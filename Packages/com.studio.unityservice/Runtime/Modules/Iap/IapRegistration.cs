using UnityEngine;

namespace UnityService.Modules
{
    internal static class IapRegistration
    {
        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterIap(() => new UnityIapService(UnityServiceSettings.Load().iapValidateReceipts));
    }
}
