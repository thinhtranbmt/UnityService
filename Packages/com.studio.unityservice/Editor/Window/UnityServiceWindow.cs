using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UnityService.Editor
{
    public sealed class UnityServiceWindow : EditorWindow
    {
        const string VersionCacheKey = "UnityService.LatestVersions";

        Dictionary<string, InstalledModule> _installed = new Dictionary<string, InstalledModule>();
        readonly HashSet<string> _selected = new HashSet<string>();
        Dictionary<string, string> _latest = new Dictionary<string, string>();
        UnityServiceSettings _settings;
        SerializedObject _so;
        ReorderableList _products;
        Vector2 _scroll;
        readonly Dictionary<string, bool> _foldouts = new Dictionary<string, bool>();

        [MenuItem("Tools/Unity Service")]
        public static void Open() => GetWindow<UnityServiceWindow>("Unity Service").minSize = new Vector2(520, 480);

        void OnEnable()
        {
            _settings = SettingsAssetUtil.GetOrCreate();
            _so = new SerializedObject(_settings);
            var cached = SessionState.GetString(VersionCacheKey, "");
            if (cached.Length > 0) _latest = JsonConvert.DeserializeObject<Dictionary<string, string>>(cached) ?? _latest;
            Rescan(resetSelection: true);
        }

        void OnFocus() => Rescan(resetSelection: false);

        void Rescan(bool resetSelection)
        {
            var io = new UnityProjectIO();
            _installed = InstalledScanner.Scan(ManifestDocument.Parse(io.ReadManifest()), io.ProjectRoot, io.ReadRecord());
            if (resetSelection)
            {
                _selected.Clear();
                foreach (var m in ModuleCatalog.All.Where(m => !m.Hidden && _installed.ContainsKey(m.Id))) _selected.Add(m.Id);
            }
        }

        void OnGUI()
        {
            if (_settings == null) OnEnable();
            _so.Update();

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Bật/tắt service — Apply để cài hoặc gỡ SDK", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Check versions", EditorStyles.toolbarButton)) CheckVersions();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var group in ModuleCatalog.Groups)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(group.ToUpperInvariant(), EditorStyles.boldLabel);
                foreach (var m in ModuleCatalog.All.Where(x => !x.Hidden && x.Group == group)) DrawModule(m);
            }
            EditorGUILayout.Space(8);
            DrawCommonSettings();
            EditorGUILayout.EndScrollView();

            if (_so.ApplyModifiedProperties()) SdkSettingsSync.SyncAll();

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                var plan = CurrentPlan(new Dictionary<string, string>());
                GUILayout.Label(plan.Count == 0 ? "Không có thay đổi" : $"{plan.Count} thay đổi chờ Apply", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(plan.Count == 0))
                    if (GUILayout.Button("Apply", GUILayout.Width(120), GUILayout.Height(26))) Apply(new Dictionary<string, string>());
            }
            EditorGUILayout.Space(4);
        }

        void DrawModule(ModuleDescriptor m)
        {
            _installed.TryGetValue(m.Id, out var inst);
            _latest.TryGetValue(m.Id, out var latest);
            using (new EditorGUILayout.HorizontalScope())
            {
                bool on = _selected.Contains(m.Id);
                bool next = EditorGUILayout.ToggleLeft(new GUIContent(m.DisplayName, m.Description), on, GUILayout.Width(250));
                if (next != on) { if (next) _selected.Add(m.Id); else _selected.Remove(m.Id); }

                GUILayout.Label(inst == null ? "chưa cài" : "v" + inst.Version, EditorStyles.miniLabel, GUILayout.Width(90));

                if (inst != null && !inst.ByTool)
                    GUILayout.Label("cài ngoài tool", EditorStyles.miniLabel);
                else if (inst != null && latest != null && inst.Version != "unknown" && SemVer.Compare(latest, inst.Version) > 0)
                {
                    GUILayout.Label("⚠ có v" + latest, EditorStyles.miniLabel);
                    if (GUILayout.Button("Update", EditorStyles.miniButton, GUILayout.Width(60)))
                        Apply(UpdateTargets(m, latest));
                }
                else if (inst != null && latest != null) GUILayout.Label("✓ mới nhất", EditorStyles.miniLabel);
                else if (m.Source == SourceType.Internal) GUILayout.Label("plugin nội bộ", EditorStyles.miniLabel);
                else if (_latest.ContainsKey(m.Id) && latest == null) GUILayout.Label("? không kiểm tra được", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
            }

            if (_selected.Contains(m.Id)) DrawModuleConfig(m);
        }

        bool Foldout(string id, string label)
        {
            _foldouts.TryGetValue(id, out var open);
            open = EditorGUILayout.Foldout(open, label, true);
            _foldouts[id] = open;
            return open;
        }

        void Prop(string name, string label = null)
        {
            var p = _so.FindProperty(name);
            if (p != null) EditorGUILayout.PropertyField(p, label == null ? null : new GUIContent(label), true);
        }

        void DrawModuleConfig(ModuleDescriptor m)
        {
            EditorGUI.indentLevel++;
            switch (m.Id)
            {
                case "admob":
                    if (Foldout(m.Id, "Cấu hình AdMob"))
                    {
                        Prop("admobAndroidAppId", "App ID Android"); Prop("admobIosAppId", "App ID iOS");
                        Prop("admobRewardedAndroid", "Rewarded Android"); Prop("admobRewardedIos", "Rewarded iOS");
                        Prop("admobInterstitialAndroid", "Interstitial Android"); Prop("admobInterstitialIos", "Interstitial iOS");
                        Prop("admobBannerAndroid", "Banner Android"); Prop("admobBannerIos", "Banner iOS");
                        EditorGUILayout.HelpBox("Để trống ad unit = dùng ID test của Google (chỉ Editor/development build).", MessageType.None);
                        Prop("umpDebugGeography", "Giả lập vùng GDPR (dev build)");
                        Prop("umpTestDeviceIds", "Test device ID (UMP)");
                    }
                    AttHint();
                    break;
                case "fb":
                    if (Foldout(m.Id, "Cấu hình Facebook")) { Prop("fbAppId", "App ID"); Prop("fbClientToken", "Client Token"); }
                    AttHint();
                    break;
                case "ga":
                    if (Foldout(m.Id, "Cấu hình GameAnalytics"))
                    {
                        Prop("gaGameKeyAndroid", "Game Key Android"); Prop("gaSecretAndroid", "Secret Android");
                        Prop("gaGameKeyIos", "Game Key iOS"); Prop("gaSecretIos", "Secret iOS");
                    }
                    break;
                case "iap":
                    if (Foldout(m.Id, "Sản phẩm IAP"))
                    {
                        if (_products == null || _products.serializedProperty.serializedObject != _so)
                        {
                            _products = new ReorderableList(_so, _so.FindProperty("iapProducts"), true, true, true, true);
                            _products.drawHeaderCallback = r => EditorGUI.LabelField(r, "Product ID / Loại");
                            _products.drawElementCallback = (r, i, a, f) =>
                            {
                                var e = _products.serializedProperty.GetArrayElementAtIndex(i);
                                r.y += 2; r.height = EditorGUIUtility.singleLineHeight;
                                var w = r.width * 0.62f;
                                EditorGUI.PropertyField(new Rect(r.x, r.y, w - 4, r.height), e.FindPropertyRelative("id"), GUIContent.none);
                                EditorGUI.PropertyField(new Rect(r.x + w, r.y, r.width - w, r.height), e.FindPropertyRelative("type"), GUIContent.none);
                            };
                        }
                        _products.DoLayoutList();
                        Prop("iapValidateReceipts", "Xác thực receipt (cần obfuscate key)");
                    }
                    break;
                case "gpgs":
                    if (Foldout(m.Id, "Hướng dẫn GPGS"))
                        EditorGUILayout.HelpBox("Sau khi cài: Window > Google Play Games > Setup > Android setup, dán Resources XML từ Play Console và bật Saved Games cho game.", MessageType.Info);
                    break;
                case "att":
                    if (Foldout(m.Id, "Cấu hình ATT"))
                    {
                        Prop("attUsageDescription", "Lời xin quyền (Info.plist)");
                        Prop("attRequestOnStart", "Hỏi ngay khi khởi tạo");
                        EditorGUILayout.HelpBox("Tắt \"Hỏi ngay khi khởi tạo\" nếu muốn tự hỏi đúng lúc bằng Services.Tracking.Request(...). " +
                            "Khi chưa được phép, AdMob/Facebook/Firebase chạy chế độ không cá nhân hoá.", MessageType.None);
                    }
                    break;
                case "icloud":
                    if (Foldout(m.Id, "Ghi chú iCloud"))
                        EditorGUILayout.HelpBox("Build iOS sẽ tự bật iCloud Key-Value Storage. Cần bật iCloud cho App ID trên Apple Developer.", MessageType.Info);
                    break;
                case "fa": case "crash": case "rc": case "push":
                    if (!FirebaseConfigPresent())
                        EditorGUILayout.HelpBox("Thiếu google-services.json / GoogleService-Info.plist trong Assets/ — tải từ Firebase Console.", MessageType.Warning);
                    break;
            }
            EditorGUI.indentLevel--;
        }

        void AttHint()
        {
            if (!_selected.Contains("att"))
                EditorGUILayout.HelpBox("Nên bật ATT: thiếu ATT thì trên iOS quảng cáo/đo lường luôn ở chế độ không cá nhân hoá.", MessageType.Warning);
        }

        void DrawCommonSettings()
        {
            EditorGUILayout.LabelField("CHUNG", EditorStyles.boldLabel);
            Prop("autoInitialize", "Tự khởi tạo khi mở game");
            Prop("cloudLoadTimeoutSeconds", "Cloud load timeout (giây)");
            Prop("askOnCloudConflict", "Hỏi người chơi khi save xung đột");
        }

        static bool FirebaseConfigPresent() =>
            Directory.GetFiles(Application.dataPath, "google-services.json", SearchOption.AllDirectories).Any() ||
            Directory.GetFiles(Application.dataPath, "GoogleService-Info.plist", SearchOption.AllDirectories).Any();

        /// <summary>SDKs released together (all Firebase packages) must move to the same version.</summary>
        Dictionary<string, string> UpdateTargets(ModuleDescriptor m, string version)
        {
            var targets = new Dictionary<string, string> { { m.Id, version } };
            if (m.GitHubRepo != null)
                foreach (var other in ModuleCatalog.All.Where(o => o.GitHubRepo == m.GitHubRepo && _installed.ContainsKey(o.Id)))
                    targets[other.Id] = version;
            return targets;
        }

        List<InstallAction> CurrentPlan(Dictionary<string, string> targets) => InstallPlanner.Plan(_selected, _installed, targets);

        void Apply(Dictionary<string, string> targets)
        {
            var plan = CurrentPlan(targets);
            if (plan.Count == 0) return;
            var text = string.Join("\n", plan.Select(a =>
                (a.Kind == InstallActionKind.Remove ? "− Gỡ " : a.Kind == InstallActionKind.Update ? "↑ Cập nhật " : "+ Cài ")
                + ModuleCatalog.Get(a.ModuleId).DisplayName + (a.Version != null ? " " + a.Version : "")));
            if (!EditorUtility.DisplayDialog("Unity Service — Apply", text, "Apply", "Huỷ")) return;

            var result = CiEntry.ApplyModules(_selected.ToList(), targets, a => EditorUtility.DisplayDialog(
                "SDK cài ngoài tool",
                $"{ModuleCatalog.Get(a.ModuleId).DisplayName} đã có trong project trước khi dùng Unity Service.\nGỡ nó khỏi project?",
                "Gỡ", "Giữ lại"));
            if (!result.Success) EditorUtility.DisplayDialog("Unity Service", "Apply thất bại.\n\n" + result.Error, "OK");
            Rescan(resetSelection: true);
        }

        void CheckVersions()
        {
            using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("UnityService-VersionCheck/1.0");
                var checker = new VersionChecker(url =>
                {
                    EditorUtility.DisplayProgressBar("Unity Service", "Kiểm tra " + url, 0.5f);
                    try
                    {
                        var resp = client.GetAsync(url).GetAwaiter().GetResult();
                        return resp.IsSuccessStatusCode ? resp.Content.ReadAsStringAsync().GetAwaiter().GetResult() : null;
                    }
                    catch (Exception) { return null; }
                });
                try { _latest = checker.LatestFor(ModuleCatalog.All.Where(m => !m.Hidden)); }
                finally { EditorUtility.ClearProgressBar(); }
            }
            SessionState.SetString(VersionCacheKey, JsonConvert.SerializeObject(_latest));
        }
    }
}
