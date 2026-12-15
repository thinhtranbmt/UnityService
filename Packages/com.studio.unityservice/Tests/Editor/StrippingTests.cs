using System.IO;
using System.Linq;
using NUnit.Framework;

namespace UnityService.Tests
{
    /// <summary>
    /// Nothing references a module assembly directly (modules self-register), so IL2CPP's linker drops the whole
    /// assembly unless it is marked [assembly: AlwaysLinkAssembly]. Found on the iOS Simulator: every module was Null.
    /// </summary>
    public class StrippingTests
    {
        const string ModulesDir = "Packages/com.studio.unityservice/Runtime/Modules";

        [Test]
        public void EveryModuleAssembly_IsAlwaysLinked()
        {
            var missing = Directory.GetFiles(ModulesDir, "*.asmdef", SearchOption.AllDirectories)
                .Select(Path.GetDirectoryName)
                .Where(dir => !Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
                    .Any(f => File.ReadAllText(f).Contains("[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]")))
                .ToList();
            CollectionAssert.IsEmpty(missing, "module assemblies IL2CPP would strip away");
        }

        [Test]
        public void EveryRegisterMethod_IsPreserved()
        {
            var bad = Directory.GetFiles(ModulesDir, "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("RuntimeInitializeLoadType.SubsystemRegistration"))
                .Where(f => !File.ReadAllText(f).Contains("[UnityEngine.Scripting.Preserve]"))
                .ToList();
            CollectionAssert.IsEmpty(bad, "registration methods without [Preserve]");
        }
    }
}
