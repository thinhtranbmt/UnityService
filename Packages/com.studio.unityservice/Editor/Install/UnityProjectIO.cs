using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace UnityService.Editor
{
    public sealed class UnityProjectIO : IProjectIO
    {

        public string ProjectRoot { get; } = Path.GetDirectoryName(Application.dataPath);
        public string StagingDir => Path.Combine(ProjectRoot, "Temp", "UnityServiceStaging");
        string ManifestPath => Path.Combine(ProjectRoot, "Packages", "manifest.json");
        string TgzDir => Path.Combine(ProjectRoot, "Packages", InstallExecutor.TgzFolder);

        public string ReadManifest() => File.ReadAllText(ManifestPath);
        public void WriteManifest(string json) => File.WriteAllText(ManifestPath, json + "\n");

        public void PutTgz(string stagedPath, string fileName)
        {
            Directory.CreateDirectory(TgzDir);
            File.Copy(stagedPath, Path.Combine(TgzDir, fileName), true);
        }

        public void DeleteTgz(string fileName)
        {
            var p = Path.Combine(TgzDir, fileName);
            if (File.Exists(p)) File.Delete(p);
            if (Directory.Exists(TgzDir) && !Directory.EnumerateFileSystemEntries(TgzDir).Any()) Directory.Delete(TgzDir);
        }

        public string PrepareUnityPackage(string stagedPath, ModuleDescriptor m)
        {
            var root = Path.Combine(StagingDir, m.Id, "root");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            var pkg = UnityPackageExtractor.UnpackZipIfNeeded(stagedPath, Path.Combine(StagingDir, m.Id));
            var written = UnityPackageExtractor.Extract(pkg, root, m.ImportInclude, m.ImportRemap);
            if (written.Count == 0) throw new InvalidDataException("no SDK files found in " + Path.GetFileName(stagedPath));
            return root;
        }

        public void InstallUnityPackage(string preparedPath, ModuleDescriptor m, string version)
        {
            foreach (var src in Directory.GetFiles(preparedPath, "*", SearchOption.AllDirectories))
            {
                var dest = Path.Combine(ProjectRoot, src.Substring(preparedPath.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(src, dest, true);
            }
            var folder = Path.Combine(ProjectRoot, m.ImportFolder);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, InstalledScanner.VersionMarker), version);
            AssetDatabase.Refresh();
        }

        public void DeleteFolder(string assetPath)
        {
            if (!AssetDatabase.DeleteAsset(assetPath))
            {
                var full = Path.Combine(ProjectRoot, assetPath);
                if (Directory.Exists(full)) Directory.Delete(full, true);
                else if (File.Exists(full)) File.Delete(full);
                if (File.Exists(full + ".meta")) File.Delete(full + ".meta");
            }
        }

        static NamedBuildTarget Target(string platform) => platform == "iOS" ? NamedBuildTarget.iOS : NamedBuildTarget.Android;
        public string ReadDefines(string platform) => PlayerSettings.GetScriptingDefineSymbols(Target(platform));
        public void WriteDefines(string platform, string defines) => PlayerSettings.SetScriptingDefineSymbols(Target(platform), defines);

        public List<string> ReadRecord() => InstallRecord.Load(ProjectRoot);
        public void WriteRecord(IEnumerable<string> ids) => InstallRecord.Save(ProjectRoot, ids);

        public void ResolvePackages()
        {
            AssetDatabase.Refresh();
            UnityEditor.PackageManager.Client.Resolve();
        }

        static readonly string[] ResolverTemplates = { "mainTemplate.gradle", "settingsTemplate.gradle", "launcherTemplate.gradle", "baseProjectTemplate.gradle" };

        public void CleanAndroidResolverOutput()
        {
            var manifest = ManifestDocument.Parse(ReadManifest());
            bool Exists(string src)
            {
                if (src.StartsWith("Packages/"))
                {
                    var pkg = src.Split('/')[1];
                    return manifest.GetDependency(pkg) != null || Directory.Exists(Path.Combine(ProjectRoot, "Packages", pkg));
                }
                return File.Exists(Path.Combine(ProjectRoot, src));
            }
            foreach (var name in ResolverTemplates)
            {
                var path = Path.Combine(ProjectRoot, "Assets", "Plugins", "Android", name);
                if (!File.Exists(path)) continue;
                var text = File.ReadAllText(path);
                var cleaned = ResolverCleaner.Clean(text, Exists);
                if (cleaned != text) File.WriteAllText(path, cleaned);
            }
        }

        public void CleanAndroidManifest(IEnumerable<string> namePrefixes)
        {
            var path = Path.Combine(ProjectRoot, "Assets", "Plugins", "Android", "AndroidManifest.xml");
            if (!File.Exists(path)) return;
            var r = AndroidManifestCleaner.Clean(File.ReadAllText(path), namePrefixes);
            if (r.DeleteFile) { File.Delete(path); if (File.Exists(path + ".meta")) File.Delete(path + ".meta"); }
            else if (r.Changed) File.WriteAllText(path, r.Xml);
        }

        public string BuiltInPackageVersion(string packageName) =>
            packageName == "com.unity.ugui" && !Application.unityVersion.StartsWith("2022") && !Application.unityVersion.StartsWith("2023")
                ? "2.0.0" : "1.0.0";

        public void SchedulePostReloadCleanup(IEnumerable<string> moduleIds) =>
            PostReloadCleanup.Schedule(ProjectRoot, moduleIds);

        public void RunEdm4uResolve()
        {
            // EDM4U resolves automatically on build; trigger now if it is already loaded.
            var t = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("GooglePlayServices.PlayServicesResolver", false)).FirstOrDefault(x => x != null);
            var m = t?.GetMethod("MenuResolve", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            try { m?.Invoke(null, null); } catch (Exception e) { Debug.LogWarning("[UnityService] EDM4U resolve: " + e.Message); }
        }
    }

    /// <summary>Which modules this tool installed (others found in the project are treated as external).</summary>
    public static class InstallRecord
    {
        const string File_ = "ProjectSettings/UnityServiceInstall.json";
        class Data { public List<string> installedByTool = new List<string>(); }

        public static List<string> Load(string projectRoot)
        {
            var p = Path.Combine(projectRoot, File_);
            if (!File.Exists(p)) return new List<string>();
            try { return JsonConvert.DeserializeObject<Data>(File.ReadAllText(p))?.installedByTool ?? new List<string>(); }
            catch (Exception) { return new List<string>(); }
        }

        public static void Save(string projectRoot, IEnumerable<string> ids) =>
            File.WriteAllText(Path.Combine(projectRoot, File_),
                JsonConvert.SerializeObject(new Data { installedByTool = ids.ToList() }, Formatting.Indented));
    }
}
