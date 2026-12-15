using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityService
{
    /// <summary>Sends every event to all enabled analytics SDKs (Firebase, Facebook, GameAnalytics).</summary>
    public sealed class AnalyticsHub
    {
        const int MaxBuffered = 100;
        readonly List<IAnalyticsSink> _sinks = new List<IAnalyticsSink>();
        readonly List<(string name, Dictionary<string, object> p)> _buffer = new List<(string, Dictionary<string, object>)>();
        bool _attached;

        public IReadOnlyList<string> ActiveSinkIds => _sinks.ConvertAll(s => s.Id);

        /// <summary>Events logged before Services.Initialize finishes are buffered (up to 100) and sent afterwards.</summary>
        public void LogEvent(string name, Dictionary<string, object> parameters = null)
        {
            var normalized = new Dictionary<string, object>();
            if (parameters != null)
                foreach (var kv in parameters)
                    if (kv.Key != null) normalized[kv.Key] = EventNames.NormalizeValue(kv.Value);

            if (!_attached)
            {
                if (_buffer.Count < MaxBuffered) _buffer.Add((name, normalized));
                return;
            }
            Dispatch(name, normalized);
        }

        internal void Attach(IEnumerable<IAnalyticsSink> sinks)
        {
            _sinks.Clear();
            foreach (var s in sinks) if (s != null) _sinks.Add(s);
            _attached = true;
            foreach (var (n, p) in _buffer) Dispatch(n, p);
            _buffer.Clear();
        }

        internal IReadOnlyList<IAnalyticsSink> Sinks => _sinks;

        void Dispatch(string name, Dictionary<string, object> p)
        {
            foreach (var sink in _sinks)
            {
                try { sink.LogEvent(name ?? "", p); }
                catch (Exception e) { Debug.LogError($"[UnityService] analytics sink '{sink.Id}' failed: {e.Message}"); }
            }
        }
    }
}
