using TMPro;
using UnityEngine;

// (2026-12-28 사용자) 상점 패키지 탭 개발자 후원 칸 "개발자에게 커피 한 잔" (버튼 key = DevSupport, 소모성 $1.99)
//   씬 = ShopCanvas/…/Package_Scroll/Contents/DevSupport, 메뉴 Tools/Lobby/Add Dev Support To Shop (강제 광고 제거 칸 복사)
//   게임 내 보상 없음(스토어 설명에도 명시) → 감사 토스트만. 여러 번 살 수 있어서 산 뒤에도 칸을 숨기지 않음
//   후원 횟수 = 구매 기록(UserPurchaseManager, key DevSupport)에 남음
public class DevSupportPanel : ProductPanel
{
    public TMP_Text descText; // 번역 Product.DevSupport.Desc

    public override void UpdatePanel()
    {
        base.UpdatePanel();
        if (descText != null)
            descText.text = ProductData.GetDesc(InAppProductInfo.DEV_SUPPORT_KEY);
    }

    public override void Purchased()
    {
        base.Purchased();
        ToastCanvas.Toast(TranslateManager.GetText("Purchase_DevSupport"));
    }
}
