namespace UnityService.Editor
{
    public enum SourceType { UnityRegistry, OpenUpm, Tgz, UnityPackage, Internal }
    public enum VersionSourceKind { UnityRegistry, OpenUpm, GitHubRelease, None }

    public sealed class ModuleDescriptor
    {
        public string Id, DisplayName, Group, Define;
        /// <summary>UPM package name (UnityRegistry / OpenUpm / Tgz).</summary>
        public string PackageName;
        public SourceType Source;
        public VersionSourceKind VersionSource;
        public string GitHubRepo, TagPrefix = "v";
        /// <summary>Tgz / UnityPackage: URL with "{version}".</summary>
        public string DownloadUrlTemplate;
        /// <summary>UnityPackage: the folder the SDK lives in after import; deleted on removal.</summary>
        public string ImportFolder;
        /// <summary>UnityPackage: only asset paths starting with one of these are imported.</summary>
        public string[] ImportInclude;
        /// <summary>UnityPackage: "from=>to" path remaps applied before import.</summary>
        public string[] ImportRemap;
        /// <summary>Known-good version installed when the version check is unavailable.</summary>
        public string DefaultVersion;
        public string[] DependsOn = new string[0];
        public string[] Platforms = { "Android", "iOS" };
        /// <summary>Folders the SDK generates in Assets/ (settings, local maven repo); deleted on removal.</summary>
        public string[] GeneratedFolders = new string[0];
        /// <summary>android:name prefixes this SDK writes into Assets/Plugins/Android/AndroidManifest.xml; cleaned on removal.</summary>
        public string[] AndroidManifestPrefixes = new string[0];
        /// <summary>Unity built-in packages the SDK needs; added on install if missing, never removed.</summary>
        public string[] RequiredPackages = new string[0];
        public bool Hidden;
        public string Description;

        public bool IsUpm => Source == SourceType.UnityRegistry || Source == SourceType.OpenUpm || Source == SourceType.Tgz;
    }
}
