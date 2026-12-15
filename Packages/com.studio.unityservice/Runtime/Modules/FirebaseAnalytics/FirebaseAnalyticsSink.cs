using System;
using System.Collections.Generic;
using Firebase.Analytics;
using UnityEngine;

namespace UnityService.Modules
{
    internal sealed class FirebaseAnalyticsSink : IAnalyticsSink
    {
        bool _ready;
        readonly ReadyBuffer _early = new ReadyBuffer(100); // events that arrive before Firebase is ready (init may exceed Services' 10 s)
        ConsentResult? _consent;

        public string Id => "firebase";

        public void Initialize(Action<bool> onDone) => FirebaseBootstrap.WhenReady(ok =>
        {
            _ready = ok;
            if (ok)
            {
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                if (_consent.HasValue) ApplyConsent(_consent.Value);
            }
            _early.SetReady(ok);
            onDone(ok);
        });

        public void SetConsent(ConsentResult c)
        {
            _consent = c;
            if (_ready) ApplyConsent(c);
        }

        static void ApplyConsent(ConsentResult c)
        {
            var granted = ConsentStatus.Granted;
            var ads = c.PersonalizedAds ? granted : ConsentStatus.Denied;
            FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, ConsentStatus>
            {
                { ConsentType.AnalyticsStorage, granted },
                { ConsentType.AdStorage, ads },
                { ConsentType.AdUserData, ads },
                { ConsentType.AdPersonalization, ads },
            });
        }

        public void LogEvent(string name, IReadOnlyDictionary<string, object> parameters)
        {
            var eventName = FirebaseRules.EventName(name);
            var list = new List<Parameter>();
            foreach (var kv in FirebaseRules.Params(parameters))
            {
                switch (kv.Value)
                {
                    case long l: list.Add(new Parameter(kv.Key, l)); break;
                    case double d: list.Add(new Parameter(kv.Key, d)); break;
                    default: list.Add(new Parameter(kv.Key, (string)kv.Value)); break;
                }
            }
            var args = list.ToArray();
            _early.Run(() => FirebaseAnalytics.LogEvent(eventName, args));
        }

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterAnalyticsSink(() => new FirebaseAnalyticsSink());
    }
}
