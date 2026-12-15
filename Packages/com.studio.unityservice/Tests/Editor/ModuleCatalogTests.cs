using System.Linq;
using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class ModuleCatalogTests
    {
        [Test] public void All_HasElevenVisibleModules() => Assert.AreEqual(11, ModuleCatalog.All.Count(m => !m.Hidden));

        [Test]
        public void Ids_Unique_DefinesUnique()
        {
            Assert.AreEqual(ModuleCatalog.All.Count, ModuleCatalog.All.Select(m => m.Id).Distinct().Count());
            var defines = ModuleCatalog.All.Where(m => m.Define != null).Select(m => m.Define).ToList();
            Assert.AreEqual(defines.Count, defines.Distinct().Count());
            Assert.AreEqual(11, defines.Count);
        }

        [Test]
        public void EveryNonInternal_HasPackageNameOrImportFolder()
        {
            foreach (var m in ModuleCatalog.All.Where(m => m.Source != SourceType.Internal))
                Assert.IsTrue(!string.IsNullOrEmpty(m.PackageName) || !string.IsNullOrEmpty(m.ImportFolder), m.Id);
        }

        [Test]
        public void Downloads_HaveVersionPlaceholder()
        {
            foreach (var m in ModuleCatalog.All.Where(m => m.Source == SourceType.Tgz || m.Source == SourceType.UnityPackage))
                StringAssert.Contains("{version}", m.DownloadUrlTemplate, m.Id);
        }

        [Test]
        public void EveryModule_HasDefaultVersion_ExceptInternal()
        {
            foreach (var m in ModuleCatalog.All.Where(m => m.Source != SourceType.Internal))
                Assert.IsFalse(string.IsNullOrEmpty(m.DefaultVersion), m.Id);
        }

        [Test]
        public void ExpandDependencies_FirebaseAnalytics_AddsAppAndEdm4u() =>
            CollectionAssert.AreEqual(new[] { "edm4u", "firebase-app", "fa" }, ModuleCatalog.ExpandDependencies(new[] { "fa" }));

        [Test]
        public void ExpandDependencies_IapOnly_NoEdm4u() =>
            CollectionAssert.AreEqual(new[] { "iap" }, ModuleCatalog.ExpandDependencies(new[] { "iap" }));

        [Test]
        public void ExpandDependencies_ICloudOnly_ReturnsICloud() =>
            CollectionAssert.AreEqual(new[] { "icloud" }, ModuleCatalog.ExpandDependencies(new[] { "icloud" }));

        [Test]
        public void ExpandDependencies_NoDuplicates()
        {
            var r = ModuleCatalog.ExpandDependencies(new[] { "fa", "rc", "gpgs", "fa" });
            Assert.AreEqual(r.Count, r.Distinct().Count());
            Assert.Less(r.ToList().IndexOf("edm4u"), r.ToList().IndexOf("firebase-app"));
        }

        [Test] public void Get_Unknown_ReturnsNull() => Assert.IsNull(ModuleCatalog.Get("nope"));
    }
}
