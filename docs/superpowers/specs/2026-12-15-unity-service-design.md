# Unity Service — Thiết kế

Ngày: 2026-12-15

## 1. Mục đích

Một package Unity dùng lại cho nhiều game offline của studio, gom sẵn các SDK thường dùng (cloud save, IAP, ads, analytics, Facebook, Firebase). Trong Editor có cửa sổ bật/tắt từng SDK: bật thì SDK được cài vào project, tắt thì SDK bị gỡ hẳn — để build nhẹ và tránh xung đột thư viện. Có nút kiểm tra phiên bản mới nhất của từng SDK.

Thành công = tạo game mới, cài package, tick vài ô, bấm Apply, điền ID, và game gọi được `Services.Ads.ShowRewarded(...)` / `Services.CloudSave.Save(...)` mà không phải tự cài/cấu hình từng SDK.

## 2. Mục tiêu / Không làm / Thất bại

**Mục tiêu**
- Một package, một cửa sổ Editor, một API runtime chung.
- Bật/tắt từng module; tắt = SDK không còn trong project.
- Check version + Update từng SDK.
- Game không phải sửa code khi bật/tắt module (module tắt = gọi vào không làm gì, không lỗi).

**Không làm**
- Đồng bộ save giữa Android và iOS.
- Server riêng, chống gian lận, xác thực IAP phía server.
- Login bằng Facebook/Google làm tài khoản (Facebook chỉ dùng event).
- Mediation quảng cáo (LevelPlay/MAX).

**Thất bại dù vẫn "chạy được"**
- Tắt module mà SDK vẫn nằm trong build.
- Bật/tắt làm vỡ compile của game.
- Cloud save ghi đè làm mất tiến trình của người chơi.

## 3. Danh sách module

| Id | Nhóm | Module | Nền tảng | Nguồn SDK |
|---|---|---|---|---|
| `gpgs` | Cloud Save | Google Play Games Saved Games | Android | tgz GitHub `playgameservices/play-games-plugin-for-unity` |
| `icloud` | Cloud Save | iCloud (plugin nội bộ) | iOS | Có sẵn trong package, không có SDK ngoài |
| `iap` | IAP | Unity IAP (`com.unity.purchasing`) | Cả hai | Unity Registry |
| `admob` | Ads | Google Mobile Ads | Cả hai | OpenUPM `com.google.ads.mobile` (hoặc tgz GitHub) |
| `fb` | Analytics | Facebook SDK (events) | Cả hai | GitHub `facebook/facebook-sdk-for-unity` (.unitypackage) |
| `fa` | Analytics | Firebase Analytics | Cả hai | tgz Google (`firebase/firebase-unity-sdk` releases) |
| `ga` | Analytics | GameAnalytics | Cả hai | OpenUPM `com.gameanalytics.sdk` |
| `crash` | Khác | Firebase Crashlytics | Cả hai | tgz Google |
| `rc` | Khác | Firebase Remote Config | Cả hai | tgz Google |
| `push` | Khác | Firebase Messaging (FCM) | Cả hai | tgz Google |

Phụ thuộc chung: **External Dependency Manager (EDM4U)** tự cài khi có ít nhất một module trong `gpgs, admob, fb, fa, crash, rc, push`; tự gỡ khi không còn module nào cần. Các module Firebase tự kéo theo `firebase-app` (core).

> Nguồn cài đặt từng SDK (tên package, có trên OpenUPM hay không, định dạng tgz/.unitypackage) là thông tin cần kiểm tra lại lúc làm — xem §8.

## 4. Các hướng đã cân nhắc

| Hướng | Mô tả | Đánh đổi |
|---|---|---|
| **A. Công tắc cài/gỡ SDK thật** (đã chọn) | Apply sửa `Packages/manifest.json` (hoặc import/xoá thư mục với SDK dạng .unitypackage), đồng thời đặt scripting define; code wrapper của module chỉ compile khi define bật. | Làm editor tốn công hơn, nhưng đúng mục tiêu: build sạch, không xung đột. |
| B. Nhúng hết SDK, công tắc chỉ đổi define | Đơn giản. | SDK vẫn vào build → nặng, xung đột Android. Loại. |
| C. Chỉ hiện trạng thái, người dùng tự cài SDK | Ít code nhất. | Mất ý nghĩa "tích hợp sẵn". Loại. |

Về Ads: ban đầu xét AdMob + LevelPlay (trùng vai trò mediation). Sau đó đổi sang AdMob + Unity Ads, nhưng Unity Ads bản độc lập đã ngừng hỗ trợ từ 31/01/2026 (chỉ còn qua LevelPlay). Người dùng chốt **chỉ dùng AdMob**.

## 5. Thiết kế

### 5.1 Cấu trúc repo

```
UnityService/                         ← Unity project dùng để phát triển & test
  Packages/
    com.studio.unityservice/          ← package chính (tên package: builder đặt, xem §7)
      package.json
      Runtime/
        Core/                         ← Services facade, interfaces, null impl, settings
        Modules/<Id>/                 ← mỗi module một asmdef riêng
      Editor/
        Window/                       ← cửa sổ Tools > Unity Service
        Install/                      ← cài/gỡ SDK, sửa manifest, define
        Versions/                     ← check version
        Build/                        ← post-process iOS (iCloud entitlement, ATT plist)
      Plugins/iOS/ICloudSave/         ← plugin native iCloud
      Tests/Editor, Tests/Runtime
  Assets/Sample/                      ← scene demo gọi API
  docs/
```

Game cài bằng git URL: `<repo>.git?path=Packages/com.studio.unityservice`.

### 5.2 Cửa sổ Editor (`Tools > Unity Service`)

- Liệt kê module theo nhóm: checkbox, tên, phiên bản đang cài, phiên bản mới nhất (sau khi check), trạng thái (`chưa cài` / `✓ mới nhất` / `⚠ có bản vX` + nút **Update**).
- Ô điền cấu hình cho module đang bật (AdMob App ID Android/iOS + ad unit id, GameAnalytics keys, Facebook App ID/Client token…). Firebase dùng file `google-services.json` / `GoogleService-Info.plist` — cửa sổ chỉ cảnh báo nếu thiếu.
- **Apply**: tính chênh lệch giữa trạng thái tick và trạng thái đang cài, hiện danh sách sẽ cài/gỡ, xác nhận, rồi thực hiện. Sau đó chạy lại EDM4U resolve (Android).
- **Check versions**: hỏi nguồn của từng module (GitHub Releases API, Unity registry `packages.unity.com/<id>`, OpenUPM registry), cache kết quả trong phiên Editor.
- Trạng thái tick + cấu hình lưu trong asset `Assets/UnityService/Resources/UnityServiceSettings.asset` (ScriptableObject), commit cùng game.

### 5.3 Cài / gỡ

Mỗi module có descriptor: `id, displayName, group, platforms, sourceType (UnityRegistry | OpenUPM | GitHubTgz | GitHubUnityPackage | Internal), packageName, versionSource, dependsOn, defineSymbol`.

- `UnityRegistry` / `OpenUPM`: thêm/xoá dependency trong `manifest.json` (thêm/xoá scoped registry OpenUPM khi cần), dùng `UnityEditor.PackageManager.Client`.
- `GitHubTgz`: tải tgz vào `Packages/UnityServiceTgz/` và thêm `file:` dependency; gỡ = xoá dependency + file.
- `GitHubUnityPackage` (Facebook): tải `.unitypackage`, `AssetDatabase.ImportPackage`; gỡ = xoá thư mục SDK đã import (đường dẫn ghi trong descriptor) — cần xác nhận người dùng.
- `Internal` (iCloud): chỉ bật/tắt define.
- Update = cài lại với phiên bản mới.
- Define symbol (`US_ADMOB`, `US_FA`, …) ghi cho cả Android và iOS build target. Mỗi asmdef module có `defineConstraints` theo define đó, nên module tắt không compile và không tham chiếu SDK.

### 5.4 API runtime

```csharp
Services.Initialize();                         // tự gọi khi khởi động; gọi tay được
Services.CloudSave.Save(string json, long progress);
Services.CloudSave.Load(Action<string> onLoaded);
Services.Ads.ShowInterstitial(Action onClosed);
Services.Ads.ShowRewarded(Action<bool> onDone); // bool = có nhận thưởng
Services.Ads.ShowBanner() / HideBanner();
Services.Iap.Buy(string productId, Action<bool> onDone);
Services.Iap.RestorePurchases(...);            // iOS
Services.Analytics.LogEvent(string name, Dictionary<string, object> p = null);
Services.RemoteConfig.GetString/GetInt/GetBool(key, default);
Services.Push.OnTokenReceived / OnMessage;
```

- Mỗi interface có bản "null" dùng khi module tắt: không làm gì; `ShowRewarded` gọi `onDone(false)`, `RemoteConfig` trả default.
- `Analytics.LogEvent` gửi tới **mọi** module analytics đang bật (Firebase, Facebook, GameAnalytics); tự chuẩn hoá tên event theo giới hạn từng SDK.
- Crashlytics bật là chạy, không cần API.
- Ads: chỉ AdMob. Quảng cáo chưa sẵn sàng thì `ShowRewarded` gọi `onDone(false)`, `ShowInterstitial` gọi `onClosed` ngay; package tự load lại quảng cáo sau mỗi lần hiện.

### 5.5 Cloud save

- Một slot save: chuỗi JSON do game đưa vào, kèm `progress` (số do game tự định nghĩa, càng lớn càng xa) và `updatedAt`.
- Luôn ghi file trên máy trước (`persistentDataPath`). Có mạng thì đẩy lên cloud (Android: GPGS Saved Games; iOS: iCloud).
- Khi khởi động: tải bản cloud; nếu khác bản trên máy thì giữ bản có `progress` lớn hơn (bằng nhau → `updatedAt` mới hơn). Tuỳ chọn trong settings: bật popup để người chơi tự chọn (game cung cấp UI qua callback).
- Không bao giờ ghi đè bản trên máy bằng bản cloud có progress nhỏ hơn mà không hỏi.
- iOS: plugin Objective-C dùng `NSUbiquitousKeyValueStore` (giới hạn 1 MB — đủ cho save game offline); post-process build tự thêm iCloud capability + entitlement.
- Android: GPGS đăng nhập ngầm; nếu người chơi từ chối/không có Play Games thì chỉ lưu trên máy.

### 5.6 Kiểm thử

- EditMode: sửa manifest (thêm/xoá dependency, scoped registry), so sánh version, tính chênh lệch Apply, descriptor hợp lệ.
- PlayMode/Runtime: null implementation, ads khi chưa có quảng cáo (provider giả), logic giải quyết xung đột cloud save với provider giả.
- Thủ công trên máy thật (checklist): từng module bật riêng build được Android + iOS; bật tất cả build được; tắt tất cả build được; cloud save khôi phục sau khi cài lại.

## 6. Ràng buộc

- Unity **2022.3 LTS trở lên** (quyết định của builder; Unity 6 cũng phải chạy).
- Nền tảng: Android, iOS. Editor chạy được trên macOS và Windows.
- Game offline: mọi API phải chạy được khi không có mạng.

### 5.7 IAP

- Danh sách sản phẩm khai báo trong cửa sổ Editor (id, loại: consumable / non-consumable / subscription), lưu trong settings asset; package đăng ký catalog với Unity IAP lúc khởi động.
- Ngoài callback của `Buy`, có event toàn cục `Services.Iap.OnPurchaseGranted(productId)` — bắn cả với giao dịch pending/deferred, giao dịch hoàn tất sau khi app bị tắt giữa chừng, và restore. Game **phải** cấp vật phẩm qua event này, không chỉ qua callback.
- Không lưu quyền sở hữu riêng: `Services.Iap.IsOwned(productId)` đọc từ receipt của Unity IAP (store tự giữ non-consumable/subscription).
- Xác thực receipt cục bộ bằng validator của Unity IAP: tuỳ chọn, mặc định tắt (cần obfuscated key của store).

### 5.8 Thời điểm tải cloud save

- `Load` chờ bản cloud tối đa N giây (mặc định 5s, chỉnh trong settings); hết giờ hoặc offline thì trả bản trên máy.
- Nếu bản cloud đến muộn và có progress lớn hơn: bắn event `Services.CloudSave.OnNewerCloudSave(json)` để game tự quyết reload; nếu game không xử lý thì áp dụng ở lần mở game sau.
- Khi đang có bản cloud mới hơn chưa được game xử lý, package **không đẩy** bản trên máy lên cloud (chỉ lưu trên máy) — tránh ghi đè mất tiến trình.

### 5.9 SDK đã có sẵn & file SDK tải về

- File SDK tải về (tgz, thư mục Facebook) **commit cùng repo game** — clone/CI build được ngay, không phụ thuộc mạng. Phiên bản đã cài ghi trong settings asset.
- SDK đã có trong project mà không do tool cài: cửa sổ hiện "cài ngoài tool", tick sẵn, **không tự gỡ**; bỏ tick thì hỏi xác nhận rõ ràng trước khi gỡ. Mục tiêu chính là game mới.

### 5.10 Consent (GDPR / ATT)

- Hiện khi có bất kỳ module quảng cáo hoặc Facebook nào bật (không chỉ AdMob). Dùng Google UMP nếu có AdMob; ATT trên iOS luôn có khi điều kiện trên đúng.
- `Services.Initialize` chạy theo thứ tự: consent/ATT → khởi tạo Ads và analytics. Cờ advertiser tracking của Facebook và consent của Firebase/GameAnalytics đặt theo kết quả.

## 7. Các quyết định do builder đặt (người dùng có thể sửa)

- Tên package `com.studio.unityservice` và tên define `US_*` — tạm, đổi theo tên studio.
- Unity tối thiểu 2022.3.
- iCloud dùng Key-Value Store (1 MB).
- Xung đột save: progress lớn hơn thắng, popup là tuỳ chọn.
- Khi bật AdMob: kèm luồng xin đồng ý GDPR (Google UMP, có sẵn trong AdMob SDK) và ATT trên iOS — cần để qua duyệt store.

## 8. Để builder kiểm tra khi làm

- Nguồn chính xác và định dạng của từng SDK (§3): Firebase (tgz), GPGS (tgz), AdMob (OpenUPM?), Facebook (.unitypackage hay đã có UPM), GameAnalytics (OpenUPM?), EDM4U.
- API Unity IAP phiên bản mới nhất (v5 đổi API so với v4).
