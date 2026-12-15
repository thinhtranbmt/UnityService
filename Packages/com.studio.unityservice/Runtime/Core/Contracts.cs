using System;
using System.Collections.Generic;

namespace UnityService
{
    public interface IAdsService
    {
        void Initialize(Action<bool> onDone);
        bool IsRewardedReady { get; }
        /// <summary>onDone(true) only when the player earned the reward.</summary>
        void ShowRewarded(Action<bool> onDone);
        void ShowInterstitial(Action onClosed);
        void ShowBanner();
        void HideBanner();
    }

    public interface IAnalyticsSink
    {
        string Id { get; }
        void Initialize(Action<bool> onDone);
        void LogEvent(string name, IReadOnlyDictionary<string, object> parameters);
        void SetConsent(ConsentResult consent);
    }

    public enum IapProductType { Consumable, NonConsumable, Subscription }

    [Serializable]
    public class IapProduct
    {
        public string id;
        public IapProductType type;
    }

    public interface IIapService
    {
        void Initialize(IReadOnlyList<IapProduct> products, Action<bool> onDone);
        void Buy(string productId, Action<bool> onDone);
        void RestorePurchases(Action<bool> onDone);
        bool IsOwned(string productId);
        /// <summary>Fires for every completed purchase, including deferred and restored ones. Grant items here.</summary>
        event Action<string> OnPurchaseGranted;
    }

    public interface IRemoteConfigService
    {
        void Initialize(Action<bool> onDone);
        string GetString(string key, string def);
        long GetInt(string key, long def);
        bool GetBool(string key, bool def);
    }

    public interface IPushService
    {
        void Initialize(Action<bool> onDone);
        event Action<string> OnTokenReceived;
        event Action<IReadOnlyDictionary<string, string>> OnMessage;
    }

    public interface ICrashService
    {
        void Initialize(Action<bool> onDone);
    }

    public interface ICloudProvider
    {
        /// <summary>onDone(ok, data). data is null when the cloud has no save yet.</summary>
        void Fetch(Action<bool, CloudSaveData> onDone);
        void Upload(CloudSaveData data, Action<bool> onDone);
    }

    public interface IConsentService
    {
        void Request(Action<ConsentResult> onDone);
    }

    public struct ConsentResult
    {
        public bool PersonalizedAds;
        public bool TrackingAuthorized;
    }

    [Serializable]
    public class CloudSaveData
    {
        public string json;
        public long progress;
        public long updatedAtUnixMs;
    }

    public interface IScheduler
    {
        void After(float seconds, Action action);
    }
}

namespace UnityService
{
    /// <summary>Optional for cloud providers that learn about remote changes (iCloud KVS external change).</summary>
    public interface ICloudChangeSource
    {
        event System.Action OnCloudChanged;
    }
}
