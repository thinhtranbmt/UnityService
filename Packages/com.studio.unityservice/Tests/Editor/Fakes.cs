using System;
using System.Collections.Generic;

namespace UnityService.Tests
{
    public class FakeAds : IAdsService
    {
        public int InitCalls;
        public bool Ready;
        public void Initialize(Action<bool> onDone) { InitCalls++; onDone(true); }
        public bool IsRewardedReady => Ready;
        public void ShowRewarded(Action<bool> onDone) => onDone(true);
        public void ShowInterstitial(Action onClosed) => onClosed();
        public void ShowBanner() { }
        public void HideBanner() { }
    }
}

namespace UnityService.Tests
{
    public class FakeSink : UnityService.IAnalyticsSink
    {
        public string Id { get; set; } = "fake";
        public bool Throw;
        public readonly System.Collections.Generic.List<string> Events = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.IReadOnlyDictionary<string, object> LastParams;
        public UnityService.ConsentResult? Consent;
        public void Initialize(System.Action<bool> onDone) => onDone(true);
        public void LogEvent(string name, System.Collections.Generic.IReadOnlyDictionary<string, object> p)
        {
            if (Throw) throw new System.Exception("boom");
            Events.Add(name); LastParams = p;
        }
        public void SetConsent(UnityService.ConsentResult c) => Consent = c;
    }
}
