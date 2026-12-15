using System;
using System.IO;
using System.Linq;
using System.Xml;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityService.Editor
{
    /// <summary>
    /// Firebase kills the app at launch (iOS: uncaught 'com.firebase.installations' exception) when the API key in
    /// GoogleService-Info.plist / google-services.json is malformed. Fail the build instead, with the reason.
    /// </summary>
    public sealed class FirebaseConfigCheck : IPreprocessBuildWithReport
    {
        static readonly string[] FirebaseModules = { "fa", "crash", "rc", "push" };
        public int callbackOrder => -90;

        /// <summary>null if the key looks like a real Firebase API key, else what is wrong.</summary>
        public static string ApiKeyProblem(string key)
        {
            if (string.IsNullOrEmpty(key)) return "thiếu API key";
            if (key.Length != 39 || key[0] != 'A') return $"API key \"{key}\" sai định dạng (phải dài 39 ký tự và bắt đầu bằng 'A')";
            return null;
        }

        public static string ApiKeyFromPlist(string xml)
        {
            try
            {
                var doc = new XmlDocument { XmlResolver = null };
                doc.LoadXml(xml);
                var keys = doc.SelectNodes("/plist/dict/key");
                foreach (XmlNode k in keys)
                    if (k.InnerText == "API_KEY") return k.NextSibling?.InnerText;
            }
            catch (Exception) { }
            return null;
        }

        public static string ApiKeyFromJson(string json)
        {
            try { return (string)JObject.Parse(json).SelectToken("client[0].api_key[0].current_key"); }
            catch (Exception) { return null; }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.iOS && target != BuildTarget.Android) return;
            var s = UnityServiceSettings.Load();
            if (!FirebaseModules.Any(s.IsEnabled)) return;

            bool ios = target == BuildTarget.iOS;
            var name = ios ? "GoogleService-Info.plist" : "google-services.json";
            var path = Directory.GetFiles("Assets", name, SearchOption.AllDirectories).FirstOrDefault();
            if (path == null)
                throw new BuildFailedException($"[UnityService] Firebase đang bật nhưng không có {name} trong Assets/ — tải từ Firebase Console.");
            var text = File.ReadAllText(path);
            var problem = ApiKeyProblem(ios ? ApiKeyFromPlist(text) : ApiKeyFromJson(text));
            if (problem != null)
                throw new BuildFailedException($"[UnityService] {path}: {problem}. Firebase sẽ làm app crash khi mở — " +
                                               "tải lại file từ Firebase Console.");
        }
    }
}
