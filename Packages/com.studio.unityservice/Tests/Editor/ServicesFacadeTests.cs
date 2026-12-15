using NUnit.Framework;

namespace UnityService.Tests
{
    public class ServicesFacadeTests
    {
        [SetUp] public void SetUp() { ModuleRegistry.ResetForTests(); Services.ResetForTests(); }
        [TearDown] public void TearDown() { ModuleRegistry.ResetForTests(); Services.ResetForTests(); }

        [Test]
        public void ShowRewarded_BeforeInitialize_CallsBackFalse()
        {
            ModuleRegistry.RegisterAds(() => new FakeAds { Ready = true });
            bool? result = null;
            Services.Ads.ShowRewarded(r => result = r);
            Assert.AreEqual(false, result);
        }

        [Test]
        public void ShowRewarded_NoAdsModule_CallsBackFalse()
        {
            Services.Initialize();
            bool? result = null;
            Services.Ads.ShowRewarded(r => result = r);
            Assert.AreEqual(false, result);
        }

        [Test]
        public void ShowInterstitial_NoModule_InvokesOnClosed()
        {
            bool closed = false;
            Services.Ads.ShowInterstitial(() => closed = true);
            Assert.IsTrue(closed);
        }

        [Test]
        public void RemoteConfig_NoModule_ReturnsDefaults()
        {
            Services.Initialize();
            Assert.AreEqual(7, Services.RemoteConfig.GetInt("x", 7));
            Assert.AreEqual("d", Services.RemoteConfig.GetString("x", "d"));
            Assert.IsTrue(Services.RemoteConfig.GetBool("x", true));
        }

        [Test]
        public void Iap_NoModule_BuyCallsBackFalse_IsOwnedFalse()
        {
            Services.Initialize();
            bool? result = null;
            Services.Iap.Buy("gems", r => result = r);
            Assert.AreEqual(false, result);
            Assert.IsFalse(Services.Iap.IsOwned("gems"));
        }

        [Test]
        public void Initialize_IsIdempotent()
        {
            var ads = new FakeAds();
            ModuleRegistry.RegisterAds(() => ads);
            Services.Initialize();
            Services.Initialize();
            Assert.AreEqual(1, ads.InitCalls);
            Assert.IsTrue(Services.IsInitialized);
            Assert.AreSame(ads, Services.Ads);
        }

        [Test]
        public void Settings_LoadWithoutAsset_ReturnsDefaults()
        {
            var s = UnityServiceSettings.Load();
            Assert.AreEqual(5f, s.cloudLoadTimeoutSeconds);
            Assert.IsTrue(s.autoInitialize);
            Assert.IsFalse(s.iapValidateReceipts);
        }
    }
}
