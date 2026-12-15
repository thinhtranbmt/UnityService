#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace UnityService.Editor
{
    /// <summary>Adds the ATT usage string + framework when the ATT module is enabled.</summary>
    public static class IosPostProcess
    {
        /// <summary>Facebook iOS SDK 19 ships binaries built with Swift 6.4: older Xcode cannot read them ("expected type").</summary>
        static readonly System.Version FacebookMinSwift = new System.Version(6, 4);

        static void WarnIfSwiftTooOld()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("xcrun", "swift --version")
                    { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    var text = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(10000);
                    var m = System.Text.RegularExpressions.Regex.Match(text, @"Apple Swift version (\d+)\.(\d+)");
                    if (!m.Success) return;
                    var v = new System.Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
                    if (v < FacebookMinSwift)
                        UnityEngine.Debug.LogWarning($"[UnityService] Facebook iOS SDK cần Xcode có Swift {FacebookMinSwift}+ " +
                            $"(máy này: Swift {v}). Project Xcode sẽ không compile được — cập nhật Xcode trên máy build iOS.");
                }
            }
            catch (System.Exception) { /* no Xcode on this machine: the build machine decides */ }
        }

        [PostProcessBuild(900)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var settings = UnityServiceSettings.Load();
            if (settings.IsEnabled("fb")) WarnIfSwiftTooOld();
            if (!settings.IsEnabled("att")) return;

            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSUserTrackingUsageDescription", settings.attUsageDescription);
            plist.WriteToFile(plistPath);

            var projPath = PBXProject.GetPBXProjectPath(path);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            proj.AddFrameworkToProject(proj.GetUnityFrameworkTargetGuid(), "AppTrackingTransparency.framework", true);
            proj.WriteToFile(projPath);
        }
    }
}
#endif
