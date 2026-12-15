using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityService
{
    /// <summary>Single entry point for every service. Modules that are off (or not ready yet) are no-ops that still call back.</summary>
    public static partial class Services
    {
        static IAdsService _ads;
        static IIapService _iap;
        static IRemoteConfigService _rc;
        static IPushService _push;
        static ICrashService _crash;
        static List<IAnalyticsSink> _sinks = new List<IAnalyticsSink>();
        static AnalyticsHub _analytics = new AnalyticsHub();
        static bool _initStarted;
        static readonly List<Action> _pendingReady = new List<Action>();

        public static IAdsService Ads => IsInitialized && _ads != null ? _ads : NullAds.Instance;
        public static IIapService Iap => IsInitialized && _iap != null ? _iap : NullIap.Instance;
        public static IRemoteConfigService RemoteConfig => IsInitialized && _rc != null ? _rc : NullRemoteConfig.Instance;
        public static IPushService Push => IsInitialized && _push != null ? _push : NullPush.Instance;

        public static AnalyticsHub Analytics => _analytics;

        public static bool IsInitialized { get; private set; }
        public static event Action OnInitialized;

        internal static UnityServiceSettings Settings { get; set; }
        public static IScheduler Scheduler { get; internal set; } = UnityScheduler.Instance;
        const float ServiceTimeoutSeconds = 10f;
        const float ConsentTimeoutSeconds = 30f;

        /// <summary>Last consent answer (all false until asked).</summary>
        public static ConsentResult Consent { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInitialize()
        {
            if (UnityServiceSettings.Load().autoInitialize) Initialize();
        }

        /// <summary>Idempotent. onReady fires once every enabled service has finished initializing.</summary>
        public static void Initialize(Action onReady = null)
        {
            if (IsInitialized) { onReady?.Invoke(); return; }
            if (onReady != null) _pendingReady.Add(onReady);
            if (_initStarted) return;
            _initStarted = true;
            if (Settings == null) Settings = UnityServiceSettings.Load();
            MainThread.EnsureRunner();

            _ads = ModuleRegistry.Ads?.Invoke();
            _iap = ModuleRegistry.Iap?.Invoke();
            _rc = ModuleRegistry.RemoteConfig?.Invoke();
            _push = ModuleRegistry.Push?.Invoke();
            _crash = ModuleRegistry.Crash?.Invoke();
            _sinks = new List<IAnalyticsSink>();
            foreach (var f in ModuleRegistry.AnalyticsSinks) { var s = f(); if (s != null) _sinks.Add(s); }

            bool consentRequired = Settings.IsEnabled("admob") || Settings.IsEnabled("fb");
            if (!consentRequired) { InitServices(); return; }

            var consent = ModuleRegistry.Consent?.Invoke() ?? new DefaultConsentService();
            bool answered = false;
            void OnConsent(ConsentResult c)
            {
                if (answered) return;
                answered = true;
                Consent = c;
                InitServices();
            }
            Scheduler?.After(ConsentTimeoutSeconds, () => OnConsent(new ConsentResult())); // no answer → non-personalized
            try { consent.Request(c => MainThread.Post(() => OnConsent(c))); }
            catch (Exception e) { Debug.LogException(e); OnConsent(new ConsentResult()); }
        }

        static void InitServices()
        {
            foreach (var sink in _sinks)
            {
                try { sink.SetConsent(Consent); } catch (Exception e) { Debug.LogException(e); }
            }
            var steps = new List<Action<Action<bool>>>();
            if (_crash != null) steps.Add(_crash.Initialize);
            foreach (var sink in _sinks) steps.Add(sink.Initialize);
            if (_rc != null) steps.Add(_rc.Initialize);
            if (_push != null) steps.Add(_push.Initialize);
            if (_iap != null) steps.Add(cb => _iap.Initialize(Settings.iapProducts, cb));
            if (_ads != null) steps.Add(_ads.Initialize);
            RunAll(steps, Finish);
        }

        static void RunAll(List<Action<Action<bool>>> steps, Action done)
        {
            int remaining = steps.Count;
            if (remaining == 0) { done(); return; }
            foreach (var step in steps)
            {
                bool called = false;
                void Callback(bool ok)
                {
                    if (called) return;
                    called = true;
                    if (--remaining == 0) done();
                }
                Scheduler?.After(ServiceTimeoutSeconds, () => Callback(false));
                try { step(Callback); }
                catch (Exception e) { Debug.LogException(e); Callback(false); }
            }
        }

        static void Finish()
        {
            IsInitialized = true;
            _analytics.Attach(_sinks);
            var ready = _pendingReady.ToArray();
            _pendingReady.Clear();
            foreach (var r in ready) r();
            OnInitialized?.Invoke();
        }

        internal static void ResetForTests()
        {
            _ads = null; _iap = null; _rc = null; _push = null; _crash = null;
            _sinks = new List<IAnalyticsSink>(); _analytics = new AnalyticsHub();
            ResetCloudSaveForTests();
            _initStarted = false; IsInitialized = false; OnInitialized = null;
            _pendingReady.Clear(); Settings = null; Scheduler = UnityScheduler.Instance; Consent = default;
        }
    }
}
