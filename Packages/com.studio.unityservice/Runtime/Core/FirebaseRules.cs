using System;
using System.Collections.Generic;

namespace UnityService
{
    /// <summary>Firebase Analytics limits: 40-char names, reserved prefixes/names, 25 params, 100-char string values.</summary>
    public static class FirebaseRules
    {
        public const int MaxName = 40, MaxParams = 25, MaxStringValue = 100;
        static readonly string[] ReservedPrefixes = { "firebase_", "google_", "ga_" };
        static readonly HashSet<string> ReservedEvents = new HashSet<string>
        {
            "ad_activeview", "ad_click", "ad_exposure", "ad_query", "ad_reward", "adunit_exposure", "app_background",
            "app_clear_data", "app_exception", "app_remove", "app_store_refund", "app_store_subscription_cancel",
            "app_store_subscription_convert", "app_store_subscription_renew", "app_uninstall", "app_update", "app_upgrade",
            "dynamic_link_app_open", "dynamic_link_app_update", "dynamic_link_first_open", "error", "first_open",
            "first_visit", "in_app_purchase", "notification_dismiss", "notification_foreground", "notification_open",
            "notification_receive", "os_update", "session_start", "session_start_with_rollout", "user_engagement",
        };

        public static string EventName(string raw) => Safe(raw, ReservedEvents.Contains(EventNames.ToIdentifier(raw, MaxName)));

        public static List<KeyValuePair<string, object>> Params(IReadOnlyDictionary<string, object> p)
        {
            var list = new List<KeyValuePair<string, object>>();
            if (p == null) return list;
            foreach (var kv in p)
            {
                if (list.Count >= MaxParams) break;
                object v = kv.Value;
                if (v is bool b) v = b ? 1L : 0L;
                else if (!(v is long) && !(v is double))
                {
                    var s = v?.ToString() ?? "";
                    v = s.Length > MaxStringValue ? s.Substring(0, MaxStringValue) : s;
                }
                list.Add(new KeyValuePair<string, object>(Safe(kv.Key, false), v));
            }
            return list;
        }

        static string Safe(string raw, bool reservedName)
        {
            var id = EventNames.ToIdentifier(raw, MaxName);
            bool reserved = reservedName;
            foreach (var pre in ReservedPrefixes) if (id.StartsWith(pre, StringComparison.Ordinal)) reserved = true;
            if (!reserved) return id;
            id = "e_" + id;
            return id.Length > MaxName ? id.Substring(0, MaxName).TrimEnd('_') : id;
        }
    }

    /// <summary>Holds actions until an SDK reports ready; runs them in order then. If it fails, drops them.</summary>
    public sealed class ReadyBuffer
    {
        readonly int _max;
        readonly List<Action> _queue = new List<Action>();
        bool? _ready;
        public ReadyBuffer(int max) { _max = max; }
        public int Count => _queue.Count;

        public void Run(Action a)
        {
            if (a == null || _ready == false) return;
            if (_ready == true) { a(); return; }
            if (_queue.Count < _max) _queue.Add(a);
        }

        public void SetReady(bool ok)
        {
            _ready = ok;
            var q = _queue.ToArray();
            _queue.Clear();
            if (!ok) return;
            foreach (var a in q)
            {
                try { a(); } catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
        }
    }

    /// <summary>Callbacks waiting for a result, several per id (e.g. tapping Buy twice).</summary>
    public sealed class PendingCallbacks
    {
        readonly Dictionary<string, List<Action<bool>>> _byId = new Dictionary<string, List<Action<bool>>>();

        public void Add(string id, Action<bool> cb)
        {
            if (cb == null) return;
            if (!_byId.TryGetValue(id ?? "", out var l)) _byId[id ?? ""] = l = new List<Action<bool>>();
            l.Add(cb);
        }

        public void Complete(string id, bool ok)
        {
            if (!_byId.TryGetValue(id ?? "", out var l)) return;
            _byId.Remove(id ?? "");
            foreach (var cb in l)
            {
                try { cb(ok); } catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
        }

        public void CompleteAll(bool ok)
        {
            foreach (var id in new List<string>(_byId.Keys)) Complete(id, ok);
        }
    }
}
