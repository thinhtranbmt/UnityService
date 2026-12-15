using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace UnityService.Modules
{
    internal sealed class AdMobAdsService : IAdsService
    {
        // Google's public test ad units (used when the field is empty in Editor / development builds).
        const string TestRewardedAndroid = "ca-app-pub-3940256099942544/5224354917", TestRewardedIos = "ca-app-pub-3940256099942544/1712485313";
        const string TestInterAndroid = "ca-app-pub-3940256099942544/1033173712", TestInterIos = "ca-app-pub-3940256099942544/4411468910";
        const string TestBannerAndroid = "ca-app-pub-3940256099942544/6300978111", TestBannerIos = "ca-app-pub-3940256099942544/2934735716";
        const float MaxBackoff = 60f;

        readonly UnityServiceSettings _s;
        readonly IScheduler _scheduler;
        RewardedAd _rewarded;
        InterstitialAd _interstitial;
        BannerView _banner;
        float _rewardedBackoff = 2f, _interBackoff = 2f;
        bool _initialized;

        public AdMobAdsService(UnityServiceSettings settings, IScheduler scheduler) { _s = settings; _scheduler = scheduler; }

        static bool IsIos => Application.platform == RuntimePlatform.IPhonePlayer;
        static bool AllowTestIds => Application.isEditor || Debug.isDebugBuild;

        string Unit(string android, string ios, string testAndroid, string testIos)
        {
            var id = IsIos ? ios : android;
            if (string.IsNullOrEmpty(id) && AllowTestIds) id = IsIos ? testIos : testAndroid;
            return id;
        }

        string RewardedId => Unit(_s.admobRewardedAndroid, _s.admobRewardedIos, TestRewardedAndroid, TestRewardedIos);
        string InterId => Unit(_s.admobInterstitialAndroid, _s.admobInterstitialIos, TestInterAndroid, TestInterIos);
        string BannerId => Unit(_s.admobBannerAndroid, _s.admobBannerIos, TestBannerAndroid, TestBannerIos);

        /// <summary>Ads are initialized and requested only once UMP says ads may be requested (Google policy).</summary>
        public void Initialize(Action<bool> onDone)
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            onDone(true); // the service is usable at once; ads simply stay "not ready" until consent allows them
            StartWhenAllowed();
        }

        void StartWhenAllowed()
        {
            if (!ConsentInformation.CanRequestAds()) { _scheduler.After(5f, StartWhenAllowed); return; }
            MobileAds.Initialize(_ =>
            {
                _initialized = true;
                LoadRewarded();
                LoadInterstitial();
            });
        }

        public bool IsRewardedReady => _rewarded != null && _rewarded.CanShowAd();

        public void ShowRewarded(Action<bool> onDone)
        {
            if (!IsRewardedReady) { onDone?.Invoke(false); return; }
            var ad = _rewarded;
            _rewarded = null;
            bool earned = false, finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                ad.Destroy();
                LoadRewarded();
                onDone?.Invoke(earned);
            }
            ad.OnAdFullScreenContentClosed += Finish;
            ad.OnAdFullScreenContentFailed += _ => Finish();
            ad.Show(_ => earned = true);
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (_interstitial == null || !_interstitial.CanShowAd()) { onClosed?.Invoke(); return; }
            var ad = _interstitial;
            _interstitial = null;
            bool finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                ad.Destroy();
                LoadInterstitial();
                onClosed?.Invoke();
            }
            ad.OnAdFullScreenContentClosed += Finish;
            ad.OnAdFullScreenContentFailed += _ => Finish();
            ad.Show();
        }

        public void ShowBanner()
        {
            if (!_initialized || string.IsNullOrEmpty(BannerId)) return;
            if (_banner == null)
            {
                var size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
                _banner = new BannerView(BannerId, size, AdPosition.Bottom);
                _banner.LoadAd(new AdRequest());
            }
            _banner.Show();
        }

        public void HideBanner() => _banner?.Hide();

        void LoadRewarded()
        {
            if (string.IsNullOrEmpty(RewardedId)) return;
            RewardedAd.Load(RewardedId, new AdRequest(), (ad, error) =>
            {
                if (error != null || ad == null)
                {
                    _scheduler.After(_rewardedBackoff, LoadRewarded);
                    _rewardedBackoff = Mathf.Min(_rewardedBackoff * 2, MaxBackoff);
                    return;
                }
                _rewardedBackoff = 2f;
                _rewarded = ad;
            });
        }

        void LoadInterstitial()
        {
            if (string.IsNullOrEmpty(InterId)) return;
            InterstitialAd.Load(InterId, new AdRequest(), (ad, error) =>
            {
                if (error != null || ad == null)
                {
                    _scheduler.After(_interBackoff, LoadInterstitial);
                    _interBackoff = Mathf.Min(_interBackoff * 2, MaxBackoff);
                    return;
                }
                _interBackoff = 2f;
                _interstitial = ad;
            });
        }
    }
}
