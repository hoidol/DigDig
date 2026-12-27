using System;
using System.Collections.Generic;
using System.Linq;

// (2026-12-24 사용자) 용사 패스 = 한 번 사면 영구 (ProductData.csv HeroFullEdition, NonConsumable). 월 구독 아님
// - 패스(또는 프리미엄 게임팩)를 샀으면 HeroData.csv isFree가 아닌 용사를 모두 이용 (UserHeroManager.IsOwned)
// - 용사 하나씩도 따로 팔음 (상품 key = 용사 key, UserHeroManager.HeroProductKey)
// - 상태 = 구매 기록 (UserPurchaseManager). 구매 복원 = InAppPurchaseManager.RestorePurchases가 기록을 다시 남김
// - (2026-12-26) 구매 기록이 없는데 스토어에 보유 기록이 있으면(재설치 등) InAppPurchaseManager.CheckHeroPass가 영수증 확인 후 기록을 다시 남김
// (이전 2026-11-27: 월 구독 + 스토어 확인 72시간 유예 + 기본 게임 팩 30일 → 폐기)
public static class HeroPass
{
    // 이 중 하나라도 샀으면 모든 유료 용사 이용
    public static string[] KEYS => InAppProductInfo.HERO_PASS_KEYS;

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
            return purchase?.userPurchaseData != null && purchase.HasPurchasedAny(KEYS);
        }
    }

    // 씬 없이 계산 (테스트)
    public static bool IsActiveFor(IEnumerable<string> purchasedKeys) =>
        purchasedKeys != null && purchasedKeys.Any(k => KEYS.Contains(k));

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

    // 결제 → 성공하면 구매 기록(→ OnChanged). 결과는 메인 스레드에서 done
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
                UserDataManager.Instance.userPurchaseManager.AddUserPurchase(product);
            done?.Invoke(ok);
        });
    }
}
