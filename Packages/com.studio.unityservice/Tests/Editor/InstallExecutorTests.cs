using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class InstallExecutorTests
    {
        FakeDownloader _dl; FakeProjectIO _io;
        [SetUp] public void SetUp() { _dl = new FakeDownloader(); _io = new FakeProjectIO(); }

        InstallResult Run(string[] selected, bool confirm = true)
        {
            var installed = InstalledScanner.Scan(ManifestDocument.Parse(_io.Manifest), "/nonexistent", _io.Record);
            var plan = InstallPlanner.Plan(selected, installed, new Dictionary<string, string>());
            return new InstallExecutor(_dl, _io, _ => confirm).Execute(plan, installed);
        }

        [Test]
        public void DownloadFails_NothingWritten()
        {
            _dl.FailUrls.Add("*");
            var before = _io.Manifest;
            var r = Run(new[] { "fa", "iap" });
            Assert.IsFalse(r.Success);
            StringAssert.Contains("404", r.Error);
            Assert.AreEqual(before, _io.Manifest);
            Assert.IsEmpty(_io.Calls);
        }

        [Test]
        public void RemoveExternalDeclined_ModuleKept()
        {
            _io.Manifest = "{\"dependencies\":{\"com.unity.purchasing\":\"4.12.0\"}}";
            var r = Run(new string[0], confirm: false);
            Assert.IsTrue(r.Success);
            Assert.AreEqual("4.12.0", (string)JObject.Parse(_io.Manifest)["dependencies"]["com.unity.purchasing"]);
            StringAssert.Contains("US_IAP", _io.Defines["Android"]);
        }

        [Test]
        public void Tgz_Install_WritesFileDependency()
        {
            var r = Run(new[] { "fa" });
            Assert.IsTrue(r.Success, r.Error);
            var deps = JObject.Parse(_io.Manifest)["dependencies"];
            Assert.AreEqual("file:UnityServiceTgz/com.google.firebase.analytics-14.2.0.tgz", (string)deps["com.google.firebase.analytics"]);
            Assert.AreEqual("file:UnityServiceTgz/com.google.firebase.app-14.2.0.tgz", (string)deps["com.google.firebase.app"]);
            CollectionAssert.Contains(_io.Calls, "put:com.google.firebase.analytics-14.2.0.tgz");
            CollectionAssert.Contains(_dl.Urls, "https://dl.google.com/games/registry/unity/com.google.firebase.analytics/com.google.firebase.analytics-14.2.0.tgz");
            StringAssert.Contains("US_FA", _io.Defines["iOS"]);
            CollectionAssert.AreEquivalent(new[] { "edm4u", "firebase-app", "fa" }, _io.Record);
            Assert.AreEqual(1, _io.ManifestWrites);
        }

        [Test]
        public void OpenUpm_Install_AddsScopedRegistry()
        {
            Run(new[] { "admob" });
            var regs = (JArray)JObject.Parse(_io.Manifest)["scopedRegistries"];
            Assert.AreEqual("https://package.openupm.com", (string)regs[0]["url"]);
            CollectionAssert.Contains(regs[0]["scopes"].ToObject<string[]>(), "com.google.ads.mobile");
            CollectionAssert.Contains(regs[0]["scopes"].ToObject<string[]>(), "com.google.external-dependency-manager");
        }

        [Test]
        public void Remove_LastOpenUpm_PrunesRegistry()
        {
            Run(new[] { "admob" });
            Run(new string[0]);
            var j = JObject.Parse(_io.Manifest);
            Assert.IsNull(j["scopedRegistries"]);
            Assert.IsNull(j["dependencies"]["com.google.ads.mobile"]);
            Assert.IsFalse(_io.Defines["Android"].Contains("US_ADMOB"));
            Assert.IsEmpty(_io.Record);
        }

        [Test]
        public void UnityPackage_Install_ImportsAndRemove_DeletesImportFolder()
        {
            Run(new[] { "fb" });
            CollectionAssert.Contains(_io.Calls, "import:fb@19.0.1");
            CollectionAssert.Contains(_dl.Urls, "https://github.com/facebook/facebook-sdk-for-unity/releases/download/sdk-version-19.0.1/facebook-unity-sdk-19.0.1.zip");
            // simulate scanner seeing the folder: mark installed by tool via record + manifest has edm4u
            var installed = new Dictionary<string, InstalledModule>
            {
                { "fb", new InstalledModule { Id = "fb", Version = "19.0.1", ByTool = true } },
                { "edm4u", new InstalledModule { Id = "edm4u", Version = "1.2.190", ByTool = true } },
            };
            var plan = InstallPlanner.Plan(new string[0], installed, new Dictionary<string, string>());
            _io.Calls.Clear();
            new InstallExecutor(_dl, _io, _ => true).Execute(plan, installed);
            CollectionAssert.Contains(_io.Calls, "delete:Assets/FacebookSDK");
        }

        [Test]
        public void Tgz_Remove_DeletesTgzFile()
        {
            Run(new[] { "fa" });
            _io.Calls.Clear();
            Run(new string[0]);
            CollectionAssert.Contains(_io.Calls, "deltgz:com.google.firebase.analytics-14.2.0.tgz");
            CollectionAssert.Contains(_io.Calls, "deltgz:com.google.firebase.app-14.2.0.tgz");
        }

        [Test]
        public void Android_DependencyEnabled_RunsEdmResolve()
        {
            Run(new[] { "admob" });
            CollectionAssert.Contains(_io.Calls, "edm");
            _io.Calls.Clear();
            Run(new[] { "iap" });
            CollectionAssert.DoesNotContain(_io.Calls, "edm");
        }
    }
}

namespace UnityService.Tests
{
    public class InstallExecutorCleanupTests
    {
        [Test]
        public void Remove_DeletesGeneratedFolders_AndCleansResolverOutput()
        {
            var dl = new FakeDownloader(); var io = new FakeProjectIO();
            InstallResult Run(string[] sel)
            {
                var installed = InstalledScanner.Scan(ManifestDocument.Parse(io.Manifest), "/nonexistent", io.Record);
                var plan = InstallPlanner.Plan(sel, installed, new System.Collections.Generic.Dictionary<string, string>());
                return new InstallExecutor(dl, io, _ => true).Execute(plan, installed);
            }
            Run(new[] { "fa", "admob" });
            io.Calls.Clear();
            Run(new string[0]);
            CollectionAssert.Contains(io.Calls, "delete:Assets/GeneratedLocalRepo/Firebase");
            CollectionAssert.Contains(io.Calls, "delete:Assets/GoogleMobileAds");
            CollectionAssert.Contains(io.Calls, "cleanResolver");
        }
    }
}

namespace UnityService.Tests
{
    public class InstallExecutorAndroidLeftoverTests
    {
        FakeDownloader _dl; FakeProjectIO _io;
        [SetUp] public void SetUp() { _dl = new FakeDownloader(); _io = new FakeProjectIO(); }

        void Run(string[] sel)
        {
            var installed = InstalledScanner.Scan(ManifestDocument.Parse(_io.Manifest), "/nonexistent", _io.Record);
            var plan = InstallPlanner.Plan(sel, installed, new System.Collections.Generic.Dictionary<string, string>());
            new InstallExecutor(_dl, _io, _ => true).Execute(plan, installed);
        }

        [Test]
        public void RemovePushAndCrash_DeletesTheirGeneratedFiles_AndCleansManifest()
        {
            Run(new[] { "crash", "push" });
            _io.Calls.Clear();
            Run(new string[0]);
            CollectionAssert.Contains(_io.Calls, "delete:Assets/Plugins/Android/MessagingUnityPlayerActivity.java");
            CollectionAssert.Contains(_io.Calls, "delete:Assets/Plugins/Android/FirebaseCrashlytics.androidlib");
            CollectionAssert.Contains(_io.Calls, "delete:Assets/Plugins/Android/FirebaseApp.androidlib");
            CollectionAssert.Contains(_io.Calls, "androidManifest:com.google.firebase.MessagingUnityPlayerActivity|com.google.firebase.messaging.");
        }

        [Test]
        public void InstallFacebook_AddsUguiWhenMissing()
        {
            Run(new[] { "fb" });
            Assert.AreEqual("2.0.0", (string)Newtonsoft.Json.Linq.JObject.Parse(_io.Manifest)["dependencies"]["com.unity.ugui"]);
        }

        [Test]
        public void InstallFacebook_KeepsExistingUgui()
        {
            _io.Manifest = "{\"dependencies\":{\"com.unity.ugui\":\"9.9.9\"}}";
            Run(new[] { "fb" });
            Assert.AreEqual("9.9.9", (string)Newtonsoft.Json.Linq.JObject.Parse(_io.Manifest)["dependencies"]["com.unity.ugui"]);
        }
    }
}

namespace UnityService.Tests
{
    public class InstallExecutorAtomicityTests
    {
        FakeDownloader _dl; FakeProjectIO _io;
        [SetUp] public void SetUp() { _dl = new FakeDownloader(); _io = new FakeProjectIO(); }

        InstallResult Run(string[] sel)
        {
            var installed = InstalledScanner.Scan(ManifestDocument.Parse(_io.Manifest), "/nonexistent", _io.Record);
            var plan = InstallPlanner.Plan(sel, installed, new System.Collections.Generic.Dictionary<string, string>());
            return new InstallExecutor(_dl, _io, _ => true).Execute(plan, installed);
        }

        [Test]
        public void CorruptPackage_FailsBeforeAnyChange()
        {
            Run(new[] { "fa" });
            var before = _io.Manifest;
            _io.Calls.Clear();
            _io.FailPrepare = true;
            var r = Run(new[] { "fb" });   // also removes fa
            Assert.IsFalse(r.Success);
            StringAssert.Contains("corrupt zip", r.Error);
            Assert.AreEqual(before, _io.Manifest);
            Assert.IsEmpty(_io.Calls);
        }

        [Test]
        public void ImportThrows_NoDeletes_ManifestUnchanged_ErrorReported()
        {
            Run(new[] { "fa" });
            var before = _io.Manifest;
            _io.Calls.Clear();
            _io.FailImport = true;
            var r = Run(new[] { "fb" });
            Assert.IsFalse(r.Success);
            StringAssert.Contains("disk full", r.Error);
            Assert.AreEqual(before, _io.Manifest);
            Assert.IsFalse(_io.Calls.Exists(c => c.StartsWith("delete") || c.StartsWith("deltgz")));
        }
    }
}
