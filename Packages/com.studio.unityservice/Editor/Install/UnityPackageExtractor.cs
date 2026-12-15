using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace UnityService.Editor
{
    /// <summary>
    /// Reads a .unitypackage (gzip tar of guid/{pathname,asset,asset.meta}) and writes only the wanted assets,
    /// keeping their .meta (GUIDs). Used instead of AssetDatabase.ImportPackage so SDK samples and
    /// bundled duplicate libraries never enter the project.
    /// </summary>
    public static class UnityPackageExtractor
    {
        /// <summary>If <paramref name="path"/> is a .zip, extracts it and returns the first .unitypackage inside.</summary>
        public static string UnpackZipIfNeeded(string path, string workDir)
        {
            if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return path;
            Directory.CreateDirectory(workDir);
            using (var fs = File.OpenRead(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var entry = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".unitypackage", StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidDataException("No .unitypackage inside " + Path.GetFileName(path));
                var dest = Path.Combine(workDir, Path.GetFileName(entry.FullName));
                using (var es = entry.Open())
                using (var outFs = File.Create(dest)) es.CopyTo(outFs);
                return dest;
            }
        }

        /// <returns>Project-relative asset paths written.</returns>
        public static List<string> Extract(string unityPackagePath, string projectRoot, string[] include, string[] remap)
        {
            var entries = new Dictionary<string, Dictionary<string, byte[]>>();
            using (var fs = File.OpenRead(unityPackagePath))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            {
                foreach (var (name, data) in ReadTar(gz))
                {
                    var parts = name.TrimStart('.', '/').Split('/');
                    if (parts.Length != 2) continue;
                    if (!entries.TryGetValue(parts[0], out var e)) entries[parts[0]] = e = new Dictionary<string, byte[]>();
                    e[parts[1]] = data;
                }
            }

            var written = new List<string>();
            foreach (var e in entries.Values)
            {
                if (!e.TryGetValue("pathname", out var pn)) continue;
                var assetPath = Encoding.UTF8.GetString(pn).Split('\n')[0].Trim();
                if (include != null && !include.Any(i => assetPath == i || assetPath.StartsWith(i.TrimEnd('/') + "/"))) continue;
                assetPath = Remap(assetPath, remap);
                var full = Path.Combine(projectRoot, assetPath);
                if (e.TryGetValue("asset", out var asset))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllBytes(full, asset);
                    written.Add(assetPath);
                }
                else Directory.CreateDirectory(full);
                if (e.TryGetValue("asset.meta", out var meta))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllBytes(full + ".meta", meta);
                }
            }
            return written;
        }

        static string Remap(string path, string[] remap)
        {
            if (remap == null) return path;
            foreach (var r in remap)
            {
                var i = r.IndexOf("=>", StringComparison.Ordinal);
                var from = r.Substring(0, i); var to = r.Substring(i + 2);
                if (path.StartsWith(from)) return to + path.Substring(from.Length);
            }
            return path;
        }

        static IEnumerable<(string name, byte[] data)> ReadTar(Stream s)
        {
            var header = new byte[512];
            string longName = null;
            while (true)
            {
                if (!ReadExactly(s, header, 512)) yield break;
                if (header.All(b => b == 0)) yield break;
                var name = Cstr(header, 0, 100);
                var prefix = Cstr(header, 345, 155);
                if (prefix.Length > 0) name = prefix + "/" + name;
                var size = Convert.ToInt64(Cstr(header, 124, 12).Trim().Trim('\0').DefaultIfEmpty0(), 8);
                var type = (char)header[156];
                var data = new byte[size];
                if (!ReadExactly(s, data, (int)size)) yield break;
                var pad = (int)((512 - size % 512) % 512);
                if (pad > 0 && !ReadExactly(s, new byte[pad], pad)) yield break;

                if (type == 'L') { longName = Encoding.UTF8.GetString(data).TrimEnd('\0'); continue; }
                if (longName != null) { name = longName; longName = null; }
                if (type == '0' || type == '\0') yield return (name, data);
            }
        }

        static string DefaultIfEmpty0(this string s) => s.Length == 0 ? "0" : s;

        static string Cstr(byte[] b, int offset, int len)
        {
            int end = offset;
            while (end < offset + len && b[end] != 0) end++;
            return Encoding.UTF8.GetString(b, offset, end - offset);
        }

        static bool ReadExactly(Stream s, byte[] buf, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buf, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }
    }
}
