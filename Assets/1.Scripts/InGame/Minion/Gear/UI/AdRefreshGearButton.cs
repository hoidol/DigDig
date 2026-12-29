using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// (2026-12-29 사용자) 미니언 장비 창 광고 다시 뽑기: 장비 보상(창 한 번)마다 MinionGearCanvas.refreshPerReward번 (기본 1)
//   광고를 보면 카드 3장을 새로 뽑음 (지금 보이는 장비는 가능하면 빼고). 남은 횟수 0이면 숨김
//   씬 = 룬 창의 광고 다시 뽑기 버튼을 복사한 것 (Tools/InGame/Add MinionGearCanvas To Scene)
public class AdRefreshGearButton : ButtonUI
{
    public TMP_Text remainText;

    MinionGearCanvas Canvas => GetComponentInParent<MinionGearCanvas>(true);

    void OnEnable() => UpdateButton();

    public void UpdateButton()
    {
        MinionGearCanvas canvas = Canvas;
        if (canvas == null)
            return;
        if (remainText != null)
            remainText.text = $"{canvas.RefreshLeft}/{canvas.refreshPerReward}";
        if (button != null)
            button.interactable = canvas.RefreshLeft > 0;
        gameObject.SetActive(canvas.RefreshLeft > 0);
    }

    public override void OnClickedBtn()
    {
        MinionGearCanvas canvas = Canvas;
        if (canvas == null || canvas.RefreshLeft <= 0)
            return;
        button.interactable = false; // 광고 보는 동안 중복 클릭 방지
        AdManager.Show("refresh_gear", AdType.RA, async success =>
        {
            await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
            if (this == null)
                return;
            if (success && canvas != null)
                canvas.Refresh();
            UpdateButton();
        });
    }
}
