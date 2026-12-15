using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityService
{
    /// <summary>
    /// What Services.Iap returns. Subscriptions live here, so subscribing before Initialize works, and a grant
    /// with no subscriber yet is persisted and delivered to the first subscriber (never lost).
    /// </summary>
    internal sealed class IapFacade : IIapService
    {
        readonly Func<IIapService> _current;
        Action<string> _handlers;

        public IapFacade(Func<IIapService> current) { _current = current; }

        public event Action<string> OnPurchaseGranted
        {
            add { _handlers += value; foreach (var id in PendingGrants.TakeAll()) Deliver(id); }
            remove { _handlers -= value; }
        }

        internal void Dispatch(string productId)
        {
            if (_handlers == null) { PendingGrants.Add(productId); return; }
            Deliver(productId);
        }

        void Deliver(string id)
        {
            try { _handlers?.Invoke(id); } catch (Exception e) { Debug.LogException(e); }
        }

        public void Initialize(IReadOnlyList<IapProduct> products, Action<bool> onDone) => onDone?.Invoke(true);
        public void Buy(string productId, Action<bool> onDone) => _current().Buy(productId, onDone);
        public void RestorePurchases(Action<bool> onDone) => _current().RestorePurchases(onDone);
        public bool IsOwned(string productId) => _current().IsOwned(productId);
    }

    /// <summary>What Services.Push returns. The last token is replayed to late subscribers; messages wait for a subscriber.</summary>
    internal sealed class PushFacade : IPushService
    {
        Action<string> _token;
        Action<IReadOnlyDictionary<string, string>> _message;
        string _lastToken;
        readonly List<IReadOnlyDictionary<string, string>> _queued = new List<IReadOnlyDictionary<string, string>>();

        public void Initialize(Action<bool> onDone) => onDone?.Invoke(true);

        public event Action<string> OnTokenReceived
        {
            add { _token += value; if (_lastToken != null) Safe(() => value(_lastToken)); }
            remove { _token -= value; }
        }

        public event Action<IReadOnlyDictionary<string, string>> OnMessage
        {
            add
            {
                _message += value;
                var q = _queued.ToArray(); _queued.Clear();
                foreach (var m in q) Safe(() => value(m));
            }
            remove { _message -= value; }
        }

        internal void DispatchToken(string t) { _lastToken = t; Safe(() => _token?.Invoke(t)); }

        internal void DispatchMessage(IReadOnlyDictionary<string, string> m)
        {
            if (_message == null) { if (_queued.Count < 50) _queued.Add(m); return; }
            Safe(() => _message(m));
        }

        static void Safe(Action a) { try { a(); } catch (Exception e) { Debug.LogException(e); } }
    }
}
