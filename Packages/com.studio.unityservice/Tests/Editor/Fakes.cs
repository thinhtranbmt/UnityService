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
