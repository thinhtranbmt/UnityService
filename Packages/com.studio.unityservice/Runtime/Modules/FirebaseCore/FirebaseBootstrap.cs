using System;
using System.Threading.Tasks;
using Firebase;

namespace UnityService.Modules
{
    /// <summary>Runs CheckAndFixDependenciesAsync once; every Firebase module waits on it.</summary>
    public static class FirebaseBootstrap
    {
        static Task<bool> _ready;

        public static bool IsReady => _ready != null && _ready.IsCompleted && !_ready.IsFaulted && _ready.Result;

        public static void WhenReady(Action<bool> onDone)
        {
            if (_ready == null)
                _ready = FirebaseApp.CheckAndFixDependenciesAsync()
                    .ContinueWith(t => !t.IsFaulted && !t.IsCanceled && t.Result == DependencyStatus.Available);
            _ready.ContinueWith(t =>
            {
                bool ok = !t.IsFaulted && t.Result;
                MainThread.Post(() => onDone(ok));
            });
        }
    }
}
