using System;
using System.Collections.Generic;
using Firebase.Messaging;
using UnityEngine;

namespace UnityService.Modules
{
    internal sealed class PushService : IPushService
    {
        public event Action<string> OnTokenReceived;
        public event Action<IReadOnlyDictionary<string, string>> OnMessage;

        public void Initialize(Action<bool> onDone) => FirebaseBootstrap.WhenReady(ok =>
        {
            if (!ok) { onDone(false); return; }
            FirebaseMessaging.TokenReceived += (_, e) => MainThread.Post(() => OnTokenReceived?.Invoke(e.Token));
            FirebaseMessaging.MessageReceived += (_, e) =>
            {
                var data = new Dictionary<string, string>(e.Message?.Data ?? new Dictionary<string, string>());
                MainThread.Post(() => OnMessage?.Invoke(data));
            };
            FirebaseMessaging.RequestPermissionAsync(); // iOS prompt; Android 13+ POST_NOTIFICATIONS
            onDone(true);
        });

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => ModuleRegistry.RegisterPush(() => new PushService());
    }
}
