using System.IO;
using UnityEditor;

namespace UnityService.Editor
{
    public static class SettingsAssetUtil
    {
        public const string Folder = "Assets/UnityService/Resources";
        public const string AssetPath = Folder + "/UnityServiceSettings.asset";

        public static UnityServiceSettings GetOrCreate()
        {
            var s = AssetDatabase.LoadAssetAtPath<UnityServiceSettings>(AssetPath);
            if (s != null) return s;
            Directory.CreateDirectory(Folder);
            s = UnityEngine.ScriptableObject.CreateInstance<UnityServiceSettings>();
            AssetDatabase.CreateAsset(s, AssetPath);
            AssetDatabase.SaveAssets();
            return s;
        }
    }
}
