using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class ManifestDocumentTests
    {
        const string Base = "{\"dependencies\":{\"com.unity.ugui\":\"2.0.0\"},\"testables\":[\"x\"]}";

        [Test]
        public void Manifest_SetAndRemove_PreservesOtherKeys()
        {
            var m = ManifestDocument.Parse(Base);
            m.SetDependency("com.a", "1.0.0");
            Assert.AreEqual("1.0.0", m.GetDependency("com.a"));
            m.RemoveDependency("com.a");
            Assert.IsNull(m.GetDependency("com.a"));
            var j = JObject.Parse(m.ToJson());
            Assert.AreEqual("2.0.0", (string)j["dependencies"]["com.unity.ugui"]);
            Assert.AreEqual("x", (string)j["testables"][0]);
        }

        [Test]
        public void EnsureScopedRegistry_AddsOnce_MergesScopes()
        {
            var m = ManifestDocument.Parse(Base);
            m.EnsureScopedRegistry("package.openupm.com", "https://package.openupm.com", "com.a");
            m.EnsureScopedRegistry("package.openupm.com", "https://package.openupm.com", "com.b");
            m.EnsureScopedRegistry("package.openupm.com", "https://package.openupm.com", "com.a");
            var regs = (JArray)JObject.Parse(m.ToJson())["scopedRegistries"];
            Assert.AreEqual(1, regs.Count);
            CollectionAssert.AreEquivalent(new[] { "com.a", "com.b" }, regs[0]["scopes"].ToObject<string[]>());
        }

        [Test]
        public void PruneScopedRegistry_RemovesUnusedScopeAndEmptyRegistry()
        {
            var m = ManifestDocument.Parse(Base);
            m.EnsureScopedRegistry("package.openupm.com", "https://package.openupm.com", "com.a");
            m.EnsureScopedRegistry("package.openupm.com", "https://package.openupm.com", "com.b");
            m.SetDependency("com.a", "1.0.0");
            m.PruneScopedRegistry("https://package.openupm.com", new[] { "com.b" });
            var regs = (JArray)JObject.Parse(m.ToJson())["scopedRegistries"];
            CollectionAssert.AreEqual(new[] { "com.a" }, regs[0]["scopes"].ToObject<string[]>());
            m.RemoveDependency("com.a");
            m.PruneScopedRegistry("https://package.openupm.com", new[] { "com.a" });
            Assert.IsNull(JObject.Parse(m.ToJson())["scopedRegistries"]);
        }

        [Test]
        public void PruneScopedRegistry_KeepsScopesNotManagedByUs()
        {
            var m = ManifestDocument.Parse(Base);
            m.EnsureScopedRegistry("package.openupm.com", "https://package.openupm.com", "com.user.thing");
            m.PruneScopedRegistry("https://package.openupm.com", new[] { "com.a" });
            Assert.IsNotNull(JObject.Parse(m.ToJson())["scopedRegistries"]);
        }
    }
}
