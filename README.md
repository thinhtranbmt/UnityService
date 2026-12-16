# Unity Service

Bộ service dùng chung cho game mobile offline: cloud save, IAP, quảng cáo, analytics, Firebase và quyền riêng tư. Mỗi SDK có công tắc riêng trong Editor.

📖 Bản HTML của tài liệu này (mở bằng trình duyệt, không cần mạng): [`Documentation~/index.html`](Packages/com.studio.unityservice/Documentation~/index.html)

## Mục lục
- [Tổng quan](#tổng-quan)
- [Module và chi phí](#module-và-chi-phí)
- [Cài vào game](#cài-vào-game)
- [Cửa sổ Editor](#cửa-sổ-editor)
- [Dùng trong code](#dùng-trong-code)
- [Cloud save](#cloud-save)
- [GDPR và ATT](#gdpr-và-att)
- [Thiết lập từng module](#thiết-lập-từng-module)
- [Yêu cầu và lỗi thường gặp](#yêu-cầu-và-lỗi-thường-gặp)
- [Test](#test)
- [Checklist máy thật](#checklist-máy-thật)
- [Phát triển package](#phát-triển-package)

## Tổng quan

- **Bật thì cài, tắt thì gỡ hẳn.** Tick một module rồi bấm Apply thì SDK được tải về và cài vào project. Bỏ tick thì SDK bị gỡ khỏi project, kể cả file gradle, AndroidManifest và các file do SDK tự sinh ra. Nhờ vậy bản build nhẹ và không lẫn thư viện thừa.
- **Một API chung** qua class `Services`. Module đang tắt thì lời gọi không làm gì, không báo lỗi, và callback vẫn được gọi. Vì vậy game không phải sửa code khi bật hoặc tắt module.
- **Kiểm tra phiên bản** từ Unity Registry, OpenUPM và GitHub. Module có bản mới thì có nút Update riêng.
- Chỉ build cho **Android và iOS**. Cần Unity 2022.3 LTS trở lên, đã cài Android Build Support và/hoặc iOS Build Support.

## Module và chi phí

| Nhóm | Module | Nền tảng | Chi phí |
|---|---|---|---|
| Cloud Save | Google Play Games Saved Games | Android | Miễn phí (tài khoản Play Console 25 USD, trả một lần) |
| Cloud Save | iCloud Key-Value Store (plugin nội bộ) | iOS | Miễn phí (tài khoản Apple Developer 99 USD/năm) |
| IAP | Unity IAP v5 | Android, iOS | SDK miễn phí. Store thu phí 15–30% trên mỗi giao dịch |
| Ads | Google AdMob + form GDPR (UMP) | Android, iOS | Miễn phí. Google giữ một phần doanh thu quảng cáo |
| Analytics | Firebase Analytics | Android, iOS | Miễn phí |
| Analytics | Facebook SDK (App Events) | Android, iOS | Miễn phí |
| Analytics | GameAnalytics | Android, iOS | Gói cơ bản miễn phí |
| Quyền riêng tư | App Tracking Transparency (ATT) | iOS | Miễn phí (có sẵn trong iOS) |
| Khác | Firebase Crashlytics | Android, iOS | Miễn phí |
| Khác | Firebase Remote Config | Android, iOS | Miễn phí |
| Khác | Push Notification (FCM) | Android, iOS | Miễn phí (iOS cần APNs key từ Apple Developer) |

> Chi phí là thông tin tham khảo, lấy tại thời điểm viết (12/2026). Hãy kiểm tra lại trên trang của từng nhà cung cấp trước khi phát hành.

## Cài vào game

`Window > Package Manager > + > Add package from git URL…`

```
https://github.com/thinhtranbmt/UnityService.git?path=Packages/com.studio.unityservice
```

Repo đang để private, nên máy cài package cần có quyền đọc repo, ví dụ đã đăng nhập git với tài khoản có quyền.

> **Hãy commit vào repo game những file sau:** `Packages/manifest.json`, `Packages/UnityServiceTgz/` (file SDK Firebase đã tải), `Assets/FacebookSDK/`, `Assets/UnityService/`, `ProjectSettings/UnityServiceInstall.json`.

## Cửa sổ Editor

Mở bằng menu `Tools > Unity Service`.

```
┌ Unity Service ──────────────────────────────────────────────┐
│ Bật/tắt service — Apply để cài hoặc gỡ SDK  [Check versions] │
│                                                              │
│ CLOUD SAVE                                                   │
│ [x] Google Play Games Saved Games   v2.3.0    ✓ mới nhất     │
│ [x] iCloud (plugin nội bộ)          built-in  plugin nội bộ  │
│ IAP                                                          │
│ [x] Unity IAP                       v5.6.2    ⚠ có v5.x [Update]
│     ▸ Sản phẩm IAP (ID / loại)                               │
│ ADS                                                          │
│ [ ] Google AdMob                    chưa cài                 │
│ ANALYTICS · QUYỀN RIÊNG TƯ · KHÁC                            │
│ ...                                                          │
│ CHUNG: tự khởi tạo · cloud load timeout · hỏi khi xung đột   │
│ 3 thay đổi chờ Apply                             [ Apply ]   │
└──────────────────────────────────────────────────────────────┘
```

- **Apply** mở hộp thoại liệt kê những gì sẽ được cài, gỡ hoặc cập nhật. Apply chạy kiểu "tất cả hoặc không gì cả": mọi file được tải và kiểm tra trước. Nếu một file tải lỗi thì project được giữ nguyên.
- Module đã tick có phần **cấu hình** ngay bên dưới, để điền ID AdMob, Facebook, GameAnalytics, danh sách sản phẩm IAP và lời xin quyền ATT. Các ID này được chép sang file cấu hình riêng của từng SDK, cả lúc Apply lẫn trước mỗi lần build.
- SDK đã có trong project từ trước khi dùng tool được ghi là "cài ngoài tool". Tool sẽ hỏi trước khi gỡ những SDK này.
- Firebase luôn được cập nhật đồng loạt: mọi gói Firebase dùng cùng một phiên bản.

> Module chỉ được compile cho Android và iOS. Khi Play trong Editor với build target là PC/Mac, mọi service chạy ở chế độ tắt. Hãy chuyển build target sang Android hoặc iOS để test.

## Dùng trong code

```csharp
using UnityService;

// Tự khởi tạo khi mở game. Tắt "Tự khởi tạo" trong cửa sổ nếu muốn tự gọi:
Services.Initialize(() => Debug.Log("ready"));
Services.OnInitialized += () => { };
```

Thứ tự khởi tạo: hỏi quyền trước (form GDPR, rồi ATT), sau đó mới khởi tạo Crashlytics, analytics, Remote Config, Push, IAP và Ads. Mỗi service có tối đa 10 giây; service nào lỗi thì chỉ service đó tắt, các service khác vẫn chạy.

### Quảng cáo

```csharp
Services.Ads.ShowRewarded(earned => { if (earned) GiveReward(); });
Services.Ads.ShowInterstitial(() => ContinueGame());
Services.Ads.ShowBanner();  Services.Ads.HideBanner();
bool ready = Services.Ads.IsRewardedReady;
```

Ad unit để trống thì Editor và development build dùng ID test của Google. Quảng cáo chỉ được tải sau khi form GDPR cho phép.

### IAP

```csharp
// Luôn cấp vật phẩm trong OnPurchaseGranted. Event này cũng chạy cho giao dịch
// hoàn tất muộn (app bị tắt giữa chừng) và giao dịch restore. Đăng ký lúc nào cũng được.
Services.Iap.OnPurchaseGranted += productId => Grant(productId);
Services.Iap.Buy("remove_ads", ok => { });
Services.Iap.RestorePurchases(ok => { });   // nút Restore bắt buộc trên iOS
bool noAds = Services.Iap.IsOwned("remove_ads");
```

Giao dịch chưa kịp cấp vật phẩm sẽ được lưu lại và cấp khi game đăng ký event. Receipt không hợp lệ thì giao dịch được để ở trạng thái chờ, không bị xác nhận.

### Analytics

```csharp
Services.Analytics.LogEvent("level_complete", new Dictionary<string, object> { { "level", 5 } });
```

Event được gửi tới mọi SDK analytics đang bật. Event gửi trước khi khởi tạo xong được giữ lại (tối đa 100) rồi gửi sau. Tên event được tự sửa theo luật của Firebase: thêm tiền tố `e_` nếu trùng tên dành riêng, tối đa 25 tham số, chuỗi tối đa 100 ký tự.

### Remote Config và Push

```csharp
int lives = (int)Services.RemoteConfig.GetInt("start_lives", 3);   // trả mặc định nếu key chưa publish
Services.Push.OnTokenReceived += token => { };                       // token gần nhất được phát lại khi đăng ký
Services.Push.OnMessage += msg => { };
```

### ATT

```csharp
Services.Tracking.Request(status => { });   // Authorized / Denied / Restricted / NotSupported (Android)
bool canTrack = Services.Tracking.IsAllowed;
```

## Cloud save

```csharp
Services.CloudSave.Load(json => ApplySave(json));                  // gọi được ngay từ Awake
Services.CloudSave.Save(JsonUtility.ToJson(state), state.level);   // tham số 2 = tiến trình (càng lớn càng xa)
Services.CloudSave.OnNewerCloudSave += json => { ApplySave(json); Services.CloudSave.AcceptNewerCloudSave(); };
```

| Tình huống | Cách xử lý |
|---|---|
| Mọi lần Save | Ghi trên máy trước, an toàn khi app bị tắt giữa chừng (file `.tmp` → `.bak` → file chính), rồi mới đẩy lên cloud. |
| Load chậm hoặc offline | Chờ cloud tối đa *Cloud load timeout* (mặc định 5 giây), hết thời gian thì trả bản trên máy. |
| Bản trên máy và cloud khác nhau | Giữ bản có `progress` lớn hơn. Nếu bằng nhau thì giữ bản mới hơn. Có thể bật chế độ hỏi người chơi và gán `ConflictResolver`. |
| Bản cloud về muộn và xa hơn | Game nhận `OnNewerCloudSave`. Trong lúc chưa xử lý, Save chỉ ghi trên máy, không đẩy lên cloud. |
| Máy mới cài, chưa tải được cloud | Không đẩy lên cloud, để không ghi đè bản save thật của người chơi. |

Android dùng Google Play Games Saved Games, iOS dùng iCloud. **Không** hỗ trợ chuyển save giữa Android và iOS.

## GDPR và ATT

- **GDPR:** form của Google (UMP) đi kèm module AdMob. Để thử như người chơi ở EU hoặc ngoài EU, chọn "Giả lập vùng GDPR" trong phần cấu hình AdMob. Tuỳ chọn này chỉ có tác dụng trong development build, và máy thật cần thêm test device ID.
- **ATT** là module riêng. Mặc định popup hiện lúc khởi tạo, trước khi quảng cáo và analytics chạy. Tắt "Hỏi ngay khi khởi tạo" nếu muốn tự hỏi đúng lúc bằng `Services.Tracking.Request`. Nếu không bật ATT thì trên iOS mọi SDK chạy chế độ không cá nhân hoá.
- Game không có AdMob mà vẫn cần hỏi GDPR (ví dụ chỉ có Facebook): tự làm popup, cài `IConsentService` rồi gọi `Services.SetConsentProvider(...)` trong `Awake` của scene đầu tiên.
- Người chơi không trả lời trong 30 giây thì game chạy tiếp với chế độ không cá nhân hoá.

## Thiết lập từng module

| Module | Cần làm |
|---|---|
| Firebase | Tải `google-services.json` và `GoogleService-Info.plist` từ Firebase Console, đặt trong `Assets/`. Build sẽ **dừng** nếu thiếu file hoặc API key sai định dạng, vì Firebase làm app crash ngay khi mở trong trường hợp đó. |
| AdMob | Điền App ID cho Android, iOS và các ad unit. |
| Facebook | Điền App ID và Client Token. **iOS cần Xcode có Swift 6.4 trở lên.** |
| GameAnalytics | Điền Game Key và Secret Key cho cả Android và iOS. Thiếu key của nền tảng nào thì GA tắt trên nền tảng đó. |
| IAP | Khai báo sản phẩm (ID và loại) trong cửa sổ. Muốn xác thực receipt thì chạy `Services > In-App Purchasing > Receipt Validation Obfuscator` rồi bật "Xác thực receipt". |
| GPGS | Vào `Window > Google Play Games > Setup > Android setup`, dán Resources XML từ Play Console, rồi bật Saved Games cho game. |
| iCloud | Bật iCloud cho App ID trên Apple Developer. Build iOS tự thêm quyền iCloud Key-Value Storage. |
| ATT | Sửa lời xin quyền trong cửa sổ. Build iOS tự thêm `NSUserTrackingUsageDescription` và framework AppTrackingTransparency. |

## Yêu cầu và lỗi thường gặp

| Hiện tượng | Nguyên nhân / cách xử lý |
|---|---|
| Xcode báo `expected type` trong `FBAEMKit` | SDK Facebook iOS 19 cần Swift 6.4 (Xcode 26.4 trở lên). Hãy cập nhật Xcode trên máy build iOS. Khi export iOS, tool cũng in cảnh báo này. |
| Build dừng với lỗi "API key sai định dạng" | File cấu hình Firebase không đúng. Hãy tải lại từ Firebase Console. |
| Play trong Editor mà mọi service đều "tắt" | Build target đang là PC/Mac. Chuyển sang Android hoặc iOS. |
| Build log có "CONTRIBUTING.md has no meta file" | Lỗi đóng gói của GameAnalytics. Không ảnh hưởng gì, có thể bỏ qua. |
| Quảng cáo không tải | Người chơi chưa trả lời form GDPR. Quảng cáo chỉ được tải sau khi form cho phép. |

## Test

| Loại | Lệnh | Kiểm tra gì |
|---|---|---|
| Unit test | `tools/test.sh EditMode` | Logic: cloud save, khởi tạo, cài/gỡ, dọn file (171 test) |
| Play Mode | `tools/test.sh PlayMode` | Frame, timer, thread, file thật |
| iOS Simulator | `tools/sim-selftest.sh` | Build app mẫu, compile Xcode, chạy trên Simulator, đọc kết quả `[SelfTest]` |

Kết quả Simulator gần nhất (iPhone 17, iOS 26.3, 10 module, không có Facebook): **11/11 PASS**. Gồm khởi tạo, AdMob tải được rewarded, Firebase, GameAnalytics, Remote Config, cloud save, IAP, ATT và chuyển việc về main thread.

## Checklist máy thật

- [ ] Rewarded hiện quảng cáo test và trả `true` khi xem xong.
- [ ] Mua sản phẩm test thì vật phẩm được cấp qua `OnPurchaseGranted`.
- [ ] Save, xoá app, cài lại, Load ra được tiến trình cũ (Android qua GPGS, iOS qua iCloud).
- [ ] Form GDPR hiện ở lần mở đầu khi ở EU (dùng test device của UMP).
- [ ] Popup ATT hiện ở lần mở đầu. Chọn "Ask App Not to Track" thì `Services.Tracking.IsAllowed` là `false`.
- [ ] Push token về được trên máy thật có ký app.
- [ ] Event hiện trong DebugView của Firebase, Events Manager của Facebook và dashboard của GameAnalytics.

## Phát triển package

Project chứa package này cũng là project test.

```bash
tools/apply.sh "iap,admob"        # cài các module (để trống = gỡ hết)
tools/compile.sh Android          # compile cho Android (hoặc iOS)
tools/build.sh android            # android | ios | ios-sim
TARGET=iOS tools/test.sh PlayMode # Play Mode với module bật
```

Thêm module mới: xem [`Runtime/Modules/_Template.md`](Packages/com.studio.unityservice/Runtime/Modules/_Template.md). Mỗi module **bắt buộc** có `[assembly: AlwaysLinkAssembly]` và `[Preserve]` trên hàm đăng ký. Thiếu thì IL2CPP xoá module khỏi bản build trên máy, và test `StrippingTests` sẽ báo.
