using System;
using System.IO;
using UnityEngine;

namespace UnityService
{
    public static partial class Services
    {
        static CloudSave _cloudSave;

        /// <summary>Usable at any time, also before Initialize. Without a cloud module it only saves locally.</summary>
        public static CloudSave CloudSave
        {
            get
            {
                if (_cloudSave != null) return _cloudSave;
                var s = Settings ?? UnityServiceSettings.Load();
                ICloudProvider provider = null;
                try { provider = ModuleRegistry.CloudProvider?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                _cloudSave = new CloudSave(
                    new FileSaveStore(Path.Combine(Application.persistentDataPath, "unityservice_save.json")),
                    provider, UnityScheduler.Instance,
                    () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    s.cloudLoadTimeoutSeconds, s.askOnCloudConflict);
                return _cloudSave;
            }
        }

        static void ResetCloudSaveForTests() => _cloudSave = null;
    }
}
