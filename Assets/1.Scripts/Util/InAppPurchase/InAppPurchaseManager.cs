using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

public class InAppPurchaseManager : MonoSingleton<InAppPurchaseManager>
{
    // 상품 목록 = InAppProductInfo.PRODUCTS (= ProductData.csv의 InApp 행)
    public bool IsInitialized { get; private set; }

    public static event Action OnStoreInitialized; // 스토어 상품 정보(가격) 도착 → 상점 가격 글씨 갱신 (ProductPurchaseButton·UnitShopPanel)
    public event Action<Product> OnPurchaseSuccess;
    public event Action<Product, string> OnPurchaseFailed;
    public event Action<Product> OnPurchaseDeferred;

    private StoreController storeController;
    private readonly HashSet<string> processedOrderIds = new();
    private Action<bool> purchaseCallback;

    async void Awake()
    {
        storeController = UnityIAPServices.StoreController();

        // 재연결 시 미완료 구매가 즉시 발생할 수 있으므로 Connect() 이전에 전부 구독한다
        storeController.OnPurchasePending += HandlePurchasePending;
        storeController.OnPurchaseFailed += HandlePurchaseFailed;
        storeController.OnPurchaseDeferred += HandlePurchaseDeferred;
        storeController.OnStoreConnected += HandleStoreConnected;
        storeController.OnStoreDisconnected += HandleStoreDisconnected;
        storeController.OnProductsFetched += HandleProductsFetched;
        storeController.OnProductsFetchFailed += HandleProductsFetchFailed;
        storeController.OnCheckEntitlement += HandleCheckEntitlement; // 용사 패스·프리미엄 게임 팩 보유 확인

        await storeController.Connect();
    }

    // (2026-12-27) 연결·상품 정보 받기에 실패했으면 앱으로 돌아올 때 다시 시도 (못 받으면 가격이 CSV의 $로 보이고 구매도 안 됨)
    const float RETRY_INTERVAL = 30f;
    bool storeConnected, needRetry;
    float nextRetryTime;

    void RetryIfFailed()
    {
        if (!needRetry || storeController == null || Time.realtimeSinceStartup < nextRetryTime)
            return;
        needRetry = false;
        nextRetryTime = Time.realtimeSinceStartup + RETRY_INTERVAL;
        if (storeConnected)
            FetchProducts();
        else
            storeController.Connect();
    }

    private void HandleStoreConnected()
    {
        storeConnected = true;
        FetchProducts();
    }

    void FetchProducts()
    {
        List<ProductDefinition> definitions = InAppProductInfo.PRODUCTS
            .Select(info => new ProductDefinition(info.productId, info.productType))
            .ToList();

        storeController.FetchProducts(definitions);
    }

    private void HandleStoreDisconnected(StoreConnectionFailureDescription failure)
    {
        storeConnected = false;
        needRetry = true;
        Debug.LogError($"[IAP] 스토어 연결 실패 : {failure.Message}");
    }

    private void HandleProductsFetched(List<Product> products)
    {
        IsInitialized = true;
        Debug.Log($"[IAP] 상품 정보 로드 완료 : {products.Count}개");
        OnStoreInitialized?.Invoke();
        CheckHeroPass();
    }

    // ---- (2026-12-26) 용사 패스·프리미엄 게임 팩(영구) 보유 확인: 스토어 연결 후·앱 복귀·구매 복원 때
    //   구매 기록이 없는 상품만 스토어에 물어봄 → 보유 중이면 서버에서 영수증을 확인한 뒤(가짜 결제 앱 대비) 구매 기록을 남김
    public void CheckHeroPass()
    {
        if (!IsInitialized || UserDataManager.Instance == null)
            return;
        foreach (string key in InAppProductInfo.HERO_PASS_KEYS)
        {
            if (UserDataManager.Instance.userPurchaseManager.HasPurchased(key))
                continue;
            InAppProductInfo.Info info = InAppProductInfo.GetByKey(key);
            Product product = info != null ? GetProduct(info.productId) : null;
            if (product != null)
                storeController.CheckEntitlement(product);
        }
    }

    // 아직 확정 안 된 결제(EntitledButNotFinished)는 ProcessPendingAsync가 지급하므로 여기서는 확정된 것만
    private void HandleCheckEntitlement(Entitlement entitlement)
    {
        if (entitlement?.Product == null)
            return;
        InAppProductInfo.Info info = InAppProductInfo.GetByProductId(entitlement.Product.definition.id);
        if (info == null || !InAppProductInfo.HERO_PASS_KEYS.Contains(info.key))
            return;
        if (entitlement.Status == EntitlementStatus.FullyEntitled)
            VerifyHeroPassAsync(entitlement).Forget();
        else if (entitlement.Status == EntitlementStatus.Unknown)
            Debug.LogWarning($"[IAP] 용사 패스 보유 확인 실패 : {entitlement.ErrorMessage}");
    }

    readonly HashSet<string> verifyingHeroPassIds = new();

    async UniTaskVoid VerifyHeroPassAsync(Entitlement entitlement)
    {
        IOrderInfo orderInfo = entitlement.Order?.Info;
        if (orderInfo == null)
        {
            Debug.LogWarning("[IAP] 용사 패스 영수증 없음 → 다음에 다시 확인");
            return;
        }
        string id = entitlement.Product.definition.id;
        if (!verifyingHeroPassIds.Add(id))
            return;
        PurchaseVerifier.Result result = await PurchaseVerifier.VerifyAsync(entitlement.Product, orderInfo);
        await UniTask.SwitchToMainThread();
        verifyingHeroPassIds.Remove(id);
        if (result.status == PurchaseVerifier.Status.Valid)
            GrantOwnedIfMissing(entitlement.Product);
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus)
            return;
        CheckHeroPass(); // 다른 기기에서 샀을 수 있음
        RetryIfFailed();
    }

    private void HandleProductsFetchFailed(ProductFetchFailed failure)
    {
        needRetry = true;
        // 여기 나온 ID = 스토어가 안 준 상품 (콘솔에 없음·비활성·ID 다름·Play 테스트 계정 아님 등)
        Debug.LogWarning($"[IAP] 상품 정보 로드 실패 : {failure.FailureReason} / {string.Join(", ", failure.FailedFetchProducts.Select(d => d.id))}");
    }

    public Product GetProduct(string productId)
    {
        return storeController.GetProductById(productId);
    }

    // "KRW 1100" 형식의 문자열을 반환한다. 상품 정보를 아직 못 가져왔으면 빈 문자열을 반환한다
    public string GetFormattedPrice(string productId)
    {
        Product product = GetProduct(productId);
        if (product?.metadata == null)
        {
            return string.Empty;
        }

        ProductMetadata metadata = product.metadata;
        return $"{metadata.isoCurrencyCode} {metadata.localizedPrice:0.##}";
    }

    public void Buy(string productId, Action<bool> callback = null)
    {
        Product product = storeController.GetProductById(productId);
        if (product == null || !product.availableToPurchase)
        {
            Debug.LogError($"[IAP] 구매할 수 없는 상품 : {productId}");
            callback?.Invoke(false);
            return;
        }

        purchaseCallback = callback;
        GameAnalytics.OnIapClick(productId); // (2026-12-21) 결제창을 연 횟수 (iap_success ÷ iap_click = 결제 완료율)
        storeController.PurchaseProduct(product);
    }

    // (2026-12-18) 결제 → 서버 영수증 확인(PurchaseVerifier) → 정상일 때만 지급·확정
    //   거부 = 지급·확정 안 함 (Google은 확정 안 된 결제를 3일 뒤 자동 환불)
    //   오류(네트워크·서버) = 지급·확정 안 함 → 다음 실행 때 스토어가 미확정 결제를 다시 보내 다시 확인 → 그때 지급
    private void HandlePurchasePending(PendingOrder order) => ProcessPendingAsync(order).Forget();

    readonly HashSet<string> verifyingOrderIds = new();

    async UniTaskVoid ProcessPendingAsync(PendingOrder order)
    {
        Product product = order.CartOrdered.Items().FirstOrDefault()?.Product;
        string orderId = order.Info.TransactionID ?? "";

        // 앱이 재시작되면 확정되지 않은 구매가 다시 전달될 수 있어 중복 지급을 막는다
        if (processedOrderIds.Contains(orderId))
        {
            storeController.ConfirmPurchase(order);
            InvokePurchaseCallback(true);
            return;
        }
        if (!verifyingOrderIds.Add(orderId))
            return; // 이미 확인 중

        PurchaseVerifier.Result result = await PurchaseVerifier.VerifyAsync(product, order.Info);
        await UniTask.SwitchToMainThread();
        verifyingOrderIds.Remove(orderId);
        bool userWaiting = purchaseCallback != null; // 지금 결제창에서 산 것 (없으면 지난 실행에서 못 끝낸 결제)

        switch (result.status)
        {
            case PurchaseVerifier.Status.Valid:
                if (processedOrderIds.Add(orderId))
                {
                    GrantConsumable(product);
                    if (!userWaiting)
                        GrantOwnedIfMissing(product); // 결제창 콜백(호출한 쪽 지급)이 없으니 여기서 구매 기록
                    OnPurchaseSuccess?.Invoke(product);
                    GameAnalytics.OnIapSuccess(product?.definition?.id,
                        product?.metadata != null ? (double)product.metadata.localizedPrice : 0,
                        product?.metadata?.isoCurrencyCode, !userWaiting);
                }
                storeController.ConfirmPurchase(order);
                InvokePurchaseCallback(true);
                break;

            case PurchaseVerifier.Status.Invalid:
                Debug.LogError($"[IAP] 영수증 거부 : {product?.definition?.id} ({result.reason})");
                GameAnalytics.OnIapFail(product?.definition?.id, "verify_invalid");
                if (userWaiting)
                    ToastCanvas.Toast(TranslateManager.GetText("Purchase_VerifyFailed"));
                InvokePurchaseCallback(false);
                break;

            default:
                Debug.LogWarning($"[IAP] 영수증 확인 보류 : {product?.definition?.id} ({result.reason}) → 다음 실행 때 다시 확인");
                if (userWaiting)
                    ToastCanvas.Toast(TranslateManager.GetText("Purchase_VerifyPending"));
                InvokePurchaseCallback(false);
                break;
        }
    }

    // 비소모성·구독: 구매 기록이 없으면 남김 (결제 도중 앱이 꺼진 경우)
    private static void GrantOwnedIfMissing(Product product)
    {
        string id = product?.definition?.id;
        InAppProductInfo.Info info = InAppProductInfo.GetByProductId(id);
        if (info == null || info.productType == ProductType.Consumable || UserDataManager.Instance == null)
            return;
        UserPurchaseManager purchase = UserDataManager.Instance.userPurchaseManager;
        if (purchase.HasPurchased(info.key))
            return;
        purchase.AddUserPurchase(info.key, info.productId);
        Debug.Log($"[IAP] 미완료 결제 지급 : {info.key}");
    }

    // (2026-12-16) 소모성 상품 지급은 여기서 한 번 (앱이 결제 중 꺼져도 다음 실행 때 미확정 결제가 다시 와서 지급됨 → 콜백에 의존 안 함)
    private static void GrantConsumable(Product product)
    {
        string id = product?.definition?.id;
        if (string.IsNullOrEmpty(id) || UserDataManager.Instance == null)
            return;
        if (id == InAppProductInfo.GetProductId(InAppProductInfo.NICKNAME_CHANGE_KEY))
        {
            UserDataManager.Instance.userMyInfoManager.AddNicknameTicket();
            Debug.Log("[IAP] 닉네임 변경권 +1");
        }
        else if (id == InAppProductInfo.GetProductId(InAppProductInfo.ENERGY_FULL_KEY))
        {
            UserDataManager.Instance.AddEnerge(InAppProductInfo.ENERGY_FULL_AMOUNT);
            Debug.Log($"[IAP] 에너지 +{InAppProductInfo.ENERGY_FULL_AMOUNT}");
        }
        else
        {
            return;
        }
        FirebaseDatabase.RequestAutoSave($"결제 지급 {id}"); // (2026-12-25) 소모성 지급 → 서버 저장 (결제창 콜백이 없을 때도)
    }

    private void HandlePurchaseFailed(FailedOrder failedOrder)
    {
        Product product = failedOrder.CartOrdered.Items().FirstOrDefault()?.Product;
        Debug.LogError($"[IAP] 구매 실패 : {failedOrder.FailureReason} - {failedOrder.Details}");
        GameAnalytics.OnIapFail(product?.definition?.id, failedOrder.FailureReason.ToString()); // 취소(UserCancelled)도 여기
        OnPurchaseFailed?.Invoke(product, failedOrder.Details);

        InvokePurchaseCallback(false);
    }

    private void InvokePurchaseCallback(bool success)
    {
        Action<bool> callback = purchaseCallback;
        purchaseCallback = null;
        callback?.Invoke(success);
    }

    private void HandlePurchaseDeferred(DeferredOrder order)
    {
        Product product = order.CartOrdered.Items().FirstOrDefault()?.Product;
        Debug.Log("[IAP] 구매 승인 대기 중 (부모 승인 등)");
        OnPurchaseDeferred?.Invoke(product);
    }

    // (2026-12-22) 상점 [구매 복원] 버튼(RestorePurchasesButton, iOS)이 부름. 결과 = (성공, 새로 복원한 상품 수)
    public void RestorePurchases(Action<bool, int> callback = null)
    {
        if (!IsInitialized)
        {
            Debug.LogWarning("[IAP] 구매 복원 : 스토어 연결 전");
            callback?.Invoke(false, 0);
            return;
        }
        storeController.RestoreTransactions((success, error) =>
        {
            int restored = 0;
            if (success)
            {
                Debug.Log("[IAP] 구매 복원 완료");
                restored = RestoreOwnedProducts();
                CheckHeroPass();
            }
            else
            {
                Debug.LogError($"[IAP] 구매 복원 실패 : {error}");
            }
            callback?.Invoke(success, restored);
        });
    }

    // 스토어에 보유 기록이 있는 비소모성 상품을 inapp id마다 확인해, 유저 구매 기록이 없으면 다시 남긴다
    private int RestoreOwnedProducts()
    {
        int restored = 0;
        HashSet<string> ownedIds = storeController.GetPurchases()
            .Where(order => order is ConfirmedOrder or PendingOrder)
            .SelectMany(order => order.CartOrdered.Items())
            .Select(rune => rune.Product.definition.id)
            .ToHashSet();

        UserPurchaseManager userPurchaseManager = UserDataManager.Instance.userPurchaseManager;
        foreach (InAppProductInfo.Info info in InAppProductInfo.PRODUCTS)
        {
            if (info.productType != ProductType.NonConsumable || !ownedIds.Contains(info.productId))
                continue;
            if (userPurchaseManager.HasPurchased(info.key))
                continue;

            userPurchaseManager.AddUserPurchase(info.key, info.productId);
            Debug.Log($"[IAP] 구매 복원 : {info.productId}");
            restored++;
        }

        UserDataManager.Instance.isAdRemoved = userPurchaseManager.HasPurchasedAny(InAppProductInfo.REMOVE_AD_KEYS);
        if (restored > 0)
            UserDataManager.Instance.GrantAutoUnlocks(); // 결제 기록이 있는 용사·미니언 보유
        return restored;
    }
}
