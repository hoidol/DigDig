using System.Collections.Generic;
using UnityEngine;

// (2026-12-29 사용자) 미니언 장비 규칙: 장착·머지 전달·스탯·피해 효과
//   - 장비는 미니언에 붙음 (Minion.gears). 미니언이 칸을 옮기면 같이 감, 팔면 사라짐
//   - 머지 = 두 미니언의 장비를 모두 결과 미니언이 받음 (칸 수 제한 없음) · 카드 합성·교체(ReplaceMinion) = 그 칸 미니언 장비를 받음
//   - 잘 맞음(공명) = 장비 ResonanceTags 중 하나라도 미니언 태그에 있으면 (속성석은 공격 타입이 같으면) → ResonanceValues로 더 세짐
//   - 효과 연결: 스탯 = Minion.UpdateMinion(ApplyStats) · 피해 배율·적중·처치 = Enemy.TakeDamage
//   - (2026-12-29 사용자) 속성석 = 공격 타입 바꾸기 → 특정 방어 타입에 피해 +% · 불씨(확률 화상) → 추격타(상태 이상 걸린 적에게 피해 +%)
//   - 장비가 주는 추가 피해(파편·폭발)는 meterTag = GEAR_TAG → 다시 장비 효과가 연쇄되지 않음, 피해 집계는 그 미니언으로
public static class MinionGearSystem
{
    public const string GEAR_TAG = "Gear";

    public static MinionGearDataTable Table => MinionGearDataTable.Instance;

    public static bool HasGear(Minion m) => m != null && m.gears != null && m.gears.Count > 0;

    // 잘 맞는 장비인지
    public static bool IsResonant(Minion m, MinionGearData gear) => m != null && IsResonant(m.minionData, gear);

    public static bool IsResonant(MinionData data, MinionGearData gear)
    {
        if (data == null || gear == null)
            return false;
        if (gear.effect == MinionGearEffect.DefenceHunter)
            return data.attackType == gear.attackType;
        return gear.resonanceTags != MinionTag.None && (data.tags & gear.resonanceTags) != 0;
    }

    // 장착 (같은 장비를 또 끼우면 한 번 더 쌓임). 스탯·공격 타입 바로 반영
    public static void Equip(Minion m, MinionGearData gear)
    {
        if (m == null || gear == null)
            return;
        m.gears.Add(gear);
        Refresh(m);
    }

    // 머지·교체: 없어질 미니언들의 장비를 미리 복사 (RemoveMinion → 풀 재사용 때 Spawn이 비우므로 그 전에)
    public static List<MinionGearData> Capture(params Minion[] from)
    {
        var list = new List<MinionGearData>();
        foreach (Minion f in from)
            if (f != null && f.gears != null)
                list.AddRange(f.gears);
        return list;
    }

    // 머지·교체 결과 미니언에게 장비 넣기
    public static void AddGears(Minion to, List<MinionGearData> gears)
    {
        if (to == null || gears == null || gears.Count == 0)
            return;
        foreach (MinionGearData g in gears)
            if (g != null)
                to.gears.Add(g);
        Refresh(to);
    }

    // 이어하기 복구: 장비 Key 목록으로
    public static void SetGears(Minion m, List<string> keys)
    {
        if (m == null || keys == null || keys.Count == 0 || Table == null)
            return;
        foreach (string k in keys)
        {
            MinionGearData d = Table.Get(k);
            if (d != null)
                m.gears.Add(d);
        }
        Refresh(m);
    }

    public static List<string> GetKeys(Minion m)
    {
        var list = new List<string>();
        if (m != null && m.gears != null)
            foreach (MinionGearData g in m.gears)
                if (g != null)
                    list.Add(g.key);
        return list;
    }

    static void Refresh(Minion m) => m.UpdateMinion();

    // 상태 이상에 걸린 적인지 (적 자신의 보호막·무적은 빼고)
    public static bool HasAilment(Enemy enemy)
    {
        StatusEffectHandler h = enemy != null ? enemy.statusEffectHandler : null;
        if (h == null)
            return false;
        foreach (StatusEffect e in h.Effects)
            if (e != null && !(e is ShieldEffect) && !(e is InvincibleEffect))
                return true;
        return false;
    }

    // ---- 스탯 (Minion.UpdateMinion에서 버프 전용 스탯을 0으로 초기화한 뒤 부름)
    public static void ApplyStats(Minion m, Dictionary<StatType, float> stats)
    {
        if (!HasGear(m))
            return;
        foreach (MinionGearData g in m.gears)
        {
            if (g == null)
                continue;
            bool res = IsResonant(m, g);
            switch (g.effect)
            {
                case MinionGearEffect.SplitShot:
                    Add(stats, StatType.DoubleShotChance, g.GetValue(0, res, 30f));
                    break;
                case MinionGearEffect.GiantSlayer:
                    Add(stats, StatType.EliteBossDamage, g.GetValue(0, res, 40f));
                    break;
                case MinionGearEffect.GuardBreaker:
                    if (res)
                        Add(stats, StatType.EliteBossDamage, g.GetValue(1, true, 0f));
                    break;
            }
        }
    }

    static void Add(Dictionary<StatType, float> stats, StatType type, float v)
    {
        stats.TryGetValue(type, out float cur);
        stats[type] = cur + v;
    }

    static Minion GearMinion(DamageData damage)
        => damage is AllyUnitDamageData a && a.meterTag != GEAR_TAG && a.Attacker is Minion m && HasGear(m) ? m : null;

    // ---- 피해 배율 (Enemy.TakeDamage, 방어 타입·강적 쉴드 배율 계산 뒤)
    //   typeMultiplier = 방어 타입 표 배율 (> 1 = 약점) · guardReduced = 강적 면역 쉴드로 피해가 줄어든 공격
    public static float GetDamageMul(Enemy enemy, DamageData damage, float typeMultiplier, bool guardReduced)
    {
        Minion m = GearMinion(damage);
        if (m == null || enemy == null)
            return 1f;
        float mul = 1f;
        bool weak = typeMultiplier > 1.001f;
        float hpRatio = enemy.MaxHp > 0f ? enemy.CurHp / enemy.MaxHp * 100f : 100f;
        bool? ailing = null;
        foreach (MinionGearData g in m.gears)
        {
            if (g == null)
                continue;
            bool res = IsResonant(m, g);
            switch (g.effect)
            {
                case MinionGearEffect.WeakEye:
                    if (weak)
                        mul *= 1f + g.GetValue(0, res, 30f) / 100f;
                    break;
                case MinionGearEffect.DefenceHunter:
                    if (enemy.defenceType == g.defenceType)
                        mul *= 1f + g.GetValue(0, res, 40f) / 100f;
                    break;
                case MinionGearEffect.StatusHunter:
                    if (ailing ??= HasAilment(enemy))
                        mul *= 1f + g.GetValue(0, res, 25f) / 100f;
                    break;
                case MinionGearEffect.GuardBreaker:
                    if (guardReduced && StrongEnemyGuard.DAMAGE_TAKEN_RATE > 0f)
                    {
                        // 줄어든 만큼(1 - 30%)을 Values[0]% 되돌림 (100 = 쉴드 없을 때와 같음)
                        float restore = Mathf.Clamp01(g.GetValue(0, res, 100f) / 100f);
                        float rate = StrongEnemyGuard.DAMAGE_TAKEN_RATE;
                        mul *= (rate + (1f - rate) * restore) / rate;
                    }
                    break;
                case MinionGearEffect.Executioner:
                    if (hpRatio <= g.GetValue(0, res, 25f))
                        mul *= 1f + g.GetValue(1, res, 60f) / 100f;
                    break;
            }
        }
        return mul;
    }

    // ---- 적중 (적이 살아 있을 때, Enemy.TakeDamage)
    public static void OnHit(Enemy enemy, DamageData damage)
    {
        Minion m = GearMinion(damage);
        if (m == null || enemy == null)
            return;
        foreach (MinionGearData g in m.gears)
        {
            if (g == null)
                continue;
            bool res = IsResonant(m, g);
            switch (g.effect)
            {
                case MinionGearEffect.Shrapnel:
                    Splash(m, enemy, damage, g, res);
                    break;
                case MinionGearEffect.FrostNeedle:
                    // (2026-12-29 사용자) 냉기: Values[0]% 확률로 Values[1]초 동안 이동속도 Values[2]% 감소 (ChillEffect, 다른 냉기와 강한 쪽 유지)
                    if (enemy.statusEffectHandler != null && Random.Range(0f, 100f) < g.GetValue(0, res, 25f))
                        enemy.statusEffectHandler.Apply(new ChillEffect(g.GetValue(1, res, 3f), 1f - Mathf.Clamp01(g.GetValue(2, res, 50f) / 100f)));
                    break;
            }
        }
    }

    // ---- 처치 (Enemy.TakeDamage, 체력 0이 된 직후)
    public static void OnKill(Enemy enemy, DamageData damage)
    {
        Minion m = GearMinion(damage);
        if (m == null || enemy == null)
            return;
        foreach (MinionGearData g in m.gears)
        {
            if (g == null || g.effect != MinionGearEffect.Warhead)
                continue;
            bool res = IsResonant(m, g);
            if (Random.Range(0f, 100f) >= g.GetValue(2, res, 100f)) // 터질 확률 Values[2]% (2026-12-29 사용자 40%)
                continue;
            Vector2 pos = enemy.transform.position;
            EffectManager.Instance?.Play(EffectType.SmallExplosion, pos);
            float dmg = m.AttackPower * g.GetValue(0, res, 60f) / 100f;
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, g.GetValue(1, res, 1.5f)))
                if (e != enemy)
                    DealGearDamage(m, e, dmg);
        }
    }

    // 파편촉: 맞은 적 주변 다른 적 최대 N명에게 이번 피해의 Values[0]%
    static void Splash(Minion m, Enemy hit, DamageData damage, MinionGearData g, bool res)
    {
        float baseDamage = damage is AllyUnitDamageData a && a.lastHitDamage > 0f ? a.lastHitDamage : damage.damage;
        float dmg = baseDamage * g.GetValue(0, res, 25f) / 100f;
        if (dmg <= 0f)
            return;
        List<Enemy> near = HeroSlimeAbility.EnemiesInRange(hit.transform.position, g.GetValue(1, res, 1.2f));
        near.Remove(hit);
        int count = Mathf.RoundToInt(g.GetValue(2, res, 3f));
        near.Sort((x, y) => ((Vector2)(x.transform.position - hit.transform.position)).sqrMagnitude
            .CompareTo(((Vector2)(y.transform.position - hit.transform.position)).sqrMagnitude));
        for (int i = 0; i < near.Count && i < count; i++)
            DealGearDamage(m, near[i], dmg);
    }

    static void DealGearDamage(Minion m, Enemy e, float damage)
    {
        if (e == null || e.CurHp <= 0f || damage <= 0f)
            return;
        var d = new AllyUnitDamageData();
        d.Init(m);
        d.damage = damage;
        d.attackType = m.AttackType;
        d.critChance = 0f;
        d.meterTag = GEAR_TAG;
        e.TakeDamage(d);
    }

}
