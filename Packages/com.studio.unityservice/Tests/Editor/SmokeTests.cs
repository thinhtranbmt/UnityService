using NUnit.Framework;

namespace UnityService.Tests
{
    public class SmokeTests
    {
        [Test]
        public void PackageAssemblyLoads()
        {
            Assert.IsNotNull(typeof(UnityService.Services));
        }
    }
}
