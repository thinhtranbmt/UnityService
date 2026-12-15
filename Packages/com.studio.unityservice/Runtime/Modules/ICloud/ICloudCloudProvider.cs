using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace UnityService.Modules
{
    /// <summary>iCloud Key-Value Store (1 MB limit), key "unityservice_save". Native side: UnityServiceICloud.mm.</summary>
    internal sealed class ICloudCloudProvider : ICloudProvider, ICloudChangeSource
    {
        /// <summary>Raised when iCloud delivers server values (e.g. the first sync on a new device) so CloudSave re-checks.</summary>
        public event Action OnCloudChanged;
        static ICloudCloudProvider _instance;

        public ICloudCloudProvider()
        {
            _instance = this;
#if UNITY_IOS && !UNITY_EDITOR
            UnityService_ICloudObserve(OnChangedNative);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern bool UnityService_ICloudAvailable();
        [DllImport("__Internal")] static extern string UnityService_ICloudLoad();
        [DllImport("__Internal")] static extern bool UnityService_ICloudSave(string value);
        delegate void ChangedCallback();
        [DllImport("__Internal")] static extern void UnityService_ICloudObserve(ChangedCallback cb);

        [AOT.MonoPInvokeCallback(typeof(ChangedCallback))]
        static void OnChangedNative() => MainThread.Post(() => _instance?.OnCloudChanged?.Invoke());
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

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer) ModuleRegistry.RegisterCloudProvider(() => new ICloudCloudProvider());
        }
    }
}
