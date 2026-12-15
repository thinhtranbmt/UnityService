using System;
using System.Collections.Generic;
using UnityEngine;
using GA = GameAnalyticsSDK.GameAnalytics;

namespace UnityService.Modules
{
    /// <summary>
    /// GameAnalytics design events: LogEvent(name) → "name"; each numeric parameter also sends "name:param" with its value.
    /// </summary>
    internal sealed class GameAnalyticsSink : IAnalyticsSink
    {
        const int MaxPart = 32;
        public string Id => "gameanalytics";

        public void Initialize(Action<bool> onDone)
        {
            try { GA.Initialize(); onDone(true); }
            catch (Exception e) { Debug.LogWarning("[UnityService] GameAnalytics init: " + e.Message); onDone(false); }
        }

        public void SetConsent(ConsentResult c) { } // GA does not use advertising identifiers by default

        public void LogEvent(string name, IReadOnlyDictionary<string, object> parameters)
        {
            var evt = EventNames.ToIdentifier(name, MaxPart);
            GA.NewDesignEvent(evt);
            if (parameters == null) return;
            foreach (var kv in parameters)
            {
                float? value = kv.Value is long l ? l : kv.Value is double d ? (float?)d : null;
                if (value.HasValue) GA.NewDesignEvent(evt + ":" + EventNames.ToIdentifier(kv.Key, MaxPart), value.Value);
            }
        }

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterAnalyticsSink(() => new GameAnalyticsSink());
    }
}
