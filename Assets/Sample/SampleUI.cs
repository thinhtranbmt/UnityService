using System.Collections.Generic;
using UnityEngine;
using UnityService;

/// <summary>Demo of every Unity Service API. Modules that are off simply do nothing.</summary>
public class SampleUI : MonoBehaviour
{
    readonly List<string> _log = new List<string>();
    long _progress;
    Vector2 _scroll;

    void Log(string s) { _log.Insert(0, s); if (_log.Count > 30) _log.RemoveAt(30); }

    void Start()
    {
        Services.OnInitialized += () => Log("Services initialized");
        Services.Iap.OnPurchaseGranted += id => Log("Granted: " + id);
        Services.CloudSave.OnNewerCloudSave += json => { Log("Newer cloud save: " + json); Services.CloudSave.AcceptNewerCloudSave(); };
        Services.CloudSave.Load(json => Log("Loaded: " + (json ?? "<none>")));
    }

    void OnGUI()
    {
        GUI.skin.button.fontSize = GUI.skin.label.fontSize = Screen.height / 45;
        var h = GUILayout.Height(Screen.height / 14f);
        GUILayout.BeginArea(new Rect(20, 20, Screen.width - 40, Screen.height - 40));
        if (GUILayout.Button("Show Rewarded", h)) Services.Ads.ShowRewarded(ok => Log("Rewarded: " + ok));
        if (GUILayout.Button("Show Interstitial", h)) Services.Ads.ShowInterstitial(() => Log("Interstitial closed"));
        if (GUILayout.Button("Show Banner", h)) Services.Ads.ShowBanner();
        if (GUILayout.Button("Buy test product", h)) Services.Iap.Buy("test_product", ok => Log("Buy: " + ok));
        if (GUILayout.Button("Log event", h)) Services.Analytics.LogEvent("level_up", new Dictionary<string, object> { { "level", 3 } });
        if (GUILayout.Button("Save (progress + 1)", h)) { _progress++; Services.CloudSave.Save("{\"progress\":" + _progress + "}", _progress); Log("Saved " + _progress); }
        if (GUILayout.Button("Load", h)) Services.CloudSave.Load(json => Log("Loaded: " + (json ?? "<none>")));
        if (GUILayout.Button("ATT: " + Services.Tracking.Status, h)) Services.Tracking.Request(st => Log("ATT: " + st));
        if (GUILayout.Button("RemoteConfig 'welcome'", h)) Log("welcome = " + Services.RemoteConfig.GetString("welcome", "(default)"));
        _scroll = GUILayout.BeginScrollView(_scroll);
        foreach (var l in _log) GUILayout.Label(l);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
