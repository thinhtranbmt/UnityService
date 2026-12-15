using System;
using System.Collections.Generic;

namespace UnityService
{
    // Used when a module is off or not initialized yet: do nothing, always call back.
    internal sealed class NullAds : IAdsService
    {
        public static readonly NullAds Instance = new NullAds();
        public void Initialize(Action<bool> onDone) => onDone?.Invoke(true);
        public bool IsRewardedReady => false;
        public void ShowRewarded(Action<bool> onDone) => onDone?.Invoke(false);
        public void ShowInterstitial(Action onClosed) => onClosed?.Invoke();
        public void ShowBanner() { }
        public void HideBanner() { }
    }

    internal sealed class NullIap : IIapService
    {
        public static readonly NullIap Instance = new NullIap();
        public void Initialize(IReadOnlyList<IapProduct> products, Action<bool> onDone) => onDone?.Invoke(true);
        public void Buy(string productId, Action<bool> onDone) => onDone?.Invoke(false);
        public void RestorePurchases(Action<bool> onDone) => onDone?.Invoke(false);
        public bool IsOwned(string productId) => false;
        public event Action<string> OnPurchaseGranted { add { } remove { } }
    }

    internal sealed class NullRemoteConfig : IRemoteConfigService
    {
        public static readonly NullRemoteConfig Instance = new NullRemoteConfig();
        public void Initialize(Action<bool> onDone) => onDone?.Invoke(true);
        public string GetString(string key, string def) => def;
        public long GetInt(string key, long def) => def;
        public bool GetBool(string key, bool def) => def;
    }

    internal sealed class NullPush : IPushService
    {
        public static readonly NullPush Instance = new NullPush();
        public void Initialize(Action<bool> onDone) => onDone?.Invoke(true);
        public event Action<string> OnTokenReceived { add { } remove { } }
        public event Action<IReadOnlyDictionary<string, string>> OnMessage { add { } remove { } }
    }
}
