using System.Collections.Generic;
using System.IO;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class FakeDownloader : IDownloader
    {
        public readonly HashSet<string> FailUrls = new HashSet<string>();
        public readonly List<string> Urls = new List<string>();
        public bool TryDownload(string url, string destPath, out string error)
        {
            Urls.Add(url);
            if (FailUrls.Contains(url) || FailUrls.Contains("*")) { error = "404"; return false; }
            error = null; return true;
        }
    }

    public class FakeProjectIO : IProjectIO
    {
        public string Manifest = "{\"dependencies\":{}}";
        public int ManifestWrites;
        public readonly List<string> Calls = new List<string>();
        public readonly Dictionary<string, string> Defines = new Dictionary<string, string> { { "Android", "" }, { "iOS", "" } };
        public List<string> Record = new List<string>();

        public string ProjectRoot => Path.GetTempPath();
        public string StagingDir => Path.Combine(Path.GetTempPath(), "us_staging");
        public string ReadManifest() => Manifest;
        public void WriteManifest(string json) { Manifest = json; ManifestWrites++; Calls.Add("manifest"); }
        public void PutTgz(string stagedPath, string fileName) => Calls.Add("put:" + fileName);
        public void DeleteTgz(string fileName) => Calls.Add("deltgz:" + fileName);
        public bool FailPrepare, FailImport;
        public string PrepareUnityPackage(string stagedPath, ModuleDescriptor m)
        {
            if (FailPrepare) throw new System.IO.InvalidDataException("corrupt zip");
            return stagedPath + ".prepared";
        }
        public void InstallUnityPackage(string preparedPath, ModuleDescriptor m, string version)
        {
            if (FailImport) throw new System.IO.IOException("disk full");
            Calls.Add("import:" + m.Id + "@" + version);
        }
        public void DeleteFolder(string assetPath) => Calls.Add("delete:" + assetPath);
        public string ReadDefines(string platform) => Defines[platform];
        public void WriteDefines(string platform, string defines) { Defines[platform] = defines; Calls.Add("defines:" + platform); }
        public List<string> ReadRecord() => new List<string>(Record);
        public void WriteRecord(IEnumerable<string> ids) { Record = new List<string>(ids); Calls.Add("record"); }
        public void ResolvePackages() => Calls.Add("resolve");
        public void RunEdm4uResolve() => Calls.Add("edm");
        public void CleanAndroidResolverOutput() => Calls.Add("cleanResolver");
        public void CleanAndroidManifest(System.Collections.Generic.IEnumerable<string> prefixes) => Calls.Add("androidManifest:" + string.Join("|", prefixes));
        public string BuiltInPackageVersion(string name) => "2.0.0";
        public void SchedulePostReloadCleanup(System.Collections.Generic.IEnumerable<string> ids) => Calls.Add("schedule:" + string.Join(",", ids));
    }
}
