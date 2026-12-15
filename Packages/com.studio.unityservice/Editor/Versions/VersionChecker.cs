using System;
using System.Collections.Generic;

namespace UnityService.Editor
{
    public sealed class VersionChecker
    {
        readonly Func<string, string> _httpGet;

        /// <param name="httpGet">url → response body, or null on failure.</param>
        public VersionChecker(Func<string, string> httpGet) { _httpGet = httpGet; }

        /// <returns>id → latest version, or null when that source failed. Modules without a source are left out.</returns>
        public Dictionary<string, string> LatestFor(IEnumerable<ModuleDescriptor> modules)
        {
            var result = new Dictionary<string, string>();
            var bodies = new Dictionary<string, string>();
            foreach (var m in modules)
            {
                var url = VersionSources.UrlFor(m);
                if (url == null) continue;
                if (!bodies.TryGetValue(url, out var body))
                {
                    try { body = _httpGet(url); } catch (Exception) { body = null; }
                    bodies[url] = body;
                }
                result[m.Id] = body == null ? null
                    : m.VersionSource == VersionSourceKind.GitHubRelease ? VersionSources.ParseGitHubLatest(body, m.TagPrefix)
                    : VersionSources.ParseNpmLatest(body);
            }
            return result;
        }
    }
}
