using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class VersionTests
    {
        [Test] public void Compare_NumericNotLexical() => Assert.Greater(SemVer.Compare("1.2.10", "1.2.9"), 0);
        [Test] public void Compare_IgnoresLeadingV() => Assert.AreEqual(0, SemVer.Compare("v2.0.0", "2.0.0"));
        [Test] public void Compare_PreviewLower() => Assert.Less(SemVer.Compare("2.0.0-preview", "2.0.0"), 0);
        [Test] public void Compare_Unparsable_DoesNotThrow() => Assert.DoesNotThrow(() => SemVer.Compare("unknown", "1.0.0"));
        [Test] public void Normalize_StripsPrefix() => Assert.AreEqual("19.0.1", SemVer.Normalize("sdk-version-19.0.1", "sdk-version-"));

        [Test] public void ParseNpmLatest() => Assert.AreEqual("4.13.0", VersionSources.ParseNpmLatest("{\"name\":\"x\",\"dist-tags\":{\"latest\":\"4.13.0\"}}"));
        [Test] public void ParseNpmLatest_Garbage_Null() => Assert.IsNull(VersionSources.ParseNpmLatest("<html>"));
        [Test] public void ParseGitHubLatest() => Assert.AreEqual("11.6.0", VersionSources.ParseGitHubLatest("{\"tag_name\":\"v11.6.0\"}", "v"));

        [Test]
        public void LatestFor_HttpFailure_ReturnsNullForThatModuleOnly()
        {
            var checker = new VersionChecker(url => url.Contains("purchasing") ? null : "{\"dist-tags\":{\"latest\":\"9.9.9\"},\"tag_name\":\"v9.9.9\"}");
            var r = checker.LatestFor(new[] { ModuleCatalog.Get("iap"), ModuleCatalog.Get("admob"), ModuleCatalog.Get("fa"), ModuleCatalog.Get("icloud") });
            Assert.IsNull(r["iap"]);
            Assert.AreEqual("9.9.9", r["admob"]);
            Assert.AreEqual("9.9.9", r["fa"]);
            Assert.IsFalse(r.ContainsKey("icloud"));
        }

        [Test]
        public void LatestFor_UsesExpectedUrls()
        {
            var urls = new List<string>();
            new VersionChecker(u => { urls.Add(u); return null; })
                .LatestFor(new[] { ModuleCatalog.Get("iap"), ModuleCatalog.Get("admob"), ModuleCatalog.Get("fb") });
            CollectionAssert.AreEqual(new[]
            {
                "https://packages.unity.com/com.unity.purchasing",
                "https://package.openupm.com/com.google.ads.mobile",
                "https://api.github.com/repos/facebook/facebook-sdk-for-unity/releases/latest",
            }, urls);
        }
    }
}
