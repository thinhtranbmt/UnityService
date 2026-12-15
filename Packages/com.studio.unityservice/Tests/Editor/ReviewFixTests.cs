using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityService.Tests
{
    public class FakeIap : IIapService
    {
        public event Action<string> OnPurchaseGranted;
        public void Initialize(IReadOnlyList<IapProduct> products, Action<bool> onDone) { OnPurchaseGranted?.Invoke("restored_gem"); onDone(true); }
        public void Buy(string productId, Action<bool> onDone) { OnPurchaseGranted?.Invoke(productId); onDone(true); }
        public void RestorePurchases(Action<bool> onDone) => onDone(true);
        public bool IsOwned(string productId) => false;
    }

    public class FakePush : IPushService
    {
        public event Action<string> OnTokenReceived;
        public event Action<IReadOnlyDictionary<string, string>> OnMessage;
        public void Initialize(Action<bool> onDone)
        {
            OnTokenReceived?.Invoke("tok");
            OnMessage?.Invoke(new Dictionary<string, string> { { "k", "v" } });
            onDone(true);
        }
    }

    public class ServicesEventTests
    {
        [SetUp] public void SetUp() { ModuleRegistry.ResetForTests(); Services.ResetForTests(); PendingGrants.ClearForTests(); }
        [TearDown] public void TearDown() { ModuleRegistry.ResetForTests(); Services.ResetForTests(); PendingGrants.ClearForTests(); }

        [Test]
        public void Iap_SubscribeBeforeInit_ReceivesGrantFiredDuringInit()
        {
            ModuleRegistry.RegisterIap(() => new FakeIap());
            var got = new List<string>();
            Services.Iap.OnPurchaseGranted += got.Add;
            Services.Initialize();
            CollectionAssert.AreEqual(new[] { "restored_gem" }, got);
        }

        [Test]
        public void Iap_GrantWithNoSubscriber_DeliveredOnSubscribe_Once()
        {
            ModuleRegistry.RegisterIap(() => new FakeIap());
            Services.Initialize();
            var got = new List<string>();
            Services.Iap.OnPurchaseGranted += got.Add;
            Services.Iap.OnPurchaseGranted += _ => { };
            CollectionAssert.AreEqual(new[] { "restored_gem" }, got);
        }

        [Test]
        public void Iap_UndeliveredGrant_SurvivesRestart()
        {
            ModuleRegistry.RegisterIap(() => new FakeIap());
            Services.Initialize();
            Services.ResetForTests(); // app killed before the game subscribed
            var got = new List<string>();
            Services.Iap.OnPurchaseGranted += got.Add;
            CollectionAssert.AreEqual(new[] { "restored_gem" }, got);
        }

        [Test]
        public void Push_TokenAndMessageBeforeSubscribe_Replayed()
        {
            ModuleRegistry.RegisterPush(() => new FakePush());
            Services.Initialize();
            string token = null; IReadOnlyDictionary<string, string> msg = null;
            Services.Push.OnTokenReceived += t => token = t;
            Services.Push.OnMessage += m => msg = m;
            Assert.AreEqual("tok", token);
            Assert.AreEqual("v", msg["k"]);
        }

        [Test]
        public void Initialize_FactoryThrows_StillFinishes()
        {
            ModuleRegistry.RegisterAds(() => throw new Exception("boom"));
            LogAssert.ignoreFailingMessages = true;
            bool ready = false;
            Services.Initialize(() => ready = true);
            LogAssert.ignoreFailingMessages = false;
            Assert.IsTrue(ready);
            Assert.IsTrue(Services.IsInitialized);
        }

        [Test]
        public void Initialize_OnReadyThrows_OtherCallbacksAndEventStillRun()
        {
            bool second = false, evt = false;
            Services.OnInitialized += () => evt = true;
            LogAssert.ignoreFailingMessages = true;
            Services.Initialize(() => throw new Exception("game bug"));
            Services.Initialize(() => second = true);
            LogAssert.ignoreFailingMessages = false;
            Assert.IsTrue(second);
            Assert.IsTrue(evt);
        }
    }

    public class CloudSaveRaceTests
    {
        MemoryStore _local; FakeCloud _cloud; ManualScheduler _sched; long _now = 1000;
        [SetUp] public void SetUp() { _local = new MemoryStore(); _cloud = new FakeCloud(); _sched = new ManualScheduler(); }
        CloudSave Make(bool ask = false) => new CloudSave(_local, _cloud, _sched, () => _now, 5f, ask);

        [Test]
        public void LateFetch_ComparesAgainstLatestLocal_NotStaleSnapshot()
        {
            _local.Data = Saves.Make("L10", 10);
            var cs = Make();
            string newer = null;
            cs.OnNewerCloudSave += j => newer = j;
            cs.Load(_ => { });
            _sched.FireAll();
            cs.Save("L15", 15);
            _cloud.CompleteFetch(true, Saves.Make("C12", 12));
            Assert.IsNull(newer, "cloud 12 is behind local 15");
            Assert.IsFalse(cs.HasPendingNewerCloud);
            Assert.AreEqual("L15", _local.Data.json);
            Assert.AreEqual("L15", _cloud.Uploads[_cloud.Uploads.Count - 1].json);
        }

        [Test]
        public void LateFetch_CloudEmpty_UploadsLatestNotSnapshot()
        {
            _local.Data = Saves.Make("L10", 10);
            var cs = Make();
            cs.Load(_ => { });
            _sched.FireAll();
            cs.Save("L15", 15);
            _cloud.CompleteFetch(true, null);
            Assert.AreEqual("L15", _cloud.Uploads[_cloud.Uploads.Count - 1].json);
            Assert.IsFalse(_cloud.Uploads.Exists(u => u.json == "L10"));
        }

        [Test]
        public void Save_BeforeAnyFetch_NoUpload_ThenCloudAheadRaisesNewer()
        {
            var cs = Make();
            string newer = null;
            cs.OnNewerCloudSave += j => newer = j;
            cs.Save("fresh", 1);
            Assert.AreEqual(0, _cloud.Uploads.Count, "cloud state unknown: must not overwrite");
            Assert.IsNotNull(_cloud.PendingFetch, "Save starts a background sync");
            _cloud.CompleteFetch(true, Saves.Make("C100", 100));
            Assert.AreEqual("C100", newer);
            Assert.AreEqual(0, _cloud.Uploads.Count);
        }

        [Test]
        public void Save_BeforeAnyFetch_CloudEmpty_UploadsAfterFetch()
        {
            var cs = Make();
            cs.Save("fresh", 1);
            _cloud.CompleteFetch(true, null);
            Assert.AreEqual("fresh", _cloud.Uploads[0].json);
        }

        [Test]
        public void Save_FetchFailed_NoUpload_RetriedOnNextSave()
        {
            var cs = Make();
            cs.Save("a", 1);
            _cloud.CompleteFetch(false, null);
            Assert.AreEqual(0, _cloud.Uploads.Count);
            cs.Save("b", 2);
            Assert.IsNotNull(_cloud.PendingFetch);
            _cloud.CompleteFetch(true, null);
            Assert.AreEqual("b", _cloud.Uploads[0].json);
        }

        [Test]
        public void UploadRejected_NextSaveRefetches()
        {
            var cs = Make();
            cs.Load(_ => { });
            _cloud.CompleteFetch(true, null);
            _cloud.RejectUploads = true;
            cs.Save("x", 1);
            cs.Save("y", 2);
            Assert.IsNotNull(_cloud.PendingFetch);
        }

        [Test]
        public void CloudChangedNotification_TriggersLateResolve()
        {
            _local.Data = Saves.Make("L", 1);
            var cs = Make();
            string newer = null;
            cs.OnNewerCloudSave += j => newer = j;
            cs.Load(_ => { });
            _cloud.CompleteFetch(true, null);
            _cloud.RaiseChanged();
            _cloud.CompleteFetch(true, Saves.Make("C100", 100));
            Assert.AreEqual("C100", newer);
        }

        [Test]
        public void AskOnConflict_SlowResolver_TimeoutIgnored_ChoiceReturned()
        {
            _local.Data = Saves.Make("L", 1);
            var cs = Make(ask: true);
            Action<bool> choose = null;
            cs.ConflictResolver = (l, c, ch) => choose = ch;
            string got = null; int calls = 0;
            cs.Load(j => { got = j; calls++; });
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            _sched.FireAll();          // player still deciding
            Assert.AreEqual(0, calls);
            choose(true);
            Assert.AreEqual("C", got);
            Assert.AreEqual(1, calls);
        }
    }
}
