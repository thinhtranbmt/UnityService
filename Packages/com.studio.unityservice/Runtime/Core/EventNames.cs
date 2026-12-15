using System;
using System.Text;

namespace UnityService
{
    /// <summary>Makes event and parameter names safe for every analytics SDK.</summary>
    public static class EventNames
    {
        public static string ToIdentifier(string raw, int maxLength)
        {
            var sb = new StringBuilder();
            bool lastUnderscore = false;
            foreach (var ch in (raw ?? "").ToLowerInvariant())
            {
                bool ok = (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9');
                if (ok) { sb.Append(ch); lastUnderscore = false; }
                else if (!lastUnderscore) { sb.Append('_'); lastUnderscore = true; }
            }
            var s = sb.ToString().Trim('_');
            if (s.Length == 0) s = "event";
            if (char.IsDigit(s[0])) s = "e_" + s;
            if (maxLength > 0 && s.Length > maxLength) s = s.Substring(0, maxLength).TrimEnd('_');
            return s;
        }

        public static object NormalizeValue(object v)
        {
            switch (v)
            {
                case null: return "";
                case string _: case long _: case double _: case bool _: return v;
                case int i: return (long)i;
                case short sh: return (long)sh;
                case byte b: return (long)b;
                case uint ui: return (long)ui;
                case float f: return (double)f;
                case decimal d: return (double)d;
                default:
                    try { return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? ""; }
                    catch (Exception) { return v.GetType().Name; }
            }
        }
    }
}
