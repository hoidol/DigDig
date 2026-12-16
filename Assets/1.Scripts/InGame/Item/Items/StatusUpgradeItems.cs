using System.Collections.Generic;
using UnityEngine;

// (2026-12-16 사용자) 상태이상 강화 아이템: 화상·냉기·출혈·전기에 걸린 적을 치면 더 센 효과로 바뀜
//   레어 4 (합성 없음, 보급 뽑기) = 그 상태이상을 거는 아군(용사 또는 장착 미니언)이 있을 때만 진열 (CSV AnyTags)
//     불씨 폭발(Burn) · 혹한(Frost) · 상처 찢기(Bleed) · 벼락(조건 없음 = 스스로 전기 공격)
//   에픽 5 (일반 2 + 레어 1) = 연옥 · 절대영도 · 과다출혈 · 폭풍 전선 · 원소 공명
//   레전드 2 (에픽 2 + 레어/일반 1) = 천벌 · 역병
//   전기 공격 = 전기(Electric) 태그 미니언(플래시·크랙)의 공격 + 벼락·천벌 번개 (Item.IsElectricAttack)

// ================= 레어 =================

// 불씨 폭발: 용사가 화상 걸린 적을 치면 Values[0]% 확률로 반경 Values[2] 폭발 (공격력 Values[1]%)
public class EmberBurstItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage) || !IsBurning(enemy) || !Roll(Value(0, 15f)))
            return;
        DealAreaDamage(enemy.transform.position, Value(2, 1f), AttackPower * Value(1, 40f) / 100f);
        Proc();
    }
}

// 혹한: 용사가 냉기 걸린 적을 치면 Values[0]% 확률로 Values[1]초 빙결 (같은 적은 Values[2]초에 한 번)
public class DeepFreezeItem : Item
{
    readonly Dictionary<Enemy, float> nextTime = new Dictionary<Enemy, float>();

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage) || !IsChilled(enemy) || IsFrozen(enemy))
            return;
        if (nextTime.TryGetValue(enemy, out float t) && Time.time < t)
            return;
        if (!Roll(Value(0, 20f)))
            return;
        nextTime[enemy] = Time.time + Value(2, 4f);
        enemy.ApplyStatusEffect(new FreezeEffect(Value(1, 1f)));
        Proc();
    }

    public override void OnWaveStart(int waveIdx) => nextTime.Clear();
}

// 상처 찢기: 용사가 출혈 걸린 적을 치면 Values[0]% 확률로 남은 출혈 피해 합 + Values[1]%를 한 번에 주고 출혈 해제
public class WoundRipItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage) || !Roll(Value(0, 25f)))
            return;
        BleedEffect bleed = FindEffect<BleedEffect>(enemy);
        if (bleed == null)
            return;
        float total = bleed.RemainingDamage * (1f + Value(1, 50f) / 100f);
        enemy.statusEffectHandler.RemoveEffect(bleed);
        EffectManager.Instance?.Play(EffectType.HitSpark, enemy.transform.position, 1.2f, new Color(1f, 0.25f, 0.25f));
        DealItemDamage(enemy, total);
        Proc();
    }
}

// 벼락: 용사 공격 시 Values[0]% 확률로 맞은 적 자리에 좁은 범위(반경 Values[2]) 번개 (공격력 Values[1]%, 전기 공격)
public class ThunderboltItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage) || !Roll(Value(0, 15f)))
            return;
        Vector2 pos = enemy.transform.position;
        EffectManager.Instance?.Play(EffectType.Thunder, pos);
        float dmg = AttackPower * Value(1, 50f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Value(2, 0.8f)))
            DealElectricDamage(e, dmg);
        Proc();
    }
}

// ================= 에픽 =================

// 연옥: 화상 걸린 적이 죽으면 반경 Values[0] 폭발 (공격력 Values[1]%) + 주변 적에게 Values[2]초 화상 (초당 공격력 Values[3]%)
//   폭발로 죽은 적은 다시 터지지 않음 (한 번에 줄줄이 터지는 것 방지)
public class PurgatoryItem : Item
{
    bool exploding;

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (exploding || !IsBurning(enemy))
            return;
        exploding = true;
        try
        {
            Vector2 pos = enemy.transform.position;
            EffectManager.Instance?.Play(EffectType.Explosion, pos);
            float dmg = AttackPower * Value(1, 50f) / 100f;
            float dps = AttackPower * Value(3, 15f) / 100f;
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Value(0, 1.5f)))
            {
                if (e == enemy)
                    continue;
                DealItemDamage(e, dmg);
                if (e != null && e.CurHp > 0f)
                    e.ApplyStatusEffect(new FlameEffect(Value(2, 3f), dps, slime));
            }
            Proc();
        }
        finally { exploding = false; }
    }
}

// 절대영도: 빙결된 적에게 용사 피해 +Values[0]%, 용사가 빙결된 적을 치면 산산조각 (같은 적은 Values[5]초에 한 번)
//   = 반경 Values[2] 주변 적에게 공격력 Values[1]% + 맞은 적마다 Values[3]% 확률로 Values[4]초 빙결
public class AbsoluteZeroItem : Item
{
    readonly Dictionary<Enemy, float> nextTime = new Dictionary<Enemy, float>();

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.bySlime && IsFrozen(hit.enemy))
            hit.damageMul *= 1f + Value(0, 30f) / 100f;
    }

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage) || !IsFrozen(enemy))
            return;
        if (nextTime.TryGetValue(enemy, out float t) && Time.time < t)
            return;
        nextTime[enemy] = Time.time + Value(5, 2f);
        Vector2 pos = enemy.transform.position;
        EffectManager.Instance?.Play(EffectType.SnowBurst, pos, 1.5f);
        float dmg = AttackPower * Value(1, 60f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Value(2, 1.2f)))
        {
            if (e == enemy)
                continue;
            DealItemDamage(e, dmg);
            if (e != null && e.CurHp > 0f && Roll(Value(3, 10f)))
                e.ApplyStatusEffect(new FreezeEffect(Value(4, 1f)));
        }
        Proc();
    }

    public override void OnWaveStart(int waveIdx) => nextTime.Clear();
}

// 과다출혈: 출혈이 Values[0]중첩 쌓인 적은 출혈이 터져 최대 체력 Values[1]% 피해 (강적은 절반) + 출혈 해제
//   누가 건 출혈이든 (미니언 포함), 0.2초마다 확인
public class HemorrhageItem : Item
{
    const float SCAN_INTERVAL = 0.2f;
    float scanTimer;

    public override void Tick(float dt)
    {
        if (!IsWave)
            return;
        scanTimer += dt;
        if (scanTimer < SCAN_INTERVAL)
            return;
        scanTimer = 0f;
        int need = Mathf.Clamp(Mathf.RoundToInt(Value(0, 3f)), 1, StackDotEffect.MAX_STACK);
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
        {
            if (e == null || e.CurHp <= 0f || e.IsDying)
                continue;
            BleedEffect bleed = FindEffect<BleedEffect>(e);
            if (bleed == null || bleed.StackCount < need)
                continue;
            float ratio = Value(1, 8f) / 100f * (IsStrong(e) ? 0.5f : 1f);
            e.statusEffectHandler.RemoveEffect(bleed);
            EffectManager.Instance?.Play(EffectType.SmallExplosion, e.transform.position, 1f, new Color(0.85f, 0.1f, 0.1f));
            DealItemDamage(e, e.MaxHp * ratio);
            Proc();
        }
    }
}

// 폭풍 전선: 전기 공격이 상태이상 걸린 적에게 맞으면 Values[0]% 확률로 Values[1]초 스턴
//   강적은 확률 절반 + Values[2]초 스턴 (강적 스턴 절반 규칙 대신 이 값 그대로)
public class StormFrontItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!IsElectricAttack(damage) || AilmentCount(enemy) == 0)
            return;
        bool strong = IsStrong(enemy);
        float chance = Value(0, 20f) * (strong ? 0.5f : 1f);
        if (!Roll(chance))
            return;
        enemy.ApplyStatusEffect(new StunEffect(strong ? Value(2, 0.1f) : Value(1, 0.3f), true));
        Proc();
    }
}

// 원소 공명: 상태이상이 2종류 이상인 적에게 용사 피해 +Values[0]%, 3종류 이상이면 확정 치명타
public class ElementResonanceItem : Item
{
    public override void BeforeHit(ItemHitContext hit)
    {
        if (!hit.bySlime)
            return;
        int n = AilmentCount(hit.enemy);
        if (n < 2)
            return;
        hit.damageMul *= 1f + Value(0, 40f) / 100f;
        if (n >= 3)
            hit.data.critChance += 100f; // 이 적중에만 (ItemShop.RestoreHit)
    }
}

// ================= 레전드 =================

// 천벌: 스턴·빙결된 적에게 Values[0]초마다 번개 (공격력 Values[1]%, 전기 공격) + Values[2]초 스턴 (강적은 절반)
public class JudgmentItem : Item
{
    const float SCAN_INTERVAL = 0.2f;
    float scanTimer;
    readonly Dictionary<Enemy, float> nextTime = new Dictionary<Enemy, float>();

    public override void Tick(float dt)
    {
        if (!IsWave)
            return;
        scanTimer += dt;
        if (scanTimer < SCAN_INTERVAL)
            return;
        scanTimer = 0f;
        float dmg = AttackPower * Value(1, 80f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
        {
            if (e == null || e.CurHp <= 0f || e.IsDying || !IsStunned(e))
                continue;
            if (nextTime.TryGetValue(e, out float t) && Time.time < t)
                continue;
            nextTime[e] = Time.time + Value(0, 2f);
            EffectManager.Instance?.Play(EffectType.ThunderBlue, e.transform.position);
            DealElectricDamage(e, dmg);
            if (e.CurHp > 0f)
                e.ApplyStatusEffect(new StunEffect(Value(2, 0.5f)));
            Proc();
        }
    }

    public override void OnWaveStart(int waveIdx) => nextTime.Clear();
}

// 역병: 상태이상 걸린 적이 죽으면 반경 Values[1] 안 가까운 적 Values[0]기에게 걸려 있던 상태이상을 남은 시간 그대로 옮김
//   (화상·출혈·냉기·둔화·진흙·속박·독. 스턴·빙결은 안 옮김) 옮겨 붙은 적이 그 자리에서 죽어도 다시 퍼지지 않음
public class PlagueItem : Item
{
    const float MIN_REMAIN = 0.3f;
    bool spreading;
    readonly List<StatusEffect> copies = new List<StatusEffect>();

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (spreading || enemy == null || enemy.statusEffectHandler == null)
            return;
        IReadOnlyList<StatusEffect> list = enemy.statusEffectHandler.Effects;
        bool any = false;
        for (int i = 0; i < list.Count; i++)
            if (CanCopy(list[i])) { any = true; break; }
        if (!any)
            return;
        List<Enemy> targets = NearestEnemies(enemy.transform.position, Value(1, 2f), enemy, Mathf.Max(1, Mathf.RoundToInt(Value(0, 2f))));
        if (targets.Count == 0)
            return;
        spreading = true;
        try
        {
            Vector2 from = enemy.transform.position;
            foreach (Enemy t in targets)
            {
                copies.Clear();
                for (int i = 0; i < list.Count; i++)
                {
                    StatusEffect c = Copy(list[i]);
                    if (c != null)
                        copies.Add(c);
                }
                PlayLine(from, t.transform.position, new Color(0.55f, 0.9f, 0.3f));
                foreach (StatusEffect c in copies)
                    if (t != null && t.CurHp > 0f)
                        t.ApplyStatusEffect(c);
            }
            Proc();
        }
        finally { spreading = false; }
    }

    static bool CanCopy(StatusEffect s) => s != null && !s.isBuff && s.remainingTimer >= MIN_REMAIN && !(s is StunEffect) && !(s is ShieldEffect)
        && (s is FlameEffect || s is BleedEffect || s is ChillEffect || s is RootEffect || s is FixedSlowEffect || s is PoisonEffect || s is MudEffect || s is SlowEffect);

    StatusEffect Copy(StatusEffect s)
    {
        if (!CanCopy(s))
            return null;
        float t = s.remainingTimer;
        switch (s)
        {
            case FlameEffect f: return new FlameEffect(t, f.DamagePerSecond, f.Source ?? slime);
            case BleedEffect b: return new BleedEffect(t, b.DamagePerSecond, b.Source ?? slime);
            case ChillEffect c: return new ChillEffect(t, c.slowRate);
            case RootEffect r: return new RootEffect(t, r.slowRate, r.dps, slime);
            case FixedSlowEffect fs: return new FixedSlowEffect(t, fs.slowRate);
            case PoisonEffect p: return new PoisonEffect(t, p.DamagePerTick);
            case MudEffect: return new MudEffect(t);
            case SlowEffect: return new SlowEffect(t);
        }
        return null;
    }
}
