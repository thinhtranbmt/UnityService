using UnityEngine;

namespace UnityService.Modules
{
    internal static class AdMobRegistration
    {
        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            ModuleRegistry.RegisterAds(() => new AdMobAdsService(UnityServiceSettings.Load(), Services.Scheduler));
            ModuleRegistry.RegisterConsent(() => new AdMobConsentService());
        }
    }
}
