using NUnit.Framework;

namespace UnityService.Tests
{
    public class CloudSaveTests
    {
        MemoryStore _local; FakeCloud _cloud; ManualScheduler _sched; long _now;
        [SetUp] public void SetUp() { _local = new MemoryStore(); _cloud = new FakeCloud(); _sched = new ManualScheduler(); _now = 1000; }

        CloudSave Make(bool withCloud = true, bool ask = false) =>
            new CloudSave(_local, withCloud ? _cloud : null, _sched, () => _now, 5f, ask);

        [Test] public void PickWinner_HigherProgressWins() => Assert.AreEqual("c", SaveResolver.PickWinner(Saves.Make("l", 1, 9), Saves.Make("c", 2, 1)).json);
        [Test] public void PickWinner_TieNewerWins() => Assert.AreEqual("c", SaveResolver.PickWinner(Saves.Make("l", 2, 1), Saves.Make("c", 2, 5)).json);
        [Test] public void PickWinner_FullTie_Local() => Assert.AreEqual("l", SaveResolver.PickWinner(Saves.Make("l", 2, 5), Saves.Make("c", 2, 5)).json);
        [Test]
        public void PickWinner_NullSides()
        {
            Assert.AreEqual("c", SaveResolver.PickWinner(null, Saves.Make("c", 0)).json);
            Assert.AreEqual("l", SaveResolver.PickWinner(Saves.Make("l", 0), null).json);
            Assert.IsNull(SaveResolver.PickWinner(null, null));
        }

        [Test]
        public void Load_NoProvider_ReturnsLocal()
        {
            _local.Data = Saves.Make("L", 1);
            string got = "unset";
            Make(withCloud: false).Load(j => got = j);
            Assert.AreEqual("L", got);
        }

        [Test]
        public void Load_CloudHigher_BeforeTimeout_ReturnsCloudAndWritesLocal()
        {
            _local.Data = Saves.Make("L", 1);
            string got = null;
            Make().Load(j => got = j);
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            Assert.AreEqual("C", got);
            Assert.AreEqual("C", _local.Data.json);
        }

        [Test]
        public void Load_LocalHigher_UploadsLocal()
        {
            _local.Data = Saves.Make("L", 9);
            string got = null;
            Make().Load(j => got = j);
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            Assert.AreEqual("L", got);
            Assert.AreEqual(1, _cloud.Uploads.Count);
            Assert.AreEqual("L", _cloud.Uploads[0].json);
        }

        [Test]
        public void Load_Timeout_ReturnsLocal_ThenRaisesOnNewerCloudSave()
        {
            _local.Data = Saves.Make("L", 1);
            var cs = Make();
            string got = null, newer = null;
            cs.OnNewerCloudSave += j => newer = j;
            cs.Load(j => got = j);
            _sched.FireAll();
            Assert.AreEqual("L", got);
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            Assert.AreEqual("C", newer);
            Assert.IsTrue(cs.HasPendingNewerCloud);
            Assert.AreEqual("L", _local.Data.json, "local must not be replaced until the game accepts");
        }

        [Test]
        public void Load_CallbackFiresOnce()
        {
            int calls = 0;
            Make().Load(_ => calls++);
            _sched.FireAll();
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Save_WhilePendingNewerCloud_DoesNotUpload()
        {
            _local.Data = Saves.Make("L", 1);
            var cs = Make();
            cs.Load(_ => { });
            _sched.FireAll();
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            cs.Save("L2", 2);
            Assert.AreEqual(0, _cloud.Uploads.Count);
            Assert.AreEqual("L2", _local.Data.json);
        }

        [Test]
        public void Save_NoPending_UploadsWithTimestamp()
        {
            var cs = Make();
            cs.Load(_ => { });
            _cloud.CompleteFetch(true, null); // cloud state known (empty)
            _now = 4242;
            cs.Save("S", 3);
            Assert.AreEqual(1, _cloud.Uploads.Count);
            Assert.AreEqual(4242, _cloud.Uploads[0].updatedAtUnixMs);
            Assert.AreEqual(3, _local.Data.progress);
        }

        [Test]
        public void AcceptNewerCloudSave_WritesPendingToLocal()
        {
            _local.Data = Saves.Make("L", 1);
            var cs = Make();
            cs.Load(_ => { });
            _sched.FireAll();
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            cs.AcceptNewerCloudSave();
            Assert.AreEqual("C", _local.Data.json);
            Assert.IsFalse(cs.HasPendingNewerCloud);
        }

        [Test]
        public void Load_FetchFails_ReturnsLocal()
        {
            _local.Data = Saves.Make("L", 1);
            string got = null;
            Make().Load(j => got = j);
            _cloud.CompleteFetch(false, null);
            Assert.AreEqual("L", got);
        }

        [Test]
        public void AskOnConflict_ResolverChoosesLocal_KeepsLocal()
        {
            _local.Data = Saves.Make("L", 1);
            var cs = Make(ask: true);
            cs.ConflictResolver = (l, c, choose) => choose(false);
            string got = null;
            cs.Load(j => got = j);
            _cloud.CompleteFetch(true, Saves.Make("C", 5));
            Assert.AreEqual("L", got);
            Assert.AreEqual("L", _local.Data.json);
        }
    }
}
