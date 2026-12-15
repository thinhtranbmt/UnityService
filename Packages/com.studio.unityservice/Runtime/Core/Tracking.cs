using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace UnityService
{
    /// <summary>Apple App Tracking Transparency status (same values as ATTrackingManagerAuthorizationStatus) + NotSupported.</summary>
    public enum TrackingStatus { NotDetermined = 0, Restricted = 1, Denied = 2, Authorized = 3, NotSupported = 4 }

    public interface IAttPlatform
    {
        bool IsSupported { get; }
        TrackingStatus Status { get; }
        void Request(Action<TrackingStatus> onDone);
    }

    /// <summary>
    /// Services.Tracking — the iOS ATT permission. Turn the "ATT" module on in Tools > Unity Service.
    /// With requestOnStart on, the prompt is shown during Services.Initialize (before ads/analytics start);
    /// otherwise call Request() at the moment you choose. Other platforms: NotSupported, tracking allowed.
    /// </summary>
    public sealed class TrackingService
    {
        internal IAttPlatform Platform { get; set; } = new NativeAtt();

        public TrackingStatus Status => Platform.Status;

        /// <summary>True when ads/analytics may use the IDFA: authorized on iOS, or a platform without ATT.</summary>
        public bool IsAllowed => Allowed(Status);

        static bool Allowed(TrackingStatus s) => s == TrackingStatus.Authorized || s == TrackingStatus.NotSupported;
        static UnityServiceSettings Settings => Services.Settings ?? UnityServiceSettings.Load();

        /// <summary>Shows the prompt if not answered yet (Apple shows it only once), then reports the status.</summary>
        public void Request(Action<TrackingStatus> onDone)
        {
            if (!Platform.IsSupported) { onDone?.Invoke(TrackingStatus.NotSupported); return; }
            if (!Settings.IsEnabled("att"))
            {
                // Without NSUserTrackingUsageDescription (added only when the module is on) iOS kills the app.
                Debug.LogWarning("[UnityService] ATT module is off (Tools > Unity Service): tracking prompt not shown.");
                onDone?.Invoke(Status);
                return;
            }
            if (Status != TrackingStatus.NotDetermined) { onDone?.Invoke(Status); return; }
            Platform.Request(s => MainThread.Post(() => onDone?.Invoke(s)));
        }

        /// <summary>Used by consent services: may the SDKs track this user?</summary>
        internal void ForConsent(Action<bool> onDone)
        {
            if (!Platform.IsSupported) { onDone(true); return; }
            if (!Settings.IsEnabled("att")) { onDone(false); return; }
            if (!Settings.attRequestOnStart) { onDone(IsAllowed); return; }
            Request(s => onDone(Allowed(s)));
        }
    }

    /// <summary>Plugin UnityServiceATT.mm on iOS; elsewhere ATT does not exist.</summary>
    internal sealed class NativeAtt : IAttPlatform
    {
#if UNITY_IOS && !UNITY_EDITOR
        delegate void AttCallback(int status);
        [DllImport("__Internal")] static extern void UnityService_RequestATT(AttCallback cb);
        [DllImport("__Internal")] static extern int UnityService_ATTStatus();
        static Action<TrackingStatus> _pending;

        [AOT.MonoPInvokeCallback(typeof(AttCallback))]
        static void OnStatus(int status)
        {
            var cb = _pending; _pending = null;
            MainThread.Post(() => cb?.Invoke((TrackingStatus)status));
        }

        public bool IsSupported => true;
        public TrackingStatus Status => (TrackingStatus)UnityService_ATTStatus();
        public void Request(Action<TrackingStatus> onDone) { _pending = onDone; UnityService_RequestATT(OnStatus); }
#else
        public bool IsSupported => false;
        public TrackingStatus Status => TrackingStatus.NotSupported;
        public void Request(Action<TrackingStatus> onDone) => onDone?.Invoke(TrackingStatus.NotSupported);
#endif
    }
}
