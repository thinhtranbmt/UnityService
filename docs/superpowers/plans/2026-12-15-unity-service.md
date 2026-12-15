# Unity Service Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A reusable Unity package with one runtime API (`Services.*`) and one Editor window that installs and removes 10 SDK modules (GPGS, iCloud, Unity IAP, AdMob, Facebook, Firebase Analytics/Crashlytics/Remote Config/Messaging, GameAnalytics), with version checks.

**Architecture:** A core runtime assembly has interfaces, null implementations, the `Services` facade, analytics fan-out, cloud-save conflict logic and consent ordering. It references no SDK. Each module is its own asmdef, compiled only when its define (`US_*`) is set and its SDK package is present (`versionDefines`). Modules register themselves at `SubsystemRegistration`. Editor code is split into pure logic (catalog, manifest editing, install planning, version parsing), which is unit-tested, and thin Unity-facing executors and the IMGUI window.

**Tech Stack:** Unity 6000.3.12f1 for development (package floor 2022.3), C#, Unity Test Framework, Newtonsoft JSON (`com.unity.nuget.newtonsoft-json`), Objective-C for iOS plugins.

**Spec:** `docs/superpowers/specs/2026-12-15-unity-service-design.md`

## Global Constraints

- Package `com.studio.unityservice`, root namespace `UnityService`, `"unity": "2022.3"` in package.json.
- Defines: `US_GPGS, US_ICLOUD, US_IAP, US_ADMOB, US_FB, US_FA, US_GA, US_CRASH, US_RC, US_PUSH`. They are written for the Android and iOS build targets only.
- Core runtime asmdef (`UnityService.Runtime`) must not reference any SDK.
- Every public API must work offline and when its module is off: no exceptions, callbacks always invoked.
- Cloud save must never overwrite local data with cloud data that has lower progress without asking.
- Turning a module off removes its SDK from the project. Apply is all-or-nothing: if any download fails, manifest.json, defines and Assets are left untouched.
- An SDK installed outside the tool is never removed without an explicit confirmation.
- Downloaded SDK files live in `Packages/UnityServiceTgz/` (tgz) or their SDK's own Assets folder (unitypackage) and are meant to be committed.
- Cloud load timeout defaults to 5 s, and IAP receipt validation defaults to off.
- Consent (UMP/ATT) runs before any ads or analytics init whenever `admob` or `fb` is enabled.
- Unity binary: `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/MacOS/Unity`. The project must not be open in the Editor while batch commands run.

## Review Focus

1. **Game calls the API before `Initialize` finishes**, for example `ShowRewarded` in `Start`. It must not throw, and the callback must still fire (`false`). Covered in Task 2.
2. **Local save file is corrupt or half-written** (app killed mid-write). Load falls back to the `.bak` file, then to null, and never throws. Covered in Task 4.
3. **A download fails during Apply** (offline, 404). Nothing is changed: manifest, defines and folders stay as they were. Covered in Task 7.
4. **Defines are on but the SDK is missing**, for example a fresh clone without committed tgz files. The project still compiles, because each module asmdef also needs a `versionDefines` symbol. Covered in Task 1 (template) and each module task's compile check.
5. **Analytics parameters with odd types or overly long names** (null, enum, nested dictionary, a 60-character name). These are sanitized and never throw. Covered in Task 3.

---

### Task 1: Repo, Unity project, package skeleton, test scripts

**Files:**
- Create: `.gitignore` (Unity standard; do NOT ignore `Packages/UnityServiceTgz/`)
- Create: Unity project at repo root via `"$UNITY" -batchmode -createProject <tmp>`; then move `Assets/`, `Packages/manifest.json` and `ProjectSettings/` into the repo root
- Create: `Packages/com.studio.unityservice/package.json` (deps: `com.unity.nuget.newtonsoft-json` 3.2.1)
- Create: `Packages/com.studio.unityservice/Runtime/UnityService.Runtime.asmdef`, `Editor/UnityService.Editor.asmdef` (Editor only, refs Runtime), `Tests/Editor/UnityService.Tests.Editor.asmdef`, `Tests/Runtime/UnityService.Tests.Runtime.asmdef` (both `UNITY_INCLUDE_TESTS`, nunit)
- Create: `Packages/com.studio.unityservice/Runtime/Modules/_Template.md`. This file is the asmdef rule every module copies: `defineConstraints: ["US_X", "US_HAS_X"]`, `versionDefines: [{name: <sdk package>, expression: "0.0.0", define: "US_HAS_X"}]`. For SDKs with no UPM package (Facebook), use `defineConstraints: ["US_FB"]` only.
- Create: `tools/test.sh <EditMode|PlayMode> [filter]`. It runs `-runTests`, writes `Logs/test-<platform>.xml`, prints totals and failed test names, and exits non-zero on failure.
- Create: `tools/compile.sh`. It runs `-batchmode -quit`, then greps the log for `error CS`, and exits non-zero if any are found.
- Add the package to `Packages/manifest.json` as `"com.studio.unityservice": "file:com.studio.unityservice"`. In-folder packages are embedded automatically, so also verify this.
- Test: `Tests/Editor/SmokeTests.cs`

- [ ] Step 1: `git init`, write `.gitignore`, create the project and package skeleton.
- [ ] Step 2: Write `SmokeTests.PackageAssemblyLoads`, which asserts `typeof(UnityService.Services)` is not null. It fails because the type is missing.
- [ ] Step 3: Run `tools/test.sh EditMode Smoke`. Expected: FAIL (compile error, missing type).
- [ ] Step 4: Add an empty `public static partial class Services` in `Runtime/Core/Services.cs`.
- [ ] Step 5: Run `tools/test.sh EditMode Smoke`. Expected: PASS, 1/1.
- [ ] Step 6: Commit with message `chore: unity project + package skeleton + test scripts`.

### Task 2: Core contracts, null implementations, `Services` facade, settings, main-thread dispatcher

**Files:**
- Create in `Runtime/Core/`: `Contracts.cs`, `NullServices.cs`, `Services.cs`, `ModuleRegistry.cs`, `UnityServiceSettings.cs`, `MainThread.cs`, `IScheduler.cs`
- Test: `Tests/Editor/ServicesFacadeTests.cs`

**Interfaces (Produces):**
```csharp
namespace UnityService {
  public interface IAdsService { void Initialize(Action<bool> onDone); bool IsRewardedReady {get;} void ShowRewarded(Action<bool> onDone); void ShowInterstitial(Action onClosed); void ShowBanner(); void HideBanner(); }
  public interface IAnalyticsSink { string Id {get;} void Initialize(Action<bool> onDone); void LogEvent(string name, IReadOnlyDictionary<string, object> parameters); void SetConsent(ConsentResult c); }
  public enum IapProductType { Consumable, NonConsumable, Subscription }
  [Serializable] public class IapProduct { public string id; public IapProductType type; }
  public interface IIapService { void Initialize(IReadOnlyList<IapProduct> products, Action<bool> onDone); void Buy(string productId, Action<bool> onDone); void RestorePurchases(Action<bool> onDone); bool IsOwned(string productId); event Action<string> OnPurchaseGranted; }
  public interface IRemoteConfigService { void Initialize(Action<bool> onDone); string GetString(string key, string def); long GetInt(string key, long def); bool GetBool(string key, bool def); }
  public interface IPushService { void Initialize(Action<bool> onDone); event Action<string> OnTokenReceived; event Action<IReadOnlyDictionary<string,string>> OnMessage; }
  public interface ICrashService { void Initialize(Action<bool> onDone); }
  public interface ICloudProvider { void Fetch(Action<bool, CloudSaveData> onDone); void Upload(CloudSaveData data, Action<bool> onDone); }
  public interface IConsentService { void Request(Action<ConsentResult> onDone); }
  public struct ConsentResult { public bool PersonalizedAds; public bool TrackingAuthorized; }
  [Serializable] public class CloudSaveData { public string json; public long progress; public long updatedAtUnixMs; }
  public interface IScheduler { void After(float seconds, Action action); }
  public static class ModuleRegistry {   // called by modules at SubsystemRegistration
    public static void RegisterAds(Func<IAdsService> f); RegisterIap(Func<IIapService>); RegisterRemoteConfig(Func<IRemoteConfigService>);
    RegisterPush(Func<IPushService>); RegisterCrash(Func<ICrashService>); RegisterAnalyticsSink(Func<IAnalyticsSink>);
    RegisterCloudProvider(Func<ICloudProvider>); RegisterConsent(Func<IConsentService>); internal static void ResetForTests(); }
  public static partial class Services {
    public static IAdsService Ads {get;} IIapService Iap; IRemoteConfigService RemoteConfig; IPushService Push; AnalyticsHub Analytics; CloudSave CloudSave;
    public static bool IsInitialized {get;} public static event Action OnInitialized;
    public static void Initialize(Action onReady = null);  // idempotent; auto-called at AfterSceneLoad unless settings.autoInitialize == false
    internal static void ResetForTests(); }
  public class UnityServiceSettings : ScriptableObject { // Resources/UnityServiceSettings
    public List<string> enabledModules; public bool autoInitialize = true;
    public string admobAndroidAppId, admobIosAppId, admobRewardedAndroid, admobRewardedIos, admobInterstitialAndroid, admobInterstitialIos, admobBannerAndroid, admobBannerIos;
    public string fbAppId, fbClientToken; public string gaGameKeyAndroid, gaSecretAndroid, gaGameKeyIos, gaSecretIos;
    public List<IapProduct> iapProducts; public bool iapValidateReceipts = false;
    public float cloudLoadTimeoutSeconds = 5f; public bool askOnCloudConflict = false;
    public string attUsageDescription = "This identifier will be used to deliver personalized ads to you.";
    public static UnityServiceSettings Load(); } // Resources.Load, or CreateInstance with defaults if missing
  public static class MainThread { public static void Post(Action a); } // queue drained by hidden DontDestroyOnLoad runner; runs inline if already on the main thread
}
```
`AnalyticsHub` and `CloudSave` are defined in Tasks 3 and 4. Until then, `Services` exposes only the other members. Every getter returns the null implementation when nothing is registered, and also returns it until `Initialize` completes.

- [ ] Step 1: Write the tests.
  - `ShowRewarded_BeforeInitialize_CallsBackFalse`
  - `ShowRewarded_NoAdsModule_CallsBackFalse`
  - `ShowInterstitial_NoModule_InvokesOnClosed`
  - `RemoteConfig_NoModule_ReturnsDefaults` (`GetInt("x",7)==7`)
  - `Iap_NoModule_BuyCallsBackFalse_IsOwnedFalse`
  - `Initialize_IsIdempotent`: register a fake ads module that counts `Initialize` calls, call `Services.Initialize` twice, and assert count == 1.
  - `Settings_LoadWithoutAsset_ReturnsDefaults` (`cloudLoadTimeoutSeconds==5f`)
- [ ] Step 2: Run `tools/test.sh EditMode ServicesFacade`. Expected: FAIL (compile).
- [ ] Step 3: Implement the contracts, null services, registry and facade. In this task, `Initialize` calls each registered service's `Initialize` and fires `OnInitialized` when all have called back. Consent ordering arrives in Task 8.
- [ ] Step 4: Run the same command. Expected: PASS, 7/7.
- [ ] Step 5: Commit with message `feat(core): contracts, null services, Services facade, settings`.

### Task 3: Analytics hub and name sanitizing

**Files:**
- Create: `Runtime/Core/AnalyticsHub.cs`, `Runtime/Core/EventNames.cs`
- Test: `Tests/Editor/AnalyticsHubTests.cs`

**Interfaces:**
- Consumes: `IAnalyticsSink` and `ModuleRegistry.RegisterAnalyticsSink`.
- Produces:
  - `public sealed class AnalyticsHub { void LogEvent(string name, Dictionary<string, object> parameters = null); IReadOnlyList<string> ActiveSinkIds {get;} }`
  - `public static class EventNames { string ToIdentifier(string raw, int maxLength); object NormalizeValue(object v); }`

Rules for `ToIdentifier`:
- Lowercase the name, and replace every run of non-`[a-z0-9]` characters with a single `_`.
- Trim `_` from both ends.
- Empty result becomes `"event"`. If the name starts with a digit, prefix it with `"e_"`.
- Truncate to `maxLength` and trim a trailing `_`.

Rules for `NormalizeValue`:
- `string`, `long`, `double` and `bool` pass through unchanged.
- `int`, `short` and `byte` become `long`. `float` and `decimal` become `double`.
- `null` becomes `""`. Anything else becomes `ToString()`.

The hub sends the raw name and normalized params to every sink; each sink applies its own `maxLength`. An exception thrown in one sink is caught and logged, and the remaining sinks still receive the event.

- [ ] Step 1: Write the tests.
  - `ToIdentifier("Level Up!",40)=="level_up"`
  - `ToIdentifier("1st win",40)=="e_1st_win"`
  - `ToIdentifier("!!!",40)=="event"`
  - `ToIdentifier(new string('a',60),40).Length==40`
  - `NormalizeValue(3) is long`, `NormalizeValue(null)==""`, `NormalizeValue(new Dictionary<string,int>()) is string`
  - `LogEvent_FansOutToAllSinks`: 2 fakes, each receives 1 event.
  - `LogEvent_SinkThrows_OthersStillReceive`
  - `LogEvent_NoSinks_DoesNotThrow`
- [ ] Step 2: Run `tools/test.sh EditMode AnalyticsHub`. Expected: FAIL.
- [ ] Step 3: Implement the hub, and add `Services.Analytics`.
- [ ] Step 4: Run the same command. Expected: PASS.
- [ ] Step 5: Commit with message `feat(core): analytics hub + event name sanitizing`.

### Task 4: Cloud save controller (local store, conflict, timeout, upload blocking)

**Files:**
- Create: `Runtime/Core/CloudSave.cs`, `Runtime/Core/FileSaveStore.cs`, `Runtime/Core/SaveResolver.cs`
- Test: `Tests/Editor/CloudSaveTests.cs`, `Tests/Editor/FileSaveStoreTests.cs`

**Interfaces:**
- Consumes: `ICloudProvider`, `IScheduler`, `CloudSaveData`, `MainThread`.
- Produces:
  ```csharp
  public interface ILocalSaveStore { CloudSaveData Read(); void Write(CloudSaveData d); }
  public sealed class FileSaveStore : ILocalSaveStore { public FileSaveStore(string path); } // write path.tmp → move current to path.bak → move tmp to path; Read: path, else path.bak, else null; never throws
  public static class SaveResolver { public static CloudSaveData PickWinner(CloudSaveData local, CloudSaveData cloud); } // null-safe; higher progress; tie → newer updatedAtUnixMs; full tie → local
  public sealed class CloudSave {
    public CloudSave(ILocalSaveStore local, ICloudProvider cloud /*nullable*/, IScheduler scheduler, Func<long> nowMs, float timeoutSeconds, bool askOnConflict);
    public void Load(Action<string> onLoaded);                // json or null
    public void Save(string json, long progress);
    public event Action<string> OnNewerCloudSave;           // cloud arrived after timeout and wins
    public void AcceptNewerCloudSave();                     // game reloaded: write pending to local, clear pending
    public Action<CloudSaveData, CloudSaveData, Action<bool>> ConflictResolver; // (local, cloud, chooseCloud) — used only when askOnConflict
    public bool HasPendingNewerCloud {get;} }
  ```

Load algorithm:
1. Read local. If there is no cloud provider, call back with the local data.
2. Start `Fetch` and a `timeoutSeconds` timer. The first of the two to finish decides the callback; the callback fires exactly once.
3. If Fetch finishes first:
   - If it succeeded and both copies exist and differ, ask the player when `askOnConflict` and `ConflictResolver` are set. Otherwise use `PickWinner`.
   - If cloud wins, write it to local. If local wins and has higher progress than cloud, upload local.
   - Call back with the winner.
4. If the timer finishes first: call back with local. When the fetch later succeeds and `PickWinner(local, cloud) == cloud`, set `pending` and raise `OnNewerCloudSave`.

Save algorithm:
1. Write the data to local with `updatedAt = nowMs()`.
2. If `pending != null && pending.progress >= progress`, skip the upload. Otherwise upload; an upload failure is ignored and retried on the next Save.

The cloud provider's callbacks are marshalled through `MainThread.Post`.

- [ ] Step 1: Write the `FileSaveStore` tests, using a temp directory.
  - `ReadMissing_ReturnsNull`
  - `WriteThenRead_RoundTrips`
  - `CorruptMain_FallsBackToBak`: write A, write B, corrupt the main file, read → A.
  - `BothCorrupt_ReturnsNull_NoThrow`
- [ ] Step 2: Write the `CloudSave` tests. They use `FakeCloud` (manual completion), `ManualScheduler` and an in-memory store.
  - `PickWinner_HigherProgressWins`, `PickWinner_TieNewerWins`, `PickWinner_NullSides`
  - `Load_NoProvider_ReturnsLocal`
  - `Load_CloudHigher_BeforeTimeout_ReturnsCloudAndWritesLocal`
  - `Load_LocalHigher_UploadsLocal`
  - `Load_Timeout_ReturnsLocal_ThenRaisesOnNewerCloudSave`
  - `Load_CallbackFiresOnce`: fetch completes after the timeout, and the callback count stays 1.
  - `Save_WhilePendingNewerCloud_DoesNotUpload`
  - `AcceptNewerCloudSave_WritesPendingToLocal`
  - `Load_FetchFails_ReturnsLocal`
  - `AskOnConflict_ResolverChoosesLocal_KeepsLocal`
- [ ] Step 3: Run `tools/test.sh EditMode "CloudSave|FileSaveStore"`. Expected: FAIL.
- [ ] Step 4: Implement the store and controller. Add `Services.CloudSave`, built from the settings and the registered provider, with the store at `Application.persistentDataPath/unityservice_save.json`.
- [ ] Step 5: Run the same command. Expected: PASS.
- [ ] Step 6: Commit with message `feat(core): cloud save controller with conflict + timeout + upload blocking`.

### Task 5: Module catalog (with SDK source verification)

**Files:**
- Create: `Editor/Catalog/ModuleDescriptor.cs`, `Editor/Catalog/ModuleCatalog.cs`
- Test: `Tests/Editor/ModuleCatalogTests.cs`

**Interfaces (Produces):**
```csharp
public enum SourceType { UnityRegistry, OpenUpm, Tgz, UnityPackage, Internal }
public enum VersionSourceKind { UnityRegistry, OpenUpm, GitHubRelease, None }
public sealed class ModuleDescriptor {
  public string Id, DisplayName, Group, Define, PackageName, ImportFolder /*unitypackage only*/, TgzUrlTemplate /*"{version}" placeholder*/, UnityPackageUrlTemplate, GitHubRepo, OpenUpmScope;
  public SourceType Source; public VersionSourceKind VersionSource; public string[] DependsOn; public string[] Platforms; public bool Hidden /*edm4u, firebase-app*/; }
public static class ModuleCatalog {
  public static IReadOnlyList<ModuleDescriptor> All {get;}
  public static ModuleDescriptor Get(string id);
  public static IReadOnlyList<string> ExpandDependencies(IEnumerable<string> selected); } // adds edm4u, firebase-app; stable order, dependencies first
```
Modules: the 10 from spec §3, plus hidden `edm4u` (`com.google.external-dependency-manager`) and `firebase-app` (`com.google.firebase.app`). `fa`, `crash`, `rc` and `push` depend on `firebase-app`. `gpgs`, `admob`, `fb` and `firebase-app` depend on `edm4u`. `icloud` is `Internal`, with no package.

- [ ] Step 1: Verify the source for each SDK and record the exact package names and URL patterns in a comment block at the top of `ModuleCatalog.cs`, including the date checked. Use `curl -sI` and `curl -s`:
  - Unity registry `https://packages.unity.com/com.unity.purchasing`
  - OpenUPM `https://package.openupm.com/com.google.ads.mobile`, `.../com.gameanalytics.sdk`, `.../com.google.external-dependency-manager`
  - Google tgz `https://dl.google.com/games/registry/unity/com.google.firebase.analytics/` (find the current pattern and version, for example from GitHub `firebase/firebase-unity-sdk` releases)
  - GPGS tgz in GitHub `playgameservices/play-games-plugin-for-unity` (`current-build/`)
  - Facebook: `facebook/facebook-sdk-for-unity` releases (.unitypackage asset name)

  If a source is not what spec §3 says, use the real one. If an SDK can't be installed by any automated route, stop and report it.
- [ ] Step 2: Write the tests.
  - `All_HasTenVisibleModules`
  - `Ids_Unique_DefinesUnique`
  - `EveryNonInternal_HasPackageName`
  - `Tgz_HasTemplateWithVersionPlaceholder`
  - `ExpandDependencies_FirebaseAnalytics_AddsAppAndEdm4u` (order: edm4u, firebase-app, fa)
  - `ExpandDependencies_IapOnly_NoEdm4u`
  - `ExpandDependencies_ICloudOnly_ReturnsICloud`
- [ ] Step 3: Run `tools/test.sh EditMode ModuleCatalog`. Expected: FAIL.
- [ ] Step 4: Implement the catalog.
- [ ] Step 5: Run the same command. Expected: PASS.
- [ ] Step 6: Commit with message `feat(editor): module catalog with verified SDK sources`.

### Task 6: Manifest editing and install planning

**Files:**
- Create: `Editor/Install/ManifestDocument.cs`, `Editor/Install/InstallPlanner.cs`, `Editor/Install/InstalledScanner.cs`
- Test: `Tests/Editor/ManifestDocumentTests.cs`, `Tests/Editor/InstallPlannerTests.cs`

**Interfaces (Produces):**
```csharp
public sealed class ManifestDocument {               // Newtonsoft JObject wrapper, preserves unknown keys
  public static ManifestDocument Parse(string json); public string ToJson();
  public string GetDependency(string name);          // version/url or null
  public void SetDependency(string name, string versionOrUrl); public void RemoveDependency(string name);
  public void EnsureScopedRegistry(string name, string url, string scope);
  public void PruneScopedRegistry(string url);       // drop scopes with no matching dependency; drop registry if no scopes left
}
public sealed class InstalledModule { public string Id, Version; public bool ByTool; }
public static class InstalledScanner { public static Dictionary<string, InstalledModule> Scan(ManifestDocument m, string projectRoot, IReadOnlyCollection<string> byToolIds); }
  // UPM/Tgz: dependency present → version from value (tgz file name or semver); UnityPackage: ImportFolder exists → version from folder marker file or "unknown"; Internal: present iff in byToolIds
public enum InstallActionKind { Install, Update, Remove }
public sealed class InstallAction { public InstallActionKind Kind; public string ModuleId, Version; public bool NeedsConfirmation; }
public static class InstallPlanner {
  public static List<InstallAction> Plan(IEnumerable<string> selectedVisible, IReadOnlyDictionary<string, InstalledModule> installed, IReadOnlyDictionary<string,string> targetVersions /*id → version*/); }
```
Planner rules:
- Desired set = `ExpandDependencies(selected)`.
- A desired module that isn't installed gets `Install`. One installed at a different target version (when a target version is given) gets `Update`.
- An installed module that isn't desired gets `Remove`, with `NeedsConfirmation = !ByTool`.
- Removals come first, then installs in dependency order.

- [ ] Step 1: Write the tests.
  - `Manifest_SetAndRemove_PreservesOtherKeys`
  - `EnsureScopedRegistry_AddsOnce_MergesScopes`
  - `PruneScopedRegistry_RemovesUnusedScopeAndEmptyRegistry`
  - `Plan_NewSelection_InstallsWithDepsFirst`
  - `Plan_Unselected_ByTool_RemoveNoConfirm`
  - `Plan_Unselected_External_RemoveNeedsConfirmation`
  - `Plan_VersionDiffers_Update`
  - `Plan_NoChange_Empty`
  - `Plan_FirebaseAppStaysWhileAnyFirebaseSelected`
- [ ] Step 2: Run `tools/test.sh EditMode "Manifest|InstallPlanner"`. Expected: FAIL.
- [ ] Step 3: Implement.
- [ ] Step 4: Run the same command. Expected: PASS.
- [ ] Step 5: Commit with message `feat(editor): manifest editing + install planner`.

### Task 7: Install executor (downloads, manifest, unitypackage, defines, resolve), all-or-nothing

**Files:**
- Create: `Editor/Install/IDownloader.cs` (`HttpDownloader` via `UnityWebRequest`, run synchronously with a progress bar)
- Create: `Editor/Install/DefineWriter.cs`, `Editor/Install/InstallExecutor.cs`, `Editor/Install/InstallRecord.cs`
- Create: `Editor/Ci/CiEntry.cs`, `tools/apply.sh <comma-ids>`
- Test: `Tests/Editor/InstallExecutorTests.cs`, `Tests/Editor/DefineWriterTests.cs`

**Interfaces:**
- Consumes: Task 5 and Task 6 types.
- Produces:
```csharp
public interface IDownloader { bool TryDownload(string url, string destPath, out string error); }
public interface IProjectIO { string ReadManifest(); void WriteManifest(string json); void ImportUnityPackage(string path); void DeleteFolder(string assetPath); void ResolvePackages(); void RunEdm4uResolve(); string ProjectRoot {get;} }
public static class DefineWriter { public static string Compute(string existing, IEnumerable<string> enabledDefines); } // removes all US_* not in enabled (except US_HAS_*), adds enabled, keeps others, ';'-joined, stable order
public static class InstallRecord { public static List<string> Load(); public static void Save(IEnumerable<string> ids); } // ProjectSettings/UnityServiceInstall.json: ids installed by tool + versions
public sealed class InstallExecutor {
  public InstallExecutor(IDownloader d, IProjectIO io, Func<string,bool> confirm);
  public InstallResult Execute(List<InstallAction> plan); } // InstallResult { bool Success; string Error; List<string> Applied; }
public static class CiEntry { public static void Apply(); }   // -executeMethod; reads "-modules a,b" from args; installs latest catalog versions; exits 1 on failure
```
Execution order:
1. Ask for confirmation on each action with `NeedsConfirmation`. If any is declined, drop that action (the module stays installed and is recorded as kept).
2. Download every tgz and unitypackage into a staging folder (`Temp/UnityServiceStaging`). If any download fails, return the error and change nothing.
3. Build the new manifest in memory, then write it once. Move tgz files into `Packages/UnityServiceTgz/` and delete removed tgz files. Delete the ImportFolder of removed unitypackages, and import new unitypackages.
4. Write the defines for `NamedBuildTarget.Android` and `NamedBuildTarget.iOS`, then save the InstallRecord.
5. Call `ResolvePackages`. If any Android dependency module is enabled, call `RunEdm4uResolve` through reflection (`GooglePlayServices.PlayServicesResolver`, `MenuResolve`); skip it silently if the type is absent.

- [ ] Step 1: Write the tests, using `FakeDownloader` and `FakeProjectIO`.
  - `DownloadFails_NothingWritten`: manifest unchanged and no delete or import calls.
  - `RemoveExternalDeclined_ModuleKept`
  - `Tgz_Install_WritesFileDependency` (`file:UnityServiceTgz/<name>-<ver>.tgz`)
  - `OpenUpm_Install_AddsScopedRegistry`
  - `Remove_LastOpenUpm_PrunesRegistry`
  - `UnityPackage_Remove_DeletesImportFolder`
- [ ] Step 2: Write the `DefineWriter.Compute` tests.
  - `("FOO;US_FA;US_GA", [US_FA]) == "FOO;US_FA"`
  - `("", [US_ADMOB,US_FA])` contains both
  - `("US_HAS_X;US_FA", [])` keeps `US_HAS_X`
- [ ] Step 3: Run `tools/test.sh EditMode "InstallExecutor|DefineWriter"`. Expected: FAIL.
- [ ] Step 4: Implement the executor, the real `IProjectIO` (`UnityProjectIO`) and `CiEntry`.
- [ ] Step 5: Run the same command. Expected: PASS.
- [ ] Step 6: Commit with message `feat(editor): all-or-nothing install executor + defines + CI entry`.

### Task 8: Consent and initialization order, plus the in-house ATT plugin

**Files:**
- Create: `Runtime/Core/Consent.cs` (`DefaultConsentService`: on iOS it calls the native ATT; on Android and in the Editor it returns `{PersonalizedAds=true, TrackingAuthorized=true}`)
- Create: `Plugins/iOS/UnityServiceATT.mm` (`UnityService_RequestATT(callback)`; iOS < 14 counts as authorized)
- Create: `Editor/Build/IosPostProcess.cs` (adds `NSUserTrackingUsageDescription` from settings and the `AppTrackingTransparency` framework when `US_ADMOB` or `US_FB` is defined)
- Modify: `Runtime/Core/Services.cs`
- Test: `Tests/Editor/InitOrderTests.cs`

**Interfaces:**
- Consumes: `IConsentService` and `ModuleRegistry.RegisterConsent`. A module-registered consent service (AdMob UMP) replaces `DefaultConsentService`.
- Produces the initialization order inside `Services.Initialize`:
  1. If consent is required (settings has `admob` or `fb` enabled), request it, then call `SetConsent` on every analytics sink.
  2. Initialize crash, analytics, remote config, push, IAP (with `settings.iapProducts`) and ads in parallel.
  3. Raise `OnInitialized`.

  A service that never calls back must not block the others: each one has a 10 s timeout through `IScheduler`.

- [ ] Step 1: Write the tests.
  - `ConsentRequired_RequestedBeforeAnyInit`: a fake records a call log; the first entry is `consent`.
  - `ConsentNotRequired_Skipped`
  - `SinksReceiveConsentResult`
  - `HangingService_TimesOut_OnInitializedStillFires`
- [ ] Step 2: Run `tools/test.sh EditMode InitOrder`. Expected: FAIL.
- [ ] Step 3: Implement.
- [ ] Step 4: Run the same command. Expected: PASS.
- [ ] Step 5: Commit with message `feat(core): consent-first init order + ATT plugin`.

### Task 9: Version checking

**Files:**
- Create: `Editor/Versions/SemVer.cs`, `Editor/Versions/VersionSources.cs`, `Editor/Versions/VersionChecker.cs`
- Test: `Tests/Editor/VersionTests.cs`

**Interfaces (Produces):**
```csharp
public static class SemVer { public static int Compare(string a, string b); public static string Normalize(string tag); } // strips leading 'v', "-preview" sorts lower, unparsable → ordinal compare
public static class VersionSources {
  public static string ParseNpmLatest(string json);      // Unity registry & OpenUPM: dist-tags.latest
  public static string ParseGitHubLatest(string json); } // tag_name → Normalize
public sealed class VersionChecker {
  public VersionChecker(Func<string, string> httpGet /*url → body or null*/);
  public Dictionary<string, string> LatestFor(IEnumerable<ModuleDescriptor> modules); } // id → version or null on failure; GitHub: https://api.github.com/repos/{repo}/releases/latest; UnityRegistry: https://packages.unity.com/{pkg}; OpenUpm: https://package.openupm.com/{pkg}; results cached in SessionState
```
- [ ] Step 1: Write the tests.
  - `Compare("1.2.10","1.2.9")>0`, `Compare("v2.0.0","2.0.0")==0`, `Compare("2.0.0-preview","2.0.0")<0`
  - `ParseNpmLatest` (canned JSON) == `"4.13.0"`
  - `ParseGitHubLatest` (tag `"v11.6.0"`) == `"11.6.0"`
  - `LatestFor_HttpFailure_ReturnsNullForThatModuleOnly`
- [ ] Step 2: Run `tools/test.sh EditMode Version`. Expected: FAIL.
- [ ] Step 3: Implement.
- [ ] Step 4: Run the same command. Expected: PASS.
- [ ] Step 5: Commit with message `feat(editor): version checking`.

### Task 10: Editor window

**Files:**
- Create: `Editor/Window/UnityServiceWindow.cs` (IMGUI, menu `Tools/Unity Service`)
- Create: `Editor/Window/SettingsAssetUtil.cs` (creates `Assets/UnityService/Resources/UnityServiceSettings.asset` if missing)

**Interfaces:**
- Consumes: Tasks 2, 5, 6, 7 and 9.

The window has these parts:
- **Header:** `[Check versions]`.
- **Module list:** groups Cloud Save / IAP / Ads / Analytics / Other, one row per visible module. Each row shows a checkbox, the name, the installed version, and the status: `chưa cài` / `✓ mới nhất` / `⚠ có vX` with `[Update]` / `cài ngoài tool`.
- **Config:** a foldout under each enabled module.
  - AdMob: the 8 id fields.
  - Facebook: app id and client token.
  - GameAnalytics: 4 keys.
  - IAP: a reorderable product list plus a "validate receipts" toggle.
  - Cloud: timeout and ask-on-conflict.
  - Firebase: a warning when `google-services.json` or `GoogleService-Info.plist` is not found under `Assets/`.
- **Footer:** `[Apply]`. It shows a dialog listing the planned actions, then runs `InstallExecutor`. Errors appear in a dialog. `[Update]` runs a single-module plan with the target version.

- [ ] Step 1: Implement the window.
- [ ] Step 2: Run `tools/compile.sh`. Expected: exit 0.
- [ ] Step 3: Manual check: open the project and the window, tick `iap`, Apply. Then confirm `com.unity.purchasing` is in the manifest and `US_IAP` is in the Android and iOS defines. Untick, Apply, and confirm both are gone. Run Check versions and confirm every row shows a version or "?".
- [ ] Step 4: Commit with message `feat(editor): Unity Service window`.

### Task 11: AdMob module (ads and UMP consent)

**Files:**
- Create: `Runtime/Modules/AdMob/UnityService.Module.AdMob.asmdef` (template; versionDefine on `com.google.ads.mobile`)
- Create: `Runtime/Modules/AdMob/AdMobAdsService.cs`, `AdMobConsentService.cs`, `AdMobRegistration.cs`
- Create: `Editor/Modules/AdMob/AdMobSettingsSync.cs`: an `IPreprocessBuildWithReport`, plus a call after Apply, that copies the app ids into the SDK's `GoogleMobileAdsSettings` asset.

Behaviour:
- Load rewarded and interstitial ads at init, and reload each one after it closes or fails to load. On a failed load, retry with backoff of 2, 4, 8 … capped at 60 s.
- `ShowRewarded` calls `onDone(earned)` after the ad closes. If no ad is ready, it calls `onDone(false)` immediately.
- The banner is a bottom-anchored adaptive banner.
- The ad unit id is chosen per platform. In the Editor and development builds, use Google's test ad unit ids when the fields are empty.
- The consent service uses UMP (`ConsentInformation.Update`, `ConsentForm.LoadAndShowConsentFormIfRequired`), then ATT via Task 8's plugin.
- All SDK callbacks go through `MainThread.Post`.

- [ ] Step 1: Implement.
- [ ] Step 2: Run `tools/compile.sh` with the module off. Expected: exit 0.
- [ ] Step 3: Run `tools/apply.sh admob && tools/compile.sh`. Expected: exit 0, and the manifest has the AdMob package.
- [ ] Step 4: Commit with message `feat(module): AdMob ads + UMP consent`.

### Task 12: Unity IAP module

**Files:**
- Create: `Runtime/Modules/Iap/UnityService.Module.Iap.asmdef` (versionDefine on `com.unity.purchasing`)
- Create: `UnityIapService.cs`, `IapRegistration.cs`

Behaviour:
- Use the API of the installed Unity IAP version. If it is v5 or later, use the `StoreController` API; otherwise use `IDetailedStoreListener`. Pick one, and record the choice in a comment.
- Register `settings.iapProducts` at init.
- `OnPurchaseGranted` fires for every completed purchase, including deferred ones, ones restored at startup, and `RestorePurchases`. The callback passed to `Buy` fires as well, if it is still pending.
- `IsOwned` comes from the store receipt or the product's `hasReceipt`.
- When `iapValidateReceipts` is on, use `CrossPlatformValidator` with the obfuscated tangle classes, found through reflection. If they are missing, log a warning and skip validation.

- [ ] Step 1: Implement.
- [ ] Step 2: Run `tools/apply.sh iap && tools/compile.sh`. Expected: exit 0.
- [ ] Step 3: Commit with message `feat(module): Unity IAP`.

### Task 13: Firebase modules (Analytics, Crashlytics, Remote Config, Messaging)

**Files:**
- Create one asmdef per module, each with a versionDefine on its own Firebase package:
  - `Runtime/Modules/FirebaseCore/FirebaseBootstrap.cs` (shared, in its own asmdef with defineConstraints `US_HAS_FIREBASE_APP`): `CheckAndFixDependenciesAsync` runs once, and callers await a shared task.
  - `Runtime/Modules/FirebaseAnalytics/` holds `IAnalyticsSink` "firebase", with maxLength 40 and parameter names sanitized to 40.
  - `Runtime/Modules/Crashlytics/` holds `ICrashService`, which only initializes.
  - `Runtime/Modules/RemoteConfig/` holds `IRemoteConfigService`: `FetchAndActivateAsync` at init, and `Get*` falls back to the default when a key is missing.
  - `Runtime/Modules/Push/` holds `IPushService` with the token and message events.

- [ ] Step 1: Implement.
- [ ] Step 2: Run `tools/apply.sh fa,crash,rc,push && tools/compile.sh`. Expected: exit 0.
- [ ] Step 3: Run `tools/apply.sh fa && tools/compile.sh`. This checks that each module compiles when installed alone. Expected: exit 0.
- [ ] Step 4: Commit with message `feat(module): Firebase analytics/crashlytics/remote config/messaging`.

### Task 14: Facebook module and GameAnalytics module

**Files:**
- Create: `Runtime/Modules/Facebook/`: asmdef (defineConstraints `US_FB` only) and `FacebookAnalyticsSink` (`FB.Init`, `FB.LogAppEvent`, maxLength 40; `SetConsent` → `FB.Mobile.SetAdvertiserTrackingEnabled` on iOS)
- Create: `Editor/Modules/Facebook/FacebookSettingsSync.cs` (writes the app id and client token into `FacebookSettings`)
- Create: `Runtime/Modules/GameAnalytics/`: asmdef (versionDefine `com.gameanalytics.sdk`) and `GameAnalyticsSink` (`GameAnalytics.Initialize`; `LogEvent` → `NewDesignEvent(name)`, plus one design event per numeric param as `name:param`)
- Create: `Editor/Modules/GameAnalytics/GaSettingsSync.cs` (writes the game keys)

- [ ] Step 1: Implement.
- [ ] Step 2: Run `tools/apply.sh fb,ga && tools/compile.sh`. Expected: exit 0.
- [ ] Step 3: Commit with message `feat(module): Facebook + GameAnalytics sinks`.

### Task 15: Cloud providers: GPGS (Android) and iCloud (iOS)

**Files:**
- Create: `Runtime/Modules/Gpgs/`: asmdef (versionDefine `com.google.play.games`), `GpgsCloudProvider` (silent `PlayGamesPlatform.Instance.Authenticate`, Saved Games `OpenWithAutomaticConflictResolution(“unityservice_save”, UseLongestPlaytime)`, payload = UTF-8 JSON of `CloudSaveData`). On non-Android platforms it doesn't register.
- Create: `Runtime/Modules/ICloud/`: asmdef (defineConstraints `US_ICLOUD` only), and `ICloudProvider` P/Invoke into `Plugins/iOS/UnityServiceICloud.mm` (`NSUbiquitousKeyValueStore`, key `unityservice_save`, `synchronize`; Fetch returns `ok=false` when iCloud is unavailable). On other platforms it doesn't register.
- Create: `Editor/Build/ICloudPostProcess.cs`: when `US_ICLOUD` is set, add the iCloud capability with key-value storage via `ProjectCapabilityManager`.
- Create: `Editor/Modules/Gpgs/GpgsSettingsNote.cs`: when GPGS is enabled, the window shows a reminder to run the GPGS setup with the Play Console resources XML.
- Test: `Tests/Editor/CloudPayloadTests.cs` (`CloudSaveData` JSON round trip with unicode)

- [ ] Step 1: Write `CloudPayload_RoundTrip_Unicode`.
- [ ] Step 2: Run `tools/test.sh EditMode CloudPayload`. Expected: FAIL, then implement `CloudPayload.ToBytes` and `FromBytes` in Core, run again, and expect PASS.
- [ ] Step 3: Implement both providers and the post-process.
- [ ] Step 4: Run `tools/apply.sh gpgs,icloud && tools/compile.sh`. Expected: exit 0.
- [ ] Step 5: Commit with message `feat(module): GPGS + iCloud cloud save providers`.

### Task 16: Sample, README, build matrix

**Files:**
- Create: `Assets/Sample/SampleScene.unity` and `Assets/Sample/SampleUI.cs`. The UI has buttons for Show Rewarded / Interstitial / Banner, Buy test product, Log event, Save (progress+1), Load, and RemoteConfig get, plus a log text area.
- Create: `Packages/com.studio.unityservice/README.md` (Vietnamese): install via git URL, the window, the API, and the per-module setup notes (Firebase config files, GPGS resources, FB ids, AdMob ids, IAP products).
- Create: `tools/build.sh <android|ios>` (`-executeMethod UnityService.Editor.Ci.CiEntry.Build`; Android produces an APK, iOS produces an Xcode project)

- [ ] Step 1: Implement the sample, README and build script.
- [ ] Step 2: Build matrix. Each row is a `tools/apply.sh` set followed by an Android build and an iOS build, and every build must exit 0:
  - (a) no modules
  - (b) all 10 modules
  - (c) `iap,admob`
  - (d) `fa,crash,rc,push`
  - (e) `gpgs,fb,ga`
  - (f) `icloud`

  Android builds need Firebase config files. Use placeholder `google-services.json` and `GoogleService-Info.plist` in `Assets/Sample/Config/`, marked as samples.
- [ ] Step 3: Run `tools/test.sh EditMode`. Expected: all pass.
- [ ] Step 4: Commit with message `feat: sample scene, README, build matrix`.

Manual device checklist (README section, done by the user on real devices):
- Rewarded ad shows a test ad.
- A test IAP purchase grants the item.
- A save survives reinstall on Android (GPGS) and iOS (iCloud).
- The consent dialog appears on the first launch in the EU or iOS.
