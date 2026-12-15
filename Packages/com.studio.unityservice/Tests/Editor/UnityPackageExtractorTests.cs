using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class UnityPackageExtractorTests
    {
        string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "us_up_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() => Directory.Delete(_dir, true);

        static void TarEntry(Stream s, string name, byte[] data)
        {
            var h = new byte[512];
            Encoding.ASCII.GetBytes(name).CopyTo(h, 0);
            Encoding.ASCII.GetBytes("0000644\0").CopyTo(h, 100);
            Encoding.ASCII.GetBytes(System.Convert.ToString(data.Length, 8).PadLeft(11, '0') + "\0").CopyTo(h, 124);
            h[156] = (byte)'0';
            for (int i = 148; i < 156; i++) h[i] = (byte)' ';
            int sum = 0; foreach (var b in h) sum += b;
            Encoding.ASCII.GetBytes(System.Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ").CopyTo(h, 148);
            s.Write(h, 0, 512);
            s.Write(data, 0, data.Length);
            var pad = (512 - data.Length % 512) % 512;
            s.Write(new byte[pad], 0, pad);
        }

        string MakePackage()
        {
            var path = Path.Combine(_dir, "p.unitypackage");
            using (var f = File.Create(path))
            using (var gz = new GZipStream(f, CompressionMode.Compress))
            {
                void Asset(string guid, string p, string content)
                {
                    TarEntry(gz, guid + "/pathname", Encoding.UTF8.GetBytes(p + "\n00"));
                    TarEntry(gz, guid + "/asset", Encoding.UTF8.GetBytes(content));
                    TarEntry(gz, guid + "/asset.meta", Encoding.UTF8.GetBytes("guid: " + guid));
                }
                Asset("aaa", "Assets/FacebookSDK/SDK/FB.cs", "class FB{}");
                Asset("bbb", "Assets/ExternalDependencyManager/Editor/x.dll", "dll");
                Asset("ccc", "Assets/Editor/FBXcodePostProcess.cs", "post");
                gz.Write(new byte[1024], 0, 1024);
            }
            return path;
        }

        [Test]
        public void Extract_FiltersAndRemaps_WritesMeta()
        {
            var pkg = MakePackage();
            var written = UnityPackageExtractor.Extract(pkg, _dir,
                new[] { "Assets/FacebookSDK/SDK", "Assets/Editor/FBXcodePostProcess.cs" },
                new[] { "Assets/Editor/=>Assets/FacebookSDK/Editor/" });
            Assert.AreEqual("class FB{}", File.ReadAllText(Path.Combine(_dir, "Assets/FacebookSDK/SDK/FB.cs")));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "Assets/FacebookSDK/SDK/FB.cs.meta")));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "Assets/FacebookSDK/Editor/FBXcodePostProcess.cs")));
            Assert.IsFalse(Directory.Exists(Path.Combine(_dir, "Assets/ExternalDependencyManager")));
            Assert.AreEqual(2, written.Count);
        }

        [Test]
        public void Extract_FromZipContainingUnityPackage()
        {
            var pkg = MakePackage();
            var zip = Path.Combine(_dir, "sdk.zip");
            using (var fs = File.Create(zip))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
            using (var es = z.CreateEntry("sdk-1.0/FacebookSDK/sdk-1.0.unitypackage").Open())
            using (var src = File.OpenRead(pkg)) src.CopyTo(es);
            var found = UnityPackageExtractor.UnpackZipIfNeeded(zip, Path.Combine(_dir, "unz"));
            StringAssert.EndsWith(".unitypackage", found);
            Assert.IsTrue(File.Exists(found));
        }
    }
}
