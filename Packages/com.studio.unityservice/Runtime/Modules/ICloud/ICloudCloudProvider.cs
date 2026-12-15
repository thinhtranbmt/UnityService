using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace UnityService.Modules
{
    /// <summary>iCloud Key-Value Store (1 MB limit), key "unityservice_save". Native side: UnityServiceICloud.mm.</summary>
    internal sealed class ICloudCloudProvider : ICloudProvider
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern bool UnityService_ICloudAvailable();
        [DllImport("__Internal")] static extern string UnityService_ICloudLoad();
        [DllImport("__Internal")] static extern bool UnityService_ICloudSave(string value);
#else
        static bool UnityService_ICloudAvailable() => false;
        static string UnityService_ICloudLoad() => null;
        static bool UnityService_ICloudSave(string value) => false;
#endif

        public void Fetch(Action<bool, CloudSaveData> onDone)
        {
            try
            {
                if (!UnityService_ICloudAvailable()) { onDone(false, null); return; }
                onDone(true, CloudPayload.FromString(UnityService_ICloudLoad()));
            }
            catch (Exception e) { Debug.LogWarning("[UnityService] iCloud fetch: " + e.Message); onDone(false, null); }
        }

        public void Upload(CloudSaveData data, Action<bool> onDone)
        {
            try { onDone(UnityService_ICloudAvailable() && UnityService_ICloudSave(CloudPayload.ToString(data))); }
            catch (Exception e) { Debug.LogWarning("[UnityService] iCloud upload: " + e.Message); onDone(false); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer) ModuleRegistry.RegisterCloudProvider(() => new ICloudCloudProvider());
        }
    }
}
