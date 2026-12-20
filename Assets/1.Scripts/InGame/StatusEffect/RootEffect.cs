using UnityEngine;

// (2026-12-02) 속박 (잎새 Vine 미니언 씨앗탄·잎새목 덩굴): 이동속도 × slowRate + 1초마다 지속 피해(마법, 초당 dps)
// 중첩 없음 — 다시 걸리면 감속은 강한 쪽(작은 값), 피해는 센 쪽, 남은 시간은 긴 쪽 (빙결·고정 둔화와 같은 규칙)
// 감속은 다른 감속(슬로우 중첩·빙결·진흙·고정 둔화)과 곱함 (StatusEffectHandler.RootSlowRate)
// 표시 = 적 발밑 초록 고리 (EffectKey "Root", 적 프리팹에 "Root" 표시가 없으면 실행 중 SlowFeetView를 초록으로 붙임)
public class RootEffect : StatusEffect
{
    public const string EFFECT_KEY = "Root";
    public static readonly Color VIEW_COLOR = new Color(0.45f, 0.9f, 0.35f, 0.95f);
    const float TICK_INTERVAL = 1f; // (2026-12-10 사용자) 1초마다 초당 피해 (이전 0.5초마다 절반)

    public override string EffectKey => EFFECT_KEY;
    public float slowRate;
    public float dps;
    IAllyUnit source;

    IHittable hittable;
    readonly DamageData damageData = new DamageData { attackType = AttackType.Magic };
    float tickTimer;

    // slowRate = 이동속도 배율 (0.5 = 50% 감소), dps = 초당 피해, source = 건 아군 (피해 집계)
    public RootEffect(float duration, float slowRate, float dps, IAllyUnit source = null)
    {
        this.duration = duration;
        this.remainingTimer = duration;
        this.slowRate = slowRate;
        this.dps = dps;
        this.source = source;
    }

    public override void OnApply(StatusEffect effect, StatusEffectHandler handler)
    {
        hittable = handler.GetComponent<IHittable>();
        if (effect != this && effect is RootEffect other)
        {
            slowRate = Mathf.Min(slowRate, other.slowRate);
            if (other.dps >= dps)
            {
                dps = other.dps;
                source = other.source;
            }
            remainingTimer = Mathf.Max(remainingTimer, other.duration);
            duration = Mathf.Max(duration, other.duration);
        }
        handler.RootSlowRate = slowRate;
    }

    public override void OnRemove(StatusEffectHandler handler)
    {
        handler.RootSlowRate = 1f;
    }

    public override void OnUpdate(StatusEffectHandler handler)
    {
        tickTimer += Time.deltaTime;
        if (tickTimer < TICK_INTERVAL)
            return;
        tickTimer = 0f;
        if (hittable == null || dps <= 0f)
            return;
        damageData.damage = dps * TICK_INTERVAL * ItemSupply.GetDotDamageMul(hittable as Enemy); // (2026-12-15) 상점 아이템 도트 증폭
        damageData.source = source;
        hittable.TakeDamage(damageData);
    }
}
