using System;
using System.Linq;

namespace UnityService.Editor
{
    public static class SemVer
    {
        public static string Normalize(string tag, string prefix = "v")
        {
            if (tag == null) return null;
            tag = tag.Trim();
            if (!string.IsNullOrEmpty(prefix) && tag.StartsWith(prefix)) tag = tag.Substring(prefix.Length);
            if (tag.StartsWith("v")) tag = tag.Substring(1);
            return tag;
        }

        /// <summary>Numeric compare of dotted parts; a pre-release ("-preview") sorts below the release. Unparsable → ordinal.</summary>
        public static int Compare(string a, string b)
        {
            a = Normalize(a) ?? ""; b = Normalize(b) ?? "";
            Split(a, out var na, out var pa);
            Split(b, out var nb, out var pb);
            if (na == null || nb == null) return string.CompareOrdinal(a, b);
            for (int i = 0; i < Math.Max(na.Length, nb.Length); i++)
            {
                long x = i < na.Length ? na[i] : 0, y = i < nb.Length ? nb[i] : 0;
                if (x != y) return x.CompareTo(y);
            }
            if (pa == pb) return 0;
            if (pa == null) return 1;
            if (pb == null) return -1;
            return string.CompareOrdinal(pa, pb);
        }

        static void Split(string v, out long[] nums, out string pre)
        {
            var dash = v.IndexOf('-');
            pre = dash >= 0 ? v.Substring(dash + 1) : null;
            var core = dash >= 0 ? v.Substring(0, dash) : v;
            var parts = core.Split('.');
            nums = parts.All(p => long.TryParse(p, out _)) ? parts.Select(long.Parse).ToArray() : null;
        }
    }
}
