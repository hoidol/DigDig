// (2026-12-14 사용자) 슬라임이 피해를 입으면 용사 스킬 "쿨타임"(= 충전 중인 에너지 1개)이 즉시 참
//   에너지가 가득이면 아무 일 없음. 스킬을 아직 해방하지 않았으면(최대 0개) 아무 일 없음
public class HurtChargeItem : Item
{
    public override void OnSlimeDamaged(float amount)
    {
        HeroSlimeAbility hero = Hero;
        if (hero == null || hero.IsFull || amount <= 0f)
            return;
        hero.AddChargeTime(hero.ChargeTime - hero.ChargeProgress + 0.001f);
    }
}
