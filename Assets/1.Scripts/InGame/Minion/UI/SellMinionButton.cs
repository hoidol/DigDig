using UnityEngine;

// 선택한 미니언 제거 (AllySettingPanel 안). (2026-11-20) 골드 보상 없음
// (2026-11-23) 주사위 코인 환불(표시 머지 레벨만큼) → 다음 브레이크타임에 지급 (Slime.bonusDiceCoinNextBreak)
// 슬라임 선택 시엔 숨김. 제거 후 선택 해제
// (2026-12-05) 버튼 안 "[주사위 코인 그림] +N" (환불량) = 씬 SellMinionButton/RefundPanel (메뉴 Tools/InGame/Add Refund To SellMinionButton), "제거" 글씨는 위쪽에 작게
public class SellMinionButton : ButtonUI
{
    Minion minion;
    [Tooltip("환불량 묶음 (주사위 코인 그림 + 글씨). 메뉴 Tools/InGame/Add Refund To SellMinionButton")]
    public GameObject refundPanel;
    public TMPro.TMP_Text refundText;
    static bool warnedMissing;

    // (2026-11-23) 판매 환불 주사위 코인 = 표시 머지 레벨 (mergeLevel 0 → 1개, 1 → 2개, 2 → 3개 …)
    public static int GetRefundDiceCoin(int mergeLevel) => Mathf.Max(0, mergeLevel) + 1;

    public void SetMinion(IAllyUnit allyUnit)
    {
        minion = allyUnit != null && allyUnit.AllyType != AllyType.Character
            ? allyUnit.Transform.GetComponent<Minion>()
            : null;

        gameObject.SetActive(minion != null);
        RefreshRefund();
    }

    void RefreshRefund()
    {
        if (refundText == null)
        {
            if (!warnedMissing)
            {
                warnedMissing = true;
                Debug.LogWarning("[SellMinionButton] 환불량 글씨(refundText)가 연결되지 않음 → 메뉴 Tools/InGame/Add Refund To SellMinionButton");
            }
            return;
        }
        if (minion == null)
            return;
        if (refundPanel != null)
            refundPanel.SetActive(true);
        refundText.text = $"+{GetRefundDiceCoin(minion.mergeLevel)}";
    }

    // 제거 후 선택 해제 (RemoveFieldMinion이 선택 중인 타일이면 해제)
    public override void OnClickedBtn()
    {
        if (minion == null || !minion.gameObject.activeInHierarchy)
            return;

        Minion target = minion;
        minion = null;
        // (2026-11-23) 주사위 코인 환불 = 표시 머지 레벨(mergeLevel + 1)개, 다음 브레이크타임에 지급 (보너스 엘리트와 같은 주머니)
        int refund = GetRefundDiceCoin(target.mergeLevel);
        // (2026-11-25) 브레이크타임 중이면 즉시 지급
        bool now = Slime.Instance.AddRewardDiceCoin(refund);
        DiceCoinText.Instantiate().SetDiceCoinText(target.transform.position, now ? $"+{refund}" : string.Format(TranslateManager.GetText("BonusElite_NextDiceCoin"), refund));
        MinionFieldController.Instance.RemoveFieldMinion(target);
        SoundManager.Play(SFXType.ItemSell);
        MinionFieldController.Instance.DeselectTile();
    }
}
