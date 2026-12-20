using System.Collections.Generic;
using UnityEngine;
// StackDotEffect.cs — (2026-11-28) 화상(FlameEffect)·출혈(BleedEffect) 공용: 중첩 지속 피해. 아래 규칙은 원래 화상 규칙
// (2026-11-26) 화상 최대 MAX_STACK(3)중첩. 걸릴 때마다 중첩 하나 (피해·남은 시간은 중첩마다 따로 흐름)
// - 중첩이 3개 미만이면 추가
// - 3개 다 찼으면 새 화상 피해가 가장 약한 중첩보다 세면 그 중첩과 교체(시간도 새로), 같거나 약하면 무시
// - 피해 = 중첩 피해 합 (1초마다, 2026-12-10 이전 0.5초), 중첩은 각자 시간이 끝나면 빠지고 다 빠지면 화상 해제
// 예) 10초 화상 피해 2,3,4,1,5가 1초 간격 → 3초까지 2+3+4 = 9 / 4초의 1은 무시 / 5초의 5는 2와 교체 → 3+4+5 = 12
// (이전: 하나만, 다시 걸리면 시간 갱신 + 센 피해로 교체)
public abstract class StackDotEffect : StatusEffect
{
    public const int MAX_STACK = 3;

    protected class Stack
    {
        public float dps;
        public float remaining;
        public IAllyUnit source;
    }

    protected readonly List<Stack> stacks = new List<Stack>();
    float damageTimer;
    IHittable hittable;
    DamageData damageData = new DamageData();

    // (2026-12-10 사용자) 피해 간격 = 모든 도트 1초 (초당 피해, 이전 2026-12-05: 0.5초) · 방어 타입 배율 무시 (고정 피해: 정예 출혈)
    public const float TICK_INTERVAL = 1f;
    protected bool ignoreDefence;
    // 한 번(TICK_INTERVAL 1초) 피해 = 중첩 값 × 이 값. (2026-12-10) 화상·출혈 모두 중첩 값 = 초당 피해
    protected virtual float TickDamageMul => 1f;
    class FixedDamageData : DamageData { public override bool IgnoreDefence => true; }

    readonly float initDps;
    readonly IAllyUnit initSource;

    public int StackCount => stacks.Count;
    // 지금 들어가는 피해 (중첩 합)
    public float DamagePerSecond
    {
        get
        {
            float sum = 0f;
            foreach (Stack s in stacks)
                sum += s.dps;
            return sum;
        }
    }
    // (2026-12-16 사용자) 남은 지속 피해 합 (중첩마다 초당 피해 × 남은 초) — 상처 찢기
    public float RemainingDamage
    {
        get
        {
            float sum = 0f;
            foreach (Stack s in stacks)
                sum += s.dps * Mathf.Max(0f, s.remaining) * TickDamageMul;
            return sum;
        }
    }
    // 가장 센 중첩을 건 아군 (없으면 null)
    public IAllyUnit Source
    {
        get
        {
            Stack best = null;
            foreach (Stack s in stacks)
                if (best == null || s.dps > best.dps)
                    best = s;
            return best?.source;
        }
    }

    // source = 화상을 건 아군 (피해 집계용, 없으면 null)
    protected StackDotEffect(float duration, float dps, IAllyUnit source, AttackType attackType)
    {
        this.duration = duration;
        this.remainingTimer = duration;
        initDps = dps;
        initSource = source;
        damageData.attackType = attackType;
    }

    public override void OnApply(StatusEffect effect, StatusEffectHandler handler)
    {
        hittable = handler.GetComponent<IHittable>();
        if (ignoreDefence && damageData is not FixedDamageData)
            damageData = new FixedDamageData { attackType = damageData.attackType };
        if (effect is StackDotEffect f)
            AddStack(f.initDps, f.duration, f.initSource);
    }

    protected void AddStack(float dps, float time, IAllyUnit source)
    {
        if (stacks.Count < MAX_STACK)
        {
            stacks.Add(new Stack { dps = dps, remaining = time, source = source });
        }
        else
        {
            Stack weakest = stacks[0];
            foreach (Stack s in stacks)
                if (s.dps < weakest.dps)
                    weakest = s;
            if (dps <= weakest.dps)
                return; // 가장 약한 중첩보다 약하거나 같으면 무시
            weakest.dps = dps;
            weakest.remaining = time;
            weakest.source = source;
        }
        RefreshRemaining();
    }

    // 화상 전체 남은 시간 = 가장 오래 남은 중첩 (StatusEffectHandler가 0이 되면 해제)
    void RefreshRemaining()
    {
        float max = 0f;
        foreach (Stack s in stacks)
            max = Mathf.Max(max, s.remaining);
        remainingTimer = max;
    }

    public override void OnRemove(StatusEffectHandler handler)
    {
        stacks.Clear();
    }

    public override void OnUpdate(StatusEffectHandler handler)
    {
        float dt = Time.deltaTime;
        for (int i = stacks.Count - 1; i >= 0; i--)
        {
            stacks[i].remaining -= dt;
            if (stacks[i].remaining <= 0f)
                stacks.RemoveAt(i);
        }
        RefreshRemaining();
        if (stacks.Count == 0)
            return;

        if (damageTimer >= TICK_INTERVAL)
        {
            damageTimer = 0f;
            DealDamage();
        }
        damageTimer += dt;
    }

    // 피해 집계가 맞게 건 아군마다 한 번씩 (같은 미니언이 건 중첩은 합쳐서 한 번)
    void DealDamage()
    {
        if (hittable == null)
            return;
        for (int i = 0; i < stacks.Count; i++)
        {
            IAllyUnit src = stacks[i].source;
            bool done = false;
            for (int j = 0; j < i; j++)
                if (stacks[j].source == src) { done = true; break; }
            if (done)
                continue;
            float sum = 0f;
            for (int j = i; j < stacks.Count; j++)
                if (stacks[j].source == src)
                    sum += stacks[j].dps;
            damageData.damage = sum * TickDamageMul * ItemSupply.GetDotDamageMul(hittable as Enemy); // (2026-12-15) 상점 아이템 도트 증폭
            damageData.source = src;
            hittable.TakeDamage(damageData);
            if (hittable is MonoBehaviour mb && (mb == null || !mb.isActiveAndEnabled))
                return; // 죽었으면 그만
        }
    }
}
