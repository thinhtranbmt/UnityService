using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class AndroidManifestCleanerTests
    {
        const string Head = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"x\">\n  <application>\n";
        const string Tail = "  </application>\n</manifest>";
        const string MessagingActivity =
            "    <activity android:name=\"com.google.firebase.MessagingUnityPlayerActivity\" android:theme=\"@style/BaseUnityGameActivityTheme\">\n" +
            "      <intent-filter><action android:name=\"android.intent.action.MAIN\" /><category android:name=\"android.intent.category.LAUNCHER\" /></intent-filter>\n" +
            "    </activity>\n";
        const string FbActivity = "    <activity android:name=\"com.facebook.unity.FBUnityLoginActivity\" />\n";
        const string FbMeta = "    <meta-data android:name=\"com.facebook.sdk.ApplicationId\" android:value=\"fb1\" />\n";
        const string UserMeta = "    <meta-data android:name=\"my.game.flag\" android:value=\"1\" />\n";

        [Test]
        public void RemovesElementsByPrefix_KeepsOthers()
        {
            var r = AndroidManifestCleaner.Clean(Head + FbActivity + FbMeta + UserMeta + MessagingActivity + Tail, new[] { "com.facebook." });
            Assert.IsFalse(r.DeleteFile);
            StringAssert.DoesNotContain("com.facebook", r.Xml);
            StringAssert.Contains("my.game.flag", r.Xml);
            StringAssert.Contains("MessagingUnityPlayerActivity", r.Xml);
        }

        [Test]
        public void MessagingLauncher_ReplacedByUnityGameActivity()
        {
            var r = AndroidManifestCleaner.Clean(Head + MessagingActivity + UserMeta + Tail, new[] { "com.google.firebase.MessagingUnityPlayerActivity" });
            StringAssert.Contains("com.unity3d.player.UnityPlayerGameActivity", r.Xml);
            StringAssert.Contains("android.intent.category.LAUNCHER", r.Xml);
            Assert.IsFalse(r.DeleteFile);
        }

        [Test]
        public void OnlyDefaultLauncherLeft_DeleteFile()
        {
            var r = AndroidManifestCleaner.Clean(Head + MessagingActivity + FbActivity + FbMeta + Tail,
                new[] { "com.facebook.", "com.google.firebase.MessagingUnityPlayerActivity" });
            Assert.IsTrue(r.DeleteFile);
        }

        [Test]
        public void NoMatches_Unchanged()
        {
            var xml = Head + UserMeta + Tail;
            var r = AndroidManifestCleaner.Clean(xml, new[] { "com.facebook." });
            Assert.IsFalse(r.Changed);
            Assert.AreEqual(xml, r.Xml);
        }

        [Test]
        public void InvalidXml_Unchanged_NoThrow()
        {
            var r = AndroidManifestCleaner.Clean("<manifest", new[] { "com.facebook." });
            Assert.IsFalse(r.Changed);
        }
    }
}
