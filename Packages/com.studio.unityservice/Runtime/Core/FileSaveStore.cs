using System;
using System.IO;
using UnityEngine;

namespace UnityService
{
    public interface ILocalSaveStore
    {
        CloudSaveData Read();
        void Write(CloudSaveData d);
    }

    /// <summary>Crash-safe file store: write .tmp, keep previous as .bak, then swap. Read prefers a complete .tmp, falls back to .bak.</summary>
    public sealed class FileSaveStore : ILocalSaveStore
    {
        readonly string _path;
        public FileSaveStore(string path) { _path = path; }

        /// <summary>A readable .tmp only survives an interrupted Write, so it is the newest save.</summary>
        public CloudSaveData Read() => TryRead(_path + ".tmp") ?? TryRead(_path) ?? TryRead(_path + ".bak");

        public void Write(CloudSaveData d)
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(d));
            if (File.Exists(_path) && TryRead(_path) != null) File.Copy(_path, _path + ".bak", true);
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(tmp, _path);
        }

        static CloudSaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var text = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(text)) return null;
                var d = JsonUtility.FromJson<CloudSaveData>(text);
                return d != null && d.json != null ? d : null;
            }
            catch (Exception) { return null; }
        }
    }
}
