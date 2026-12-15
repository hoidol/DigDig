// (2026-12-14 사용자) 정예 칸 미니언이 적을 처치할 때마다(마지막 타격, Enemy.LastAttacker) 용사 스킬 쿨타임이 Values[0]%씩 충전됨
//   = 충전 중인 에너지에 (충전 시간 × Values[0]%)만큼 더함. 에너지가 가득이거나 스킬을 아직 해방하지 않았으면 아무 일 없음
public class EliteKillChargeItem : Item
{
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!IsEliteMinion(killer))
            return;
        HeroSlimeAbility hero = Hero;
        if (hero == null || hero.IsFull)
            return;
        hero.AddChargeTime(hero.ChargeTime * Value(0, 1f) / 100f);
    }
}
