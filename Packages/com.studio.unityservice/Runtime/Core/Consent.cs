using System;

namespace UnityService
{
    /// <summary>Used when no module provides consent (AdMob replaces it with UMP + ATT): only the ATT answer.</summary>
    internal sealed class DefaultConsentService : IConsentService
    {
        public void Request(Action<ConsentResult> onDone) => Services.Tracking.ForConsent(allowed =>
            onDone(new ConsentResult { PersonalizedAds = allowed, TrackingAuthorized = allowed }));
    }
}
