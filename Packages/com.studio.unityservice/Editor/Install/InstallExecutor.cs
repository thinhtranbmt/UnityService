using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityService.Editor
{
    public sealed class InstallResult
    {
        public bool Success;
        public string Error;
        public List<string> Applied = new List<string>();
    }

    /// <summary>Applies an install plan all-or-nothing: every download happens before the project is touched.</summary>
    public sealed class InstallExecutor
    {
        public const string TgzFolder = "UnityServiceTgz";
        static readonly string[] AndroidResolverModules = { "edm4u" };

        readonly IDownloader _downloader;
        readonly IProjectIO _io;
        readonly Func<InstallAction, bool> _confirm;

        public InstallExecutor(IDownloader downloader, IProjectIO io, Func<InstallAction, bool> confirm)
        {
            _downloader = downloader; _io = io; _confirm = confirm ?? (_ => true);
        }

        public static string TgzFileName(ModuleDescriptor m, string version) => $"{m.PackageName}-{version}.tgz";
        public static string DownloadUrl(ModuleDescriptor m, string version) => m.DownloadUrlTemplate.Replace("{version}", version);

        public InstallResult Execute(List<InstallAction> plan, IReadOnlyDictionary<string, InstalledModule> installedBefore)
        {
            var result = new InstallResult();
            var actions = plan.Where(a => !a.NeedsConfirmation || _confirm(a)).ToList();
            var removals = actions.Where(a => a.Kind == InstallActionKind.Remove).ToList();
            var adds = actions.Where(a => a.Kind != InstallActionKind.Remove).ToList();

            // 1. Download everything first.
            var staged = new Dictionary<string, string>();
            foreach (var a in adds)
            {
                var m = ModuleCatalog.Get(a.ModuleId);
                if (m.Source != SourceType.Tgz && m.Source != SourceType.UnityPackage) continue;
                var url = DownloadUrl(m, a.Version);
                var dest = Path.Combine(_io.StagingDir, Path.GetFileName(new Uri(url).AbsolutePath));
                if (!_downloader.TryDownload(url, dest, out var error))
                {
                    result.Error = $"Không tải được {m.DisplayName} {a.Version}: {error}";
                    return result;
                }
                staged[a.ModuleId] = dest;
            }

            if (actions.Count == 0 && !NeedsDefineSync(installedBefore))
            {
                result.Success = true;
                return result;
            }

            // 2. Manifest + files.
            var manifest = ManifestDocument.Parse(_io.ReadManifest());
            foreach (var a in removals)
            {
                var m = ModuleCatalog.Get(a.ModuleId);
                RemoveFiles(m, manifest);
                if (m.IsUpm) manifest.RemoveDependency(m.PackageName);
                foreach (var folder in m.GeneratedFolders) _io.DeleteFolder(folder);
                result.Applied.Add(a.ToString());
            }
            foreach (var a in adds)
            {
                var m = ModuleCatalog.Get(a.ModuleId);
                if (a.Kind == InstallActionKind.Update) RemoveFiles(m, manifest);
                foreach (var pkg in m.RequiredPackages)
                    if (manifest.GetDependency(pkg) == null) manifest.SetDependency(pkg, _io.BuiltInPackageVersion(pkg));
                switch (m.Source)
                {
                    case SourceType.UnityRegistry:
                        manifest.SetDependency(m.PackageName, a.Version);
                        break;
                    case SourceType.OpenUpm:
                        manifest.EnsureScopedRegistry(ModuleCatalog.OpenUpmRegistryName, ModuleCatalog.OpenUpmUrl, m.PackageName);
                        manifest.SetDependency(m.PackageName, a.Version);
                        break;
                    case SourceType.Tgz:
                        var file = TgzFileName(m, a.Version);
                        _io.PutTgz(staged[m.Id], file);
                        manifest.SetDependency(m.PackageName, $"file:{TgzFolder}/{file}");
                        break;
                    case SourceType.UnityPackage:
                        _io.InstallUnityPackage(staged[m.Id], m, a.Version);
                        break;
                }
                result.Applied.Add(a.ToString());
            }
            manifest.PruneScopedRegistry(ModuleCatalog.OpenUpmUrl,
                ModuleCatalog.All.Where(m => m.Source == SourceType.OpenUpm).Select(m => m.PackageName));
            _io.WriteManifest(manifest.ToJson());
            if (removals.Count > 0 || adds.Any(a => a.Kind == InstallActionKind.Update)) _io.CleanAndroidResolverOutput();
            var manifestPrefixes = removals.SelectMany(a => ModuleCatalog.Get(a.ModuleId).AndroidManifestPrefixes).ToList();
            if (manifestPrefixes.Count > 0) _io.CleanAndroidManifest(manifestPrefixes);

            // 3. Final installed set → defines + record.
            var final = new HashSet<string>(installedBefore.Keys);
            foreach (var a in removals) final.Remove(a.ModuleId);
            foreach (var a in adds) final.Add(a.ModuleId);

            var enabledDefines = ModuleCatalog.All.Where(m => m.Define != null && final.Contains(m.Id)).Select(m => m.Define).ToList();
            foreach (var p in DefineWriter.Platforms)
            {
                var current = _io.ReadDefines(p);
                var next = DefineWriter.Compute(current, enabledDefines);
                if (next != current) _io.WriteDefines(p, next);
            }

            var record = new HashSet<string>(_io.ReadRecord());
            foreach (var a in removals) record.Remove(a.ModuleId);
            foreach (var a in adds) record.Add(a.ModuleId);
            _io.WriteRecord(ModuleCatalog.All.Select(m => m.Id).Where(record.Contains));

            // 4. Resolve.
            _io.ResolvePackages();
            if (final.Overlaps(AndroidResolverModules)) _io.RunEdm4uResolve();

            result.Success = true;
            return result;
        }

        bool NeedsDefineSync(IReadOnlyDictionary<string, InstalledModule> installed)
        {
            var enabled = ModuleCatalog.All.Where(m => m.Define != null && installed.ContainsKey(m.Id)).Select(m => m.Define).ToList();
            return DefineWriter.Platforms.Any(p => DefineWriter.Compute(_io.ReadDefines(p), enabled) != _io.ReadDefines(p));
        }

        void RemoveFiles(ModuleDescriptor m, ManifestDocument manifest)
        {
            if (m.Source == SourceType.Tgz)
            {
                var value = manifest.GetDependency(m.PackageName);
                if (value != null && value.StartsWith("file:" + TgzFolder + "/"))
                    _io.DeleteTgz(value.Substring(("file:" + TgzFolder + "/").Length));
            }
            else if (m.Source == SourceType.UnityPackage)
            {
                _io.DeleteFolder(m.ImportFolder);
            }
        }
    }
}
