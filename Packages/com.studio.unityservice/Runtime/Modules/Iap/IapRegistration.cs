using UnityEngine;

namespace UnityService.Modules
{
    internal static class IapRegistration
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterIap(() => new UnityIapService(UnityServiceSettings.Load().iapValidateReceipts));
    }
}
