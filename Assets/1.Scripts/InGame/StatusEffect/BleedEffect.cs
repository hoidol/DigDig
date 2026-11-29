// (2026-11-28) 출혈 (제일검): 물리 중첩 지속 피해. 화상과 같은 규칙 (StackDotEffect: 최대 3중첩, 0.5초마다 중첩 피해 합, 다 차면 약한 중첩 교체)
// 화상과는 따로 쌓임 (StatusEffectHandler는 타입이 같을 때만 합침). 표시 = 적 StatusEffect 프리팹에 "Bleed" 표시가 있으면 그걸 씀 (지금은 없음)
public class BleedEffect : StackDotEffect
{
    public override string EffectKey => "Bleed";

    // tickDamage = 0.5초마다 들어가는 피해 (화상의 dps와 같은 자리)
    public BleedEffect(float duration, float tickDamage, IAllyUnit source = null) : base(duration, tickDamage, source, AttackType.Physic) { }
}
