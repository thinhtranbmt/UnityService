using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace UnityService
{
    /// <summary>Used when no module provides consent (AdMob replaces it with UMP + ATT): ATT on iOS, nothing elsewhere.</summary>
    internal sealed class DefaultConsentService : IConsentService
    {
        public void Request(Action<ConsentResult> onDone) => AttRequest.Request(authorized =>
            onDone(new ConsentResult { PersonalizedAds = authorized, TrackingAuthorized = authorized }));
    }

    /// <summary>iOS App Tracking Transparency prompt (plugin UnityServiceATT.mm). Other platforms: authorized.</summary>
    public static class AttRequest
    {
#if UNITY_IOS && !UNITY_EDITOR
        delegate void AttCallback(int status);
        [DllImport("__Internal")] static extern void UnityService_RequestATT(AttCallback cb);
        static Action<bool> _pending;

        [AOT.MonoPInvokeCallback(typeof(AttCallback))]
        static void OnStatus(int status)
        {
            var cb = _pending; _pending = null;
            MainThread.Post(() => cb?.Invoke(status == 3)); // 3 = ATTrackingManagerAuthorizationStatusAuthorized
        }

        public static void Request(Action<bool> onDone)
        {
            _pending = onDone;
            UnityService_RequestATT(OnStatus);
        }
#else
        public static void Request(Action<bool> onDone) => onDone?.Invoke(true);
#endif
    }
}
