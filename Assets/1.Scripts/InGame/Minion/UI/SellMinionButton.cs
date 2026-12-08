using UnityEngine;

// 선택한 미니언 제거 (AllySettingPanel 안). (2026-11-20) 골드 보상 없음
// (2026-12-08 사용자) 주사위 코인 환불도 없음 → 제거만 (이전 2026-11-23: 표시 머지 레벨만큼 환불)
// 슬라임 선택 시엔 숨김. 제거 후 선택 해제
// 버튼 안은 "제거" 글씨 하나 (환불 칸 RefundPanel 삭제 = 메뉴 Tools/InGame/Remove Refund From SellMinionButton)
public class SellMinionButton : ButtonUI
{
    Minion minion;

    public void SetMinion(IAllyUnit allyUnit)
    {
        minion = allyUnit != null && allyUnit.AllyType != AllyType.Character
            ? allyUnit.Transform.GetComponent<Minion>()
            : null;

        gameObject.SetActive(minion != null);
    }

    // 제거 후 선택 해제 (RemoveFieldMinion이 선택 중인 타일이면 해제)
    public override void OnClickedBtn()
    {
        if (minion == null || !minion.gameObject.activeInHierarchy)
            return;

        Minion target = minion;
        minion = null;
        MinionFieldController.Instance.RemoveFieldMinion(target);
        SoundManager.Play(SFXType.ItemSell);
        MinionFieldController.Instance.DeselectTile();
    }
}
