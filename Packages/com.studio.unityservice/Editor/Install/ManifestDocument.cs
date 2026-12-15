using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnityService.Editor
{
    /// <summary>Edits Packages/manifest.json in memory, keeping every key it does not touch.</summary>
    public sealed class ManifestDocument
    {
        readonly JObject _root;
        ManifestDocument(JObject root) { _root = root; }

        public static ManifestDocument Parse(string json) => new ManifestDocument(JObject.Parse(json));
        public string ToJson() => _root.ToString(Formatting.Indented);

        JObject Deps => (JObject)(_root["dependencies"] ?? (_root["dependencies"] = new JObject()));

        public string GetDependency(string name) => (string)Deps[name];
        public IEnumerable<string> DependencyNames => Deps.Properties().Select(p => p.Name);
        public void SetDependency(string name, string versionOrUrl) => Deps[name] = versionOrUrl;
        public void RemoveDependency(string name) => Deps.Remove(name);

        JArray Registries => _root["scopedRegistries"] as JArray;

        public void EnsureScopedRegistry(string name, string url, string scope)
        {
            var regs = Registries;
            if (regs == null) { regs = new JArray(); _root["scopedRegistries"] = regs; }
            var reg = regs.OfType<JObject>().FirstOrDefault(r => (string)r["url"] == url);
            if (reg == null)
            {
                reg = new JObject { ["name"] = name, ["url"] = url, ["scopes"] = new JArray() };
                regs.Add(reg);
            }
            var scopes = (JArray)(reg["scopes"] ?? (reg["scopes"] = new JArray()));
            if (!scopes.Any(s => (string)s == scope)) scopes.Add(scope);
        }

        /// <summary>
        /// Drops scopes from <paramref name="managedScopes"/> that no dependency uses any more,
        /// and the registry itself when it has no scopes left. Scopes the user added are kept.
        /// </summary>
        public void PruneScopedRegistry(string url, IEnumerable<string> managedScopes)
        {
            var regs = Registries;
            var reg = regs?.OfType<JObject>().FirstOrDefault(r => (string)r["url"] == url);
            if (reg == null) return;
            var scopes = (JArray)reg["scopes"];
            var managed = new HashSet<string>(managedScopes);
            var deps = DependencyNames.ToList();
            foreach (var s in scopes.ToList())
            {
                var scope = (string)s;
                if (managed.Contains(scope) && !deps.Any(d => d == scope || d.StartsWith(scope + ".")))
                    s.Remove();
            }
            if (!scopes.Any()) reg.Remove();
            if (!regs.Any()) _root.Remove("scopedRegistries");
        }
    }
}
