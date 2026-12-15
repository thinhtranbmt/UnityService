using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnityService.Editor
{
    public sealed class InstalledModule
    {
        public string Id, Version;
        /// <summary>False when the SDK was already in the project before this tool installed it.</summary>
        public bool ByTool;
    }

    public static class InstalledScanner
    {
        public const string VersionMarker = ".unityservice-version";
        static readonly Regex TgzVersion = new Regex(@"-(\d[^/\\]*)\.tgz$");

        public static Dictionary<string, InstalledModule> Scan(ManifestDocument manifest, string projectRoot, IReadOnlyCollection<string> byToolIds)
        {
            var byTool = new HashSet<string>(byToolIds ?? new string[0]);
            var result = new Dictionary<string, InstalledModule>();
            foreach (var m in ModuleCatalog.All)
            {
                string version = null;
                switch (m.Source)
                {
                    case SourceType.Internal:
                        if (byTool.Contains(m.Id)) version = "built-in";
                        break;
                    case SourceType.UnityPackage:
                        var folder = Path.Combine(projectRoot, m.ImportFolder);
                        if (Directory.Exists(folder))
                        {
                            var marker = Path.Combine(folder, VersionMarker);
                            version = File.Exists(marker) ? File.ReadAllText(marker).Trim() : "unknown";
                        }
                        break;
                    default:
                        var value = manifest.GetDependency(m.PackageName);
                        if (value != null) version = VersionFromManifestValue(value);
                        break;
                }
                if (version != null)
                    result[m.Id] = new InstalledModule { Id = m.Id, Version = version, ByTool = byTool.Contains(m.Id) };
            }
            return result;
        }

        public static string VersionFromManifestValue(string value)
        {
            if (value.StartsWith("file:"))
            {
                var match = TgzVersion.Match(value);
                return match.Success ? match.Groups[1].Value : "unknown";
            }
            return value;
        }
    }
}
