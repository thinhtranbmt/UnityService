using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using UnityEngine.Purchasing.Security;
#endif

namespace UnityService.Modules
{
    /// <summary>
    /// Unity IAP v5 (StoreController API). Requires com.unity.purchasing >= 5.0 (see asmdef versionDefines).
    /// Items are granted through OnPurchaseGranted for every pending order — including ones that finish
    /// after an app restart or a restore — and the order is confirmed only after granting.
    /// </summary>
    internal sealed class UnityIapService : IIapService
    {
        readonly bool _validate;
        StoreController _store;
        object _validator; // CrossPlatformValidator exists only in Android/iOS player builds
        Action<bool> _initDone;
        readonly PendingCallbacks _pendingBuys = new PendingCallbacks();
        readonly List<Action<bool>> _pendingRestores = new List<Action<bool>>();
        readonly HashSet<string> _owned = new HashSet<string>();
        readonly Dictionary<string, IapProductType> _types = new Dictionary<string, IapProductType>();

        public event Action<string> OnPurchaseGranted;

        public UnityIapService(bool validateReceipts) { _validate = validateReceipts; }

        public async void Initialize(IReadOnlyList<IapProduct> products, Action<bool> onDone)
        {
            _initDone = onDone;
            foreach (var p in products ?? new List<IapProduct>()) if (!string.IsNullOrEmpty(p.id)) _types[p.id] = p.type;
            if (_validate) _validator = CreateValidator();

            _store = UnityIAPServices.StoreController();
            _store.OnPurchasePending += OnPending;
            _store.OnPurchaseConfirmed += OnConfirmed;
            _store.OnPurchaseFailed += OnFailed;
            _store.OnPurchasesFetched += OnFetched;
            _store.OnPurchasesFetchFailed += _ => FinishRestores(false);
            _store.OnProductsFetched += _ => { _store.FetchPurchases(); FinishInit(true); };
            _store.OnProductsFetchFailed += _ => FinishInit(false);
            _store.ProcessPendingOrdersOnPurchasesFetched(true);

            try
            {
                await _store.Connect();
                var defs = _types.Select(kv => new ProductDefinition(kv.Key, kv.Key, ToUnity(kv.Value))).ToList();
                if (defs.Count == 0) { FinishInit(true); return; }
                _store.FetchProducts(defs);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UnityService] IAP connect failed: " + e.Message);
                FinishInit(false);
            }
        }

        void FinishInit(bool ok)
        {
            var cb = _initDone; _initDone = null;
            cb?.Invoke(ok);
        }

        public void Buy(string productId, Action<bool> onDone)
        {
            var product = _store?.GetProductById(productId);
            if (product == null || !product.availableToPurchase) { onDone?.Invoke(false); return; }
            _pendingBuys.Add(productId, onDone);
            _store.PurchaseProduct(product);
        }

        public void RestorePurchases(Action<bool> onDone)
        {
            if (_store == null) { onDone?.Invoke(false); return; }
            if (Application.platform == RuntimePlatform.IPhonePlayer)
                _store.RestoreTransactions((ok, _) => MainThread.Post(() => onDone?.Invoke(ok)));
            else
            {
                // Google Play restores through fetched purchases: report once the fetch has finished.
                if (onDone != null) _pendingRestores.Add(onDone);
                _store.FetchPurchases();
            }
        }

        public bool IsOwned(string productId) => _owned.Contains(productId);

        void OnPending(PendingOrder order)
        {
            bool valid = IsValid(order.Info?.Receipt);
            foreach (var item in order.CartOrdered.Items())
            {
                var id = item.Product.definition.id;
                if (valid)
                {
                    if (_types.TryGetValue(id, out var t) && t != IapProductType.Consumable) _owned.Add(id);
                    try { OnPurchaseGranted?.Invoke(id); } catch (Exception e) { Debug.LogException(e); }
                }
                CompleteBuy(id, valid);
            }
            // Grants are persisted by Services before this point. A receipt that fails validation is NOT confirmed:
            // the order stays pending (Google refunds unacknowledged purchases), so a misconfigured validator never
            // consumes a real payment without granting it.
            if (valid) _store.ConfirmPurchase(order);
        }

        void OnConfirmed(Order order)
        {
            foreach (var item in order.CartOrdered.Items())
            {
                var id = item.Product.definition.id;
                if (_types.TryGetValue(id, out var t) && t != IapProductType.Consumable) _owned.Add(id);
            }
        }

        void OnFailed(FailedOrder order)
        {
            foreach (var item in order.CartOrdered.Items()) CompleteBuy(item.Product.definition.id, false);
        }

        void OnFetched(Orders orders)
        {
            foreach (var o in orders.ConfirmedOrders) OnConfirmed(o);
            FinishRestores(true);
        }

        void FinishRestores(bool ok)
        {
            var cbs = _pendingRestores.ToArray();
            _pendingRestores.Clear();
            foreach (var cb in cbs) MainThread.Post(() => cb(ok));
        }

        void CompleteBuy(string id, bool ok) => _pendingBuys.Complete(id, ok);

        bool IsValid(string receipt)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (!(_validator is CrossPlatformValidator v)) return true;
            try { v.Validate(receipt); return true; }
            catch (Exception e) { Debug.LogWarning("[UnityService] invalid receipt: " + e.Message); return false; }
#else
            return true;
#endif
        }

        static ProductType ToUnity(IapProductType t) =>
            t == IapProductType.Consumable ? ProductType.Consumable
            : t == IapProductType.Subscription ? ProductType.Subscription
            : ProductType.NonConsumable;

        /// <summary>Uses the obfuscated GooglePlayTangle / AppleTangle classes (Services > In-App Purchasing > Receipt Validation Obfuscator).</summary>
        static object CreateValidator()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            byte[] Data(string typeName)
            {
                var t = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("UnityEngine.Purchasing.Security." + typeName, false)).FirstOrDefault(x => x != null);
                return t?.GetMethod("Data")?.Invoke(null, null) as byte[];
            }
            var google = Data("GooglePlayTangle");
            var apple = Data("AppleTangle");
            if (google == null && apple == null)
            {
                Debug.LogWarning("[UnityService] receipt validation is on but no tangle classes found — run the Receipt Validation Obfuscator. Validation skipped.");
                return null;
            }
            try { return new CrossPlatformValidator(google, apple, Application.identifier, Application.identifier); }
            catch (Exception e) { Debug.LogWarning("[UnityService] validator: " + e.Message); return null; }
#else
            return null;
#endif
        }
    }
}
