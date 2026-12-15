using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace UnityService
{
    /// <summary>Marshals SDK callbacks (often on background threads) back to Unity's main thread.</summary>
    public static class MainThread
    {
        static readonly Queue<Action> Queue = new Queue<Action>();
        static int _mainThreadId = -1;
        static Runner _runner;

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Capture() => _mainThreadId = Thread.CurrentThread.ManagedThreadId;

        static bool IsMain => _mainThreadId == -1 || Thread.CurrentThread.ManagedThreadId == _mainThreadId;

        public static void Post(Action a)
        {
            if (a == null) return;
            if (IsMain) { SafeInvoke(a); return; }
            lock (Queue) Queue.Enqueue(a);
        }

        internal static void ClearQueue() { lock (Queue) Queue.Clear(); }

        internal static void EnsureRunner()
        {
            if (_runner != null || !Application.isPlaying) return;
            var go = new GameObject("[UnityService]") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        internal static Runner RunnerInstance { get { EnsureRunner(); return _runner; } }

        static void SafeInvoke(Action a)
        {
            try { a(); } catch (Exception e) { Debug.LogException(e); }
        }

        internal sealed class Runner : MonoBehaviour
        {
            void Update()
            {
                while (true)
                {
                    Action a;
                    lock (Queue) { if (Queue.Count == 0) break; a = Queue.Dequeue(); }
                    SafeInvoke(a);
                }
            }
        }
    }
}
