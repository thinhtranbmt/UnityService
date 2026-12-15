using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UnityService.Editor
{
    /// <summary>
    /// Copies IDs from UnityServiceSettings into each SDK's own settings asset (found by reflection, so this
    /// compiles whether or not the SDK is installed). Runs before every build and from the window.
    /// </summary>
    public sealed class SdkSettingsSync : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) => SyncAll();

        public static void SyncAll()
        {
            var s = UnityServiceSettings.Load();
            if (s.IsEnabled("admob")) SyncAdMob(s);
            if (s.IsEnabled("fb")) SyncFacebook(s);
            if (s.IsEnabled("ga")) SyncGameAnalytics(s);
        }

        static Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(fullName, false)).FirstOrDefault(t => t != null);

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        static void SetMember(object target, string name, object value)
        {
            var t = target.GetType();
            var p = t.GetProperty(name, Any);
            if (p != null && p.CanWrite) { p.SetValue(p.GetSetMethod(true).IsStatic ? null : target, value); return; }
            var f = t.GetField(name, Any);
            if (f != null) { f.SetValue(f.IsStatic ? null : target, value); return; }
            Debug.LogWarning($"[UnityService] {t.Name}.{name} not found — set it manually in the SDK settings.");
        }

        static void SyncAdMob(UnityServiceSettings s)
        {
            var t = FindType("GoogleMobileAds.Editor.GoogleMobileAdsSettings");
            var inst = t?.GetMethod("LoadInstance", Any)?.Invoke(null, null) as ScriptableObject;
            if (inst == null) return;
            SetMember(inst, "GoogleMobileAdsAndroidAppId", s.admobAndroidAppId ?? "");
            SetMember(inst, "GoogleMobileAdsIOSAppId", s.admobIosAppId ?? "");
            EditorUtility.SetDirty(inst);
            AssetDatabase.SaveAssets();
        }

        public const string FacebookSettingsPath = "Assets/FacebookSDK/SDK/Resources/FacebookSettings.asset";

        static void SyncFacebook(UnityServiceSettings s)
        {
            var t = FindType("Facebook.Unity.Settings.FacebookSettings");
            if (t == null) return;
            var inst = t.GetProperty("Instance", Any)?.GetValue(null) as ScriptableObject;
            if (inst == null) return;
            // The SDK's Instance lives only in memory until its own editor menu saves it: save it ourselves,
            // or the App ID never reaches the build.
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(inst)))
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FacebookSettingsPath));
                AssetDatabase.CreateAsset(inst, FacebookSettingsPath);
            }
            SetMember(inst, "AppIds", new System.Collections.Generic.List<string> { s.fbAppId ?? "0" });
            SetMember(inst, "ClientTokens", new System.Collections.Generic.List<string> { s.fbClientToken ?? "" });
            SetMember(inst, "AppLabels", new System.Collections.Generic.List<string> { Application.productName });
            EditorUtility.SetDirty(inst);
            AssetDatabase.SaveAssets();
        }

        static void SyncGameAnalytics(UnityServiceSettings s)
        {
            var t = FindType("GameAnalyticsSDK.Setup.Settings");
            if (t == null) return;
            var inst = Resources.Load("GameAnalytics/Settings", t) as ScriptableObject;
            if (inst == null)
            {
                System.IO.Directory.CreateDirectory("Assets/Resources/GameAnalytics");
                inst = ScriptableObject.CreateInstance(t);
                AssetDatabase.CreateAsset(inst, "Assets/Resources/GameAnalytics/Settings.asset");
            }
            var platforms = t.GetMethod("AddPlatform", Any);
            var getPlatforms = (t.GetProperty("Platforms", Any)?.GetValue(inst) ?? t.GetField("Platforms", Any)?.GetValue(inst)) as System.Collections.IList;
            var updateKey = t.GetMethod("UpdateGameKey", Any);
            var updateSecret = t.GetMethod("UpdateSecretKey", Any);
            if (platforms == null || getPlatforms == null || updateKey == null || updateSecret == null)
            {
                Debug.LogWarning("[UnityService] GameAnalytics settings API changed — set keys in Window > GameAnalytics.");
                return;
            }
            void Ensure(RuntimePlatform p, string key, string secret)
            {
                if (string.IsNullOrEmpty(key)) return;
                if (!getPlatforms.Contains(p)) platforms.Invoke(inst, new object[] { p });
                var i = getPlatforms.IndexOf(p);
                updateKey.Invoke(inst, new object[] { i, key });
                updateSecret.Invoke(inst, new object[] { i, secret ?? "" });
            }
            Ensure(RuntimePlatform.Android, s.gaGameKeyAndroid, s.gaSecretAndroid);
            Ensure(RuntimePlatform.IPhonePlayer, s.gaGameKeyIos, s.gaSecretIos);
            EditorUtility.SetDirty(inst);
            AssetDatabase.SaveAssets();
        }
    }
}
