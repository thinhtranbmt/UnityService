using System;
using System.Text;
using UnityEngine;

namespace UnityService
{
    /// <summary>Serialization of CloudSaveData for cloud providers (UTF-8 JSON).</summary>
    public static class CloudPayload
    {
        public static string ToString(CloudSaveData d) => JsonUtility.ToJson(d);
        public static byte[] ToBytes(CloudSaveData d) => Encoding.UTF8.GetBytes(ToString(d));

        public static CloudSaveData FromString(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                var d = JsonUtility.FromJson<CloudSaveData>(s);
                return d != null && d.json != null ? d : null;
            }
            catch (Exception) { return null; }
        }

        public static CloudSaveData FromBytes(byte[] b)
        {
            if (b == null || b.Length == 0) return null;
            try { return FromString(Encoding.UTF8.GetString(b)); }
            catch (Exception) { return null; }
        }
    }
}
