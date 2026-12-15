using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace UnityService.Editor
{
    /// <summary>
    /// EDM4U writes Android dependencies into gradle templates between "// Android Resolver ... Start/End" markers,
    /// each line ending with "// <source Dependencies.xml>:<line>". When an SDK is removed (or EDM itself is gone)
    /// those lines stay and the SDK would still ship. This drops lines whose source no longer exists.
    /// </summary>
    public static class ResolverCleaner
    {
        static readonly Regex StartMarker = new Regex(@"^\s*// Android Resolver .* Start\s*$");
        static readonly Regex EndMarker = new Regex(@"^\s*// Android Resolver .* End\s*$");
        static readonly Regex Comment = new Regex(@"//\s*((?:Assets|Packages)/.*)$");
        static readonly Regex OneSource = new Regex(@"^((?:Assets|Packages)/[^\s:,]+)(?::\d+)?$");

        /// <summary>All "Assets/..." or "Packages/..." sources named in the line's trailing comment (EDM joins them with ", ").</summary>
        public static List<string> SourcesOf(string line)
        {
            var result = new List<string>();
            var m = Comment.Match(line);
            if (!m.Success) return result;
            foreach (var part in m.Groups[1].Value.Split(','))
            {
                var one = OneSource.Match(part.Trim());
                if (one.Success) result.Add(one.Groups[1].Value);
            }
            return result;
        }

        public static string SourceOf(string line)
        {
            var all = SourcesOf(line);
            return all.Count > 0 ? all[0] : null;
        }

        public static string Clean(string text, Func<string, bool> sourceExists)
        {
            var newline = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = text.Split(new[] { newline }, StringSplitOptions.None);
            var kept = new List<string>(lines.Length);
            bool inBlock = false, changed = false;
            foreach (var line in lines)
            {
                if (StartMarker.IsMatch(line)) inBlock = true;
                else if (EndMarker.IsMatch(line)) inBlock = false;
                else if (inBlock)
                {
                    var sources = SourcesOf(line);
                    if (sources.Count > 0 && !sources.Exists(src => sourceExists(src))) { changed = true; continue; }
                }
                kept.Add(line);
            }
            // A repo entry is "maven {" / "url ... // source" / "}": drop braces left with nothing inside.
            for (int i = kept.Count - 2; i >= 0; i--)
                if (kept[i].Trim() == "maven {" && kept[i + 1].Trim() == "}")
                {
                    kept.RemoveAt(i + 1);
                    kept.RemoveAt(i);
                    changed = true;
                }
            return changed ? string.Join(newline, kept) : text;
        }
    }
}
