using System.Collections.Generic;

namespace UnityService.Editor
{
    public interface IDownloader
    {
        bool TryDownload(string url, string destPath, out string error);
    }

    /// <summary>Everything the installer does to the project. Faked in tests.</summary>
    public interface IProjectIO
    {
        string ProjectRoot { get; }
        string StagingDir { get; }
        string ReadManifest();
        void WriteManifest(string json);
        void PutTgz(string stagedPath, string fileName);
        void DeleteTgz(string fileName);
        /// <summary>Unpacks and fully reads a downloaded SDK package into staging; throws if it is corrupt. Returns the prepared path.</summary>
        string PrepareUnityPackage(string stagedPath, ModuleDescriptor module);
        void InstallUnityPackage(string preparedPath, ModuleDescriptor module, string version);
        void DeleteFolder(string assetPath);
        string ReadDefines(string platform);
        void WriteDefines(string platform, string defines);
        List<string> ReadRecord();
        void WriteRecord(IEnumerable<string> ids);
        void ResolvePackages();
        void RunEdm4uResolve();
        /// <summary>Drops EDM4U-generated gradle lines whose source SDK is gone.</summary>
        void CleanAndroidResolverOutput();
        /// <summary>Removes AndroidManifest.xml entries whose android:name starts with one of the prefixes.</summary>
        void CleanAndroidManifest(IEnumerable<string> namePrefixes);
        /// <summary>Version to use for a Unity built-in package (e.g. com.unity.ugui) in this editor.</summary>
        string BuiltInPackageVersion(string packageName);
        /// <summary>Remember removed modules so their generated files are cleaned again after the next domain reload,
        /// when the SDK's own editor code (which can regenerate them) is really gone.</summary>
        void SchedulePostReloadCleanup(IEnumerable<string> moduleIds);
    }
}
