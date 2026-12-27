using TMPro;
using UnityEngine;

// (2026-12-20 사용자) 상점 패키지 탭 맨 위 에너지 줄의 한 칸 (씬 Package_Scroll/Contents/EnergyRow, 메뉴 Tools/Lobby/Add Energy Products To Shop)
//   왼쪽 = 인앱 $0.99 에너지 50 (EnergyFull, 소모성 → 지급은 InAppPurchaseManager.GrantConsumable에서 한 번)
//   오른쪽 = 광고 보고 에너지 10 (EnergyAd, 하루 3번 = 버튼 dailyLimit) → 지급은 여기 Purchased
//   여러 번 살 수 있어서 산 뒤에도 칸을 숨기지 않음
public class EnergyProductPanel : ProductPanel
{
    public int amount = 10;      // 화면 글씨 {0} · 광고 상품 지급량
    public TMP_Text descText;    // 번역 Product.{key}.Desc ({0} = 에너지, {1} = 오늘 남은 횟수, {2} = 하루 횟수)
                                 // (2026-12-24 사용자) 광고 칸 남은 횟수는 오른쪽 위 글씨 대신 설명 끝 "(3/3)"

    ProductPurchaseButton Button => purchaseButtons != null && purchaseButtons.Length > 0 ? purchaseButtons[0] : null;

    public override void UpdatePanel()
    {
        base.UpdatePanel();
        ProductPurchaseButton b = Button;
        if (descText != null && b != null)
        {
            int remain = b.dailyLimit > 0 ? b.DailyRemainCount : 0;
            descText.text = string.Format(ProductData.GetDesc(b.key), amount, remain, b.dailyLimit);
        }
    }

    public override void Purchased()
    {
        base.Purchased();
        ProductPurchaseButton b = Button;
        bool inApp = b != null && b.ProductData != null && !string.IsNullOrEmpty(b.ProductData.productId);
        if (!inApp) // 인앱은 결제 확인 때 이미 지급됨
            UserDataManager.Instance.AddEnerge(amount);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("Purchase_Energy"), amount));
    }
}
