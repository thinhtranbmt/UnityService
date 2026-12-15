using System;
using System.Collections;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityService.Tests.Runtime
{
    /// <summary>Runs inside real Play Mode: real frames, real timers, real threads, real files.</summary>
    public class PlayModeTests
    {
        static IEnumerator WaitUntil(Func<bool> cond, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator AutoInitialize_FinishesInPlayMode()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return WaitUntil(() => Services.IsInitialized, 10f);
            Assert.IsTrue(Services.IsInitialized, "Services did not finish initializing within 10 s");
            bool ready = false;
            Services.Initialize(() => ready = true);
            Assert.IsTrue(ready, "onReady after init must fire immediately");
        }

        [UnityTest]
        public IEnumerator DisabledModules_AreSafeNoOps()
        {
            yield return WaitUntil(() => Services.IsInitialized, 10f);
            // With AdMob compiled in, the Editor shows a placeholder ad that waits for a click.
            if (!Services.Ads.GetType().Name.StartsWith("Null")) Assert.Ignore("Ads module active in this build target");
            bool? rewarded = null, bought = null;
            Assert.DoesNotThrow(() =>
            {
                Services.Ads.ShowRewarded(ok => rewarded = ok);
                Services.Iap.Buy("x", ok => bought = ok);
                Services.Analytics.LogEvent("play_mode_test", new System.Collections.Generic.Dictionary<string, object> { { "n", 1 } });
                Services.RemoteConfig.GetString("k", "d");
            });
            yield return WaitUntil(() => rewarded.HasValue && bought.HasValue, 2f);
            Assert.IsTrue(rewarded.HasValue, "Ads.ShowRewarded never called back (initialized=" + Services.IsInitialized + ")");
            Assert.IsTrue(bought.HasValue, "Iap.Buy never called back (initialized=" + Services.IsInitialized + ")");
            Assert.IsFalse(rewarded.Value);
            Assert.IsFalse(bought.Value);
            Assert.AreEqual("d", Services.RemoteConfig.GetString("k", "d"));
        }

        [UnityTest]
        public IEnumerator MainThreadPost_FromWorkerThread_RunsOnMainThread()
        {
            yield return WaitUntil(() => Services.IsInitialized, 10f);
            int mainId = Thread.CurrentThread.ManagedThreadId, ranOn = -1;
            Task.Run(() => MainThread.Post(() => ranOn = Thread.CurrentThread.ManagedThreadId));
            yield return WaitUntil(() => ranOn != -1, 3f);
            Assert.AreEqual(mainId, ranOn);
        }

        [UnityTest]
        public IEnumerator Scheduler_After_UsesRealTime()
        {
            bool fired = false;
            Services.Scheduler.After(0.5f, () => fired = true);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(fired, "fired too early");
            yield return WaitUntil(() => fired, 2f);
            Assert.IsTrue(fired);
        }

        sealed class SlowCloud : ICloudProvider
        {
            public CloudSaveData Remote; public float Delay; public int Uploads;
            public void Fetch(Action<bool, CloudSaveData> onDone)
            {
                var data = Remote;
                Task.Run(async () => { await Task.Delay((int)(Delay * 1000)); MainThread.Post(() => onDone(true, data)); });
            }
            public void Upload(CloudSaveData data, Action<bool> onDone) { Remote = data; Uploads++; onDone(true); }
        }

        string _dir;
        // The sample project uses placeholder Firebase/SDK keys, so SDKs log network errors in Play Mode; assertions decide.
        [SetUp] public void SetUp() { LogAssert.ignoreFailingMessages = true; _dir = Path.Combine(Application.temporaryCachePath, "us_pm_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch (Exception) { } }

        static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        [UnityTest]
        public IEnumerator CloudSave_SlowCloud_LocalAfterTimeout_ThenOffersNewerCloud()
        {
            var store = new FileSaveStore(Path.Combine(_dir, "save.json"));
            store.Write(new CloudSaveData { json = "local", progress = 1, updatedAtUnixMs = 1 });
            var cloud = new SlowCloud { Delay = 1.5f, Remote = new CloudSaveData { json = "cloud", progress = 9, updatedAtUnixMs = 2 } };
            var cs = new CloudSave(store, cloud, Services.Scheduler, Now, 0.5f, false);
            string loaded = null, newer = null;
            cs.OnNewerCloudSave += j => newer = j;
            var start = Time.realtimeSinceStartup;
            cs.Load(j => loaded = j);
            yield return WaitUntil(() => loaded != null, 3f);
            Assert.AreEqual("local", loaded);
            Assert.Less(Time.realtimeSinceStartup - start, 1.4f, "Load must not wait for the slow cloud");
            yield return WaitUntil(() => newer != null, 4f);
            Assert.AreEqual("cloud", newer);
            Assert.IsTrue(cs.HasPendingNewerCloud);
        }

        [UnityTest]
        public IEnumerator CloudSave_Save_WritesDiskAndUploadsAfterFetch()
        {
            var path = Path.Combine(_dir, "save.json");
            var cloud = new SlowCloud { Delay = 0.2f };
            var cs = new CloudSave(new FileSaveStore(path), cloud, Services.Scheduler, Now, 3f, false);
            string loaded = "unset";
            cs.Load(j => loaded = j);
            yield return WaitUntil(() => loaded != "unset", 3f);
            cs.Save("{\"lv\":2}", 2);
            yield return WaitUntil(() => cloud.Uploads > 0, 3f);
            Assert.AreEqual(1, cloud.Uploads);
            Assert.AreEqual("{\"lv\":2}", cloud.Remote.json);
            Assert.AreEqual("{\"lv\":2}", new FileSaveStore(path).Read().json, "local file on disk");
        }
    }
}
