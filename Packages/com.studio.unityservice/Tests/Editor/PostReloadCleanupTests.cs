using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class PostReloadCleanupTests
    {
        [Test]
        public void Executor_SchedulesCleanupForRemovedModules()
        {
            var dl = new FakeDownloader(); var io = new FakeProjectIO();
            void Run(string[] sel)
            {
                var installed = InstalledScanner.Scan(ManifestDocument.Parse(io.Manifest), "/nonexistent", io.Record);
                var plan = InstallPlanner.Plan(sel, installed, new Dictionary<string, string>());
                new InstallExecutor(dl, io, _ => true).Execute(plan, installed);
            }
            Run(new[] { "push" });
            io.Calls.Clear();
            Run(new string[0]);
            CollectionAssert.Contains(io.Calls, "schedule:push,firebase-app,edm4u");
        }

        [Test]
        public void Split_CleansOnlyModulesReallyGone()
        {
            var manifest = ManifestDocument.Parse("{\"dependencies\":{\"com.google.firebase.app\":\"file:x-1.tgz\"}}");
            var (clean, keep) = PostReloadCleanup.Split(new[] { "push", "firebase-app", "fb" }, manifest, folder => folder == "Assets/FacebookSDK");
            CollectionAssert.AreEqual(new[] { "push" }, clean);
            CollectionAssert.AreEquivalent(new[] { "firebase-app", "fb" }, keep);
        }
    }
}
