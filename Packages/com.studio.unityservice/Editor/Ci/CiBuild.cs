using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityService.Editor
{
    public static class CiBuild
    {
        const string SampleScene = "Assets/Sample/SampleScene.unity";

        /// <summary>Creates the sample scene (one GameObject with SampleUI) if it does not exist.</summary>
        public static void EnsureSampleScene()
        {
            if (File.Exists(SampleScene)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var go = new GameObject("UnityServiceSample");
            var t = Type.GetType("SampleUI, Assembly-CSharp");
            if (t != null) go.AddComponent(t);
            EditorSceneManager.SaveScene(scene, SampleScene);
        }

        /// <summary>-executeMethod UnityService.Editor.CiBuild.Build -target android|ios -out path [-simulator]</summary>
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string n) { var i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var target = (Arg("-target") ?? "android").ToLowerInvariant();
            var output = Arg("-out") ?? "Builds/" + target;

            EnsureSampleScene();
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.studio.unityservice.sample");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.studio.unityservice.sample");
            SdkSettingsSync.SyncAll();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { SampleScene },
                target = target == "ios" ? BuildTarget.iOS : BuildTarget.Android,
                locationPathName = target == "ios" ? output : output + ".apk",
                options = BuildOptions.Development,
            };
            // -simulator: iOS Simulator build (restored to device SDK afterwards).
            bool simulator = target == "ios" && Array.IndexOf(args, "-simulator") >= 0;
            var sdkBefore = PlayerSettings.iOS.sdkVersion;
            var archBefore = PlayerSettings.iOS.simulatorSdkArchitecture;
            if (simulator)
            {
                PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
                PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            }
            BuildReport report;
            try { report = BuildPipeline.BuildPlayer(options); }
            finally
            {
                if (simulator) { PlayerSettings.iOS.sdkVersion = sdkBefore; PlayerSettings.iOS.simulatorSdkArchitecture = archBefore; }
            }
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        Debug.Log("[UnityService] build error: " + m.content.Split('\n')[0]);
            Debug.Log($"[UnityService] build {target}: {report.summary.result} ({report.summary.totalErrors} errors)");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
