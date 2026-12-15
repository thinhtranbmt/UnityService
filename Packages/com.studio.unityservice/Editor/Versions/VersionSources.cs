using System;
using Newtonsoft.Json.Linq;

namespace UnityService.Editor
{
    public static class VersionSources
    {
        /// <summary>Unity registry and OpenUPM are npm registries: dist-tags.latest.</summary>
        public static string ParseNpmLatest(string json)
        {
            try { return (string)JObject.Parse(json)["dist-tags"]?["latest"]; }
            catch (Exception) { return null; }
        }

        public static string ParseGitHubLatest(string json, string tagPrefix)
        {
            try { return SemVer.Normalize((string)JObject.Parse(json)["tag_name"], tagPrefix); }
            catch (Exception) { return null; }
        }

        public static string UrlFor(ModuleDescriptor m)
        {
            switch (m.VersionSource)
            {
                case VersionSourceKind.UnityRegistry: return "https://packages.unity.com/" + m.PackageName;
                case VersionSourceKind.OpenUpm: return ModuleCatalog.OpenUpmUrl + "/" + m.PackageName;
                case VersionSourceKind.GitHubRelease: return $"https://api.github.com/repos/{m.GitHubRepo}/releases/latest";
                default: return null;
            }
        }
    }
}
