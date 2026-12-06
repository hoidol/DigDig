// 타겟 방식(가까운 적 → 높은 체력 → 먼저 나온 적) 순환 버튼
// 타겟을 쓰지 않는 슬라임(회전체·경로 순환 등, Minion.UseFindTarget = false)에게는 숨김
public class SetFindTargetButton : AllyOptionButton
{
    public override bool IsAvailable(IAllyUnit unit)
    {
        if (unit is Minion minion)
            return minion.UseFindTarget;
        // (2026-11-30) 슬라임(킹): 용사가 타겟을 노리지 않으면(가디언 쉴드 회전 방패) 숨김
        if (unit is Slime slime && slime.abilityInventory != null)
        {
            HeroSlimeAbility hero = slime.abilityInventory.Get<HeroSlimeAbility>();
            return hero == null || hero.UseFindTarget;
        }
        return true;
    }

    protected override void SetNext()
    {
        if (targetAlly is Minion fixedMinion && fixedMinion.FixedTargetTextKey != null)
            return; // (2026-12-05) 고정 글씨 (쏘나 깃발 위치): 눌러도 동작 없음
        int nextFindTargetTypeIdx = ((int)targetAlly.FindTargetType + 1) % (int)FindTargetType.Count;
        targetAlly.SetFindTargetType((FindTargetType)nextFindTargetTypeIdx);
    }

    protected override string GetText()
    {
        if (targetAlly is Minion fixedMinion && fixedMinion.FixedTargetTextKey != null)
            return TranslateManager.GetText(fixedMinion.FixedTargetTextKey);
        switch (targetAlly.FindTargetType)
        {
            case FindTargetType.Closest: return TranslateManager.GetText("FindTarget.Closest");
            case FindTargetType.HighHp: return TranslateManager.GetText("FindTarget.HighHp");
            case FindTargetType.First: return TranslateManager.GetText("FindTarget.First");
            default: return targetAlly.FindTargetType.ToString();
        }
    }
}
