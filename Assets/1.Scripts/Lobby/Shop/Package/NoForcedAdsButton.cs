using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-18 사용자) 로비 오른쪽 [강제 광고 영구 제거] 버튼 (BattleCanvas/Panel, 업적 버튼 아래. 메뉴 Tools/Lobby/Add No Forced Ads Button)
// 누르면 확인 창: 제목 Product.NoForcedAds · 내용 Product.NoForcedAds.Desc(V 싱글·V 멀티·X 보상형) + 가격 → 예 = 인앱 결제(NoForcedAds)
// 이미 강제 광고가 제거됐으면(NoForcedAds·PremiumGamePack 구매) 버튼을 숨김
public class NoForcedAdsButton : ButtonUI
{
    bool isPurchasing;

    static string Key => InAppProductInfo.REMOVE_AD_KEY;
    static bool IsRemoved => UserDataManager.Instance != null && UserDataManager.Instance.isAdRemoved;

    void OnEnable() => Refresh();

    public void Refresh()
    {
        if (IsRemoved)
            gameObject.SetActive(false);
    }

    public override void OnClickedBtn()
    {
        if (isPurchasing || IsRemoved)
            return;
        ProductData data = ProductManager.Instance != null ? ProductManager.Instance.GetProductData(Key) : null;
        if (data == null)
        {
            Debug.LogWarning($"[NoForcedAdsButton] ProductData 없음 : '{Key}'");
            return;
        }
        string body = $"{ProductData.GetDesc(Key)}\n\n{data.GetPriceToString()}";
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Product.NoForcedAds"), body, yes =>
        {
            if (yes)
                Purchase(data);
        });
    }

    void Purchase(ProductData data)
    {
        isPurchasing = true;
        BlockCanvas.Instance.OpenCanvas(TranslateManager.GetText("Purchasing"));
        ProductManager.Instance.TryToBuy(data, async success =>
        {
            await UniTask.SwitchToMainThread(); // 결제 SDK 콜백은 메인 스레드가 아닐 수 있음
            isPurchasing = false;
            BlockCanvas.Instance.CloseCanvas();
            if (!success)
                return;
            UserDataManager.Instance.userPurchaseManager.AddUserPurchase(data); // isAdRemoved = true
            SoundManager.Play(SFXType.PurchaseComplete);
            ToastCanvas.Toast(TranslateManager.GetText("Purchase_RemoveAd"));
            gameObject.SetActive(false);
        });
    }
}
