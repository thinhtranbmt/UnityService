using UnityEngine;

namespace UnityService.Modules
{
    internal static class AdMobRegistration
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            ModuleRegistry.RegisterAds(() => new AdMobAdsService(UnityServiceSettings.Load(), Services.Scheduler));
            ModuleRegistry.RegisterConsent(() => new AdMobConsentService());
        }
    }
}
