using System.IO;
using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class InstalledScannerTests
    {
        [Test] public void TgzValue_ParsesVersion() =>
            Assert.AreEqual("14.2.0", InstalledScanner.VersionFromManifestValue("file:UnityServiceTgz/com.google.firebase.app-14.2.0.tgz"));

        [Test]
        public void Scan_FindsUpmTgzAndUnityPackage()
        {
            var root = Path.Combine(Path.GetTempPath(), "us_scan_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "Assets/FacebookSDK"));
            File.WriteAllText(Path.Combine(root, "Assets/FacebookSDK", InstalledScanner.VersionMarker), "19.0.1\n");
            try
            {
                var m = ManifestDocument.Parse("{\"dependencies\":{\"com.unity.purchasing\":\"5.6.2\",\"com.google.firebase.app\":\"file:UnityServiceTgz/com.google.firebase.app-14.2.0.tgz\"}}");
                var r = InstalledScanner.Scan(m, root, new[] { "iap", "icloud" });
                Assert.AreEqual("5.6.2", r["iap"].Version);
                Assert.IsTrue(r["iap"].ByTool);
                Assert.AreEqual("14.2.0", r["firebase-app"].Version);
                Assert.IsFalse(r["firebase-app"].ByTool);
                Assert.AreEqual("19.0.1", r["fb"].Version);
                Assert.IsTrue(r.ContainsKey("icloud"));
                Assert.IsFalse(r.ContainsKey("admob"));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
