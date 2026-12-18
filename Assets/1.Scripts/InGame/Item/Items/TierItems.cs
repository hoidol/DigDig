using System.Collections.Generic;
using UnityEngine;

// (2026-12-15 사용자) 4등급 아이템 (1 일반 · 2 레어 = 일반 2 또는 보급 · 3 에픽 = 레어 2 · 4 레전드 = 에픽 2, 2026-12-17 재료 2개, 레시피 = ItemData.csv Recipe)
//   수치는 전부 CSV Values (아래 주석의 Values[i]). 대상 = CSV Target (Hero = 용사, Elite = 정예 칸, Both = 둘 다)

// ================= 공용 =================

// 여러 스탯: Stat 열 "A/B/C" ↔ Values 같은 순서 (공격력·공격 속도 = %곱하기, 그 외 = 더하기, 공격 범위 = 화면 값)
public class MultiStatItem : Item
{
    public override void OnEquip()
    {
        StatType[] stats = Data != null ? Data.statTypes : null;
        if (stats == null)
            return;
        for (int i = 0; i < stats.Length; i++)
        {
            bool mul = stats[i] == StatType.AttackPower || stats[i] == StatType.AttackSpeed;
            NewBuff(stats[i], mul).Set(Value(i));
        }
    }
}

// ================= 1등급 (일반) =================

// 선제공격: 웨이브 시작 시 Values[0]초간 공격력 +Values[1]% (대상 = CSV Target)
public class WaveStartAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);
    public override void OnWaveStart(int waveIdx) => buff.SetFor(Value(0, 15f), Value(1, 80f));
}

// 일곱 번째 일격: 용사 기본 공격 Values[0]회째마다 그 공격의 타격 전부 확정 치명타
//   (2026-12-17 사용자) 공격 횟수 기준 (예전: 적중 수 기준 → 여러 적을 맞히면 빨리 참). 공격 번호 = Weapon.AttackSeq / AllyUnitDamageData.slimeAttackId
//   추가 공격(두번 베기 등)·룬 연발처럼 공격 순간 밖에서 나간 타격은 번호 없음 → 세지도, 치명타도 아님
public class NthCritItem : Item
{
    int baseSeq;      // 장착 때의 공격 번호 (이 뒤로 n번째마다)
    int lastProcId;

    int N => Mathf.Max(1, Mathf.RoundToInt(Value(0, 7f)));
    int CurSeq => slime != null && slime.weapon != null ? slime.weapon.AttackSeq : 0;

    public override void OnEquip() => baseSeq = CurSeq;

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!hit.isBasic)
            return;
        int id = hit.data.slimeAttackId;
        if (id <= baseSeq || (id - baseSeq) % N != 0)
            return;
        hit.data.critChance = 100f;
        if (id != lastProcId)
        {
            lastProcId = id;
            Proc();
        }
    }

    // 남은 공격 횟수 (다음 확정 치명타 공격까지)
    public override ItemStatus GetStatus()
    {
        int n = N;
        return new ItemStatus { count = (n - (CurSeq - baseSeq) % n).ToString() };
    }
}

// ================= 2등급 (레어) =================

// 마력 순환 (2026-12-18 사용자 ItemRecipe 창): 용사 체력 +Values[0], 웨이브 시작 시 스킬 쿨타임(에너지 1개) Values[1]% 충전,
//   용사 스킬 사용 시 Values[2]% 확률로 스킬 쿨타임 Values[3]% 충전 (이전: 스킬 사용 시 Values[0]% 확률로 Values[1]% 충전만)
public class SkillProcChargeItem : Item
{
    public override void OnEquip() => NewBuff(StatType.MaxHp, false).Set(Value(0, 5f));

    public override void OnWaveStart(int waveIdx)
    {
        float ratio = Value(1, 30f) / 100f;
        if (ratio <= 0f)
            return;
        ChargeHeroEnergy(ratio);
        Proc();
    }

    public override void OnSkillUsed(int skillIndex)
    {
        if (Roll(Value(2, 20f)))
        {
            ChargeHeroEnergy(Value(3, 25f) / 100f);
            Proc();
        }
    }
}

// 보호 마법 파괴: 강적(엘리트·보스)의 면역 쉴드를 대상 공격이 맞히면 깨뜨림 (웨이브당 Values[0]회)
//   피해 면역이었으면 그 타격은 줄지 않은 피해. Values[1] = 강적 피해 +% (비우면 없음, 에픽 거인 사냥꾼)
//   (2026-12-18) 하위 클래스 ShieldBreakerItem = 방패 깨기 (값 순서가 다름). 이 클래스(CSV Class ShieldBreak) = 거인 사냥꾼
public class ShieldBreakItem : Item
{
    static readonly Color BREAK_COLOR = new Color(0.55f, 0.9f, 1f);
    int charges;

    protected virtual int MaxCharges => Mathf.RoundToInt(Value(0, 2f));
    protected virtual float BreakChance => 100f; // 보호 마법이 켜진 강적을 맞혔을 때 깨뜨릴 확률(%)

    public override void OnEquip()
    {
        charges = MaxCharges;
        NewBuff(StatType.EliteBossDamage, false).Set(StrongDamage);
    }

    protected virtual float StrongDamage => Value(1, 0f); // 강적 피해 +% (거인 사냥꾼)

    public override void OnWaveStart(int waveIdx) => charges = MaxCharges;

    public override ItemStatus GetStatus() => new ItemStatus { count = charges.ToString() }; // 이번 웨이브 남은 횟수

    public override void BeforeHit(ItemHitContext hit)
    {
        if (charges <= 0 || !IsTargetUnit(hit.data.Attacker) || Item.IsItemDamage(hit.data))
            return;
        StrongEnemyGuard guard = StrongEnemyGuard.Get(hit.enemy);
        if (guard == null || !guard.IsActive)
            return;
        if (BreakChance < 100f && !Roll(BreakChance))
            return;
        bool wasDamage = guard.ReducesDamage;
        guard.Stop();
        charges--;
        Proc();
        if (wasDamage)
            hit.damageMul /= StrongEnemyGuard.DAMAGE_TAKEN_RATE; // Enemy.TakeDamage가 이미 곱한 면역 배율을 되돌림
        EffectManager.PlayPopText((Vector2)hit.enemy.HpPoint.position + Vector2.up * 0.5f, TranslateManager.GetText("Item_ShieldBroken"), BREAK_COLOR);
    }
}

// 방패 깨기 (2026-12-18 사용자 ItemRecipe 창): 용사·정예 공격력 +Values[0]%, 보호 마법이 켜진 강적을 맞히면 Values[1]% 확률로 깨뜨림 (웨이브당 Values[2]회)
//   대상 = CSV Target (Both = 용사·정예). 이전: 확정으로 깨뜨림, 공격력 없음
public class ShieldBreakerItem : ShieldBreakItem
{
    protected override int MaxCharges => Mathf.RoundToInt(Value(2, 2f));
    protected override float BreakChance => Value(1, 5f);
    protected override float StrongDamage => 0f;

    public override void OnEquip()
    {
        base.OnEquip();
        NewBuff(StatType.AttackPower, true).Set(Value(0, 15f));
    }
}

// 정예 연계 (2026-12-18 사용자 ItemRecipe 창): 용사·정예 칸 공격력 +Values[0]%, 공격 속도 +Values[1]% (CSV Target과 상관없이 둘 다),
//   정예 칸 미니언이 스킬을 쓸 때마다(쿨타임이 다 차서 발동) 용사 스킬 쿨타임 Values[2]% 충전 (이전: 충전 Values[0]%만)
public class EliteSkillLinkItem : Item
{
    public override void OnEquip()
    {
        NewBuff(StatType.AttackPower, true, true, true).Set(Value(0, 15f));
        NewBuff(StatType.AttackSpeed, true, true, true).Set(Value(1, 5f));
    }

    public override void OnMinionSkillUsed(Minion minion)
    {
        if (IsEliteMinion(minion))
        {
            ChargeHeroEnergy(Value(2, 10f) / 100f);
            Proc();
        }
    }
}

// 맥박: 웨이브 중 Values[0]초마다 Values[1]초간 공격력 +Values[2]%, 공격 속도 +Values[3]%, (2026-12-18 사용자) 치명타 확률 +Values[4]%
public class PeriodicBuffItem : Item
{
    ItemBuff attack, speed, crit;
    float timer;

    public override void OnEquip()
    {
        attack = NewBuff(StatType.AttackPower, true);
        speed = NewBuff(StatType.AttackSpeed, true);
        crit = NewBuff(StatType.CritChance, false);
    }

    public override void OnWaveStart(int waveIdx) => timer = 0f;

    public override void Tick(float dt)
    {
        if (!IsWave)
            return;
        timer += dt;
        if (timer < Value(0, 20f))
            return;
        timer = 0f;
        attack.SetFor(Value(1, 3f), Value(2, 30f));
        speed.SetFor(Value(1, 3f), Value(3, 10f));
        crit.SetFor(Value(1, 3f), Value(4, 0f));
    }

    // 발동 중 + 다음 발동까지 (웨이브 중에만 돎)
    public override ItemStatus GetStatus()
    {
        ItemStatus st = base.GetStatus();
        float period = Value(0, 20f);
        if (IsWave && period > 0f)
        {
            st.cooldownDuration = period;
            st.cooldownRemain = Mathf.Max(0f, period - timer);
        }
        return st;
    }
}

// ================= 3등급 (에픽) =================

// 이중 타겟: 용사 기본 공격마다 공격 범위 안 다른 적 Values[0]기도 공격력만큼 공격 (치명타 적용)
public class ExtraTargetItem : Item
{
    public override void OnSlimeAttack(Weapon weapon) => HitExtraTargets(Mathf.RoundToInt(Value(0, 1f)));
}

// 학살의 메아리: 스킬 사용 후 Values[0]초 안에 용사가 적 Values[1]기 이상 처치하면 에너지 Values[2]% 충전 (발동 1번에 1번)
public class SkillKillEnergyItem : Item
{
    float window;
    int kills;

    public override void OnSkillUsed(int skillIndex)
    {
        window = Value(0, 5f);
        kills = 0;
    }

    public override void Tick(float dt) { if (window > 0f) window -= dt; }

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (window <= 0f || !(killer is Slime))
            return;
        if (++kills < Value(1, 5f))
            return;
        window = 0f;
        ChargeHeroEnergy(Value(2, 70f) / 100f);
        Proc();
    }

    // 스킬 뒤 처치 창: 남은 초 + 처치 수
    public override ItemStatus GetStatus() => window > 0f
        ? new ItemStatus { activeRemain = window, activeDuration = Value(0, 5f), count = $"{kills}/{Mathf.RoundToInt(Value(1, 5f))}" }
        : new ItemStatus();
}

// 파편 폭발: 대상(용사·정예)이 적을 처치하면 파편 Values[0]개가 반경 Values[2] 안 랜덤 적에게 날아가 마지막 피해의 Values[1]%
//   Values[3] = 파편으로 처치하면 다시 파편이 터지는 횟수 (0 = 없음, 레전드 사신의 낫)
public class ShardBurstItem : Item
{
    static readonly Color SHARD_COLOR = new Color(0.85f, 0.9f, 1f);
    const int MAX_SHARDS_PER_KILL = 30; // 연쇄가 너무 커지지 않게
    int shardsLeft;

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (IsItemKill(enemy) || !IsTargetUnit(killer))
            return;
        float last = enemy.killedBy != null && enemy.killedBy.damage > 0f ? enemy.killedBy.damage : AttackPower;
        shardsLeft = MAX_SHARDS_PER_KILL;
        if (HeroSlimeAbility.EnemiesInRange(enemy.transform.position, Value(2, 2.5f)).Exists(e => e != enemy))
            Proc();
        Burst(enemy.transform.position, last * Value(1, 30f) / 100f, 0, enemy);
    }

    void Burst(Vector2 from, float damage, int depth, Enemy except)
    {
        List<Enemy> near = HeroSlimeAbility.EnemiesInRange(from, Value(2, 2.5f));
        near.Remove(except);
        int count = Mathf.RoundToInt(Value(0, 3f));
        for (int i = 0; i < count && near.Count > 0 && shardsLeft > 0; i++)
        {
            int idx = Random.Range(0, near.Count);
            Enemy target = near[idx];
            near.RemoveAt(idx);
            shardsLeft--;
            PlayLine(from, target.transform.position, SHARD_COLOR);
            DealItemDamage(target, damage);
            if (target.CurHp <= 0f && depth < Mathf.RoundToInt(Value(3, 0f)))
                Burst(target.transform.position, damage, depth + 1, target);
        }
    }
}

// 정예 지휘: 정예 칸 미니언 공격력 +Values[0]%, 스킬 쿨타임 -Values[1]% (= 스킬 충전 속도 +)
public class EliteCommandItem : Item
{
    public override void OnEquip()
    {
        NewBuff(StatType.AttackPower, true, false, true).Set(Value(0, 30f));
        float cut = Mathf.Clamp(Value(1, 15f) / 100f, 0f, 0.95f);
        NewBuff(StatType.SkillCooldownSpeed, false, false, true).Set((1f / (1f - cut) - 1f) * 100f);
    }
}

// ================= 4등급 (레전드) =================

// 만능: 여러 스탯(MultiStat과 같음) + 강적의 피해 면역 쉴드를 무시 (대상 공격은 면역 중에도 피해 그대로)
public class AlmightyItem : MultiStatItem
{
    public override void BeforeHit(ItemHitContext hit)
    {
        if (!IsTargetUnit(hit.data.Attacker))
            return;
        StrongEnemyGuard guard = StrongEnemyGuard.Get(hit.enemy);
        if (guard != null && guard.ReducesDamage)
        {
            hit.damageMul /= StrongEnemyGuard.DAMAGE_TAKEN_RATE;
            Proc();
        }
    }
}

// 삼중 사격: 용사 기본 공격 추가 대상 Values[0]기 + 치명타 확률 +Values[3]%p + 용사 치명타가 맞은 적 Values[1]초간 Values[2]% 슬로우
public class TripleCritItem : ExtraTargetItem
{
    public override void OnEquip() => NewBuff(StatType.CritChance, false).Set(Value(3, 10f));

    public override void AfterHit(ItemHitContext hit)
    {
        if (!hit.bySlime || !hit.crit || hit.enemy == null || hit.enemy.CurHp <= 0f || hit.enemy.statusEffectHandler == null)
            return;
        hit.enemy.statusEffectHandler.Apply(new FixedSlowEffect(Value(1, 3f), Mathf.Clamp01(1f - Value(2, 60f) / 100f)));
        Proc();
    }
}

// 서리와 불꽃 (회전체): 회전체 +Values[0]개. 용사 기본 공격이 맞으면 Values[1]% 확률로 Values[2]초 빙결,
//   Values[3]% 확률로 Values[4]초 화상(초당 공격력 Values[5]%). 화상·빙결 걸린 적에게 용사 기본 공격 피해 +Values[6]%
public class FrostFireOrbitItem : Item
{
    public override int OrbitBonusCount => Mathf.RoundToInt(Value(0, 2f));

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage))
            return;
        bool proc = false;
        if (Roll(Value(1, 10f)))
        {
            enemy.ApplyStatusEffect(new FreezeEffect(Value(2, 1f)));
            proc = true;
        }
        if (Roll(Value(3, 20f)))
        {
            enemy.ApplyStatusEffect(new FlameEffect(Value(4, 3f), AttackPower * Value(5, 20f) / 100f, slime));
            proc = true;
        }
        if (proc)
            Proc();
    }

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.isBasic && (IsBurning(hit.enemy) || IsFrozen(hit.enemy)))
            hit.damageMul *= 1f + Value(6, 30f) / 100f;
    }
}

// 피의 검무 (베기): 용사 공격이 맞으면 Values[0]% 확률로 Values[1]초 출혈(초당 공격력 Values[2]%),
//   출혈 걸린 적을 맞히면 Values[3]% 확률로 Values[4]초 Values[5]% 슬로우, 출혈+슬로우 걸린 적에게 치명타 확률 +Values[6]%p
public class BleedSlashItem : Item
{
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!(damage.Attacker is Slime) || IsItemDamage(damage))
            return;
        bool proc = false;
        if (IsBleeding(enemy) && Roll(Value(3, 35f)) && enemy.statusEffectHandler != null)
        {
            enemy.statusEffectHandler.Apply(new FixedSlowEffect(Value(4, 3f), Mathf.Clamp01(1f - Value(5, 60f) / 100f)));
            proc = true;
        }
        if (Roll(Value(0, 40f)))
        {
            enemy.ApplyStatusEffect(new BleedEffect(Value(1, 3f), AttackPower * Value(2, 10f) / 100f, slime));
            proc = true;
        }
        if (proc)
            Proc();
    }

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.bySlime && IsBleeding(hit.enemy) && IsSlowed(hit.enemy))
            hit.data.critChance += Value(6, 30f);
    }
}

// 도트 증폭: 용사 공격 범위 안 적의 화상·출혈·속박 지속 피해 ×Values[0] (누가 걸었든) + 공격 범위 +Values[1] (화면 값)
public class DotAmpItem : Item
{
    public override void OnEquip() => NewBuff(StatType.AttackRange, false).Set(Value(1, 100f));

    public override float DotDamageMul(Enemy enemy)
    {
        if (enemy == null || slime == null || slime.statMgr == null)
            return 1f;
        float r = slime.statMgr.AttackRange;
        return ((Vector2)(enemy.transform.position - slime.transform.position)).sqrMagnitude <= r * r ? Value(0, 2f) : 1f;
    }
}

// 대현자의 서: 스킬 쿨타임 -Values[0]%, 스킬(1·2단계) 피해 +Values[1]%, 스킬 사용 시 Values[2]% 확률로 에너지 1개 즉시 회복
public class ArchSageItem : Item
{
    public override float ChargeTimeMul => Mathf.Clamp(1f - Value(0, 25f) / 100f, 0.05f, 1f);

    public override void BeforeHit(ItemHitContext hit)
    {
        string tag = hit.data.meterTag;
        if (hit.bySlime && (tag == HeroSlimeAbility.TAG_SKILL1 || tag == HeroSlimeAbility.TAG_SKILL2))
            hit.damageMul *= 1f + Value(1, 50f) / 100f;
    }

    public override void OnSkillUsed(int skillIndex)
    {
        if (Roll(Value(2, 40f)))
        {
            ChargeHeroEnergy(1f);
            Proc();
        }
    }
}

// 군단장의 깃발: 정예 칸 미니언 공격력 +Values[0]%·공격 속도 +Values[1]%, 정예 미니언 공격이 맞은 적 근처 적 1기도 같은 피해,
//   용사 스킬 사용 시 정예 미니언 스킬 쿨타임 Values[2]% 충전
public class WarlordItem : Item
{
    const float SPLASH_RADIUS = 1.5f;
    static bool splashing; // 추가 타격이 다시 추가 타격을 부르지 않게

    public override void OnEquip()
    {
        NewBuff(StatType.AttackPower, true, false, true).Set(Value(0, 40f));
        NewBuff(StatType.AttackSpeed, true, false, true).Set(Value(1, 40f));
    }

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (splashing || !(damage.Attacker is Minion m) || !IsEliteMinion(m) || damage.damage <= 0f)
            return;
        Enemy other = null;
        float best = float.MaxValue;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(enemy.transform.position, SPLASH_RADIUS))
        {
            if (e == enemy)
                continue;
            float d = ((Vector2)(e.transform.position - enemy.transform.position)).sqrMagnitude;
            if (d < best)
            {
                best = d;
                other = e;
            }
        }
        if (other == null)
            return;
        splashing = true;
        try { MinionEvolution.DealDamage(m, other, damage.damage); }
        finally { splashing = false; }
    }

    public override void OnSkillUsed(int skillIndex)
    {
        var minions = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (minions == null)
            return;
        foreach (Minion m in minions)
            if (m != null)
                m.ChargeSkillRatio(Value(2, 30f) / 100f);
        if (minions.Count > 0)
            Proc();
    }
}

// 사신의 낫: 파편 폭발(연쇄 포함, ShardBurstItem Values[0~3]) + 대상 공격 뒤 체력 Values[4]% 이하로 남은 일반 적 즉사
public class ReaperItem : ShardBurstItem
{
    public override void AfterHit(ItemHitContext hit)
    {
        Enemy e = hit.enemy;
        if (e == null || e.CurHp <= 0f || e.enemyType != EnemyType.Normal || !IsTargetUnit(hit.data.Attacker))
            return;
        if (e.CurHp <= e.MaxHp * Value(4, 10f) / 100f)
        {
            DealItemDamage(e, e.CurHp * 100f + 1f);
            Proc();
        }
    }
}
