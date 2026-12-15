using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityService
{
    /// <summary>IAP grants not yet delivered to the game; persisted in PlayerPrefs so a paid purchase survives an app kill.</summary>
    internal static class PendingGrants
    {
        const string Key = "unityservice.pendingGrants";
        [Serializable] class Data { public List<string> ids = new List<string>(); }

        static Data Load()
        {
            try { return JsonUtility.FromJson<Data>(PlayerPrefs.GetString(Key, "")) ?? new Data(); }
            catch (Exception) { return new Data(); }
        }

        public static void Add(string productId)
        {
            var d = Load();
            d.ids.Add(productId);
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        public static List<string> TakeAll()
        {
            var d = Load();
            if (d.ids.Count > 0) { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
            return d.ids;
        }

        internal static void ClearForTests() => PlayerPrefs.DeleteKey(Key);
    }
}
