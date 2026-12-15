using System.Collections.Generic;
using System.Linq;

namespace UnityService.Editor
{
    /*
     * SDK sources — verified 2026-12-15 (curl):
     *   Unity IAP        Unity registry  com.unity.purchasing                     latest 5.6.2
     *   AdMob            OpenUPM         com.google.ads.mobile                    latest 11.7.0 (depends on Unity registry com.unity.external-dependency-manager)
     *   GameAnalytics    OpenUPM         com.gameanalytics.sdk                    latest 8.4.0
     *   GPGS             OpenUPM         com.google.play.games                    latest 2.3.0 (depends on com.google.external-dependency-manager)
     *   EDM4U            OpenUPM         com.google.external-dependency-manager   latest 1.2.190
     *   Firebase         tgz             https://dl.google.com/games/registry/unity/com.google.firebase.<x>/com.google.firebase.<x>-<ver>.tgz
     *                                    version from GitHub firebase/firebase-unity-sdk (tag v14.2.0); every package depends on com.google.firebase.app
     *   Facebook         GitHub zip      facebook/facebook-sdk-for-unity tag "sdk-version-19.0.1",
     *                                    asset facebook-unity-sdk-<ver>.zip → FacebookSDK/facebook-unity-sdk-<ver>.unitypackage
     *                                    (the unitypackage also carries EDM4U, Examples, IAP samples — filtered out by ImportInclude)
     */
    public static class ModuleCatalog
    {
        public const string OpenUpmRegistryName = "package.openupm.com";
        public const string OpenUpmUrl = "https://package.openupm.com";
        const string FirebaseTgz = "https://dl.google.com/games/registry/unity/{name}/{name}-{version}.tgz";
        const string FirebaseRepo = "firebase/firebase-unity-sdk";
        const string FirebaseVersion = "14.2.0";

        static ModuleDescriptor Firebase(string id, string short_, string display, string group, string define, string desc) => new ModuleDescriptor
        {
            Id = id, DisplayName = display, Group = group, Define = define,
            PackageName = "com.google.firebase." + short_, Source = SourceType.Tgz,
            VersionSource = VersionSourceKind.GitHubRelease, GitHubRepo = FirebaseRepo,
            DownloadUrlTemplate = FirebaseTgz.Replace("{name}", "com.google.firebase." + short_),
            DefaultVersion = FirebaseVersion, DependsOn = new[] { "firebase-app" }, Description = desc,
        };

        static ModuleDescriptor With(ModuleDescriptor m, System.Action<ModuleDescriptor> change) { change(m); return m; }

        public static readonly IReadOnlyList<ModuleDescriptor> All = new List<ModuleDescriptor>
        {
            // hidden shared dependencies
            new ModuleDescriptor { Id = "edm4u", DisplayName = "External Dependency Manager", Group = "Hidden", Hidden = true,
                PackageName = "com.google.external-dependency-manager", Source = SourceType.OpenUpm,
                VersionSource = VersionSourceKind.OpenUpm, DefaultVersion = "1.2.190" },
            new ModuleDescriptor { Id = "firebase-app", DisplayName = "Firebase App (core)", Group = "Hidden", Hidden = true,
                PackageName = "com.google.firebase.app", Source = SourceType.Tgz,
                VersionSource = VersionSourceKind.GitHubRelease, GitHubRepo = FirebaseRepo,
                DownloadUrlTemplate = FirebaseTgz.Replace("{name}", "com.google.firebase.app"),
                DefaultVersion = FirebaseVersion, DependsOn = new[] { "edm4u" },
                GeneratedFolders = new[] { "Assets/GeneratedLocalRepo/Firebase", "Assets/Plugins/Android/FirebaseApp.androidlib",
                                           "Assets/StreamingAssets/google-services-desktop.json" } },

            // Cloud Save
            new ModuleDescriptor { Id = "gpgs", DisplayName = "Google Play Games Saved Games", Group = "Cloud Save", Define = "US_GPGS",
                PackageName = "com.google.play.games", Source = SourceType.OpenUpm, VersionSource = VersionSourceKind.OpenUpm,
                DefaultVersion = "2.3.0", DependsOn = new[] { "edm4u" }, Platforms = new[] { "Android" },
                GeneratedFolders = new[] { "Assets/GooglePlayGames", "ProjectSettings/GooglePlayGameSettings.txt" }, // created on import
                Description = "Sao lưu save lên Google Play (Android)." },
            new ModuleDescriptor { Id = "icloud", DisplayName = "iCloud (plugin nội bộ)", Group = "Cloud Save", Define = "US_ICLOUD",
                Source = SourceType.Internal, VersionSource = VersionSourceKind.None, Platforms = new[] { "iOS" },
                Description = "Sao lưu save lên iCloud Key-Value Store (iOS)." },

            // Privacy
            new ModuleDescriptor { Id = "att", DisplayName = "App Tracking Transparency (ATT)", Group = "Quyền riêng tư", Define = "US_ATT",
                Source = SourceType.Internal, VersionSource = VersionSourceKind.None, Platforms = new[] { "iOS" },
                Description = "Xin quyền theo dõi (IDFA) trên iOS — cần cho quảng cáo cá nhân hoá và đo lường." },

            // IAP
            new ModuleDescriptor { Id = "iap", DisplayName = "Unity IAP", Group = "IAP", Define = "US_IAP",
                PackageName = "com.unity.purchasing", Source = SourceType.UnityRegistry, VersionSource = VersionSourceKind.UnityRegistry,
                DefaultVersion = "5.6.2", Description = "Mua vật phẩm trong game." },

            // Ads
            new ModuleDescriptor { Id = "admob", DisplayName = "Google AdMob", Group = "Ads", Define = "US_ADMOB",
                PackageName = "com.google.ads.mobile", Source = SourceType.OpenUpm, VersionSource = VersionSourceKind.OpenUpm,
                DefaultVersion = "11.7.0", DependsOn = new[] { "edm4u" }, Description = "Quảng cáo + popup GDPR (UMP).",
                GeneratedFolders = new[] { "Assets/GoogleMobileAds" } },

            // Analytics
            new ModuleDescriptor { Id = "fb", DisplayName = "Facebook SDK", Group = "Analytics", Define = "US_FB",
                Source = SourceType.UnityPackage, VersionSource = VersionSourceKind.GitHubRelease,
                GitHubRepo = "facebook/facebook-sdk-for-unity", TagPrefix = "sdk-version-",
                DownloadUrlTemplate = "https://github.com/facebook/facebook-sdk-for-unity/releases/download/sdk-version-{version}/facebook-unity-sdk-{version}.zip",
                ImportFolder = "Assets/FacebookSDK",
                // Mobile only: Plugins/Windows + Plugins/Canvas ship metas that collide in Android builds.
                ImportInclude = new[] { "Assets/FacebookSDK/Plugins/Android", "Assets/FacebookSDK/Plugins/iOS",
                                        "Assets/FacebookSDK/Plugins/Editor", "Assets/FacebookSDK/Plugins/Settings",
                                        "Assets/FacebookSDK/Plugins/Facebook.Unity.dll", "Assets/FacebookSDK/SDK",
                                        "Assets/FacebookSDK/link.xml",
                                        "Assets/Editor/FBXcodePostProcess.cs", "Assets/Editor/DisableBitcode.cs" },
                ImportRemap = new[] { "Assets/Editor/=>Assets/FacebookSDK/Editor/" },
                DefaultVersion = "19.0.1", DependsOn = new[] { "edm4u" }, Description = "Facebook App Events.",
                AndroidManifestPrefixes = new[] { "com.facebook." }, RequiredPackages = new[] { "com.unity.ugui" } },
            Firebase("fa", "analytics", "Firebase Analytics", "Analytics", "US_FA", "Theo dõi hành vi người chơi."),
            new ModuleDescriptor { Id = "ga", DisplayName = "GameAnalytics", Group = "Analytics", Define = "US_GA",
                PackageName = "com.gameanalytics.sdk", Source = SourceType.OpenUpm, VersionSource = VersionSourceKind.OpenUpm,
                DefaultVersion = "8.4.0", Description = "Analytics chuyên cho game.",
                GeneratedFolders = new[] { "Assets/Resources/GameAnalytics" } },

            // Other
            With(Firebase("crash", "crashlytics", "Firebase Crashlytics", "Khác", "US_CRASH", "Báo lỗi crash."), m =>
                m.GeneratedFolders = new[] { "Assets/Plugins/Android/FirebaseCrashlytics.androidlib", "Assets/Editor Default Resources/CrashlyticsSettings.asset" }),
            Firebase("rc", "remote-config", "Firebase Remote Config", "Khác", "US_RC", "Đổi thông số game không cần update."),
            With(Firebase("push", "messaging", "Push Notification (FCM)", "Khác", "US_PUSH", "Gửi thông báo."), m =>
            {
                m.GeneratedFolders = new[] { "Assets/Plugins/Android/MessagingUnityPlayerActivity.java" };
                m.AndroidManifestPrefixes = new[] { "com.google.firebase.MessagingUnityPlayerActivity", "com.google.firebase.messaging." };
            }),
        };

        public static readonly string[] Groups = { "Cloud Save", "IAP", "Ads", "Analytics", "Quyền riêng tư", "Khác" };

        public static ModuleDescriptor Get(string id) => All.FirstOrDefault(m => m.Id == id);

        /// <summary>Adds hidden dependencies. Order: dependencies first, then catalog order. No duplicates.</summary>
        public static IReadOnlyList<string> ExpandDependencies(IEnumerable<string> selected)
        {
            var result = new List<string>();
            void Visit(string id)
            {
                var m = Get(id);
                if (m == null || result.Contains(id)) return;
                foreach (var d in m.DependsOn) Visit(d);
                if (!result.Contains(id)) result.Add(id);
            }
            var wanted = new HashSet<string>(selected ?? Enumerable.Empty<string>());
            foreach (var m in All) if (wanted.Contains(m.Id)) Visit(m.Id);
            return result;
        }
    }
}
