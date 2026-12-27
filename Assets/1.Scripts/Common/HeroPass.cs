using System;

// (2026-12-26) 용사 패스 = 한 번 사면 영구 이용 (ProductData.csv HeroFullEdition, NonConsumable). 이전: 월 구독
// - 용사 패스 또는 프리미엄 게임 팩의 구매 기록이 있으면 HeroData.csv isFree가 아닌 용사 모두 이용 (UserHeroManager.IsOwned). isFree 용사는 패스 없이 레벨 해금
// - 구매 기록이 없는데 스토어에 보유 기록이 있으면(재설치 등) InAppPurchaseManager.CheckHeroPass가 영수증 확인 후 기록을 다시 남김
public static class HeroPass
{
    // 테스트용: null이 아니면 이 값을 씀 (기본 null)
    public static bool? ForceActiveForTest;

    public static event Action OnChanged;

    public static bool IsActive
    {
        get
        {
            if (ForceActiveForTest.HasValue)
                return ForceActiveForTest.Value;
            var purchase = UserDataManager.Instance != null ? UserDataManager.Instance.userPurchaseManager : null;
            return purchase?.userPurchaseData != null && purchase.HasPurchasedAny(InAppProductInfo.HERO_PASS_KEYS);
        }
    }

    public static void NotifyChanged() => OnChanged?.Invoke();

    public static ProductData Product =>
        ProductManager.Instance != null ? ProductManager.Instance.GetProductData(InAppProductInfo.HERO_PASS_KEY) : null;

    public static string PriceText
    {
        get
        {
            ProductData product = Product;
            return product != null ? product.GetPriceToString() : TranslateManager.GetText("Unlock_NotReady");
        }
    }

    // 결제 → 성공하면 구매 기록 (= 영구 이용). 결과는 메인 스레드에서 done
    public static void Buy(Action<bool> done)
    {
        ProductData product = Product;
        if (product == null || ProductManager.Instance == null)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Unlock_NotReady"));
            done?.Invoke(false);
            return;
        }
        ProductManager.Instance.TryToBuy(product, async ok =>
        {
            await Cysharp.Threading.Tasks.UniTask.SwitchToMainThread(); // 결제 SDK 콜백은 메인 스레드가 아닐 수 있음
            if (ok)
                UserDataManager.Instance.userPurchaseManager.AddUserPurchase(product); // → NotifyChanged
            done?.Invoke(ok);
        });
    }
}
