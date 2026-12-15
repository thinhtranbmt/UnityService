using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;

namespace UnityService.Editor
{
    /// <summary>
    /// SDKs (Facebook, Firebase Messaging) write entries into Assets/Plugins/Android/AndroidManifest.xml.
    /// When such an SDK is removed, its entries must go too or the build/app breaks.
    /// </summary>
    public static class AndroidManifestCleaner
    {
        public sealed class Result
        {
            public string Xml;
            public bool Changed;
            /// <summary>Nothing but Unity's default launcher activity is left: delete the file and let Unity generate it.</summary>
            public bool DeleteFile;
        }

        const string AndroidNs = "http://schemas.android.com/apk/res/android";
        /// <summary>Attributes Unity's own default manifest puts on &lt;application&gt;; anything else was added by the developer.</summary>
        static readonly string[] DefaultAppAttributes = { "label", "icon", "roundIcon", "theme", "debuggable", "isGame", "banner" };
        static readonly string[] Components = { "activity", "activity-alias", "service", "receiver", "provider", "meta-data" };

        public static Result Clean(string xml, IEnumerable<string> namePrefixes)
        {
            var prefixes = namePrefixes.ToList();
            var unchanged = new Result { Xml = xml };
            var doc = new XmlDocument { PreserveWhitespace = true };
            try { doc.LoadXml(xml); } catch (Exception) { return unchanged; }

            var app = doc.DocumentElement?.SelectSingleNode("application") as XmlElement;
            if (app == null) return unchanged;

            bool changed = false;
            foreach (var el in app.ChildNodes.OfType<XmlElement>().ToList())
            {
                if (!Components.Contains(el.Name)) continue;
                var name = el.GetAttribute("name", AndroidNs);
                if (!prefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal))) continue;
                changed = true;
                if (IsLauncher(el))
                {
                    var theme = el.GetAttribute("theme", AndroidNs);
                    el.SetAttribute("name", AndroidNs, theme.Contains("GameActivity")
                        ? "com.unity3d.player.UnityPlayerGameActivity" : "com.unity3d.player.UnityPlayerActivity");
                }
                else RemoveWithIndent(el);
            }
            if (!changed) return unchanged;

            var appChildren = app.ChildNodes.OfType<XmlElement>().ToList();
            bool onlyDefault = doc.DocumentElement.ChildNodes.OfType<XmlElement>().Count() == 1
                               && appChildren.Count == 1 && appChildren[0].Name == "activity"
                               && appChildren[0].GetAttribute("name", AndroidNs).StartsWith("com.unity3d.player.")
                               && app.Attributes.OfType<XmlAttribute>().All(a => DefaultAppAttributes.Contains(a.LocalName));
            return new Result { Xml = doc.OuterXml, Changed = true, DeleteFile = onlyDefault };
        }

        static bool IsLauncher(XmlElement el) =>
            el.Name == "activity" && el.GetElementsByTagName("category").OfType<XmlElement>()
                .Any(c => c.GetAttribute("name", AndroidNs) == "android.intent.category.LAUNCHER");

        static void RemoveWithIndent(XmlElement el)
        {
            var parent = el.ParentNode;
            if (el.PreviousSibling is XmlWhitespace ws) parent.RemoveChild(ws);
            parent.RemoveChild(el);
        }
    }
}
