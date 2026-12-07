using UnityEngine;
using UnityEngine.UI;

// 경험치 구매(레벨업 버튼) 블록 (2026-11-30): 카드 줄 왼쪽 EXP +1 버튼만 누를 수 있게 포커스 + 손가락 터치
// 눌러서 슬라임 레벨이 오르면(Lv.0 → 1 = 2번) 다음 단계. 레벨이 오르면 레벨업 창(LevelUpCanvas)이 바로 열림 → 다음 블록 WaitLevelUp
// 주사위 코인이 모자라면 레벨업까지 필요한 만큼 채워 줌
// (2026-12-07 사용자) buyCount > 0 = 그 횟수만 사면 다음 단계 (1번 사고 → 주사위 코인 줄어든 것 보여 주기 → 한 번 더 눌러 레벨업)
public class BuyExpTutorialStep : TutorialStep
{
    [Tooltip("이만큼 사면 다음 단계 (0 = 레벨이 오를 때까지)")]
    public int buyCount;

    int startLv;
    int startExp;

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
        startExp = slime.exp;
        int buys = Mathf.CeilToInt((slime.MaxExp - slime.exp) / (float)GameSetting.BUY_EXP_AMOUNT);
        if (buyCount > 0)
            buys = Mathf.Min(buys, buyCount);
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
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        if (slime.lv > startLv)
            Complete();
        else if (buyCount > 0 && slime.exp - startExp >= buyCount * GameSetting.BUY_EXP_AMOUNT)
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
