using System;
using System.Collections.Generic;
using Facebook.Unity;
using UnityEngine;

namespace UnityService.Modules
{
    /// <summary>Facebook App Events. App ID / client token come from UnityServiceSettings (synced into FacebookSettings).</summary>
    internal sealed class FacebookAnalyticsSink : IAnalyticsSink
    {
        const int MaxName = 40;
        ConsentResult? _consent;

        public string Id => "facebook";

        public void Initialize(Action<bool> onDone)
        {
            void Ready()
            {
                if (FB.IsInitialized)
                {
                    ApplyConsent();
                    FB.ActivateApp();
                }
                onDone(FB.IsInitialized);
            }
            if (FB.IsInitialized) { Ready(); return; }
            try { FB.Init(Ready); }
            catch (Exception e) { Debug.LogWarning("[UnityService] FB.Init: " + e.Message); onDone(false); }
        }

        public void SetConsent(ConsentResult c)
        {
            _consent = c;
            if (FB.IsInitialized) ApplyConsent();
        }

        void ApplyConsent()
        {
            if (!_consent.HasValue) return;
#if UNITY_IOS
            FB.Mobile.SetAdvertiserTrackingEnabled(_consent.Value.TrackingAuthorized);
#endif
            FB.Mobile.SetAdvertiserIDCollectionEnabled(_consent.Value.TrackingAuthorized);
        }

        public void LogEvent(string name, IReadOnlyDictionary<string, object> parameters)
        {
            if (!FB.IsInitialized) return;
            var p = new Dictionary<string, object>();
            if (parameters != null) foreach (var kv in parameters) p[EventNames.ToIdentifier(kv.Key, MaxName)] = kv.Value;
            FB.LogAppEvent(EventNames.ToIdentifier(name, MaxName), null, p);
        }

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterAnalyticsSink(() => new FacebookAnalyticsSink());
    }
}
