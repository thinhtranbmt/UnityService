using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityService.Editor;

namespace UnityService.Tests
{
    /// <summary>Regression tests for the reviewer's deferred minor findings.</summary>
    public class MinorFixTests
    {
        // ---- 1. FileSaveStore: a write interrupted after .tmp is complete must not lose that save ----
        string _dir, _path;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "us_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); _path = Path.Combine(_dir, "save.json"); Services.ResetForTests(); }
        [TearDown] public void TearDown() { Directory.Delete(_dir, true); Services.ResetForTests(); }

        [Test]
        public void FileStore_CrashAfterMainDeleted_ReadsCompletedTmp()
        {
            var s = new FileSaveStore(_path);
            s.Write(Saves.Make("A", 1));
            s.Write(Saves.Make("B", 2));          // main=B, bak=A
            File.WriteAllText(_path + ".tmp", UnityEngine.JsonUtility.ToJson(Saves.Make("C", 3)));
            File.Delete(_path);                   // crash between delete and move
            Assert.AreEqual("C", s.Read().json);
        }

        [Test]
        public void FileStore_CrashBeforeSwap_ReadsCompletedTmp()
        {
            var s = new FileSaveStore(_path);
            s.Write(Saves.Make("A", 1));
            File.WriteAllText(_path + ".tmp", UnityEngine.JsonUtility.ToJson(Saves.Make("B", 2)));
            Assert.AreEqual("B", s.Read().json);
        }

        [Test]
        public void FileStore_HalfWrittenTmp_Ignored()
        {
            var s = new FileSaveStore(_path);
            s.Write(Saves.Make("A", 1));
            File.WriteAllText(_path + ".tmp", "{\"json\":\"B\",\"pro");
            Assert.AreEqual("A", s.Read().json);
        }

        // ---- 2. Firebase limits ----
        [Test]
        public void Firebase_ReservedEventNames_Prefixed()
        {
            Assert.AreEqual("e_firebase_x", FirebaseRules.EventName("firebase_x"));
            Assert.AreEqual("e_ga_level", FirebaseRules.EventName("ga_level"));
            Assert.AreEqual("e_session_start", FirebaseRules.EventName("session_start"));
            Assert.AreEqual("level_up", FirebaseRules.EventName("Level Up"));
            Assert.LessOrEqual(FirebaseRules.EventName(new string('a', 60)).Length, 40);
        }

        [Test]
        public void Firebase_Params_LimitedTo25_ReservedKeysPrefixed_StringsTrimmed()
        {
            var p = new Dictionary<string, object>();
            for (int i = 0; i < 30; i++) p["k" + i] = (long)i;
            p["google_x"] = new string('z', 150);
            var r = FirebaseRules.Params(p);
            Assert.AreEqual(25, r.Count);
            var all = FirebaseRules.Params(new Dictionary<string, object> { { "google_x", new string('z', 150) } });
            Assert.AreEqual("e_google_x", all[0].Key);
            Assert.AreEqual(100, ((string)all[0].Value).Length);
        }

        [Test]
        public void ReadyBuffer_HoldsUntilReady_ThenFlushesInOrder()
        {
            var got = new List<int>();
            var b = new ReadyBuffer(3);
            b.Run(() => got.Add(1)); b.Run(() => got.Add(2));
            Assert.IsEmpty(got);
            b.SetReady(true);
            b.Run(() => got.Add(3));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, got);
        }

        [Test]
        public void ReadyBuffer_Failed_DropsAndStopsBuffering()
        {
            var got = new List<int>();
            var b = new ReadyBuffer(3);
            for (int i = 0; i < 10; i++) b.Run(() => got.Add(1));
            b.SetReady(false);
            b.Run(() => got.Add(2));
            Assert.IsEmpty(got);
            Assert.AreEqual(0, b.Count);
        }

        // ---- 3. RunAll is safe when SDKs call back from many threads at once ----
        [Test]
        public void RunAll_ConcurrentCallbacks_DoneExactlyOnce()
        {
            Services.Scheduler = new ManualScheduler();
            const int n = 2000;
            int done = 0;
            var gate = new ManualResetEventSlim();
            var steps = new List<Action<Action<bool>>>();
            for (int i = 0; i < n; i++) steps.Add(cb => ThreadPool.QueueUserWorkItem(_ => { gate.Wait(); cb(true); }));
            Services.RunAll(steps, () => Interlocked.Increment(ref done));
            gate.Set();
            var until = DateTime.UtcNow.AddSeconds(10);
            while (Volatile.Read(ref done) == 0 && DateTime.UtcNow < until) Thread.Sleep(10);
            Thread.Sleep(100);
            Assert.AreEqual(1, done);
        }

        // ---- 4. A value whose ToString throws must not crash the game ----
        class Evil { public override string ToString() => throw new InvalidOperationException("boom"); }

        [Test]
        public void NormalizeValue_ThrowingToString_ReturnsTypeName()
        {
            Assert.DoesNotThrow(() => EventNames.NormalizeValue(new Evil()));
            Assert.AreEqual("Evil", EventNames.NormalizeValue(new Evil()));
        }

        // ---- 5. Buying the same product twice calls back both callers ----
        [Test]
        public void PendingCallbacks_SameIdTwice_BothCalled()
        {
            var cbs = new PendingCallbacks();
            int a = 0, b = 0;
            cbs.Add("gem", ok => a++);
            cbs.Add("gem", ok => b++);
            cbs.Complete("gem", true);
            cbs.Complete("gem", true);
            Assert.AreEqual(1, a); Assert.AreEqual(1, b);
        }

        [Test]
        public void PendingCallbacks_CompleteAll_CallsEveryId()
        {
            var cbs = new PendingCallbacks();
            var got = new List<bool>();
            cbs.Add("a", got.Add); cbs.Add("b", got.Add);
            cbs.CompleteAll(false);
            CollectionAssert.AreEqual(new[] { false, false }, got);
        }

        // ---- 6. Declining removal of an external module keeps what it depends on ----
        [Test]
        public void DeclinedExternalRemoval_KeepsItsDependencies()
        {
            var io = new FakeProjectIO
            {
                Manifest = "{\"dependencies\":{\"com.google.ads.mobile\":\"11.7.0\",\"com.google.external-dependency-manager\":\"1.2.190\"}}",
                Record = new List<string> { "edm4u" },
            };
            var installed = InstalledScanner.Scan(ManifestDocument.Parse(io.Manifest), "/nonexistent", io.Record);
            var plan = InstallPlanner.Plan(new string[0], installed, new Dictionary<string, string>());
            var r = new InstallExecutor(new FakeDownloader(), io, a => false).Execute(plan, installed);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual("1.2.190", (string)JObject.Parse(io.Manifest)["dependencies"]["com.google.external-dependency-manager"]);
        }

        // ---- 7. Custom <application> attributes keep the manifest file ----
        [Test]
        public void ManifestCleaner_UserApplicationAttribute_KeepsFile()
        {
            const string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"x\">\n" +
                "  <application android:networkSecurityConfig=\"@xml/net\">\n" +
                "    <activity android:name=\"com.unity3d.player.UnityPlayerGameActivity\"><intent-filter><category android:name=\"android.intent.category.LAUNCHER\" /></intent-filter></activity>\n" +
                "    <meta-data android:name=\"com.facebook.sdk.ApplicationId\" android:value=\"fb1\" />\n" +
                "  </application>\n</manifest>";
            var r = AndroidManifestCleaner.Clean(xml, new[] { "com.facebook." });
            Assert.IsTrue(r.Changed);
            Assert.IsFalse(r.DeleteFile);
        }

        [Test]
        public void ManifestCleaner_DefaultApplicationAttributes_StillDeletes()
        {
            const string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"x\">\n" +
                "  <application android:label=\"@string/app_name\" android:icon=\"@mipmap/app_icon\">\n" +
                "    <activity android:name=\"com.unity3d.player.UnityPlayerGameActivity\"><intent-filter><category android:name=\"android.intent.category.LAUNCHER\" /></intent-filter></activity>\n" +
                "    <meta-data android:name=\"com.facebook.sdk.ApplicationId\" android:value=\"fb1\" />\n" +
                "  </application>\n</manifest>";
            Assert.IsTrue(AndroidManifestCleaner.Clean(xml, new[] { "com.facebook." }).DeleteFile);
        }

        // ---- 8. Enter Play Mode without domain reload: registering again must not duplicate ----
        static IAnalyticsSink MakeSink() => new FakeSink();
        static void RegisterTwice() { ModuleRegistry.RegisterAnalyticsSink(MakeSink); }

        [Test]
        public void RegisterAnalyticsSink_SameFactoryTwice_NoDuplicate()
        {
            ModuleRegistry.ResetForTests();
            RegisterTwice(); RegisterTwice();
            Assert.AreEqual(1, ModuleRegistry.AnalyticsSinks.Count);
            ModuleRegistry.ResetForTests();
        }

        [Test]
        public void ResetOnPlay_ClearsInitializedState()
        {
            Services.Scheduler = new ManualScheduler();
            Services.Settings = UnityEngine.ScriptableObject.CreateInstance<UnityServiceSettings>();
            Services.Initialize();
            Assert.IsTrue(Services.IsInitialized);
            Services.ResetOnPlay();
            Assert.IsFalse(Services.IsInitialized);
        }

        // ---- 9. Games with Facebook but no AdMob can plug in their own GDPR dialog ----
        class AskedConsent : IConsentService
        {
            public bool Asked;
            public void Request(Action<ConsentResult> onDone) { Asked = true; onDone(new ConsentResult { PersonalizedAds = true }); }
        }

        [Test]
        public void CustomConsentProvider_UsedWhenSet()
        {
            Services.Scheduler = new ManualScheduler();
            var s = UnityEngine.ScriptableObject.CreateInstance<UnityServiceSettings>();
            s.enabledModules = new List<string> { "fb" };
            Services.Settings = s;
            var c = new AskedConsent();
            Services.SetConsentProvider(c);
            Services.Initialize();
            Assert.IsTrue(c.Asked);
            Assert.IsTrue(Services.Consent.PersonalizedAds);
        }
    }
}

namespace UnityService.Tests
{
    public class GeneratedFolderTests
    {
        [Test]
        public void Gpgs_Remove_DeletesItsSettingsFolder() =>
            CollectionAssert.Contains(UnityService.Editor.ModuleCatalog.Get("gpgs").GeneratedFolders, "Assets/GooglePlayGames");

        [Test]
        public void Gpgs_Remove_DeletesItsProjectSettingsFile() =>
            CollectionAssert.Contains(UnityService.Editor.ModuleCatalog.Get("gpgs").GeneratedFolders, "ProjectSettings/GooglePlayGameSettings.txt");
    }
}
