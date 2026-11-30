// 회전체 슬라임(Orbit/Mud/Shield) · 경로 순환 슬라임(Hail) 회전 방향: 시계 ↔ 반시계
// (2026-11-30) 슬라임(킹)을 고르면 용사가 IRotationDirectionUnit일 때(가디언 쉴드 회전 방패) 그 용사의 회전 방향
public class SetRotationDirectionButton : AllyOptionButton
{
    public override bool IsAvailable(IAllyUnit unit) => GetRotationUnit(unit) != null;

    static IRotationDirectionUnit GetRotationUnit(IAllyUnit unit)
    {
        if (unit is IRotationDirectionUnit r)
            return r;
        if (unit is Slime slime && slime.abilityInventory != null)
            return slime.abilityInventory.Get<HeroSlimeAbility>() as IRotationDirectionUnit;
        return null;
    }

    protected override void SetNext()
    {
        IRotationDirectionUnit unit = GetRotationUnit(targetAlly);
        unit.SetRotationDirection(unit.RotationDirection == RotationDirection.Clockwise
            ? RotationDirection.CounterClockwise
            : RotationDirection.Clockwise);
    }

    protected override string GetText()
    {
        return TranslateManager.GetText($"Rotation.{GetRotationUnit(targetAlly).RotationDirection}");
    }
}
