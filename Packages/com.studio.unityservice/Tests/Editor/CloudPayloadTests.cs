using NUnit.Framework;

namespace UnityService.Tests
{
    public class CloudPayloadTests
    {
        [Test]
        public void CloudPayload_RoundTrip_Unicode()
        {
            var d = Saves.Make("{\"name\":\"Trần Văn Ánh 🎮\",\"lv\":7}", 7, 1734000000000);
            var back = CloudPayload.FromBytes(CloudPayload.ToBytes(d));
            Assert.AreEqual(d.json, back.json);
            Assert.AreEqual(7, back.progress);
            Assert.AreEqual(1734000000000, back.updatedAtUnixMs);
        }

        [Test] public void FromBytes_Empty_ReturnsNull() => Assert.IsNull(CloudPayload.FromBytes(new byte[0]));
        [Test] public void FromBytes_Null_ReturnsNull() => Assert.IsNull(CloudPayload.FromBytes(null));
        [Test] public void FromBytes_Garbage_ReturnsNull() => Assert.IsNull(CloudPayload.FromBytes(new byte[] { 1, 2, 3 }));
        [Test] public void FromString_RoundTrip() => Assert.AreEqual("x", CloudPayload.FromString(CloudPayload.ToString(Saves.Make("x", 1))).json);
    }
}
