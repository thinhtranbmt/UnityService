#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace UnityService.Editor
{
    /// <summary>Turns on the iCloud capability (key-value storage) when the iCloud module is enabled.</summary>
    public static class ICloudPostProcess
    {
        [PostProcessBuild(901)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS || !UnityServiceSettings.Load().IsEnabled("icloud")) return;
            var projPath = PBXProject.GetPBXProjectPath(path);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            var mainTarget = proj.GetUnityMainTargetGuid();
            var caps = new ProjectCapabilityManager(projPath, "Unity-iPhone.entitlements", null, mainTarget);
            caps.AddiCloud(true, false, false, false, null);
            caps.WriteToFile();
        }
    }
}
#endif
