using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System;
public class StatusEffectHandler : MonoBehaviour
{
    [field: SerializeField] public bool IsStunned { get; set; }
    [field: SerializeField] public bool IsShielded { get; set; }
    public const int MAX_SLOW_STACK = 3;
    const float SLOW_RATE_PER_STACK = 0.7f;
    [field: SerializeField] public int SlowStack { get; set; } // 슬로우 중첩 (빙결은 2026-11-19부터 별도 ChillSlowRate)
    [field: SerializeField] public float ChillSlowRate { get; set; } = 1f; // 빙결 이동속도 배율 (ChillEffect, 중첩 없이 가장 강한 값)
    [field: SerializeField] public float MudSlow { get; set; } // 진흙 감속 비율 (MudEffect, 0~0.8)
    [field: SerializeField] public float FixedSlowRate { get; set; } = 1f; // (2026-11-25) 고정 비율 둔화 (FixedSlowEffect, 기사 칼날 회오리 등). 중첩 없이 가장 강한 값
    [field: SerializeField] public float RootSlowRate { get; set; } = 1f; // (2026-12-02) 속박 감속 (RootEffect, 잎새). 중첩 없이 가장 강한 값
    // 이동속도 배율 = 슬로우 중첩 × 빙결 × 진흙 감속 × 고정 둔화 × 속박
    public float SlowRate => Mathf.Pow(SLOW_RATE_PER_STACK, Mathf.Min(SlowStack, MAX_SLOW_STACK)) * ChillSlowRate * (1f - MudSlow) * FixedSlowRate * RootSlowRate;
    [field: SerializeField] public float StigmaDamageMul { get; set; } = 1f;   // 낙인으로 받는 피해 배율 (Enemy.TakeDamage)
    [field: SerializeField] public float CurseDamageMul { get; set; } = 1f;    // (2026-11-25) 저주(네크로멘서 스킬)로 받는 피해 배율, 낙인과 곱함

    // 방어막 소모 시도. 막으면 true 반환
    public bool TryBlock()
    {
        if (!IsShielded) return false;

        var shield = effects.FirstOrDefault(e => e is ShieldEffect) as ShieldEffect;
        shield?.Consume(this);
        return true;
    }
    public bool OnDebuff() //디버프(화염 독 스턴 등) 적용 중이면
    {
        return effects.Count > 0;
    }

    // (2026-12-28) 화상·출혈·독 같은 지속 피해가 걸려 있음 (적 특성 재생이 멈춤)
    public bool HasDotEffect()
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] is StackDotEffect || effects[i] is PoisonEffect) return true;
        return false;
    }

    public bool HasEffect(string effectKey) // 특정 이펙트 보유 여부
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i].EffectKey == effectKey) return true;
        return false;
    }
    [SerializeField] List<StatusEffect> effects = new List<StatusEffect>();
    public IReadOnlyList<StatusEffect> Effects => effects; // 권능 전염의 성배
    Dictionary<string, List<StatusEffectView>> activeEffects = new();
    public void Init()
    {
        // Debug.Log("StatusEffectHandler Init()1");
        if (activeEffects.Count <= 0)
        {
            StatusEffectView[] views = GetComponentsInChildren<StatusEffectView>();

            // Debug.Log($"StatusEffectHandler Init() {views.Length}");
            foreach (StatusEffectView view in views)
            {
                if (!activeEffects.ContainsKey(view.effectKey))
                {
                    activeEffects[view.effectKey] = new List<StatusEffectView>();
                }
                activeEffects[view.effectKey].Add(view);
                view.gameObject.SetActive(false);
            }
            // (2026-11-25) 둔화 발밑 표시: 프리팹에 없으면 기본 모양을 붙임
            if (!activeEffects.ContainsKey(SlowEffect.EFFECT_KEY))
                activeEffects[SlowEffect.EFFECT_KEY] = new List<StatusEffectView> { SlowFeetView.Create(transform) };
            // (2026-11-30) 출혈 핏방울 표시: 프리팹에 없으면 기본 모양을 붙임
            if (!activeEffects.ContainsKey(BleedEffect.EFFECT_KEY))
                activeEffects[BleedEffect.EFFECT_KEY] = new List<StatusEffectView> { BleedDropsView.Create(transform) };
            // (2026-12-06 사용자) 빙결(FreezeEffect = 얼음 스턴) = 어는 것처럼 발밑부터 얼음 결정이 솟아 감쌈. 프리팹에 "Freeze" 표시가 없으면 기본 모양
            if (!activeEffects.ContainsKey(FreezeEffect.EFFECT_KEY))
                activeEffects[FreezeEffect.EFFECT_KEY] = new List<StatusEffectView> { FrostEncaseView.Create(transform, FreezeEffect.EFFECT_KEY) };
            // (2026-12-05) 속박 표시 = 발밑에서 덩굴이 살짝 자라 오름 (이전: 초록 고리). 프리팹에 "Root" 표시가 없으면 기본 모양
            if (!activeEffects.ContainsKey(RootEffect.EFFECT_KEY))
                activeEffects[RootEffect.EFFECT_KEY] = new List<StatusEffectView> { FrostEncaseView.Create(transform, RootEffect.EFFECT_KEY, true) }; // (2026-12-09 사용자) 속박 = 빙결 결정 모양을 초록 넝쿨로 (이전 RootVineView 그림)
        }
        Reset();
    }

    // 적용 중인 상태이상 전부 해제 (풀링 재소환 시 이전 상태이상이 남지 않도록)
    public void Reset()
    {
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            effects[i].OnRemove(this);
            StopEffect(effects[i]);   // 파티클 해제
        }
        effects.Clear();

        IsStunned = false;
        IsShielded = false;
        SlowStack = 0;
        ChillSlowRate = 1f;
        MudSlow = 0f;
        FixedSlowRate = 1f;
        RootSlowRate = 1f;
        StigmaDamageMul = 1f;
        CurseDamageMul = 1f;
    }

    public bool HasStunExcept(StatusEffect e)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] != e && effects[i] is StunEffect)
                return true;
        return false;
    }

    // 엘리트/보스는 스턴 시간 절반 (모든 스턴 공통)
    public const float BIG_ENEMY_STUN_DURATION_MUL = 0.5f;
    // (2026-12-08 사용자) 엘리트/보스는 둔화(느려지는 양) 절반: 이동속도 배율 0.2(80% 느려짐) → 0.6(40% 느려짐). 모든 둔화 합친 값에 적용
    public const float BIG_ENEMY_SLOW_AMOUNT_MUL = 0.5f;
    public static float ToBigEnemySlowRate(float slowRate) => 1f - (1f - Mathf.Clamp01(slowRate)) * BIG_ENEMY_SLOW_AMOUNT_MUL;

    public void Apply(StatusEffect effect)
    {
        // (2026-12-07) 보스 너프 면역 쉴드 중엔 새 상태이상 안 걸림 (걸려 있던 건 쉴드가 켜질 때 Reset)
        if (TryGetComponent(out StrongEnemyGuard guard) && guard.enabled && guard.BlocksDebuff)
        {
            guard.OnBlocked(transform.position + Vector3.up);
            return;
        }
        if (TryGetComponent(out Enemy traitEnemy))
            EnemyTrait.ModifyStatus(traitEnemy, effect); // (2026-12-28 사용자) 맵 고유 특성 냉기 저항: 냉기 슬로우 세기·빙결 시간 절반
        if (effect is StunEffect stun && !stun.fullOnBigEnemy && TryGetComponent(out Enemy enemy) && enemy.IsEliteOrBoss)
        {
            effect.duration *= BIG_ENEMY_STUN_DURATION_MUL;
            effect.remainingTimer = effect.duration;
        }

        // 같은 타입이 이미 있으면 시간만 갱신
        // Debug.Log($"{effect.EffectKey} 적용 대상{gameObject.name}");
        var existing = effects.FirstOrDefault(e => e.GetType() == effect.GetType());
        if (existing != null)
        {
            existing.OnApply(effect, this);
            if (effect is BleedEffect b1) BleedEffect.LogApplied(b1, this, ((BleedEffect)existing).StackCount);
            return;
        }


        effects.Add(effect);
        effect.OnApply(effect, this);
        if (effect is BleedEffect b2) BleedEffect.LogApplied(b2, this, b2.StackCount);

        PlayEffect(effect);      // 파티클 시작
    }

    void PlayEffect(StatusEffect effect)
    {
        if (effect.EffectKey == null) return;

        // EffectManager에서 파티클 가져와서 대상에 붙이기
        if (!activeEffects.TryGetValue(effect.EffectKey, out var views)) return;

        foreach (var view in views) view.Play();
    }

    void Update()
    {
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            effects[i].remainingTimer -= Time.deltaTime;
            effects[i].OnUpdate(this);

            if (effects[i].IsExpired)
            {
                effects[i].OnRemove(this);
                StopEffect(effects[i]);   // 파티클 해제
                effects.RemoveAt(i);
            }
        }
    }

    // (2026-11-28) 효과를 바로 없앰 (화염술사 화염 폭발 = 화상 소모). 없으면 false
    public bool RemoveEffect(StatusEffect effect)
    {
        int i = effect != null ? effects.IndexOf(effect) : -1;
        if (i < 0)
            return false;
        effect.OnRemove(this);
        effects.RemoveAt(i);
        StopEffect(effect);
        return true;
    }

    public void StopEffect(StatusEffect effect)
    {
        if (effect.EffectKey == null) return;
        // 같은 표시를 쓰는 다른 효과가 아직 남아 있으면 끄지 않음 (슬로우 중첩 + 고정 둔화)
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] != effect && effects[i].EffectKey == effect.EffectKey)
                return;
        if (!activeEffects.TryGetValue(effect.EffectKey, out var views)) return;

        foreach (var view in views) view.Stop();
    }
}
