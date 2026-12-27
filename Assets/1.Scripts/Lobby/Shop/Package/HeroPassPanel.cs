using TMPro;
using UnityEngine;

// 용사 패스 칸 (버튼 key = HeroFullEdition, 영구): 보유하면 숨기지 않고 "보유 중" + 구매 버튼 잠금
// 보유 = HeroPass.IsActive (프리미엄 게임 팩으로 얻은 경우 포함)
public class HeroPassPanel : PackageProductPanel
{
    public GameObject subscribedObject; // 보유 중일 때 켜짐 (선택)
    public TMP_Text statusText;         // "보유 중" (선택)

    public override bool IsPurchased => false; // 보유해도 숨기지 않음

    void OnEnable() => HeroPass.OnChanged += UpdatePanel;
    void OnDisable() => HeroPass.OnChanged -= UpdatePanel;

    public override void UpdatePanel()
    {
        base.UpdatePanel();
        bool owned = HeroPass.IsActive;
        if (subscribedObject != null)
            subscribedObject.SetActive(owned);
        if (statusText != null)
        {
            statusText.gameObject.SetActive(owned);
            statusText.text = TranslateManager.GetText("HeroPass_Owned");
        }
        if (purchaseButtons != null)
            foreach (ProductPurchaseButton b in purchaseButtons)
                if (b != null && b.TryGetComponent(out UnityEngine.UI.Button button))
                    button.interactable = !owned;
    }

    public override void Purchased()
    {
        // 구매 기록은 UserPurchaseManager.AddUserPurchase. 패널은 그대로 두고 상태만 갱신
        ToastCanvas.Toast(TranslateManager.GetText("HeroPass_Bought"));
        UpdatePanel();
    }
}
