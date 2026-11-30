using UnityEngine;

// 레벨업 창 대기 블록 (2026-11-30): 레벨업 창(LevelUpCanvas)을 플레이어가 평소처럼 고르는 동안 기다림
// (카드는 평소처럼 랜덤으로 나옴: 용사 선택 → 스탯 변화 → 미니언 강화). 밀린 레벨업을 모두 고르고 창이 닫히면 다음 단계
public class WaitLevelUpTutorialStep : TutorialStep
{
    protected override void OnEnter()
    {
        SetBlock(false); // 레벨업 창을 누를 수 있게
        InGame.LevelUpCanvas.OpenPending(); // 아직 안 열렸으면 열기
    }

    void Update()
    {
        if (!IsActive)
            return;
        Slime slime = Slime.Instance;
        InGame.LevelUpCanvas canvas = InGame.LevelUpCanvas.Instance;
        bool open = canvas != null && canvas.gameObject.activeSelf;
        if (!open && (slime == null || slime.pendingLevelUps <= 0))
            Complete();
    }

    protected override void OnExit()
    {
        SetBlock(true);
    }
}
