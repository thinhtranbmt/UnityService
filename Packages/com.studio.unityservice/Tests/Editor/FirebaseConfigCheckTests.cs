using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class FirebaseConfigCheckTests
    {
        const string Good = "AIzaSyA1234567890abcdefghijklmnopqrstuv"; // 39 chars, starts with A

        [Test] public void ValidKey_Accepted() => Assert.IsNull(FirebaseConfigCheck.ApiKeyProblem(Good));
        [Test] public void Placeholder_Rejected() => Assert.IsNotNull(FirebaseConfigCheck.ApiKeyProblem("SAMPLE_PLACEHOLDER_NOT_A_REAL_KEY"));
        [Test] public void WrongLength_Rejected() => Assert.IsNotNull(FirebaseConfigCheck.ApiKeyProblem("AIza123"));
        [Test] public void Missing_Rejected() => Assert.IsNotNull(FirebaseConfigCheck.ApiKeyProblem(null));

        [Test]
        public void ReadsKey_FromPlist()
        {
            var plist = "<?xml version=\"1.0\"?><plist version=\"1.0\"><dict><key>API_KEY</key><string>" + Good + "</string><key>X</key><string>y</string></dict></plist>";
            Assert.AreEqual(Good, FirebaseConfigCheck.ApiKeyFromPlist(plist));
        }

        [Test]
        public void ReadsKey_FromGoogleServicesJson()
        {
            var json = "{\"client\":[{\"api_key\":[{\"current_key\":\"" + Good + "\"}]}]}";
            Assert.AreEqual(Good, FirebaseConfigCheck.ApiKeyFromJson(json));
        }
    }
}
