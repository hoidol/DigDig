using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// 아이템 선택 단계에서 광고를 보면 선택지 갱신. 한 판에 REFRESH_COUNT_PER_GAME번
public class AdRefreshRuneButton : ButtonUI
{
    const int REFRESH_COUNT_PER_GAME = 2;
    public TMP_Text remainText;
    int remainCount = REFRESH_COUNT_PER_GAME; // 버튼이 판마다 새로 생기므로 판 단위로 리셋됨

    void OnEnable()
    {
        UpdateButton();
    }

    void UpdateButton()
    {
        if (remainText != null)
            remainText.text = $"{remainCount}/{REFRESH_COUNT_PER_GAME}";

        if(remainCount <= 0)
        {
            gameObject.SetActive(false);
        }       
            
    }

    // (2026-12-29 사용자) 멀티 공용 시장에서 산 룬(정해진 1개) 창 = 다시 뽑기 없음 → 숨김. 일반 룬 보상 = 남은 횟수가 있으면 보임
    public void SetFixedMode(bool fixedMode)
    {
        if (fixedMode)
        {
            gameObject.SetActive(false);
            return;
        }
        gameObject.SetActive(remainCount > 0);
        UpdateButton();
    }

    public override void OnClickedBtn()
    {
        if (remainCount <= 0)
        {
            ToastCanvas.Toast(TranslateManager.GetText("TileItem_RefreshLimit"));
            return;
        }

        // 보상형 광고 (강제 광고 제거 구매자도 시청)
        button.interactable = false; // 광고 보는 동안 중복 클릭 방지
        AdManager.Show("refresh_item", AdType.RA, async (success) =>
        {
            await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
            if (success)
                Refresh(); // 안에서 UpdateButton
            else
                UpdateButton();
        });
    }

    void Refresh()
    {
        if (SelectRuneCanvas.Instance.RefreshRunes())
            remainCount--;
        UpdateButton();
    }
}
