using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityService;

/// <summary>
/// Sample app only: in development player builds, checks every service on the device/simulator at launch and
/// prints "[SelfTest] PASS|FAIL|INFO ..." lines, then "[SelfTest] DONE pass=N fail=M". Read them from the device log.
/// </summary>
public class SelfTest : MonoBehaviour
{
    int _pass, _fail;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Application.isEditor || !Debug.isDebugBuild) return;
        var go = new GameObject("[SelfTest]");
        DontDestroyOnLoad(go);
        go.AddComponent<SelfTest>();
    }

    void Check(bool ok, string name, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        Debug.Log($"[SelfTest] {(ok ? "PASS" : "FAIL")} {name} {detail}");
    }

    static void Info(string name, string detail) => Debug.Log($"[SelfTest] INFO {name} {detail}");

    static IEnumerator Wait(Func<bool> cond, float seconds)
    {
        var end = Time.realtimeSinceStartup + seconds;
        while (!cond() && Time.realtimeSinceStartup < end) yield return null;
    }

    IEnumerator Start()
    {
        Debug.Log($"[SelfTest] START {Application.platform} {SystemInfo.operatingSystem}");
        var t0 = Time.realtimeSinceStartup;

        var reg = typeof(ModuleRegistry);
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        Info("registry", $"ads={reg.GetField("Ads", flags)?.GetValue(null) != null} rc={reg.GetField("RemoteConfig", flags)?.GetValue(null) != null} " +
            $"sinks={(reg.GetField("AnalyticsSinks", flags)?.GetValue(null) as System.Collections.ICollection)?.Count}");

        // ATT: the native plugin answers (prompt may be on screen, so NotDetermined is expected).
        Check(Services.Tracking.Status != TrackingStatus.NotSupported, "att.native", "status=" + Services.Tracking.Status);

        // Init: consent (UMP + ATT prompt, 30 s timeout if nobody taps) then every module.
        yield return Wait(() => Services.IsInitialized, 60f);
        Check(Services.IsInitialized, "init", $"after {Time.realtimeSinceStartup - t0:0.0}s");
        Info("consent", $"personalizedAds={Services.Consent.PersonalizedAds} tracking={Services.Consent.TrackingAuthorized}");

        // Modules really active (not the null fallbacks).
        Check(!Services.Ads.GetType().Name.StartsWith("Null"), "ads.active", Services.Ads.GetType().Name);
        Check(!Services.RemoteConfig.GetType().Name.StartsWith("Null"), "remoteconfig.active", Services.RemoteConfig.GetType().Name);
        var sinks = string.Join(",", Services.Analytics.ActiveSinkIds);
        var st = UnityServiceSettings.Load();
        int expected = (st.IsEnabled("fa") ? 1 : 0) + (st.IsEnabled("fb") ? 1 : 0) + (st.IsEnabled("ga") ? 1 : 0);
        Check(Services.Analytics.ActiveSinkIds.Count == expected, "analytics.sinks", sinks + " expected=" + expected);

        // Main thread marshalling from a worker thread.
        int main = Thread.CurrentThread.ManagedThreadId, ranOn = -1;
        Task.Run(() => MainThread.Post(() => ranOn = Thread.CurrentThread.ManagedThreadId));
        yield return Wait(() => ranOn != -1, 3f);
        Check(ranOn == main, "mainthread.post");

        // Analytics + Remote Config must never throw.
        Exception err = null;
        try
        {
            Services.Analytics.LogEvent("selftest_event", new Dictionary<string, object> { { "level", 3 }, { "name", "x" }, { "ok", true } });
            Services.RemoteConfig.GetString("missing_key", "def");
        }
        catch (Exception e) { err = e; }
        Check(err == null, "analytics.remoteconfig.nothrow", err?.Message ?? "");
        Check(Services.RemoteConfig.GetString("missing_key", "def") == "def", "remoteconfig.default");

        // Cloud save: local round trip (iCloud is unavailable on an unsigned simulator → local only, within timeout).
        var stamp = DateTime.UtcNow.Ticks;
        Services.CloudSave.Save("{\"stamp\":" + stamp + "}", 1);
        string loaded = null; bool got = false;
        Services.CloudSave.Load(j => { loaded = j; got = true; });
        yield return Wait(() => got, 10f);
        Check(got && loaded != null && loaded.Contains(stamp.ToString()), "cloudsave.roundtrip", loaded ?? "<null>");

        // IAP: on a simulator without a StoreKit config the purchase fails — it must call back, not hang.
        bool? bought = null;
        Services.Iap.Buy("test_product", ok => bought = ok);
        yield return Wait(() => bought.HasValue, 20f);
        Check(bought.HasValue, "iap.buy.callsback", "result=" + bought);

        // Ads: Google test rewarded ad loads over the network.
        yield return Wait(() => Services.Ads.IsRewardedReady, 45f);
        Check(Services.Ads.IsRewardedReady, "ads.rewarded.loaded");

        // Push token (simulator usually has no APNs token): informational.
        string token = null;
        Services.Push.OnTokenReceived += tk => token = tk;
        yield return Wait(() => token != null, 5f);
        Info("push.token", token == null ? "<none>" : token.Substring(0, Math.Min(12, token.Length)) + "...");

        Info("att.final", Services.Tracking.Status.ToString());
        Debug.Log($"[SelfTest] DONE pass={_pass} fail={_fail} in {Time.realtimeSinceStartup - t0:0.0}s");

        // Ads need the GDPR form answered (a person must tap it): keep watching and report when it happens.
        if (!Services.Ads.IsRewardedReady)
        {
            yield return Wait(() => Services.Ads.IsRewardedReady, 600f);
            Debug.Log($"[SelfTest] LATE {(Services.Ads.IsRewardedReady ? "PASS" : "FAIL")} ads.rewarded.loaded after {Time.realtimeSinceStartup - t0:0.0}s " +
                      $"consent personalizedAds={Services.Consent.PersonalizedAds}");
        }
    }
}
