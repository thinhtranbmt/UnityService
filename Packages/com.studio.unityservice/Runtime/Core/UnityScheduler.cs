using System;
using System.Collections;
using UnityEngine;

namespace UnityService
{
    /// <summary>Real-time delays on the hidden runner. Outside play mode there is no runner, so no timer fires.</summary>
    internal sealed class UnityScheduler : IScheduler
    {
        public static readonly UnityScheduler Instance = new UnityScheduler();

        public void After(float seconds, Action action)
        {
            var runner = MainThread.RunnerInstance;
            if (runner == null) return; // edit mode: no timers
            runner.StartCoroutine(Delay(seconds, action));
        }

        static IEnumerator Delay(float s, Action a)
        {
            yield return new WaitForSecondsRealtime(s);
            try { a(); } catch (Exception e) { Debug.LogException(e); }
        }
    }
}
