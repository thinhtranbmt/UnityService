using System.IO;
using NUnit.Framework;

namespace UnityService.Tests
{
    public class FileSaveStoreTests
    {
        string _dir, _path;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "us_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); _path = Path.Combine(_dir, "save.json"); }
        [TearDown] public void TearDown() { Directory.Delete(_dir, true); }

        [Test] public void ReadMissing_ReturnsNull() => Assert.IsNull(new FileSaveStore(_path).Read());

        [Test]
        public void WriteThenRead_RoundTrips()
        {
            var s = new FileSaveStore(_path);
            s.Write(Saves.Make("{\"lv\":3}", 3, 100));
            var r = s.Read();
            Assert.AreEqual("{\"lv\":3}", r.json);
            Assert.AreEqual(3, r.progress);
            Assert.AreEqual(100, r.updatedAtUnixMs);
        }

        [Test]
        public void CorruptMain_FallsBackToBak()
        {
            var s = new FileSaveStore(_path);
            s.Write(Saves.Make("A", 1));
            s.Write(Saves.Make("B", 2));
            File.WriteAllText(_path, "{\"json\":\"B\",\"progr");   // half-written
            Assert.AreEqual("A", s.Read().json);
        }

        [Test]
        public void BothCorrupt_ReturnsNull_NoThrow()
        {
            File.WriteAllText(_path, "garbage");
            File.WriteAllText(_path + ".bak", "");
            Assert.IsNull(new FileSaveStore(_path).Read());
        }
    }
}
