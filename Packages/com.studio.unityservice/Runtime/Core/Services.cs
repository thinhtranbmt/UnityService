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
        static IapFacade _iapFacade = new IapFacade(() => IsInitialized && _iap != null ? _iap : NullIap.Instance);
        static PushFacade _pushFacade = new PushFacade();

        /// <summary>Subscribe to OnPurchaseGranted any time (even before Initialize); grants are never dropped.</summary>
        public static IIapService Iap => _iapFacade;
        public static IRemoteConfigService RemoteConfig => IsInitialized && _rc != null ? _rc : NullRemoteConfig.Instance;
        /// <summary>Subscribe any time; the last token is replayed and messages wait for a subscriber.</summary>
        public static IPushService Push => _pushFacade;

        public static AnalyticsHub Analytics => _analytics;

        public static TrackingService Tracking { get; private set; } = new TrackingService();

        public static bool IsInitialized { get; private set; }
        public static event Action OnInitialized;

        internal static UnityServiceSettings Settings { get; set; }
        public static IScheduler Scheduler { get; internal set; } = UnityScheduler.Instance;
        const float ServiceTimeoutSeconds = 10f;
        const float ConsentTimeoutSeconds = 30f;

        /// <summary>Last consent answer (all false until asked).</summary>
        public static ConsentResult Consent { get; private set; }

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInitialize()
        {
            if (UnityServiceSettings.Load().autoInitialize) Initialize();
        }

        /// <summary>Idempotent. onReady fires once every enabled service has finished initializing.</summary>
        public static void Initialize(Action onReady = null)
        {
            if (IsInitialized)
            {
                try { onReady?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                return;
            }
            if (onReady != null) _pendingReady.Add(onReady);
            if (_initStarted) return;
            _initStarted = true;
            if (Settings == null) Settings = UnityServiceSettings.Load();
            MainThread.EnsureRunner();

            _ads = Create(ModuleRegistry.Ads);
            _iap = Create(ModuleRegistry.Iap);
            _rc = Create(ModuleRegistry.RemoteConfig);
            _push = Create(ModuleRegistry.Push);
            _crash = Create(ModuleRegistry.Crash);
            _sinks = new List<IAnalyticsSink>();
            foreach (var f in ModuleRegistry.AnalyticsSinks) { var s = Create(f); if (s != null) _sinks.Add(s); }
            if (_iap != null) _iap.OnPurchaseGranted += _iapFacade.Dispatch;
            if (_push != null)
            {
                _push.OnTokenReceived += _pushFacade.DispatchToken;
                _push.OnMessage += _pushFacade.DispatchMessage;
            }

            bool consentRequired = Settings.IsEnabled("admob") || Settings.IsEnabled("fb") || Settings.IsEnabled("att") || _consentProvider != null;
            if (!consentRequired) { InitServices(); return; }

            var consent = _consentProvider ?? Create(ModuleRegistry.Consent) ?? new DefaultConsentService();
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

        static T Create<T>(Func<T> factory) where T : class
        {
            if (factory == null) return null;
            try { return factory(); }
            catch (Exception e) { Debug.LogException(e); return null; } // a broken module stays off; the rest still start
        }

        /// <summary>SDKs may call back on any thread: the count is locked and done() is posted to the main thread.</summary>
        internal static void RunAll(List<Action<Action<bool>>> steps, Action done)
        {
            int remaining = steps.Count;
            if (remaining == 0) { done(); return; }
            var gate = new object();
            foreach (var step in steps)
            {
                bool called = false;
                void Callback(bool ok)
                {
                    bool last;
                    lock (gate)
                    {
                        if (called) return;
                        called = true;
                        last = --remaining == 0;
                    }
                    if (last) MainThread.Post(done);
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
            foreach (var r in ready)
            {
                try { r(); } catch (Exception e) { Debug.LogException(e); }
            }
            try { OnInitialized?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        static IConsentService _consentProvider;

        /// <summary>
        /// Use your own GDPR/consent dialog instead of the built-in one (AdMob UMP, or ATT only).
        /// Needed for Facebook-only games that must ask EU players on Android. Call before Initialize.
        /// </summary>
        public static void SetConsentProvider(IConsentService provider) => _consentProvider = provider;

        /// <summary>Enter Play Mode without domain reload keeps statics: start every Play session clean.</summary>
        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetOnPlay()
        {
            ResetForTests();
            MainThread.ClearQueue();
        }

        internal static void ResetForTests()
        {
            _ads = null; _iap = null; _rc = null; _push = null; _crash = null;
            _sinks = new List<IAnalyticsSink>(); _analytics = new AnalyticsHub();
            ResetCloudSaveForTests();
            _iapFacade = new IapFacade(() => IsInitialized && _iap != null ? _iap : NullIap.Instance);
            _pushFacade = new PushFacade();
            _initStarted = false; IsInitialized = false; OnInitialized = null;
            _pendingReady.Clear(); Settings = null; Scheduler = UnityScheduler.Instance; Consent = default; _consentProvider = null; Tracking = new TrackingService();
        }
    }
}
