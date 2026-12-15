using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class InstallPlannerTests
    {
        static Dictionary<string, InstalledModule> Installed(params (string id, string ver, bool byTool)[] items) =>
            items.ToDictionary(i => i.id, i => new InstalledModule { Id = i.id, Version = i.ver, ByTool = i.byTool });

        static readonly Dictionary<string, string> NoTargets = new Dictionary<string, string>();

        [Test]
        public void Plan_NewSelection_InstallsWithDepsFirst()
        {
            var plan = InstallPlanner.Plan(new[] { "fa" }, Installed(), NoTargets);
            CollectionAssert.AreEqual(new[] { "edm4u", "firebase-app", "fa" }, plan.Select(a => a.ModuleId));
            Assert.IsTrue(plan.All(a => a.Kind == InstallActionKind.Install));
            Assert.AreEqual("14.2.0", plan[2].Version);
        }

        [Test]
        public void Plan_Unselected_ByTool_RemoveNoConfirm()
        {
            var plan = InstallPlanner.Plan(new string[0], Installed(("iap", "5.6.2", true)), NoTargets);
            Assert.AreEqual(1, plan.Count);
            Assert.AreEqual(InstallActionKind.Remove, plan[0].Kind);
            Assert.IsFalse(plan[0].NeedsConfirmation);
        }

        [Test]
        public void Plan_Unselected_External_RemoveNeedsConfirmation()
        {
            var plan = InstallPlanner.Plan(new string[0], Installed(("iap", "4.12.0", false)), NoTargets);
            Assert.IsTrue(plan[0].NeedsConfirmation);
        }

        [Test]
        public void Plan_VersionDiffers_Update()
        {
            var plan = InstallPlanner.Plan(new[] { "iap" }, Installed(("iap", "5.0.0", true)),
                new Dictionary<string, string> { { "iap", "5.6.2" } });
            Assert.AreEqual(InstallActionKind.Update, plan.Single().Kind);
            Assert.AreEqual("5.6.2", plan.Single().Version);
        }

        [Test]
        public void Plan_NoChange_Empty() =>
            Assert.IsEmpty(InstallPlanner.Plan(new[] { "iap" }, Installed(("iap", "5.0.0", true)), NoTargets));

        [Test]
        public void Plan_FirebaseAppStaysWhileAnyFirebaseSelected()
        {
            var plan = InstallPlanner.Plan(new[] { "rc" },
                Installed(("edm4u", "1.2.190", true), ("firebase-app", "14.2.0", true), ("fa", "14.2.0", true), ("rc", "14.2.0", true)), NoTargets);
            Assert.AreEqual("fa", plan.Single().ModuleId);
            Assert.AreEqual(InstallActionKind.Remove, plan.Single().Kind);
        }

        [Test]
        public void Plan_RemovalsBeforeInstalls_DependentsRemovedFirst()
        {
            var plan = InstallPlanner.Plan(new[] { "iap" },
                Installed(("edm4u", "1.2.190", true), ("firebase-app", "14.2.0", true), ("fa", "14.2.0", true)), NoTargets);
            CollectionAssert.AreEqual(new[] { "fa", "firebase-app", "edm4u", "iap" }, plan.Select(a => a.ModuleId));
        }
    }
}
