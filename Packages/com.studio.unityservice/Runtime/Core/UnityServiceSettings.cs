using System.Collections.Generic;
using UnityEngine;

namespace UnityService
{
    /// <summary>Lives at Assets/UnityService/Resources/UnityServiceSettings.asset. Edited through Tools > Unity Service.</summary>
    public class UnityServiceSettings : ScriptableObject
    {
        public const string ResourcePath = "UnityServiceSettings";

        public List<string> enabledModules = new List<string>();
        public bool autoInitialize = true;

        [Header("AdMob")]
        public string admobAndroidAppId, admobIosAppId;
        public string admobRewardedAndroid, admobRewardedIos;
        public string admobInterstitialAndroid, admobInterstitialIos;
        public string admobBannerAndroid, admobBannerIos;

        [Header("Facebook")]
        public string fbAppId, fbClientToken;

        [Header("GameAnalytics")]
        public string gaGameKeyAndroid, gaSecretAndroid, gaGameKeyIos, gaSecretIos;

        [Header("IAP")]
        public List<IapProduct> iapProducts = new List<IapProduct>();
        public bool iapValidateReceipts = false;

        [Header("Cloud Save")]
        public float cloudLoadTimeoutSeconds = 5f;
        public bool askOnCloudConflict = false;

        [Header("iOS")]
        public bool attRequestOnStart = true;
        /// <summary>Development builds only: pretend the device is in / outside the EEA to test the GDPR form.</summary>
        public UmpDebugGeography umpDebugGeography = UmpDebugGeography.Off;
        /// <summary>Real test devices need their hashed ID (printed by UMP in the device log); simulators need none.</summary>
        public List<string> umpTestDeviceIds = new List<string>();
        public string attUsageDescription = "This identifier will be used to deliver personalized ads to you.";

        public bool IsEnabled(string moduleId) => enabledModules != null && enabledModules.Contains(moduleId);

        public static UnityServiceSettings Load()
        {
            var s = Resources.Load<UnityServiceSettings>(ResourcePath);
            return s != null ? s : CreateInstance<UnityServiceSettings>();
        }
    }

    public enum UmpDebugGeography { Off, EEA, NotEEA }
}
