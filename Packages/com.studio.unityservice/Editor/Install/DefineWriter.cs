using System.Collections.Generic;
using System.Linq;

namespace UnityService.Editor
{
    public static class DefineWriter
    {
        public static readonly string[] Platforms = { "Android", "iOS" };

        /// <summary>Removes catalog defines that are not enabled, adds enabled ones, keeps everything else in order.</summary>
        public static string Compute(string existing, IEnumerable<string> enabledDefines)
        {
            var managed = new HashSet<string>(ModuleCatalog.All.Where(m => m.Define != null).Select(m => m.Define));
            var enabled = enabledDefines.ToList();
            var result = new List<string>();
            foreach (var d in (existing ?? "").Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                if (managed.Contains(d) && !enabled.Contains(d)) continue;
                if (!result.Contains(d)) result.Add(d);
            }
            foreach (var d in enabled) if (!result.Contains(d)) result.Add(d);
            return string.Join(";", result);
        }
    }
}
