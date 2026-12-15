using System;
using GoogleMobileAds.Ump.Api;

namespace UnityService.Modules
{
    /// <summary>Google UMP (GDPR form when required), then iOS ATT (when the ATT module is on).</summary>
    internal sealed class AdMobConsentService : IConsentService
    {
        public void Request(Action<ConsentResult> onDone)
        {
            ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
            {
                if (updateError != null) { AskAtt(onDone); return; }
                ConsentForm.LoadAndShowConsentFormIfRequired(_ => AskAtt(onDone));
            });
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
