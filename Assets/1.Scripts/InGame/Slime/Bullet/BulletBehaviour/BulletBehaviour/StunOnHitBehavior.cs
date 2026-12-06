using UnityEngine;

// 적중 시 chance(0~1) 확률로 스턴 (chance 생략 시 항상). 엘리트/보스는 시간 절반 (StatusEffectHandler)
public class StunOnHitBehavior : IBulletBehavior
{
    public int ApplyOrder => 0;
    readonly float duration;
    readonly float chance;
    readonly bool freeze; // (2026-12-06) true = 빙결(얼음 스턴, FreezeEffect) — 얼음 결정 표시

    public StunOnHitBehavior(float d, float chance = 1f, bool freeze = false)
    {
        duration = d;
        this.chance = chance;
        this.freeze = freeze;
    }

    public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
    {
        if (chance < 1f && Random.value >= chance)
            return true;
        if (hit is Enemy enemy) // 엘리트/보스는 StatusEffectHandler에서 시간 절반
            enemy.GetComponent<StatusEffectHandler>()?.Apply(freeze ? new FreezeEffect(duration) : new StunEffect(duration));
        return true;
    }

}
