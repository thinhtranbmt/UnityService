using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace UnityService.Editor
{
    /// <summary>
    /// Removing an SDK in one Apply leaves its editor code loaded until the domain reloads; EDM4U and Firebase can
    /// regenerate gradle lines, local maven repos and Android libs in that window. This runs on every editor load and
    /// cleans again for modules that were removed and are now really gone.
    /// </summary>
    [InitializeOnLoad]
    public static class PostReloadCleanup
    {
        const string File_ = "ProjectSettings/UnityServicePendingCleanup.json";

        static PostReloadCleanup()
        {
            try { Run(Path.GetDirectoryName(Application.dataPath)); }
            catch (Exception e) { Debug.LogWarning("[UnityService] post-reload cleanup: " + e.Message); }
        }

        public static void Schedule(string projectRoot, IEnumerable<string> ids)
        {
            var all = Load(projectRoot).Union(ids).ToList();
            File.WriteAllText(Path.Combine(projectRoot, File_), JsonConvert.SerializeObject(all));
        }

        static List<string> Load(string projectRoot)
        {
            var p = Path.Combine(projectRoot, File_);
            if (!File.Exists(p)) return new List<string>();
            try { return JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(p)) ?? new List<string>(); }
            catch (Exception) { return new List<string>(); }
        }

        /// <summary>Modules whose SDK is no longer in the project get cleaned; others wait for a later reload.</summary>
        public static (List<string> clean, List<string> keep) Split(IEnumerable<string> pending, ManifestDocument manifest, Func<string, bool> folderExists)
        {
            var clean = new List<string>(); var keep = new List<string>();
            foreach (var id in pending)
            {
                var m = ModuleCatalog.Get(id);
                if (m == null) continue;
                bool present = m.IsUpm ? manifest.GetDependency(m.PackageName) != null
                             : m.Source == SourceType.UnityPackage && folderExists(m.ImportFolder);
                (present ? keep : clean).Add(id);
            }
            return (clean, keep);
        }

        static void Run(string projectRoot)
        {
            var pending = Load(projectRoot);
            if (pending.Count == 0) return;
            var io = new UnityProjectIO();
            var manifest = ManifestDocument.Parse(io.ReadManifest());
            var (clean, keep) = Split(pending, manifest, f => Directory.Exists(Path.Combine(projectRoot, f)));
            if (clean.Count > 0)
            {
                foreach (var m in clean.Select(ModuleCatalog.Get))
                    foreach (var f in m.GeneratedFolders) DeleteFileOrFolder(projectRoot, f);
                io.CleanAndroidResolverOutput();
                var prefixes = clean.SelectMany(id => ModuleCatalog.Get(id).AndroidManifestPrefixes).ToList();
                if (prefixes.Count > 0) io.CleanAndroidManifest(prefixes);
            }
            var path = Path.Combine(projectRoot, File_);
            if (keep.Count == 0) File.Delete(path);
            else File.WriteAllText(path, JsonConvert.SerializeObject(keep));
        }

        // Plain file IO: AssetDatabase is not safe to use from an InitializeOnLoad constructor.
        static void DeleteFileOrFolder(string root, string assetPath)
        {
            var full = Path.Combine(root, assetPath);
            if (Directory.Exists(full)) Directory.Delete(full, true);
            else if (File.Exists(full)) File.Delete(full);
            if (File.Exists(full + ".meta")) File.Delete(full + ".meta");
        }
    }
}
