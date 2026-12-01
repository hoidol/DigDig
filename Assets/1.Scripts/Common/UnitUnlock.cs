using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-27) 미니언 해금 방식 (골드·다이아 구매 폐기). 용사는 isFree + 용사 패스 구독(HeroPass)으로 따로
// (2026-12-01) 미니언 = MinionData.csv NeedToBuy 열: FALSE/빈칸 = unnlockLv가 되면 자동 보유 / TRUE 또는 가격(예 1.99) = 인앱 결제 (ParseNeedToBuy)
//   (NeedToBuy 열이 없으면 예전 BuyCurrency 열: 빈칸 = 자동, Ad, InApp)
// InApp 상품 = ProductData key = 미니언 key 그대로 (ProductData.csv에 InApp 행 "Thunder" 등, 없으면 "준비 중" 토스트)
public enum UnitUnlockType
{
    Auto,
    Ad,
    InApp,
}

public static class UnitUnlock
{
    public static UnitUnlockType Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return UnitUnlockType.Auto;
        if (Enum.TryParse(value.Trim(), true, out UnitUnlockType type))
            return type;
        Debug.LogWarning($"[UnitUnlock] BuyCurrency 값 '{value}'을(를) 알 수 없음 → 자동 해금 (빈칸 / Ad / InApp)");
        return UnitUnlockType.Auto;
    }

    // NeedToBuy 칸: FALSE·0·빈칸 = 자동 / TRUE·가격(0보다 큰 숫자) = 인앱
    public static UnitUnlockType ParseNeedToBuy(string value)
    {
        string v = value?.Trim();
        if (string.IsNullOrEmpty(v) || string.Equals(v, "FALSE", StringComparison.OrdinalIgnoreCase))
            return UnitUnlockType.Auto;
        if (string.Equals(v, "TRUE", StringComparison.OrdinalIgnoreCase))
            return UnitUnlockType.InApp;
        if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float price))
            return price > 0f ? UnitUnlockType.InApp : UnitUnlockType.Auto;
        Debug.LogWarning($"[UnitUnlock] NeedToBuy 값 '{value}'을(를) 알 수 없음 → 자동 해금 (FALSE / TRUE / 가격)");
        return UnitUnlockType.Auto;
    }

    // (2026-12-01) 미니언 인앱 상품 key = 미니언 key 그대로 (ProductData.csv 행 key, 이전 "Minion_{key}")
    public static string MinionProductKey(string key) => key;

    static ProductData GetProduct(string productKey) =>
        ProductManager.Instance != null ? ProductManager.Instance.GetProductData(productKey) : null;

    // 버튼에 보일 글씨 (광고 = "광고", 유료 = 가격, 자동 = 무료)
    public static string GetPriceText(UnitUnlockType type, string productKey)
    {
        switch (type)
        {
            case UnitUnlockType.Ad:
                return TranslateManager.GetText("Ad");
            case UnitUnlockType.InApp:
                ProductData product = GetProduct(productKey);
                return product != null ? product.GetPriceToString() : TranslateManager.GetText("Unlock_NotReady");
            default:
                return TranslateManager.GetText("Shop_Free");
        }
    }

    public static Sprite GetIcon(UnitUnlockType type) =>
        type == UnitUnlockType.Ad ? CurrencyInfo.GetSprite(CurrencyType.Ad)
        : type == UnitUnlockType.InApp ? CurrencyInfo.GetSprite(CurrencyType.InApp)
        : null;

    // 광고 시청 / 결제 → 성공하면 done(true). 자동은 바로 성공. 결과는 메인 스레드에서
    public static void Pay(UnitUnlockType type, string productKey, Action<bool> done)
    {
        switch (type)
        {
            case UnitUnlockType.Ad:
                AdManager.Show($"unlock_{productKey}", AdType.RA, ok => OnMain(ok, done));
                return;
            case UnitUnlockType.InApp:
                ProductData product = GetProduct(productKey);
                if (product == null || ProductManager.Instance == null)
                {
                    ToastCanvas.Toast(TranslateManager.GetText("Unlock_NotReady"));
                    done?.Invoke(false);
                    return;
                }
                ProductManager.Instance.TryToBuy(product, ok =>
                {
                    if (ok)
                        UserDataManager.Instance.userPurchaseManager.AddUserPurchase(product);
                    OnMain(ok, done);
                });
                return;
            default:
                done?.Invoke(true);
                return;
        }
    }

    static async void OnMain(bool ok, Action<bool> done)
    {
        await UniTask.SwitchToMainThread(); // 광고·결제 SDK 콜백은 메인 스레드가 아닐 수 있음
        done?.Invoke(ok);
    }
}
