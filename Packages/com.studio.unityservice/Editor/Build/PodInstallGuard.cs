using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace UnityService.Editor
{
    /// <summary>
    /// All iOS SDKs of this package come in as Swift packages, so EDM usually writes no Podfile. EDM 1.2.190 still
    /// runs "pod install" then, which fails ("No Podfile found") and logs a build error. When the export has no
    /// Podfile, turn EDM's pod install off for this build only; projects with real pods are untouched.
    /// </summary>
    internal static class PodInstallGuard
    {
        const string Prop = "PodfileGenerationEnabled"; // EDM: "Cocoapod installation requires Podfile generation to be enabled."
        static bool _restore;

        static PropertyInfo Setting() => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("Google.IOSResolver", false)).FirstOrDefault(t => t != null)
            ?.GetProperty(Prop, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        // EDM: Podfile generated at 40, pods installed at 50.
        [PostProcessBuild(46)]
        static void BeforeInstall(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS || File.Exists(Path.Combine(path, "Podfile"))) return;
            var p = Setting();
            if (p == null || !p.CanWrite) return;
            try
            {
                if (!(bool)p.GetValue(null)) return;
                p.SetValue(null, false);
                _restore = true;
                Debug.Log("[UnityService] no Podfile (all iOS SDKs are Swift packages): skipping pod install for this build.");
            }
            catch (Exception e) { Debug.LogWarning("[UnityService] could not skip pod install: " + e.Message); }
        }

        [PostProcessBuild(1000)]
        static void AfterBuild(BuildTarget target, string path)
        {
            if (!_restore) return;
            _restore = false;
            try { Setting()?.SetValue(null, true); } catch (Exception) { }
        }
    }
}
