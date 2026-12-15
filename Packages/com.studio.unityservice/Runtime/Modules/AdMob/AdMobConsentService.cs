using System;
using GoogleMobileAds.Ump.Api;

namespace UnityService.Modules
{
    /// <summary>Google UMP (GDPR form when required), then iOS ATT (when the ATT module is on).</summary>
    internal sealed class AdMobConsentService : IConsentService
    {
        public void Request(Action<ConsentResult> onDone)
        {
            ConsentInformation.Update(Parameters(UnityServiceSettings.Load()), updateError =>
            {
                if (updateError != null) { AskAtt(onDone); return; }
                ConsentForm.LoadAndShowConsentFormIfRequired(_ => AskAtt(onDone));
            });
        }

        static ConsentRequestParameters Parameters(UnityServiceSettings s)
        {
            var p = new ConsentRequestParameters();
            if (!UnityEngine.Debug.isDebugBuild || s.umpDebugGeography == UmpDebugGeography.Off) return p;
            p.ConsentDebugSettings = new ConsentDebugSettings
            {
                DebugGeography = s.umpDebugGeography == UmpDebugGeography.EEA ? DebugGeography.EEA : DebugGeography.NotEEA,
                TestDeviceHashedIds = new System.Collections.Generic.List<string>(s.umpTestDeviceIds ?? new System.Collections.Generic.List<string>()),
            };
            return p;
        }

        static void AskAtt(Action<ConsentResult> onDone)
        {
            bool canRequestAds = ConsentInformation.CanRequestAds();
            Services.Tracking.ForConsent(tracking => onDone(new ConsentResult
            {
                PersonalizedAds = canRequestAds && tracking,
                TrackingAuthorized = tracking,
            }));
        }
    }
}
