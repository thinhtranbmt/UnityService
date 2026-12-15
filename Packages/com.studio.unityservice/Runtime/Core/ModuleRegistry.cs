using System;
using System.Collections.Generic;

namespace UnityService
{
    /// <summary>Modules register factories here from [RuntimeInitializeOnLoadMethod(SubsystemRegistration)].</summary>
    public static class ModuleRegistry
    {
        internal static Func<IAdsService> Ads;
        internal static Func<IIapService> Iap;
        internal static Func<IRemoteConfigService> RemoteConfig;
        internal static Func<IPushService> Push;
        internal static Func<ICrashService> Crash;
        internal static Func<ICloudProvider> CloudProvider;
        internal static Func<IConsentService> Consent;
        internal static readonly List<Func<IAnalyticsSink>> AnalyticsSinks = new List<Func<IAnalyticsSink>>();

        public static void RegisterAds(Func<IAdsService> f) => Ads = f;
        public static void RegisterIap(Func<IIapService> f) => Iap = f;
        public static void RegisterRemoteConfig(Func<IRemoteConfigService> f) => RemoteConfig = f;
        public static void RegisterPush(Func<IPushService> f) => Push = f;
        public static void RegisterCrash(Func<ICrashService> f) => Crash = f;
        public static void RegisterCloudProvider(Func<ICloudProvider> f) => CloudProvider = f;
        public static void RegisterConsent(Func<IConsentService> f) => Consent = f;
        public static void RegisterAnalyticsSink(Func<IAnalyticsSink> f) { if (f != null) AnalyticsSinks.Add(f); }

        internal static void ResetForTests()
        {
            Ads = null; Iap = null; RemoteConfig = null; Push = null; Crash = null;
            CloudProvider = null; Consent = null; AnalyticsSinks.Clear();
        }
    }
}
