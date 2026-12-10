using UnityEngine;

// (2026-11-30) 정예 버프 중 "공격 시 확률" 효과 (HeroData.csv EliteBuffDesc, 정예 칸 미니언만 버프로 받음)
// 미니언 공격이 적에게 맞을 때마다(Enemy.TakeDamage, 지속 피해 제외) 판정
//   가디언 쉴드 = SlowOnHitChance% 확률로 SLOW_DURATION초 이동속도 50% 감소 (FixedSlowEffect, 중첩 없음)
//   제일검     = BleedOnHitChance% 확률로 출혈 (BleedEffect: 2초 동안 1초마다 올림(용사 레벨 / 2) × 2 고정 피해, 최대 3중첩)
public static class EliteHitEffect
{
    public const float SLOW_DURATION = 2f; // 임시 (시트에 시간 없음)
    public const float SLOW_RATE = 0.5f;   // 50% 느려짐

    public static void OnHit(Enemy enemy, DamageData damage)
    {
        // 직접 공격만 (화상·출혈 같은 지속 피해는 AllyUnitDamageData가 아님)
        if (damage is not AllyUnitDamageData || damage.Attacker is not Minion minion || enemy == null)
            return;
        StatusEffectHandler handler = enemy.statusEffectHandler;
        if (handler == null)
            return;

        float slow = minion.statDic.TryGetValue(StatType.SlowOnHitChance, out float s) ? s : 0f;
        if (slow > 0f && Random.Range(0f, 100f) < slow)
            handler.Apply(new FixedSlowEffect(SLOW_DURATION, SLOW_RATE));

        float bleed = minion.statDic.TryGetValue(StatType.BleedOnHitChance, out float b) ? b : 0f;
        if (bleed > 0f && Random.Range(0f, 100f) < bleed)
            handler.Apply(BleedEffect.Create(minion));
    }
}
