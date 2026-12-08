using UnityEngine;

public class SlowOnHitBehavior : IBulletBehavior
{
    public int ApplyOrder => 0;    
    readonly float chance;
    readonly float duration;
    readonly float slowAmount; // (2026-12-07) 0~1 = 느려지는 양 → 고정 둔화(FixedSlowEffect), 음수 = 슬로우 중첩(SlowEffect)

    public SlowOnHitBehavior(float chance, float duration, float slowAmount = -1f)
    {
        this.chance = chance;
        this.duration = duration;
        this.slowAmount = slowAmount;
    }

    public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
    {
        if (Random.value <= chance && hit is Enemy enemy)
        {
            var handler = enemy.GetComponent<StatusEffectHandler>();
            if (handler != null)
                handler.Apply(slowAmount >= 0f
                    ? new FixedSlowEffect(duration, Mathf.Clamp01(1f - slowAmount))
                    : new SlowEffect(duration));
        }
        return true;
    }


}
