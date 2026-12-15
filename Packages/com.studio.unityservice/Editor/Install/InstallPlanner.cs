using System.Collections.Generic;
using System.Linq;

namespace UnityService.Editor
{
    public enum InstallActionKind { Install, Update, Remove }

    public sealed class InstallAction
    {
        public InstallActionKind Kind;
        public string ModuleId, Version;
        public bool NeedsConfirmation;
        public override string ToString() => $"{Kind} {ModuleId} {Version}";
    }

    public static class InstallPlanner
    {
        /// <param name="targetVersions">Optional id → version (from Update buttons). Missing ids keep the installed version or use the catalog default.</param>
        public static List<InstallAction> Plan(IEnumerable<string> selectedVisible,
            IReadOnlyDictionary<string, InstalledModule> installed, IReadOnlyDictionary<string, string> targetVersions)
        {
            var desired = ModuleCatalog.ExpandDependencies(selectedVisible);
            var plan = new List<InstallAction>();

            // Removals: dependents before their dependencies (reverse of dependency order).
            var allOrdered = ModuleCatalog.ExpandDependencies(ModuleCatalog.All.Select(m => m.Id));
            foreach (var id in allOrdered.Reverse())
            {
                if (installed.TryGetValue(id, out var inst) && !desired.Contains(id))
                    plan.Add(new InstallAction { Kind = InstallActionKind.Remove, ModuleId = id, Version = inst.Version, NeedsConfirmation = !inst.ByTool });
            }

            foreach (var id in desired)
            {
                targetVersions.TryGetValue(id, out var target);
                if (!installed.TryGetValue(id, out var inst))
                    plan.Add(new InstallAction { Kind = InstallActionKind.Install, ModuleId = id, Version = target ?? ModuleCatalog.Get(id).DefaultVersion });
                else if (target != null && target != inst.Version)
                    plan.Add(new InstallAction { Kind = InstallActionKind.Update, ModuleId = id, Version = target });
            }
            return plan;
        }
    }
}
