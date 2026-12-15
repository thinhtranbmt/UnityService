using System;
using Firebase.RemoteConfig;
using UnityEngine;

namespace UnityService.Modules
{
    /// <summary>Fetch + activate at startup. Keys that were never published return the caller's default.</summary>
    internal sealed class RemoteConfigService : IRemoteConfigService
    {
        bool _ready;

        public void Initialize(Action<bool> onDone) => FirebaseBootstrap.WhenReady(ok =>
        {
            if (!ok) { onDone(false); return; }
            _ready = true;
            FirebaseRemoteConfig.DefaultInstance.FetchAndActivateAsync()
                .ContinueWith(t => MainThread.Post(() => onDone(!t.IsFaulted && !t.IsCanceled)));
        });

        bool TryGet(string key, out ConfigValue value)
        {
            value = default;
            if (!_ready || string.IsNullOrEmpty(key)) return false;
            try
            {
                value = FirebaseRemoteConfig.DefaultInstance.GetValue(key);
                return value.Source == ValueSource.RemoteValue;
            }
            catch (Exception) { return false; }
        }

        public string GetString(string key, string def) => TryGet(key, out var v) ? v.StringValue : def;
        public long GetInt(string key, long def) { try { return TryGet(key, out var v) ? v.LongValue : def; } catch (Exception) { return def; } }
        public bool GetBool(string key, bool def) { try { return TryGet(key, out var v) ? v.BooleanValue : def; } catch (Exception) { return def; } }

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterRemoteConfig(() => new RemoteConfigService());
    }
}
