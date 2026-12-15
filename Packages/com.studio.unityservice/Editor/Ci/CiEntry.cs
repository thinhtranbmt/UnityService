using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityService.Editor
{
    /// <summary>Batch-mode entry points used by tools/*.sh.</summary>
    public static class CiEntry
    {
        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        /// <summary>-executeMethod UnityService.Editor.CiEntry.Apply -modules admob,fa   (empty = remove all)</summary>
        public static void Apply()
        {
            var selected = (Arg("-modules") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
            var unknown = selected.Where(s => ModuleCatalog.Get(s) == null || ModuleCatalog.Get(s).Hidden).ToList();
            if (unknown.Any()) { Debug.LogError("[UnityService] unknown modules: " + string.Join(",", unknown)); EditorApplication.Exit(1); return; }

            var result = ApplyModules(selected, new Dictionary<string, string>(), _ => true);
            Debug.Log("[UnityService] applied: " + string.Join(" | ", result.Applied));
            if (!result.Success) Debug.LogError("[UnityService] apply failed: " + result.Error);
            EditorApplication.Exit(result.Success ? 0 : 1);
        }

        /// <summary>Shared by the window and CI: plan + execute + store selection in the settings asset.</summary>
        public static InstallResult ApplyModules(IList<string> selected, IReadOnlyDictionary<string, string> targetVersions, Func<InstallAction, bool> confirm)
        {
            var io = new UnityProjectIO();
            var installed = InstalledScanner.Scan(ManifestDocument.Parse(io.ReadManifest()), io.ProjectRoot, io.ReadRecord());
            var plan = InstallPlanner.Plan(selected, installed, targetVersions);
            var result = new InstallExecutor(new HttpDownloader(), io, confirm).Execute(plan, installed);
            if (result.Success)
            {
                var settings = SettingsAssetUtil.GetOrCreate();
                var after = InstalledScanner.Scan(ManifestDocument.Parse(io.ReadManifest()), io.ProjectRoot, io.ReadRecord());
                settings.enabledModules = ModuleCatalog.All.Where(m => !m.Hidden && after.ContainsKey(m.Id)).Select(m => m.Id).ToList();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                SdkSettingsSync.SyncAll();
            }
            return result;
        }
    }
}
