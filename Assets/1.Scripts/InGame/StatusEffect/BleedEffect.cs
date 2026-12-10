using UnityEngine;

// (2026-11-28) 출혈 (제일검). (2026-11-30) 출혈은 하나로 통일
//   (2026-12-10 사용자) 피해 간격 1초 (값 = 초당 피해). 정예 출혈 = 2초 동안 1초마다 올림(용사 레벨 / 2) × 2 (총 피해는 이전 0.5초 간격과 같게)
//   (2026-12-05, 시트) DURATION(2)초 동안 0.5초마다 고정 피해 올림(용사 레벨 / 2) (이전: 4초 동안 1초마다)
//   방어 타입 배율 무시, 최대 3중첩 (StackDotEffect: 다 차면 약한 중첩 교체), 화상과는 따로 쌓임
//   거는 곳: 제일검 정예 버프(EliteHitEffect, 미니언 공격 시 확률) · 제일검 검기 질주(50% 확률)
//   (이전: 3초, 0.5초마다 슬라임 공격력 20% / 정예 출혈 EliteBleedEffect 따로)
//   표시 = 적 StatusEffect 프리팹의 "Bleed" 표시 (2026-11-30 프리팹에 추가됨, StatusEffectHandler.Init), 없을 때만 BleedDropsView(빨간 핏방울)
public class BleedEffect : StackDotEffect
{
    public const string EFFECT_KEY = "Bleed";
    public const float DURATION = 2f;
    public override string EffectKey => EFFECT_KEY;

    // 초당 피해 = 올림(용사 레벨 / 2) × 2 (2026-12-10: 간격 0.5초 → 1초, 총 피해 유지)
    public static float GetDamage(int heroLevel) => Mathf.Ceil(Mathf.Max(1, heroLevel) / 2f) * 2f;

    // 지금 용사 레벨 기준 출혈 (source = 건 아군, 피해 집계용)
    public static BleedEffect Create(IAllyUnit source) =>
        new BleedEffect(DURATION, GetDamage(HeroSlimeAbility.GetHeroLevel(Slime.Instance)), source);

    // damagePerTick = 1초마다(초당) 들어가는 피해 (2026-12-10, 이전 0.5초마다)
    public BleedEffect(float duration, float damagePerTick, IAllyUnit source = null) : base(duration, damagePerTick, source, AttackType.Physic)
    {
        ignoreDefence = true;
        TickDamage = damagePerTick;
        From = source;
    }

    public readonly float TickDamage;
    public readonly IAllyUnit From;

    // (2026-12-08 사용자) 출혈이 걸릴 때 로그 (StatusEffectHandler.Apply에서 실제로 걸린 뒤)
    public static void LogApplied(BleedEffect applied, StatusEffectHandler handler, int stackCount)
    {
        string from = applied.From switch
        {
            Minion m => $"정예 버프(미니언 {m.name})",
            Slime => "검기 질주(용사)",
            Component c => c.name,
            _ => "없음",
        };
        Debug.Log($"[Bleed] {handler.name} 출혈 적용 · 출처 {from} · 1초마다 {applied.TickDamage} · {applied.duration}초 · 중첩 {stackCount}/{MAX_STACK}");
    }
}
