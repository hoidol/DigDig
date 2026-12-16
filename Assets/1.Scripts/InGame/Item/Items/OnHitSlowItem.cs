using UnityEngine;

// (2026-12-14 사용자) 진흙: 공격이 맞으면 Values[0]% 확률로 Values[1]초 동안 이동 속도 Values[2]% 감소 (FixedSlowEffect, 중첩 없음)
public class OnHitSlowItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!IsTargetAttacker(damage) || enemy.statusEffectHandler == null)
            return;
        if (Random.Range(0f, 100f) < Value(0))
        {
            enemy.statusEffectHandler.Apply(new FixedSlowEffect(Value(1, 3f), Mathf.Clamp01(1f - Value(2, 60f) / 100f)));
            Proc();
        }
    }
}
