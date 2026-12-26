using UnityEngine;

// 레벨업 창 대기 블록 (2026-11-30): 레벨업 창(LevelUpCanvas)을 플레이어가 평소처럼 고르는 동안 기다림
// (카드는 평소처럼 랜덤으로 나옴: 용사 선택 → 스탯 변화 → 미니언 강화). 밀린 레벨업을 모두 고르고 창이 닫히면 다음 단계
// (2026-12-26 사용자) heroHint가 있으면 용사를 고르는 화면에서만 용사 카드 줄을 밝게 + 안내 글 (고르면 사라짐)
public class WaitLevelUpTutorialStep : TutorialStep
{
    [Header("용사 선택 화면 안내 글 (번역 key 또는 글씨, 비우면 안내·포커스 없음)")]
    [TextArea(1, 3)] public string heroHint;

    bool guidingHero;

    protected override void OnEnter()
    {
        SetBlock(false); // 레벨업 창을 누를 수 있게
        InGame.LevelUpCanvas.OpenPending(); // 아직 안 열렸으면 열기
        UpdateHeroGuide();
    }

    void Update()
    {
        if (!IsActive)
            return;
        UpdateHeroGuide();
        Slime slime = Slime.Instance;
        bool open = InGame.LevelUpCanvas.IsBusy;
        if (!open && (slime == null || slime.pendingLevelUps <= 0))
            Complete();
    }

    void UpdateHeroGuide()
    {
        Transform cards = string.IsNullOrEmpty(heroHint) ? null : FindHeroCards();
        if (cards != null == guidingHero || Canvas == null)
            return;
        guidingHero = cards != null;
        if (guidingHero)
        {
            Canvas.ShowFocus(cards);
            Canvas.ShowHint(DialogueTutorialStep.GetText(heroHint));
        }
        else
        {
            Canvas.HideFocus();
            Canvas.HideHint();
        }
    }

    // 지금 용사를 고르는 화면이면 카드 줄(카드들의 부모), 아니면 null
    static Transform FindHeroCards()
    {
        if (!InGame.LevelUpCanvas.IsBusy)
            return null;
        InGame.LevelUpCanvas canvas = InGame.LevelUpCanvas.Instance;
        if (canvas.CurrentStep != InGame.LevelUpCanvas.Step.Hero || canvas.heroSelectCards == null)
            return null;
        foreach (HeroSelectCard card in canvas.heroSelectCards)
            if (card != null && card.gameObject.activeInHierarchy)
                return card.transform.parent;
        return null;
    }

    protected override void OnExit()
    {
        SetBlock(true);
        if (!guidingHero)
            return;
        guidingHero = false;
        if (Canvas != null)
        {
            Canvas.HideFocus();
            Canvas.HideHint();
        }
    }
}
