using TMPro;
using UnityEngine;

// 용사 패스 칸 (버튼 key = HeroFullEdition). (2026-12-24 사용자) 월 구독 아님 → 한 번 사면 영구, 모든 유료 용사 이용
// 패스나 프리미엄 게임팩을 샀으면 칸을 숨김 (HeroPass.IsActive). 용사 탭 맨 위·패키지 탭 두 곳
public class HeroPassPanel : PackageProductPanel
{
    public GameObject subscribedObject; // 예전 "구독 중" 표시 (지금은 항상 끔)
    public TMP_Text statusText;         // 예전 "구독 중" 글씨 (지금은 항상 끔)

    protected override string PurchasedMessageKey => "HeroPass_Bought";

    public override bool IsPurchased => HeroPass.IsActive;

    void OnEnable() => HeroPass.OnChanged += UpdatePanel;
    void OnDisable() => HeroPass.OnChanged -= UpdatePanel;

    public override void UpdatePanel()
    {
        if (subscribedObject != null)
            subscribedObject.SetActive(false);
        if (statusText != null)
            statusText.gameObject.SetActive(false);
        base.UpdatePanel(); // 샀으면 숨김
    }
}
