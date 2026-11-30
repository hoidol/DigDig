using UnityEngine;
using UnityEngine.UI;

// 경험치 구매(레벨업 버튼) 블록 (2026-11-30): 카드 줄 왼쪽 EXP +1 버튼만 누를 수 있게 포커스 + 손가락 터치
// 눌러서 슬라임 레벨이 오르면(Lv.0 → 1 = 2번) 다음 단계. 레벨이 오르면 레벨업 창(LevelUpCanvas)이 바로 열림 → 다음 블록 WaitLevelUp
// 주사위 코인이 모자라면 레벨업까지 필요한 만큼 채워 줌
public class BuyExpTutorialStep : TutorialStep
{
    int startLv;

    protected override void OnEnter()
    {
        Slime slime = Slime.Instance;
        MinionOfferSystem system = MinionOfferSystem.Instance;
        Button button = system != null && system.expBuyPanel != null ? system.expBuyPanel.buyButton : null;
        if (slime == null || button == null || slime.IsMaxLv)
        {
            Debug.LogError("BuyExpTutorialStep 경험치 구매 버튼 없음 또는 최대 레벨");
            Complete();
            return;
        }

        startLv = slime.lv;
        int buys = Mathf.CeilToInt((slime.MaxExp - slime.exp) / (float)GameSetting.BUY_EXP_AMOUNT);
        int lack = buys * GameSetting.BUY_EXP_DICE_COIN_PRICE - slime.diceCoin;
        if (lack > 0)
            slime.AddDiceCoin(lack);

        GameEventBus.Subscribe<ExpChangedEvent>(OnExpChanged);
        SetBlock(false); // 포커스가 버튼 밖 터치를 막음
        if (Canvas != null)
        {
            Canvas.ShowFocus(button.transform);
            Canvas.PlayFingerTap(button.transform);
        }
    }

    void OnExpChanged(ExpChangedEvent e)
    {
        if (Slime.Instance != null && Slime.Instance.lv > startLv)
            Complete();
    }

    protected override void OnExit()
    {
        GameEventBus.Unsubscribe<ExpChangedEvent>(OnExpChanged);
        SetBlock(true);
        if (Canvas != null)
        {
            Canvas.HideFinger();
            Canvas.HideFocus();
        }
    }
}
