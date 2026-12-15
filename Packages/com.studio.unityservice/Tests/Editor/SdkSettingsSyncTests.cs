using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityService.Editor;

namespace UnityService.Tests
{
    /// <summary>Integration: runs only when the Facebook SDK is installed in this project.</summary>
    public class SdkSettingsSyncTests
    {
        [Test]
        public void Facebook_SettingsAsset_SavedWithAppId()
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Facebook.Unity.Settings.FacebookSettings", false)).FirstOrDefault(x => x != null);
            if (t == null) Assert.Ignore("Facebook SDK not installed");
            var s = UnityServiceSettings.Load();
            if (!s.IsEnabled("fb")) Assert.Ignore("fb module not enabled");

            SdkSettingsSync.SyncAll();

            var asset = AssetDatabase.LoadAssetAtPath(SdkSettingsSync.FacebookSettingsPath, t);
            Assert.IsNotNull(asset, "FacebookSettings.asset was not saved to " + SdkSettingsSync.FacebookSettingsPath);
            var ids = (IList)t.GetProperty("AppIds").GetValue(null);
            Assert.AreEqual(s.fbAppId, ids[0]);
        }
    }
}
