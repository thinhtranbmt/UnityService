using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace UnityService.Tests
{
    public class InitOrderTests
    {
        readonly List<string> _log = new List<string>();
        ManualScheduler _sched;

        class LogConsent : IConsentService
        {
            public List<string> Log; public ConsentResult Result;
            public void Request(Action<ConsentResult> onDone) { Log.Add("consent"); onDone(Result); }
        }

        class LogAds : IAdsService
        {
            public List<string> Log; public bool Hang;
            public void Initialize(Action<bool> onDone) { Log.Add("ads"); if (!Hang) onDone(true); }
            public bool IsRewardedReady => false;
            public void ShowRewarded(Action<bool> onDone) => onDone(false);
            public void ShowInterstitial(Action onClosed) => onClosed();
            public void ShowBanner() { }
            public void HideBanner() { }
        }

        [SetUp]
        public void SetUp()
        {
            ModuleRegistry.ResetForTests(); Services.ResetForTests(); _log.Clear();
            _sched = new ManualScheduler();
            Services.Scheduler = _sched;
        }

        [TearDown] public void TearDown() { ModuleRegistry.ResetForTests(); Services.ResetForTests(); }

        void UseSettings(params string[] modules)
        {
            var s = ScriptableObject.CreateInstance<UnityServiceSettings>();
            s.enabledModules = new List<string>(modules);
            Services.Settings = s;
        }

        [Test]
        public void ConsentRequired_RequestedBeforeAnyInit()
        {
            UseSettings("admob");
            ModuleRegistry.RegisterConsent(() => new LogConsent { Log = _log });
            ModuleRegistry.RegisterAds(() => new LogAds { Log = _log });
            Services.Initialize();
            CollectionAssert.AreEqual(new[] { "consent", "ads" }, _log);
            Assert.IsTrue(Services.IsInitialized);
        }

        [Test]
        public void ConsentNotRequired_Skipped()
        {
            UseSettings("iap");
            ModuleRegistry.RegisterConsent(() => new LogConsent { Log = _log });
            ModuleRegistry.RegisterAds(() => new LogAds { Log = _log });
            Services.Initialize();
            CollectionAssert.AreEqual(new[] { "ads" }, _log);
        }

        [Test]
        public void SinksReceiveConsentResult()
        {
            UseSettings("fb");
            var sink = new FakeSink();
            ModuleRegistry.RegisterConsent(() => new LogConsent { Log = _log, Result = new ConsentResult { TrackingAuthorized = true } });
            ModuleRegistry.RegisterAnalyticsSink(() => sink);
            Services.Initialize();
            Assert.IsTrue(sink.Consent.HasValue);
            Assert.IsTrue(sink.Consent.Value.TrackingAuthorized);
        }

        [Test]
        public void ConsentRequired_NoConsentModule_UsesDefault()
        {
            UseSettings("fb");
            var sink = new FakeSink();
            ModuleRegistry.RegisterAnalyticsSink(() => sink);
            Services.Initialize();
            Assert.IsTrue(Services.IsInitialized);
            Assert.IsTrue(sink.Consent.HasValue);
        }

        [Test]
        public void HangingService_TimesOut_OnInitializedStillFires()
        {
            UseSettings("admob");
            ModuleRegistry.RegisterAds(() => new LogAds { Log = _log, Hang = true });
            bool ready = false;
            Services.Initialize(() => ready = true);
            Assert.IsFalse(ready);
            _sched.FireAll();
            Assert.IsTrue(ready);
        }
    }
}
