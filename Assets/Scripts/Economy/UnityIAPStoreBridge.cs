using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_IAP_ENABLED
using UnityEngine.Purchasing;
#endif

namespace DreamDungeon
{
    /// <summary>
    /// Production Unity IAP v5 (com.unity.purchasing 5.5.1) bridge for DREAM DUNGEON.
    /// Connects Google Play Store orders to CrystalTransactionManager for server-side verification,
    /// duplicate transaction prevention, and explicit ConfirmPurchase after Cloud Save persistence.
    /// Never allows the client to specify arbitrary Crystal amounts and never logs raw receipts.
    /// </summary>
    public sealed class UnityIAPStoreBridge : MonoBehaviour
    {
        public static UnityIAPStoreBridge Instance { get; private set; }

#if UNITY_IAP_ENABLED
        private StoreController storeController;
        private bool isInitialized;
        private bool isInitializing;
        private TaskCompletionSource<PurchaseTransactionResult> activePurchaseTcs;
        private string activePurchaseProductId = string.Empty;
#endif

        public bool IsStoreReady
        {
            get
            {
#if UNITY_IAP_ENABLED
                return isInitialized && storeController != null;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (transform.parent == null && gameObject.GetComponents<Component>().Length <= 2)
                    Destroy(gameObject);
                else
                    Destroy(this);
                return;
            }
            Instance = this;
            if (transform.parent == null && gameObject.GetComponents<Component>().Length <= 2)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
#if UNITY_IAP_ENABLED
            UnsubscribeStoreCallbacks();
#endif
            if (Instance == this) Instance = null;
        }

        public async Task<bool> InitializeStoreAsync()
        {
#if UNITY_IAP_ENABLED
            if (isInitialized && storeController != null) return true;
            if (isInitializing) return false;

            isInitializing = true;
            try
            {
                storeController = UnityIAPServices.StoreController();
                SubscribeStoreCallbacks();

                await storeController.Connect();

                var definitions = new List<ProductDefinition>();
                for (int i = 0; i < CrystalTransactionManager.Catalog.Length; i++)
                {
                    var prod = CrystalTransactionManager.Catalog[i];
                    definitions.Add(new ProductDefinition(prod.productId, ProductType.Consumable));
                }

                storeController.FetchProducts(definitions);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnityIAPStoreBridge] Store initialization failed: {ex.Message}");
                return false;
            }
            finally
            {
                isInitializing = false;
            }
#else
            await Task.Yield();
            return false;
#endif
        }

        public async Task<PurchaseTransactionResult> InitiatePurchaseAsync(string productId)
        {
            if (AuthenticationManager.Instance == null || !AuthenticationManager.Instance.IsSignedIn)
            {
                return new PurchaseTransactionResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.AuthenticationFailed,
                    Message = "Please sign in before purchasing Crystals."
                };
            }

            CrystalProductDefinition catalogProd = CrystalTransactionManager.FindProduct(productId);
            if (catalogProd == null)
            {
                return new PurchaseTransactionResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.InvalidProduct,
                    Message = $"Unknown product ID: '{productId}'."
                };
            }

#if UNITY_IAP_ENABLED
            if (!IsStoreReady)
            {
                bool initOk = await InitializeStoreAsync();
                if (!initOk || storeController == null)
                {
                    return new PurchaseTransactionResult
                    {
                        Success = false,
                        ErrorCode = AuthErrorCode.PurchaseFailed,
                        Message = "Google Play Store is not ready. Please check your connection and try again."
                    };
                }
            }

            if (activePurchaseTcs != null && !activePurchaseTcs.Task.IsCompleted)
            {
                return new PurchaseTransactionResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.PurchasePending,
                    Message = "Another purchase is already in progress."
                };
            }

            activePurchaseProductId = catalogProd.productId;
            activePurchaseTcs = new TaskCompletionSource<PurchaseTransactionResult>();

            try
            {
                storeController.PurchaseProduct(catalogProd.productId);
                return await activePurchaseTcs.Task;
            }
            catch (Exception ex)
            {
                activePurchaseTcs = null;
                activePurchaseProductId = string.Empty;
                return new PurchaseTransactionResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.PurchaseFailed,
                    Message = $"Failed to initiate store purchase: {ex.Message}"
                };
            }
#else
            await Task.Yield();
            return new PurchaseTransactionResult
            {
                Success = false,
                ErrorCode = AuthErrorCode.PurchaseFailed,
                Message = "Unity IAP is not enabled in Scripting Define Symbols."
            };
#endif
        }

#if UNITY_IAP_ENABLED
        private void SubscribeStoreCallbacks()
        {
            if (storeController == null) return;
            storeController.OnProductsFetched += HandleProductsFetched;
            storeController.OnProductsFetchFailed += HandleProductsFetchFailed;
            storeController.OnPurchasePending += HandlePurchasePending;
            storeController.OnPurchaseFailed += HandlePurchaseFailed;
            storeController.OnPurchaseDeferred += HandlePurchaseDeferred;
        }

        private void UnsubscribeStoreCallbacks()
        {
            if (storeController == null) return;
            storeController.OnProductsFetched -= HandleProductsFetched;
            storeController.OnProductsFetchFailed -= HandleProductsFetchFailed;
            storeController.OnPurchasePending -= HandlePurchasePending;
            storeController.OnPurchaseFailed -= HandlePurchaseFailed;
            storeController.OnPurchaseDeferred -= HandlePurchaseDeferred;
        }

        private void HandleProductsFetched(List<Product> products)
        {
            isInitialized = true;
            storeController?.FetchPurchases();
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            Debug.LogWarning($"[UnityIAPStoreBridge] FetchProducts failed: {failure?.FailureReason}");
        }

        private async void HandlePurchasePending(PendingOrder pendingOrder)
        {
            if (pendingOrder == null) return;

            string productId = ExtractProductId(pendingOrder);
            string transactionId = pendingOrder.Info?.TransactionID ?? string.Empty;
            string receipt = pendingOrder.Info?.Receipt ?? string.Empty;

            if (CrystalTransactionManager.Instance == null)
            {
                CompleteActivePurchase(new PurchaseTransactionResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.PurchaseFailed,
                    Message = "CrystalTransactionManager unavailable."
                });
                return;
            }

            // Never log receipt or credentials; pass directly to server-validated transaction pipeline
            PurchaseTransactionResult result = await CrystalTransactionManager.Instance.ProcessGooglePlayPurchaseAsync(
                productId,
                transactionId,
                receipt,
                "GooglePlay");

            if (result.ShouldConfirmWithStore && storeController != null)
            {
                storeController.ConfirmPurchase(pendingOrder);
            }

            CompleteActivePurchase(result);
        }

        private void HandlePurchaseFailed(FailedOrder failedOrder)
        {
            string reason = failedOrder != null ? failedOrder.FailureReason.ToString() : "Unknown";
            CompleteActivePurchase(new PurchaseTransactionResult
            {
                Success = false,
                ErrorCode = AuthErrorCode.PurchaseFailed,
                Message = $"Purchase failed ({reason})."
            });
        }

        private void HandlePurchaseDeferred(DeferredOrder deferredOrder)
        {
            CompleteActivePurchase(new PurchaseTransactionResult
            {
                Success = false,
                ErrorCode = AuthErrorCode.PurchasePending,
                Message = "Purchase is pending approval by Google Play. Crystals will be credited once approved."
            });
        }

        private void CompleteActivePurchase(PurchaseTransactionResult result)
        {
            if (activePurchaseTcs != null && !activePurchaseTcs.Task.IsCompleted)
            {
                activePurchaseTcs.TrySetResult(result);
            }
            activePurchaseTcs = null;
            activePurchaseProductId = string.Empty;
        }

        private string ExtractProductId(PendingOrder order)
        {
            var items = order.CartOrdered?.Items();
            if (items != null && items.Count > 0 && items[0]?.Product != null)
            {
                return items[0].Product.definition.id;
            }
            return activePurchaseProductId;
        }
#endif
    }
}
