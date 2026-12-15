using System;
using System.IO;
using System.Net.Http;

namespace UnityService.Editor
{
    public sealed class HttpDownloader : IDownloader
    {
        static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };

        public bool TryDownload(string url, string destPath, out string error)
        {
            try
            {
                UnityEditor.EditorUtility.DisplayProgressBar("Unity Service", "Đang tải " + Path.GetFileName(destPath), 0.5f);
                Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                using (var resp = Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    if (!resp.IsSuccessStatusCode) { error = $"HTTP {(int)resp.StatusCode} {url}"; return false; }
                    using (var src = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                    using (var dst = File.Create(destPath)) src.CopyTo(dst);
                }
                error = null;
                return true;
            }
            catch (Exception e) { error = e.Message; return false; }
            finally { UnityEditor.EditorUtility.ClearProgressBar(); }
        }
    }
}
