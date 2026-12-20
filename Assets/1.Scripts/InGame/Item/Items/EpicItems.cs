using System.Collections.Generic;
using UnityEngine;

// (2026-12-18 사용자) 에픽 9종 = 최종 등급 (레전드 없음). 에픽마다 ① 기본 효과 ② 개방 능력(눈에 띄는 효과, HUD에 횟수·시간)
//   ③ 용사가 될거야!(3단계 공용 스킬, Lv.10) 발동 시 추가 효과 (BeHeroActive = 그 스킬 지속 시간 동안 true)
//   값 = ItemData.csv Values (번호는 클래스마다 주석), 설명 = 번역 Item_{Key}_Desc
//   재료 레어의 효과를 다 더하지 않음 (연사 장치·연속 베기처럼 형태별로 하나만 들어가는 건 AddSub로 안에 둠)
public abstract class EpicItem : ComboItem
{
    float beHeroUntil;
    bool built;

    protected bool BeHeroActive => Time.time < beHeroUntil;
    protected float BeHeroDuration => Hero != null ? Hero.CommonDuration : 4f;

    // 안에 둘 효과 (OnEquip 전에 한 번)
    protected virtual void BuildParts() { }
    protected virtual void OnEquipEpic() { }
    protected virtual void OnHeroSkill(int skillIndex) { }
    protected virtual void OnBeHero() { }
    protected virtual bool ProcOnBeHero => true; // (2026-12-19) 용사가 될거야! 때 칸 반짝임 (각인은 Legend만)

    public sealed override void OnEquip()
    {
        if (!built)
        {
            built = true;
            BuildParts();
        }
        base.OnEquip();
        OnEquipEpic();
    }

    public override void OnSkillUsed(int skillIndex)
    {
        base.OnSkillUsed(skillIndex);
        OnHeroSkill(skillIndex);
        if (skillIndex != HeroSlimeAbility.COMMON_SKILL_INDEX)
            return;
        beHeroUntil = Time.time + BeHeroDuration;
        OnBeHero();
        if (ProcOnBeHero)
            Proc();
    }

    // ---- 도우미
    protected Item AddSub(string className, params float[] values)
    {
        Item part = ItemManager.CreatePart(className, Data.WithValues(values), slime);
        AddPart(part);
        return part;
    }

    protected void HeroEliteBuff(StatType stat, bool multiply, float value) => NewBuff(stat, multiply, true, true).Set(value);

    protected static bool IsCritByHeroOrElite(ItemHitContext hit) => hit.crit && (hit.bySlime || hit.byElite) && !IsItemDamage(hit.data);
    protected static bool IsHeroDirectHit(AllyUnitDamageData d) => d != null && d.Attacker is Slime && !IsItemDamage(d);
    protected static bool IsHeroBasicHit(AllyUnitDamageData d) => IsHeroDirectHit(d) && d.meterTag != HeroSlimeAbility.TAG_SKILL1 && d.meterTag != HeroSlimeAbility.TAG_SKILL2;

    protected bool IsRangedHero => Hero != null && HeroAttackForms.IsRanged(Hero.AttackForm);
    protected bool IsOrbitHero => Hero != null && Hero.AttackForm == HeroAttackForm.Orbit;
    protected Vector2 SlimePos => slime != null ? (Vector2)slime.transform.position : Vector2.zero;
    protected float HeroRange => slime != null && slime.statMgr != null ? slime.statMgr.AttackRange : 1.6f;

    // 슬라임에서 가까운 적 count기 (range 안, 0 = 거리 제한 없음)
    protected List<Enemy> NearestToSlime(int count, float range = 0f)
    {
        Vector2 c = SlimePos;
        var list = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
            if (e != null && e.CurHp > 0f && !e.IsDying && (range <= 0f || ((Vector2)e.transform.position - c).sqrMagnitude <= range * range))
                list.Add(e);
        list.Sort((a, b) => ((Vector2)a.transform.position - c).sqrMagnitude.CompareTo(((Vector2)b.transform.position - c).sqrMagnitude));
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }

    // 용사·정예 칸 미니언 공격 범위 안 적 전부 (겹치면 한 번)
    protected List<Enemy> EnemiesInHeroAndEliteRange()
    {
        var set = new HashSet<Enemy>();
        if (slime != null)
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(SlimePos, HeroRange))
                set.Add(e);
        List<Minion> elites = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (elites != null)
            foreach (Minion m in elites)
                if (m != null)
                    foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(m.transform.position, m.AttackRange))
                        set.Add(e);
        return new List<Enemy>(set);
    }

    // 하늘에서 떨어지는 선 (망치·천둥 낙하 연출)
    protected static void PlayDrop(Vector2 pos, Color color, float width)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("EpicDrop", color, width);
        lr.positionCount = 2;
        Vector2 top = pos + Vector2.up * 4f;
        lr.SetPosition(0, top);
        lr.SetPosition(1, top);
        HeroSkillVisual.Run(lr.gameObject, 0.2f, t =>
        {
            lr.SetPosition(1, Vector2.Lerp(top, pos, Mathf.Clamp01(t * 2f)));
            HeroSkillVisual.SetAlpha(lr, color, t < 0.5f ? 1f : 2f - t * 2f);
        });
    }

    protected static void Stun(Enemy e, float seconds)
    {
        if (e != null && e.CurHp > 0f && seconds > 0f)
            e.ApplyStatusEffect(new StunEffect(seconds)); // 강적은 StunEffect 규칙대로 절반
    }
}

// ================= 1. 거인 분쇄자 =================
// 기본: 용사·정예 치명타 확률 +V0%
// 개방: 용사·정예가 치명타를 낼 때마다 균열 +1, V1중첩이면 맞은 적 자리에 거대 망치 (반경 V2, 용사 공격력 V3%, V4초 스턴, 강적 절반)
// 용사가 될거야!: 슬라임 주변 가까운 적 V5기 자리에 망치 (적이 없으면 슬라임 주변)
public class GiantCrusherItem : EpicItem
{
    static readonly Color HAMMER_COLOR = new Color(1f, 0.85f, 0.45f);
    int cracks;

    int Need => Mathf.Max(1, Mathf.RoundToInt(Value(1, 12f)));

    protected override void OnEquipEpic() => HeroEliteBuff(StatType.CritChance, false, Value(0, 20f));

    public override void AfterHit(ItemHitContext hit)
    {
        base.AfterHit(hit);
        if (!IsCritByHeroOrElite(hit) || hit.enemy == null)
            return;
        if (++cracks < Need)
            return;
        cracks = 0;
        Vector2 pos = hit.enemy.transform.position;
        HeroSkillVisual.Delay(0.2f, () => DropHammer(pos)); // 피해 처리 중이 아닐 때 떨어지게
    }

    protected override void OnBeHero()
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(Value(5, 3f)));
        List<Enemy> targets = NearestToSlime(n, HeroRange * 2f);
        for (int i = 0; i < n; i++)
        {
            Vector2 pos = i < targets.Count ? (Vector2)targets[i].transform.position
                : SlimePos + (Vector2)(Quaternion.Euler(0, 0, 120f * i) * Vector2.right) * 1.2f;
            HeroSkillVisual.Delay(0.15f + 0.18f * i, () => DropHammer(pos));
        }
    }

    void DropHammer(Vector2 pos)
    {
        if (slime == null)
            return;
        float radius = Value(2, 1.5f);
        PlayDrop(pos, HAMMER_COLOR, 0.45f);
        HeroSkillVisual.Delay(0.1f, () =>
        {
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
            EffectManager.Instance?.Play(EffectType.MortarExplosion, pos, radius);
            HeroImpact.Play(HeroImpact.Kind.Heavy, pos, radius, HAMMER_COLOR, hits);
            SoundManager.Play(SFXType.GuardianSlam);
            float dmg = AttackPower * Value(3, 200f) / 100f;
            foreach (Enemy e in hits)
            {
                DealItemDamage(e, dmg);
                Stun(e, Value(4, 2f));
            }
            Proc();
        });
    }

    public override ItemStatus GetStatus() => new ItemStatus { count = $"{cracks}/{Need}" };
}

// ================= 2. 이중 연격 =================
// 기본: 원거리 용사 = 연사 장치(V2% 한 번 더 쏘기), 근거리·회전체 용사 = 연속 베기(V3% 한 번 더 베기, 회전체 용사는 흰 베기)
//       용사·정예 공격 속도 +V0%, 치명타 확률 +V1%
// 개방: 용사 공격 V4회마다 V5초 광란 = 용사 공격이 3번 (회전체 용사 = 회전 속도 ×1.5) · 정예 공격 속도 +V6%
// 용사가 될거야!: 즉시 광란 (스킬 지속 시간 동안), 그동안 V9초마다 슬라임 주변 360° 베기 (반경 V7, 공격력 V8%)
public class DoubleStrikeItem : EpicItem
{
    Item shot, slash;
    ItemBuff eliteFrenzy;
    int attacks;
    float frenzyUntil, frenzyDuration, spinTimer;

    int Need => Mathf.Max(1, Mathf.RoundToInt(Value(4, 14f)));
    bool InFrenzy => Time.time < frenzyUntil;

    protected override void BuildParts()
    {
        shot = AddSub("ExtraShot", 0f, Value(2, 40f));
        slash = AddSub("ExtraSlash", 0f, Value(3, 35f));
    }

    protected override void OnEquipEpic()
    {
        HeroEliteBuff(StatType.AttackSpeed, true, Value(0, 10f));
        HeroEliteBuff(StatType.CritChance, false, Value(1, 10f));
        eliteFrenzy = NewBuff(StatType.AttackSpeed, true, false, true);
    }

    // 추가 공격은 형태에 맞는 하나만 (base = 모든 안 효과에 전달하므로 부르지 않음)
    public override void OnSlimeAttack(Weapon weapon)
    {
        (IsRangedHero ? shot : slash)?.OnSlimeAttack(weapon);
        if (weapon == null)
            return;
        if (InFrenzy)
        {
            if (!IsOrbitHero)
                weapon.QueueExtraAttacks(2, 0.09f);
            return;
        }
        if (++attacks >= Need)
        {
            attacks = 0;
            StartFrenzy(Value(5, 3f));
        }
    }

    void StartFrenzy(float seconds)
    {
        frenzyUntil = Mathf.Max(frenzyUntil, Time.time + seconds);
        frenzyDuration = frenzyUntil - Time.time;
        eliteFrenzy?.SetFor(frenzyDuration, Value(6, 50f));
        if (slime != null)
            EffectManager.Instance?.Play(EffectType.BounceFrenzy, SlimePos);
        Proc();
    }

    // (2026-12-18 사용자) 회전체 용사(가디언 쉴드) 광란 = 방패 회전 속도 ×1.5 (3/2)
    const float ORBIT_FRENZY_SPEED = 1.5f;
    public override float OrbitSpeedMul => base.OrbitSpeedMul * (InFrenzy && IsOrbitHero ? ORBIT_FRENZY_SPEED : 1f);

    protected override void OnBeHero()
    {
        attacks = 0;
        StartFrenzy(BeHeroDuration);
        spinTimer = 0f;
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        if (!BeHeroActive || !InFrenzy || slime == null || !IsWave)
            return;
        spinTimer -= dt;
        if (spinTimer > 0f)
            return;
        spinTimer = Value(9, 0.25f);
        float radius = Value(7, 1.8f);
        Vector2 dir = Quaternion.Euler(0, 0, Random.Range(0f, 360f)) * Vector2.right;
        HeroSkillVisual.PlaySwing(SlimePos, dir, radius, 200f, Color.white, 0.16f, 0.26f);
        HeroSkillVisual.PlaySwing(SlimePos, -dir, radius, 200f, Color.white, 0.16f, 0.26f);
        float dmg = AttackPower * Value(8, 40f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(SlimePos, radius))
        {
            DealItemDamage(e, dmg);
            EffectManager.Instance?.Play(EffectType.HitSpark, e.transform.position);
        }
        SoundManager.Play(SFXType.SwordSlash);
    }

    public override ItemStatus GetStatus() => InFrenzy
        ? new ItemStatus { activeRemain = frenzyUntil - Time.time, activeDuration = Mathf.Max(0.01f, frenzyDuration) }
        : new ItemStatus { count = $"{attacks}/{Need}" };
}

// ================= 3. 파편 궤도 =================
// 기본: 아이템 회전체 V0개가 슬라임 주변(반경 ExtraOrbitItem.ALT_RADIUS)을 돎 (모든 용사, 용사 회전 방패와 따로), 닿은 적 = 공격력 100% 기본 공격
// 개방: 아이템 회전체들의 히트를 합쳐 V1번마다 모든 아이템 회전체 자리에서 파편 V2개씩 사방으로 (반경 V4 안 적, 공격력 V3%)
// 용사가 될거야!: 회전체 크기 ×V5 · 회전 속도 ×V6 · 히트 V7번마다 · 파편 V8개
public class ShardOrbitItem : EpicItem
{
    const float HIT_RADIUS = 0.45f;
    static readonly Color SHARD_COLOR = new Color(0.85f, 0.9f, 1f);
    readonly List<Transform> orbs = new List<Transform>();
    readonly List<float> nextHitTime = new List<float>();
    readonly List<Vector3> baseScale = new List<Vector3>();
    float angle;
    int hits;
    bool warned;

    int Need => Mathf.Max(1, Mathf.RoundToInt(BeHeroActive ? Value(7, 5f) : Value(1, 10f)));

    public override void OnUnequip()
    {
        base.OnUnequip();
        foreach (Transform t in orbs)
            if (t != null)
                Object.Destroy(t.gameObject);
        orbs.Clear();
        nextHitTime.Clear();
        baseScale.Clear();
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        if (slime == null)
            return;
        bool show = GameManager.Instance != null && GameManager.Instance.isPlaying && !slime.IsBeingDragged && !HeroSlimeAbility.IsSlimeAway;
        int count = show ? Mathf.Max(0, Mathf.RoundToInt(Value(0, 2f))) : 0;
        while (orbs.Count < count)
        {
            Transform orb = ExtraOrbitItem.CreateOrbView(ref warned);
            if (orb == null)
                break;
            orb.name = "ShardOrbitOrb";
            orbs.Add(orb);
            nextHitTime.Add(0f);
            baseScale.Add(orb.localScale);
        }
        count = Mathf.Min(count, orbs.Count);
        for (int i = 0; i < orbs.Count; i++)
            if (orbs[i] != null)
                orbs[i].gameObject.SetActive(i < count);
        if (count == 0)
            return;

        bool big = BeHeroActive;
        float scaleMul = big ? Value(5, 2f) : 1f;
        float speedMul = big ? Value(6, 1.5f) : 1f;
        float speed = slime.statMgr != null ? slime.statMgr.AttackSpeed : GameSetting.ATTACK_SPEED_PER_SECOND;
        float sign = OrbitMinion.DEFAULT_ROTATION == RotationDirection.Clockwise ? -1f : 1f;
        angle = Mathf.Repeat(angle + sign * ExtraOrbitItem.OrbitRotationSpeed * slime.itemSupply.OrbitSpeedMul * speedMul * speed / GameSetting.ATTACK_SPEED_PER_SECOND * dt, 360f);
        Vector2 center = SlimePos;
        float now = Time.time;
        bool burst = false;
        for (int i = 0; i < count; i++)
        {
            float a = (angle + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ExtraOrbitItem.ALT_RADIUS;
            if (orbs[i] == null)
                continue;
            orbs[i].position = pos;
            orbs[i].localScale = baseScale[i] * scaleMul;
            if (now < nextHitTime[i])
                continue;
            Enemy target = null;
            float best = float.MaxValue;
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, HIT_RADIUS * scaleMul))
            {
                float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
                if (d < best) { best = d; target = e; }
            }
            if (target == null)
                continue;
            nextHitTime[i] = now + OrbitMinion.ORB_HIT_INTERVAL;
            DealBasicDamage(target, AttackPower, (pos - center).normalized);
            SoundManager.Play(SFXType.OrbitHit);
            if (++hits >= Need)
            {
                hits = 0;
                burst = true;
            }
        }
        if (burst)
            Burst(count);
    }

    void Burst(int count)
    {
        int shards = Mathf.Max(1, Mathf.RoundToInt(BeHeroActive ? Value(8, 6f) : Value(2, 4f)));
        float range = Value(4, 2.5f);
        float dmg = AttackPower * Value(3, 50f) / 100f;
        for (int i = 0; i < count; i++)
        {
            if (orbs[i] == null)
                continue;
            Vector2 from = orbs[i].position;
            List<Enemy> near = HeroSlimeAbility.EnemiesInRange(from, range);
            for (int s = 0; s < shards; s++)
            {
                if (near.Count > 0)
                {
                    int idx = Random.Range(0, near.Count);
                    Enemy t = near[idx];
                    near.RemoveAt(idx);
                    PlayLine(from, t.transform.position, SHARD_COLOR);
                    DealItemDamage(t, dmg);
                }
                else // 맞을 적이 없으면 사방으로 날아가는 모습만
                    PlayLine(from, from + (Vector2)(Quaternion.Euler(0, 0, 360f * s / shards) * Vector2.right) * range * 0.6f, SHARD_COLOR);
            }
        }
        Proc();
    }

    public override ItemStatus GetStatus() => new ItemStatus { count = $"{hits}/{Need}" };
}

// ================= 4. 각성의 맥박 =================
// 기본: 웨이브 시작 시 용사 스킬 쿨타임 V0% 충전
// 개방: 용사가 스킬을 쓰면 V1초 각성(금빛 오라) = 용사 기본 공격이 맞은 자리에 충격파 (반경 V2, 공격력 V3%)
//       각성이 끝나면 슬라임 주변 큰 충격파 (반경 V4, 공격력 V5%) + V6초 스턴
// 용사가 될거야!: 즉시 각성 (스킬 지속 시간과 V1초 중 긴 쪽), 각성 동안 V7초마다 슬라임 주변 큰 충격파 (반경 V8, 공격력 V9%)
public class AwakenPulseItem : EpicItem
{
    static readonly Color GOLD = new Color(1f, 0.82f, 0.3f);
    const float WAVE_MIN_INTERVAL = 0.1f;
    float awakenUntil, awakenDuration, auraTimer, bigTimer, lastWave;

    bool Awakened => Time.time < awakenUntil;

    public override void OnWaveStart(int waveIdx)
    {
        base.OnWaveStart(waveIdx);
        ChargeHeroEnergy(Value(0, 50f) / 100f);
        Proc();
    }

    protected override void OnHeroSkill(int skillIndex)
    {
        float sec = Value(1, 5f);
        if (skillIndex == HeroSlimeAbility.COMMON_SKILL_INDEX)
            sec = Mathf.Max(sec, BeHeroDuration);
        awakenUntil = Mathf.Max(awakenUntil, Time.time + sec);
        awakenDuration = awakenUntil - Time.time;
        bigTimer = 0f;
        Proc();
    }

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        base.OnAllyHit(enemy, damage);
        if (!Awakened || !IsHeroBasicHit(damage) || Time.time - lastWave < WAVE_MIN_INTERVAL)
            return;
        lastWave = Time.time;
        Shockwave(enemy.transform.position, Value(2, 1f), Value(3, 50f), 0f, false);
    }

    public override void Tick(float dt)
    {
        bool was = Awakened;
        base.Tick(dt);
        if (slime == null)
            return;
        if (Awakened)
        {
            auraTimer -= dt;
            if (auraTimer <= 0f)
            {
                auraTimer = 0.45f;
                HeroSkillVisual.PlayRing(SlimePos, 0.7f, GOLD, 0.4f, 0.1f);
            }
            if (BeHeroActive)
            {
                bigTimer -= dt;
                if (bigTimer <= 0f)
                {
                    bigTimer = Value(7, 1f);
                    Shockwave(SlimePos, Value(8, 2.5f), Value(9, 100f), 0f, true);
                }
            }
        }
        else if (awakenDuration > 0f)
        {
            awakenDuration = 0f;
            Shockwave(SlimePos, Value(4, 2f), Value(5, 100f), Value(6, 0.5f), true); // 각성 끝
        }
    }

    void Shockwave(Vector2 pos, float radius, float percent, float stun, bool big)
    {
        List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
        HeroSkillVisual.PlayRing(pos, radius, GOLD, big ? 0.4f : 0.25f, big ? 0.14f : 0.08f);
        if (big)
            HeroImpact.Play(HeroImpact.Kind.Burst, pos, radius, GOLD);
        float dmg = AttackPower * percent / 100f;
        foreach (Enemy e in hits)
        {
            DealItemDamage(e, dmg);
            Stun(e, stun);
        }
    }

    public override ItemStatus GetStatus() => Awakened
        ? new ItemStatus { activeRemain = awakenUntil - Time.time, activeDuration = Mathf.Max(0.01f, awakenDuration) }
        : new ItemStatus();
}

// ================= 5. 마력의 메아리 =================
// 기본: 용사·정예 공격 속도 +V0%
// 개방: 용사가 스킬을 쓰면 정예 칸 미니언 전원 스킬 쿨타임 V1% 충전 · 정예가 스킬을 쓰면 용사 스킬 쿨타임 V2% 충전
// 용사가 될거야!: 용사 스킬 쿨타임 V3% + 정예 전원 스킬 쿨타임 V3% 즉시 충전
public class ManaEchoItem : EpicItem
{
    protected override void OnEquipEpic() => HeroEliteBuff(StatType.AttackSpeed, true, Value(0, 15f));

    protected override void OnHeroSkill(int skillIndex)
    {
        if (skillIndex != HeroSlimeAbility.COMMON_SKILL_INDEX)
            ChargeElites(Value(1, 30f) / 100f);
    }

    protected override void OnBeHero()
    {
        ChargeElites(Value(3, 100f) / 100f);
        ChargeHeroEnergy(Value(3, 100f) / 100f);
    }

    void ChargeElites(float ratio)
    {
        List<Minion> elites = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (elites == null || elites.Count == 0)
            return;
        foreach (Minion m in elites)
            if (m != null)
            {
                m.ChargeSkillRatio(ratio);
                EffectManager.Instance?.Play(EffectType.CommonBuff, m.transform.position);
            }
        Proc();
    }

    public override void OnMinionSkillUsed(Minion minion)
    {
        base.OnMinionSkillUsed(minion);
        if (!IsEliteMinion(minion))
            return;
        ChargeHeroEnergy(Value(2, 15f) / 100f);
        Proc();
    }
}

// ================= 6. 연옥의 벼락 =================
// 기본: 용사·정예 공격력 +V0%, 용사 공격 시 V1% 확률로 V2초 화상 (초당 공격력 V3%)
// 개방: 용사 공격 시 V4% 확률로 번개 (전기, 공격력 V5%). 맞은 적이 화상이면 반경 V7 안 화상 걸린 적에게 최대 V6번 연쇄 (튈 때마다 작은 폭발 + 공격력 V5%)
// 용사가 될거야!: 화상 걸린 모든 적에게 번개 연쇄 (공격력 V5%)
public class PurgatoryBoltItem : EpicItem
{
    static readonly Color BOLT_COLOR = new Color(1f, 0.75f, 0.35f);

    protected override void OnEquipEpic() => HeroEliteBuff(StatType.AttackPower, true, Value(0, 20f));

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        base.OnAllyHit(enemy, damage);
        if (!IsHeroDirectHit(damage) || enemy == null || enemy.CurHp <= 0f)
            return;
        if (Roll(Value(1, 15f)))
            enemy.ApplyStatusEffect(new FlameEffect(Value(2, 3f), AttackPower * Value(3, 20f) / 100f, slime));
        if (!Roll(Value(4, 12f)))
            return;
        Vector2 pos = enemy.transform.position;
        bool burning = IsBurning(enemy);
        HeroSkillVisual.Delay(0.05f, () => Strike(pos, enemy, burning ? Mathf.RoundToInt(Value(6, 3f)) : 0));
    }

    void Strike(Vector2 pos, Enemy first, int chains)
    {
        if (slime == null)
            return;
        float dmg = AttackPower * Value(5, 30f) / 100f;
        EffectManager.Instance?.Play(EffectType.Thunder, pos);
        SoundManager.Play(SFXType.Thunder);
        if (first != null && first.CurHp > 0f)
            DealElectricDamage(first, dmg);
        var visited = new HashSet<Enemy> { first };
        Vector2 from = pos;
        float range = Value(7, 2.5f);
        for (int i = 0; i < chains; i++)
        {
            Enemy next = null;
            float best = float.MaxValue;
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(from, range))
            {
                if (visited.Contains(e) || !IsBurning(e))
                    continue;
                float d = ((Vector2)e.transform.position - from).sqrMagnitude;
                if (d < best) { best = d; next = e; }
            }
            if (next == null)
                break;
            visited.Add(next);
            Vector2 to = next.transform.position;
            ChainHit(from, next, dmg);
            from = to;
        }
        if (chains > 0)
            ElementHeroCores.Sfx(SFXType.LightningChain, 0.08f, ElementHeroCores.HERO_BOLT_VOL); // (2026-12-20 사용자) 용사 번개 = 미니언보다 작게
        Proc();
    }

    void ChainHit(Vector2 from, Enemy e, float dmg)
    {
        Vector2 to = e.transform.position;
        PlayLine(from, to, BOLT_COLOR);
        EffectManager.Instance?.Play(EffectType.SmallExplosion, to, 0.7f);
        DealElectricDamage(e, dmg);
    }

    protected override void OnBeHero()
    {
        float dmg = AttackPower * Value(5, 30f) / 100f;
        var burning = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
            if (e != null && e.CurHp > 0f && !e.IsDying && IsBurning(e))
                burning.Add(e);
        Vector2 c = SlimePos;
        burning.Sort((a, b) => ((Vector2)a.transform.position - c).sqrMagnitude.CompareTo(((Vector2)b.transform.position - c).sqrMagnitude));
        Vector2 from = c;
        for (int i = 0; i < burning.Count; i++)
        {
            Enemy e = burning[i];
            Vector2 f = from;
            HeroSkillVisual.Delay(0.04f * i, () => { if (e != null && e.CurHp > 0f) ChainHit(f, e, dmg); });
            from = e.transform.position;
        }
        if (burning.Count > 0)
            ElementHeroCores.Sfx(SFXType.LightningChain, 0.08f, ElementHeroCores.HERO_BOLT_VOL); // (2026-12-20 사용자) 용사 번개 = 미니언보다 작게
    }
}

// ================= 7. 절대영도 파쇄 =================
// 기본: 용사·정예 공격력 +V0%, 용사 공격 시 V1% 확률로 V2초 냉기 (V3% 슬로우)
// 개방: 웨이브 중 V4초마다 절대영도 = 용사·정예 공격 범위 안 모든 적 V2초 냉기(V3% 슬로우) + V5% 확률 V6초 빙결, 범위 안 강적 보호 마법 깨뜨림
// 용사가 될거야!: 즉시 절대영도 (쿨타임 처음부터) + 용사 공격 범위 안은 100% V7초 빙결
public class ZeroShatterItem : EpicItem
{
    static readonly Color ICE = new Color(0.6f, 0.9f, 1f);
    float timer;

    float Period => Mathf.Max(1f, Value(4, 25f));
    float SlowRate => Mathf.Clamp01(1f - Value(3, 35f) / 100f);

    protected override void OnEquipEpic() => HeroEliteBuff(StatType.AttackPower, true, Value(0, 20f));

    public override void OnWaveStart(int waveIdx)
    {
        base.OnWaveStart(waveIdx);
        timer = 0f;
    }

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        base.OnAllyHit(enemy, damage);
        if (IsHeroDirectHit(damage) && enemy != null && enemy.CurHp > 0f && Roll(Value(1, 15f)))
            enemy.ApplyStatusEffect(new ChillEffect(Value(2, 3f), SlowRate));
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        if (!IsWave || slime == null)
            return;
        timer += dt;
        if (timer < Period)
            return;
        timer = 0f;
        Blast(0f);
    }

    protected override void OnBeHero()
    {
        timer = 0f;
        Blast(Value(7, 2f));
    }

    // heroFreeze > 0 = 용사 공격 범위 안은 확정 빙결
    void Blast(float heroFreeze)
    {
        List<Enemy> targets = EnemiesInHeroAndEliteRange();
        Vector2 c = SlimePos;
        float heroR2 = HeroRange * HeroRange;
        HeroSkillVisual.PlayRing(c, HeroRange, ICE, 0.45f, 0.14f);
        HeroImpact.Play(HeroImpact.Kind.Burst, c, HeroRange, ICE);
        List<Minion> elites = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (elites != null)
            foreach (Minion m in elites)
                if (m != null)
                    HeroSkillVisual.PlayRing(m.transform.position, m.AttackRange, ICE, 0.45f, 0.1f);
        foreach (Enemy e in targets)
        {
            if (e == null || e.CurHp <= 0f)
                continue;
            e.ApplyStatusEffect(new ChillEffect(Value(2, 3f), SlowRate));
            bool inHero = ((Vector2)e.transform.position - c).sqrMagnitude <= heroR2;
            if (heroFreeze > 0f && inHero)
                e.ApplyStatusEffect(new FreezeEffect(heroFreeze));
            else if (Roll(Value(5, 10f)))
                e.ApplyStatusEffect(new FreezeEffect(Value(6, 1f)));
            EffectManager.Instance?.Play(EffectType.SnowBurst, e.transform.position);
            StrongEnemyGuard guard = IsStrong(e) ? StrongEnemyGuard.Get(e) : null;
            if (guard != null && guard.IsActive)
            {
                guard.Stop();
                EffectManager.PlayPopText((Vector2)e.HpPoint.position + Vector2.up * 0.5f, TranslateManager.GetText("Item_ShieldBroken"), ICE);
            }
        }
        Proc();
    }

    public override ItemStatus GetStatus() => IsWave
        ? new ItemStatus { cooldownDuration = Period, cooldownRemain = Mathf.Max(0f, Period - timer) }
        : new ItemStatus();
}

// ================= 8. 피의 쌍검 =================
// 기본: 근거리 용사 = 연속 베기(V1%) · 원거리 용사 = 연사 장치(V2%) · 회전체 용사 = 회전체 +V3
//       용사·정예 치명타 확률 +V0%, 용사 치명타 시 V4초 출혈 (초당 공격력 V5%)
// 개방: 출혈 V6중첩인 적을 용사가 때리면 피 폭발 = 남은 출혈 피해 × V7 한 번에 (출혈 사라짐)
// 용사가 될거야!: 출혈 걸린 모든 적 즉시 피 폭발 (중첩 상관없이)
public class TwinBloodItem : EpicItem
{
    static readonly Color BLOOD = new Color(0.9f, 0.1f, 0.12f);
    Item shot, slash;

    protected override void BuildParts()
    {
        slash = AddSub("ExtraSlash", 0f, Value(1, 35f));
        shot = AddSub("ExtraShot", 0f, Value(2, 40f));
    }

    protected override void OnEquipEpic() => HeroEliteBuff(StatType.CritChance, false, Value(0, 15f));

    public override int OrbitBonusCount => base.OrbitBonusCount + (IsOrbitHero ? Mathf.RoundToInt(Value(3, 1f)) : 0);

    public override void OnSlimeAttack(Weapon weapon)
    {
        if (IsOrbitHero)
            return;
        (IsRangedHero ? shot : slash)?.OnSlimeAttack(weapon);
    }

    public override void AfterHit(ItemHitContext hit)
    {
        base.AfterHit(hit);
        if (!hit.bySlime || !hit.crit || IsItemDamage(hit.data) || hit.enemy == null || hit.enemy.CurHp <= 0f)
            return;
        hit.enemy.ApplyStatusEffect(new BleedEffect(Value(4, 3f), AttackPower * Value(5, 20f) / 100f, slime));
    }

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        base.OnAllyHit(enemy, damage);
        if (!IsHeroDirectHit(damage) || enemy == null || enemy.CurHp <= 0f)
            return;
        BleedEffect bleed = FindEffect<BleedEffect>(enemy);
        int need = Mathf.Clamp(Mathf.RoundToInt(Value(6, 3f)), 1, StackDotEffect.MAX_STACK);
        if (bleed != null && bleed.StackCount >= need)
            HeroSkillVisual.Delay(0f, () => Burst(enemy));
    }

    void Burst(Enemy e)
    {
        if (e == null || e.CurHp <= 0f || e.IsDying || e.statusEffectHandler == null)
            return;
        BleedEffect bleed = FindEffect<BleedEffect>(e);
        if (bleed == null)
            return;
        float dmg = bleed.RemainingDamage * Value(7, 2f);
        e.statusEffectHandler.RemoveEffect(bleed);
        Vector2 pos = e.transform.position;
        EffectManager.Instance?.Play(EffectType.SmallExplosion, pos, 1.2f, BLOOD);
        HeroSkillVisual.PlaySlashMark(pos, 45f, BLOOD, 1.2f, 0.18f, 0.22f);
        HeroSkillVisual.PlaySlashMark(pos, -45f, BLOOD, 1.2f, 0.18f, 0.22f);
        DealItemDamage(e, dmg);
        Proc();
    }

    protected override void OnBeHero()
    {
        var list = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
            if (e != null && IsBleeding(e))
                list.Add(e);
        for (int i = 0; i < list.Count; i++)
        {
            Enemy e = list[i];
            HeroSkillVisual.Delay(0.03f * i, () => Burst(e));
        }
    }
}

// ================= 9. 뇌격 전선 =================
// 기본: 용사·정예 치명타 확률 +V0%, 공격 속도 +V1%
// 개방: 용사·정예 치명타 V2번마다 다음 용사 공격이 천둥 일격 = 맞은 적 자리에 번개 기둥 (반경 V3, 공격력 V4%, 전기) + V5초 스턴 (강적 절반)
// 용사가 될거야!: 슬라임에서 가까운 적 V6기 자리에 천둥 일격이 차례로 떨어짐 (크랙 각성 + 로브 폭격 느낌)
public class ThunderFrontItem : EpicItem
{
    static readonly Color BOLT = new Color(0.55f, 0.8f, 1f);
    int crits;
    bool charged;

    int Need => Mathf.Max(1, Mathf.RoundToInt(Value(2, 15f)));

    protected override void OnEquipEpic()
    {
        HeroEliteBuff(StatType.CritChance, false, Value(0, 13f));
        HeroEliteBuff(StatType.AttackSpeed, true, Value(1, 10f));
    }

    public override void AfterHit(ItemHitContext hit)
    {
        base.AfterHit(hit);
        if (charged || !IsCritByHeroOrElite(hit))
            return;
        if (++crits >= Need)
        {
            crits = 0;
            charged = true;
        }
    }

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        base.OnAllyHit(enemy, damage);
        if (!charged || !IsHeroBasicHit(damage) || enemy == null)
            return;
        charged = false;
        Vector2 pos = enemy.transform.position;
        HeroSkillVisual.Delay(0.05f, () => Strike(pos));
    }

    protected override void OnBeHero()
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(Value(6, 4f)));
        List<Enemy> targets = NearestToSlime(n);
        for (int i = 0; i < targets.Count; i++)
        {
            Vector2 pos = targets[i].transform.position;
            HeroSkillVisual.Delay(0.12f + 0.15f * i, () => Strike(pos));
        }
    }

    void Strike(Vector2 pos)
    {
        if (slime == null)
            return;
        float radius = Value(3, 1.5f);
        PlayDrop(pos, BOLT, 0.3f);
        List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
        EffectManager.Instance?.Play(EffectType.ThunderBlue, pos, radius);
        EffectManager.Instance?.Play(EffectType.ThunderBlueExplosion, pos, radius);
        HeroImpact.Play(HeroImpact.Kind.Burst, pos, radius, BOLT, hits);
        SoundManager.Play(SFXType.ThunderCloudStrike);
        float dmg = AttackPower * Value(4, 200f) / 100f;
        foreach (Enemy e in hits)
        {
            DealElectricDamage(e, dmg);
            Stun(e, Value(5, 1f));
        }
        Proc();
    }

    public override ItemStatus GetStatus() => new ItemStatus { count = charged ? "!" : $"{crits}/{Need}" };
}
