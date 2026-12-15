using UnityEngine;

// (2026-12-14 사용자) 짱돌: 공격이 맞으면 Values[0]% 확률로 Values[1]초 스턴 (StunEffect 규칙 그대로 = 강적은 StunEffect가 줄임)
public class OnHitStunItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!IsTargetAttacker(damage) || enemy.statusEffectHandler == null)
            return;
        if (Random.Range(0f, 100f) < Value(0))
            enemy.statusEffectHandler.Apply(new StunEffect(Value(1, 1f)));
    }
}
