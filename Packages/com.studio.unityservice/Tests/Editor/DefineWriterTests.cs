using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class DefineWriterTests
    {
        [Test] public void RemovesDisabled_KeepsForeign() => Assert.AreEqual("FOO;US_FA", DefineWriter.Compute("FOO;US_FA;US_GA", new[] { "US_FA" }));
        [Test] public void AddsEnabled()
        {
            var r = DefineWriter.Compute("", new[] { "US_ADMOB", "US_FA" });
            Assert.AreEqual("US_ADMOB;US_FA", r);
        }
        [Test] public void KeepsUnmanagedUsPrefixed() => Assert.AreEqual("US_HAS_X;US_CUSTOM", DefineWriter.Compute("US_HAS_X;US_FA;US_CUSTOM", new string[0]));
        [Test] public void NoDuplicates() => Assert.AreEqual("US_FA", DefineWriter.Compute("US_FA", new[] { "US_FA" }));
    }
}
