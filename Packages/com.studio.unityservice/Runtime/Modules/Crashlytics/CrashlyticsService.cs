using System;
using Firebase.Crashlytics;
using UnityEngine;

namespace UnityService.Modules
{
    internal sealed class CrashlyticsService : ICrashService
    {
        public void Initialize(Action<bool> onDone) => FirebaseBootstrap.WhenReady(ok =>
        {
            if (ok) Crashlytics.ReportUncaughtExceptionsAsFatal = true;
            onDone(ok);
        });

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterCrash(() => new CrashlyticsService());
    }
}
