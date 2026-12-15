using System;
using System.Collections.Generic;
using Firebase.Analytics;
using UnityEngine;

namespace UnityService.Modules
{
    internal sealed class FirebaseAnalyticsSink : IAnalyticsSink
    {
        const int MaxName = 40, MaxStringValue = 100;
        bool _ready;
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
            if (!_ready) return;
            var list = new List<Parameter>();
            if (parameters != null)
                foreach (var kv in parameters)
                {
                    var key = EventNames.ToIdentifier(kv.Key, MaxName);
                    switch (kv.Value)
                    {
                        case long l: list.Add(new Parameter(key, l)); break;
                        case double d: list.Add(new Parameter(key, d)); break;
                        case bool b: list.Add(new Parameter(key, b ? 1L : 0L)); break;
                        default:
                            var s = kv.Value?.ToString() ?? "";
                            list.Add(new Parameter(key, s.Length > MaxStringValue ? s.Substring(0, MaxStringValue) : s));
                            break;
                    }
                }
            FirebaseAnalytics.LogEvent(EventNames.ToIdentifier(name, MaxName), list.ToArray());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterAnalyticsSink(() => new FirebaseAnalyticsSink());
    }
}
