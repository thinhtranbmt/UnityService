# Unity Service

Bộ service tích hợp sẵn cho game mobile offline. Mỗi SDK có công tắc bật/tắt trong Editor: **bật thì SDK được cài vào project, tắt thì SDK bị gỡ hẳn**, nên build nhẹ và không xung đột thư viện.

| Nhóm | Module | Nền tảng |
|---|---|---|
| Cloud Save | Google Play Games Saved Games | Android |
| Cloud Save | iCloud (plugin nội bộ) | iOS |
| IAP | Unity IAP (v5) | Android, iOS |
| Ads | Google AdMob + popup GDPR (UMP) | Android, iOS |
| Analytics | Facebook SDK, Firebase Analytics, GameAnalytics | Android, iOS |
| Quyền riêng tư | App Tracking Transparency (ATT) | iOS |
| Khác | Firebase Crashlytics, Remote Config, Push (FCM) | Android, iOS |

📖 Tài liệu đầy đủ (HTML, mở trực tiếp bằng trình duyệt): [`Documentation~/index.html`](Documentation~/index.html)

Yêu cầu: Unity 2022.3 LTS trở lên, đã cài Android Build Support và/hoặc iOS Build Support.

## 1. Cài vào game

`Window > Package Manager > + > Add package from git URL…`

```
https://github.com/thinhtranbmt/UnityService.git?path=Packages/com.studio.unityservice
```

## 2. Chọn service

`Tools > Unity Service`

- Tick các module cần dùng rồi bấm **Apply**. Một hộp thoại sẽ liệt kê những gì sẽ được cài, gỡ hoặc cập nhật.
- Apply làm kiểu "tất cả hoặc không gì cả": mọi file được tải về trước. Nếu một file tải lỗi thì project được giữ nguyên.
- **Check versions** lấy phiên bản mới nhất từ Unity Registry, OpenUPM và GitHub. Module nào có bản mới sẽ hiện nút **Update**. Riêng Firebase, các gói luôn được cập nhật cùng nhau.
- SDK đã có trong project từ trước khi dùng tool được ghi là "cài ngoài tool". Tool không tự gỡ các SDK này mà sẽ hỏi bạn trước.
- Điền ID của từng module ngay trong cửa sổ. Tool tự chép các ID này sang file cấu hình riêng của từng SDK, cả lúc Apply lẫn trước mỗi lần build.

**Hãy commit vào repo game những file sau:** `Packages/manifest.json`, `Packages/UnityServiceTgz/` (file SDK Firebase đã tải), `Assets/FacebookSDK/`, `Assets/UnityService/`, `ProjectSettings/UnityServiceInstall.json`.

> Code của module chỉ được build cho **Android và iOS**. Khi Play trong Editor với build target là PC/Mac, mọi service chạy ở chế độ "tắt": vẫn gọi được nhưng không làm gì. Hãy chuyển build target sang Android hoặc iOS để test.

## 3. Dùng trong code

```csharp
using UnityService;

// Tự khởi tạo khi mở game (tắt "Tự khởi tạo" trong cửa sổ nếu muốn tự gọi):
Services.Initialize(() => Debug.Log("ready"));

// Quảng cáo
Services.Ads.ShowRewarded(earned => { if (earned) GiveReward(); });
Services.Ads.ShowInterstitial(() => ContinueGame());
Services.Ads.ShowBanner(); Services.Ads.HideBanner();

// IAP: luôn cấp vật phẩm trong OnPurchaseGranted. Event này cũng chạy cho
// giao dịch hoàn tất muộn (app bị tắt giữa chừng) và giao dịch restore.
Services.Iap.OnPurchaseGranted += productId => Grant(productId);
Services.Iap.Buy("remove_ads", ok => { });
Services.Iap.RestorePurchases(ok => { });          // nút Restore bắt buộc trên iOS
bool noAds = Services.Iap.IsOwned("remove_ads");

// Analytics: event được gửi tới mọi SDK analytics đang bật
Services.Analytics.LogEvent("level_complete", new Dictionary<string, object> { { "level", 5 } });

// Remote Config
int lives = (int)Services.RemoteConfig.GetInt("start_lives", 3);

// Push
Services.Push.OnTokenReceived += token => { };

// ATT (iOS): tắt "Hỏi ngay khi khởi tạo" trong cửa sổ nếu muốn tự hỏi đúng lúc
Services.Tracking.Request(status => { });       // Authorized / Denied / Restricted / NotSupported (Android)
bool canTrack = Services.Tracking.IsAllowed;

// Cloud Save
Services.CloudSave.Load(json => ApplySave(json));                // gọi được trước khi Initialize xong
Services.CloudSave.Save(JsonUtility.ToJson(state), state.level); // tham số thứ 2 = tiến trình (càng lớn càng xa)
Services.CloudSave.OnNewerCloudSave += json => { ApplySave(json); Services.CloudSave.AcceptNewerCloudSave(); };
```

Module nào đang tắt hoặc chưa khởi tạo xong thì lời gọi không làm gì, không ném lỗi, và callback vẫn được gọi: `ShowRewarded` trả `false`, `RemoteConfig` trả giá trị mặc định.

### Cloud save hoạt động thế nào

- Dữ liệu luôn được ghi trên máy trước, trong `persistentDataPath`. File được ghi an toàn: nếu app bị tắt giữa chừng thì lần mở sau đọc lại bản vừa ghi xong (`.tmp`), hoặc bản trước đó (`.bak`).
- `Load` chờ bản trên cloud tối đa `Cloud load timeout` (mặc định 5 giây). Hết thời gian hoặc đang offline thì trả về bản trên máy.
- Nếu bản trên máy và bản trên cloud khác nhau, **bản có `progress` lớn hơn được giữ**. Nếu progress bằng nhau, bản mới hơn được giữ. Muốn người chơi tự chọn thì bật "Hỏi người chơi khi save xung đột" rồi gán `Services.CloudSave.ConflictResolver`.
- Nếu bản trên cloud về muộn mà xa hơn, game nhận event `OnNewerCloudSave`. Trong lúc chưa xử lý event này, `Save` chỉ ghi trên máy, không đẩy lên cloud, để không ghi đè làm mất tiến trình.
- Không hỗ trợ chuyển save giữa Android và iOS.

## 4. Thiết lập riêng cho từng module

| Module | Cần làm |
|---|---|
| Firebase (Analytics/Crashlytics/Remote Config/Push) | Tải `google-services.json` và `GoogleService-Info.plist` từ Firebase Console, đặt trong `Assets/`. Build sẽ **dừng** nếu thiếu file hoặc API key sai định dạng, vì Firebase làm app crash ngay khi mở trong trường hợp đó. |
| AdMob | Điền App ID cho Android và iOS cùng các ad unit. Ad unit để trống thì Editor và development build dùng ID test của Google. Muốn thử popup GDPR như người chơi ở EU (hoặc ngoài EU) thì chọn "Giả lập vùng GDPR"; chỉ có tác dụng trong development build. Máy thật cần thêm test device ID mà UMP in ra trong log của máy. |
| Facebook | Điền App ID và Client Token. **iOS: cần Xcode có Swift 6.4 trở lên** (SDK Facebook iOS 19 được Meta build bằng Swift 6.4; Xcode cũ hơn báo lỗi `expected type` trong `FBAEMKit`). Export iOS sẽ cảnh báo nếu Xcode trên máy quá cũ. |
| GameAnalytics | Điền Game Key và Secret Key cho Android và iOS. |
| IAP | Khai báo sản phẩm (ID và loại) trong cửa sổ. Muốn xác thực receipt thì chạy `Services > In-App Purchasing > Receipt Validation Obfuscator` rồi bật "Xác thực receipt". |
| GPGS | `Window > Google Play Games > Setup > Android setup`, dán Resources XML từ Play Console và bật Saved Games cho game. |
| iCloud | Bật iCloud cho App ID trên Apple Developer. Build iOS tự thêm quyền iCloud Key-Value Storage. |
| ATT (iOS) | Bật module ATT. Build iOS tự thêm `NSUserTrackingUsageDescription` (sửa lời xin quyền trong cửa sổ) và framework AppTrackingTransparency. Mặc định popup hiện lúc khởi tạo, trước khi quảng cáo và analytics chạy. Nếu không bật ATT thì trên iOS mọi SDK chạy chế độ không cá nhân hoá, và cửa sổ cảnh báo khi bạn bật AdMob/Facebook mà thiếu ATT. |
| GDPR khi không có AdMob | Popup GDPR có sẵn là của AdMob (UMP). Game chỉ dùng Facebook mà cần hỏi người chơi EU trên Android thì tự làm popup, cài `IConsentService` và gọi `Services.SetConsentProvider(myConsent)` trong `Awake` của scene đầu tiên (trước khi tự khởi tạo chạy) hoặc trước khi gọi `Initialize`. |

## 5. Checklist test trên máy thật

- [ ] Rewarded hiện quảng cáo test và trả `true` khi xem xong.
- [ ] Mua sản phẩm test thì vật phẩm được cấp qua `OnPurchaseGranted`.
- [ ] Save, xoá app, cài lại, Load ra được tiến trình cũ (Android qua GPGS, iOS qua iCloud).
- [ ] Popup GDPR hiện ở lần mở đầu khi ở EU (dùng test device của UMP).
- [ ] Popup ATT hiện trên iOS ở lần mở đầu (xoá app cài lại để thấy lại), chọn "Ask App Not to Track" thì `Services.Tracking.IsAllowed` là `false`.
- [ ] Event hiện trong DebugView của Firebase, Events Manager của Facebook và dashboard của GameAnalytics.

## Phát triển package

Project chứa package này cũng là project test:

```bash
tools/test.sh EditMode            # unit test (Editor, SDK giả)
tools/test.sh PlayMode            # test chạy trong Play Mode: frame, timer, thread, file thật
TARGET=iOS tools/test.sh PlayMode # Play Mode với module bật (Editor dùng SDK thật)
tools/sim-selftest.sh             # build app mẫu, compile Xcode, chạy trên iOS Simulator, in kết quả [SelfTest]
tools/apply.sh "iap,admob"        # cài các module (để trống = gỡ hết)
tools/compile.sh Android          # compile cho Android (hoặc iOS)
tools/build.sh android            # build APK hoặc Xcode project từ Assets/Sample
```
