using System.Collections.Generic;
using UnityEngine;

// (2026-12-19 사용자) 각인 효과 (HeroCoreData.csv Class → HeroCoreManager.FACTORY). 값 = Values 번호(V0, V1 …), 설명 = 시트 Desc
//   모두 EpicItem을 부모로: 초기화 = OnEquipEpic · 스킬 사용 = OnHeroSkill(idx) · 용사가 될거야! = OnBeHero / BeHeroActive(지속 동안)
//   스킬 1·2 피해 = meterTag Skill1·Skill2 (HeroSlimeAbility.DamageEnemy). 아이템 피해(DealItemDamage)는 다시 각인을 일으키지 않음
public abstract class HeroCoreItem : EpicItem
{
    protected static readonly Color BOLT = new Color(0.55f, 0.8f, 1f);
    protected static readonly Color GOLD = new Color(1f, 0.83f, 0.35f);
    protected static readonly Color FIRE = new Color(1f, 0.45f, 0.15f);
    protected static readonly Color ICE = new Color(0.6f, 0.9f, 1f);
    protected static readonly Color BLOOD = new Color(0.85f, 0.1f, 0.15f);

    protected HeroCoreData HeroCore => Data as HeroCoreData;
    protected override bool ProcOnBeHero => HeroCore != null && (HeroCore.slot == HeroCoreSlot.Legend || HeroCore.slot == HeroCoreSlot.Awaken);
    protected float Ap(int i, float defaultPercent) => AttackPower * Value(i, defaultPercent) / 100f;

    // 스킬 1·2 피해면 0·1, 아니면 -1
    protected static int SkillIndexOf(AllyUnitDamageData d)
    {
        if (d == null || IsItemDamage(d) || !(d.Attacker is Slime))
            return -1;
        return d.meterTag == HeroSlimeAbility.TAG_SKILL1 ? 0 : d.meterTag == HeroSlimeAbility.TAG_SKILL2 ? 1 : -1;
    }

    protected static bool IsSkillHit(ItemHitContext hit) => hit != null && hit.bySlime && SkillIndexOf(hit.data) >= 0;
    protected static bool IsMainSkill(int idx) => idx == 0 || idx == 1;
    protected static Vector2 PosOf(Enemy e) => e != null ? (Vector2)e.transform.position : Vector2.zero;

    // (2026-12-19 사용자) 스킬 사용 시 버프 = 용사 → 정예 미니언마다 점프하듯 날아가는 이펙트 (Resources/Effect/EngraveJumpEffect, FxJumpEffect)
    //   차례 간격·높이·시간 = 프리팹 FxJumpEffect 값, 색 = 루트 FxTint
    protected void PlayJumpToElites(Color color)
    {
        if (slime == null || EffectManager.Instance == null || EliteArea.Current == null)
            return;
        List<Minion> elites = EliteArea.Current.GetEliteMinions();
        if (elites == null || elites.Count == 0)
            return;
        Vector2 from = slime.bodyCenterTr != null ? slime.bodyCenterTr.position : slime.transform.position;
        int n = 0;
        foreach (Minion m in elites)
        {
            if (m == null || !m.gameObject.activeInHierarchy)
                continue;
            Effect e = EffectManager.Instance.GetEffect(EffectType.EngraveJump);
            if (!(e is FxJumpEffect fx))
            {
                if (e != null)
                    e.EndEffect();
                return;
            }
            if (fx.TryGetComponent(out FxTint tint))
                tint.SetColor(color);
            fx.PlayJump(from, m.transform, n * fx.stagger);
            n++;
        }
    }

    protected static Color JumpColorOf(StatType stat) => stat switch
    {
        StatType.AttackSpeed => BOLT,
        StatType.AttackRange => new Color(0.5f, 1f, 0.55f),
        StatType.DamageToLight or StatType.DamageToNormal or StatType.DamageToArmored or StatType.DamageToEthereal => FIRE,
        _ => GOLD,
    };

    protected static void Shock(Vector2 pos, float radius, Color color, List<Enemy> hits = null)
    {
        HeroImpact.Play(HeroImpact.Kind.Burst, pos, radius, color, hits);
    }

    // 출혈 터뜨리기 (남은 출혈 피해 × mul, 출혈 해제)
    protected void BurstBleed(Enemy e, float mul)
    {
        if (e == null || e.CurHp <= 0f || e.statusEffectHandler == null)
            return;
        BleedEffect bleed = FindEffect<BleedEffect>(e);
        if (bleed == null)
            return;
        float dmg = bleed.RemainingDamage * mul;
        e.statusEffectHandler.RemoveEffect(bleed);
        Vector2 pos = e.transform.position;
        EffectManager.Instance?.Play(EffectType.SmallExplosion, pos, 1.2f, BLOOD);
        HeroSkillVisual.PlaySlashMark(pos, 45f, BLOOD, 1.2f, 0.18f, 0.22f);
        HeroSkillVisual.PlaySlashMark(pos, -45f, BLOOD, 1.2f, 0.18f, 0.22f);
        DealItemDamage(e, dmg);
        Proc();
    }
}

// =====================================================================
// A: 스킬 1·2 강화 (HeroSlimeAbility.SkillValue / DamageEnemy / 범위 getter가 ItemSupply.SkillValueMul·Add로 모음)
// =====================================================================

// 위력·지속·확장·연발·포위·기절·속박·불꽃·핏빛·행운·고양·저주 심화: Stat = 손댈 수치, V0 = +% (타수 = +개, 확률 = ×배)
public class SkillLeverHeroCore : HeroCoreItem
{
    string kind;
    string Kind => kind ??= HeroCoreManager.LEVER_KINDS.TryGetValue(HeroCore?.statText ?? "", out string k) ? k : "";

    public override float SkillValueMul(string k)
    {
        if (k != Kind || k == "타수")
            return 1f;
        return k == HeroSlimeAbility.KIND_CHANCE ? Value(0, 1.5f) : 1f + Value(0, 30f) / 100f;
    }

    public override float SkillValueAdd(string k) => k == Kind && k == "타수" ? Value(0, 1f) : 0f;
}

// 압축(Duration/Damage: 지속 -V0%, 피해 +V1%) · 확산(Range/Damage: 범위 +V0%, 피해 -V1%)
//   첫 수치가 지속이면 줄고(압축), 아니면 늘어남(확산). 두 번째(피해)는 반대 방향
public class SkillTradeoffHeroCore : HeroCoreItem
{
    string k0, k1;

    void Parse()
    {
        if (k0 != null)
            return;
        string[] levers = (HeroCore?.statText ?? "").Split('/');
        k0 = levers.Length > 0 && HeroCoreManager.LEVER_KINDS.TryGetValue(levers[0].Trim(), out string a) ? a : "";
        k1 = levers.Length > 1 && HeroCoreManager.LEVER_KINDS.TryGetValue(levers[1].Trim(), out string b) ? b : "";
    }

    float Sign0 { get { Parse(); return k0 == "지속" ? -1f : 1f; } }

    public override float SkillValueMul(string k)
    {
        Parse();
        float v = 1f;
        if (k == k0)
            v *= Mathf.Max(0.1f, 1f + Sign0 * Value(0, 40f) / 100f);
        if (k == k1)
            v *= Mathf.Max(0.1f, 1f - Sign0 * Value(1, 50f) / 100f);
        return v;
    }
}

// 공용: 되돌림(스킬 1·2를 쓰면 V0% 확률로 에너지 1개) · 순환(충전 중 에너지 V0%) · Stat이 있으면 그 수치 +V0% (숙련 = 피해)
public class SkillCommonHeroCore : HeroCoreItem
{
    string Lever => HeroCoreManager.LEVER_KINDS.TryGetValue(HeroCore?.statText ?? "", out string k) ? k : null;
    bool IsRefund => Key != null && Key.Contains("Refund");

    public override float SkillValueMul(string k) => Lever != null && k == Lever ? 1f + Value(0, 15f) / 100f : 1f;

    protected override void OnHeroSkill(int skillIndex)
    {
        if (!IsMainSkill(skillIndex) || Lever != null)
            return;
        if (IsRefund)
        {
            if (!Roll(Value(0, 25f)))
                return;
            ChargeHeroEnergy(1f);
            EffectManager.PlayPopText(SlimePos + Vector2.up * 1.6f, "+1", GOLD);
        }
        else
            ChargeHeroEnergy(Value(0, 20f) / 100f);
        Proc();
    }
}

// =====================================================================
// B: 용사 강화 · 상성 (wave 10·20 짝 카드의 아래 줄)
// =====================================================================

// 기세·질풍·매의 시야: 스킬을 쓰는 즉시 V0초 동안 용사·정예 Stat +V1% (+ 용사 → 정예로 점프 이펙트)
//   (2026-12-19 사용자) 스킬 사용 즉시 발동. 이전 = 값 순서가 뒤바뀌어(V1초·V0%) 있었고 정예에는 안 걸렸음
public class SkillCastBuffHeroCore : HeroCoreItem
{
    ItemBuff buff;
    protected virtual bool Multiply => true;

    protected override void OnEquipEpic() => buff = NewBuff(Data.hasStat ? Data.statType : StatType.AttackPower, Multiply, true, true);

    protected override void OnHeroSkill(int skillIndex)
    {
        if (buff == null)
            return;
        buff.SetFor(Value(0, 4f), Value(1, 15f));
        PlayJumpToElites(JumpColorOf(Data.hasStat ? Data.statType : StatType.AttackPower));
    }
}

// 집중: 스킬을 쓰면 다음 기본 공격 V0발 확정 치명타 (근거리 휘두르기 한 번 = 1발)
public class SkillCastCritHeroCore : HeroCoreItem
{
    int pending;
    int lastAttackId = int.MinValue;

    protected override void OnHeroSkill(int skillIndex)
    {
        pending = Mathf.Max(pending, Mathf.RoundToInt(Value(0, 3f)));
        Proc();
    }

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!hit.isBasic || !hit.bySlime)
            return;
        int id = hit.data.slimeAttackId;
        if (id != lastAttackId)
        {
            if (pending <= 0)
                return;
            pending--;
            lastAttackId = id;
        }
        hit.data.critChance = 100f;
    }

    public override ItemStatus GetStatus() => new ItemStatus { count = pending > 0 ? pending.ToString() : null };
}

// 축전: 스킬을 쓰면 충전 중인 에너지 V0% 즉시
public class SkillCastChargeHeroCore : HeroCoreItem
{
    protected override void OnHeroSkill(int skillIndex)
    {
        ChargeHeroEnergy(Value(0, 25f) / 100f);
        Proc();
    }
}

// 경갑·중갑·중장갑·영체 파쇄: 스킬을 쓰는 즉시 V0초 동안 용사·정예 그 방어 타입 적 피해 +V1% (Stat = DamageToLight 등, 더하기)
//   (2026-12-19 사용자) 스킬 사용 즉시 발동으로 바꿈 (이전 = 늘 +V0%)
public class DefenceDamageHeroCore : SkillCastBuffHeroCore
{
    protected override bool Multiply => false;
}

// =====================================================================
// Epic (wave 30): 스킬을 쓸 때 같이 발동
// =====================================================================

// 낙뢰(연타): 스킬이 적을 맞힐 때마다 V0% 확률로 번개 (공격력 V1%, 전기)
public class SkillHitBoltHeroCore : HeroCoreItem
{
    public override void AfterHit(ItemHitContext hit)
    {
        if (!IsSkillHit(hit) || !Roll(Value(0, 3f)))
            return;
        Enemy e = hit.enemy;
        Vector2 pos = PosOf(e);
        HeroSkillVisual.Delay(0.05f, () =>
        {
            if (slime == null)
                return;
            PlayDrop(pos, BOLT, 0.22f);
            EffectManager.Instance?.Play(EffectType.ThunderBlue, pos, 0.8f);
            SoundManager.Play(SFXType.Thunder);
            if (e != null && e.CurHp > 0f)
                DealElectricDamage(e, Ap(1, 80f));
            Proc();
        });
    }
}

// 일제 사격(연타): 스킬이 V0번 맞힐 때마다 정예 미니언 전원이 그 적에게 한 발 (각자 공격력 V1%)
public class SkillHitVolleyHeroCore : HeroCoreItem
{
    int hits;
    int Need => Mathf.Max(1, Mathf.RoundToInt(Value(0, 5f)));

    public override void AfterHit(ItemHitContext hit)
    {
        if (!IsSkillHit(hit) || ++hits < Need)
            return;
        hits = 0;
        Enemy target = hit.enemy;
        HeroSkillVisual.Delay(0.05f, () => Volley(target));
    }

    void Volley(Enemy target)
    {
        List<Minion> elites = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (target == null || target.CurHp <= 0f || elites == null || elites.Count == 0)
            return;
        float mul = Value(1, 100f) / 100f;
        foreach (Minion m in elites)
        {
            if (m == null || target == null || target.CurHp <= 0f)
                continue;
            PlayLine(m.transform.position, target.transform.position, GOLD);
            DealItemDamage(target, m.AttackPower * mul);
        }
        Proc();
    }

    public override ItemStatus GetStatus() => new ItemStatus { count = $"{hits}/{Need}" };
}

// 여진(지점): 스킬을 쓴 자리에 V0초 뒤 폭발 (반경 V1, 공격력 V2%)
public class SkillPointBlastHeroCore : HeroCoreItem
{
    public override void OnSkillUsedAt(HeroSkillUsedEvent e)
    {
        if (e == null || !e.hasPos || !IsMainSkill(e.skill))
            return;
        Vector2 pos = e.pos;
        float radius = Value(1, 1f);
        HeroSkillVisual.Delay(Mathf.Max(0.05f, Value(0, 1f)), () =>
        {
            if (slime == null)
                return;
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
            EffectManager.Instance?.Play(EffectType.MortarExplosion, pos, radius);
            Shock(pos, radius, GOLD, hits);
            float dmg = Ap(2, 150f);
            foreach (Enemy en in hits)
                DealItemDamage(en, dmg);
            Proc();
        });
    }
}

// 불꽃 자국(이동): 이동하는 스킬(이동 태그)이 적을 맞힌 자리에 V0초 동안 불길 (초당 공격력 V1% 화상)
//   "지나간 자리" = 움직이는 스킬이 적을 맞힌 자리를 따라 깔림 (0.3초·0.5 거리마다 하나, 최대 12개)
public class SkillMoveTrailHeroCore : HeroCoreItem
{
    const float RADIUS = 0.7f, TICK = 0.5f, MIN_GAP_TIME = 0.3f, MIN_GAP_DIST = 0.5f;
    const int MAX_PATCHES = 12;

    class Patch { public Vector2 pos; public float until, nextTick; }
    readonly List<Patch> patches = new List<Patch>();
    float lastTime = -99f;
    Vector2 lastPos;

    public override void AfterHit(ItemHitContext hit)
    {
        int idx = SkillIndexOf(hit?.data);
        if (idx < 0 || !hit.bySlime || Hero == null || !Hero.SkillHasTag(idx, "이동"))
            return;
        Vector2 pos = PosOf(hit.enemy);
        if (Time.time - lastTime < MIN_GAP_TIME || (pos - lastPos).sqrMagnitude < MIN_GAP_DIST * MIN_GAP_DIST)
            return;
        lastTime = Time.time;
        lastPos = pos;
        if (patches.Count >= MAX_PATCHES)
            patches.RemoveAt(0);
        patches.Add(new Patch { pos = pos, until = Time.time + Value(0, 3f), nextTick = Time.time });
        EffectManager.Instance?.Play(EffectType.Flame, pos);
        Proc();
    }

    public override void Tick(float dt)
    {
        for (int i = patches.Count - 1; i >= 0; i--)
        {
            Patch p = patches[i];
            if (Time.time >= p.until)
            {
                patches.RemoveAt(i);
                continue;
            }
            if (Time.time < p.nextTick)
                continue;
            p.nextTick = Time.time + TICK;
            float dps = Ap(1, 30f);
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(p.pos, RADIUS))
                e.ApplyStatusEffect(new FlameEffect(1.5f, dps, slime));
        }
    }

    public override void OnWaveEnd(int waveIdx) => patches.Clear();
    public override ItemStatus GetStatus() => new ItemStatus { count = patches.Count > 0 ? patches.Count.ToString() : null };
}

// 마무리 일격(마무리): 스킬 1·2가 끝날 때 용사 주변 충격파 (반경 V0, 공격력 V1%, V2초 스턴, 강적 절반)
public class SkillEndShockHeroCore : HeroCoreItem
{
    public override void OnSkillEnded(int skillIndex)
    {
        if (slime == null)
            return;
        Vector2 pos = SlimePos;
        float radius = Value(0, 1.5f);
        List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
        HeroImpact.Play(HeroImpact.Kind.Heavy, pos, radius, GOLD, hits);
        SoundManager.Play(SFXType.GuardianSlam);
        float dmg = Ap(1, 200f);
        foreach (Enemy e in hits)
        {
            DealItemDamage(e, dmg);
            Stun(e, Value(2, 1f));
        }
        Proc();
    }
}

// 여운(마무리): 스킬 1·2가 끝날 때 충전 중인 에너지 V0% 즉시
public class SkillEndChargeHeroCore : HeroCoreItem
{
    public override void OnSkillEnded(int skillIndex)
    {
        ChargeHeroEnergy(Value(0, 20f) / 100f);
        Proc();
    }
}

// 파쇄(스턴): 스턴(빙결 포함)된 적을 용사·정예가 처치하면 그 자리에 파편 폭발 (반경 V0, 공격력 V1%)
public class StunKillShatterHeroCore : HeroCoreItem
{
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (enemy == null || IsItemKill(enemy) || !IsStunned(enemy) || !(killer is Slime || IsEliteMinion(killer)))
            return;
        Vector2 pos = PosOf(enemy);
        float radius = Value(0, 1f), dmg = Ap(1, 100f);
        HeroSkillVisual.Delay(0.05f, () =>
        {
            if (slime == null)
                return;
            DealAreaDamage(pos, radius, dmg, enemy);
            Shock(pos, radius, ICE);
            Proc();
        });
    }
}

// 들불(화상): 화상 걸린 적을 처치하면 반경 V0 안 적에게 화상 옮김 (같은 세기, 3초)
public class BurnKillSpreadHeroCore : HeroCoreItem
{
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (enemy == null || IsItemKill(enemy) || !IsBurning(enemy))
            return;
        FlameEffect flame = FindEffect<FlameEffect>(enemy);
        float dps = flame != null ? flame.DamagePerSecond : AttackPower * 0.2f;
        Vector2 pos = PosOf(enemy);
        int n = 0;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Value(0, 1f)))
        {
            if (e == enemy || e.CurHp <= 0f)
                continue;
            e.ApplyStatusEffect(new FlameEffect(3f, dps, slime));
            PlayLine(pos, e.transform.position, FIRE);
            n++;
        }
        if (n > 0)
            Proc();
    }
}

// 상처 폭발(출혈): 스킬이 출혈 V0중첩 적을 맞히면 피 폭발 (남은 출혈 피해 × V1)
public class BleedBurstHeroCore : HeroCoreItem
{
    public override void AfterHit(ItemHitContext hit)
    {
        if (!IsSkillHit(hit) || hit.enemy == null || hit.enemy.CurHp <= 0f)
            return;
        BleedEffect bleed = FindEffect<BleedEffect>(hit.enemy);
        if (bleed == null || bleed.StackCount < Mathf.Max(1, Mathf.RoundToInt(Value(0, 3f))))
            return;
        Enemy e = hit.enemy;
        float mul = Value(1, 2f);
        HeroSkillVisual.Delay(0.05f, () => BurstBleed(e, mul));
    }
}

// 맥동(지속): 스킬 1·2가 켜져 있는 동안 용사·정예 공격 속도 +V0%
public class SkillActiveBuffHeroCore : HeroCoreItem
{
    ItemBuff buff;
    protected override void OnEquipEpic() => buff = NewBuff(Data.hasStat ? Data.statType : StatType.AttackSpeed, true, true, true);

    public override void Tick(float dt)
    {
        HeroSlimeAbility h = Hero;
        bool on = h != null && (h.IsSkillRunning(0) || h.IsSkillRunning(1));
        buff?.Set(on ? Value(0, 20f) : 0f);
    }
}

// 혹한(슬로우): 슬로우 걸린 적을 용사·정예가 공격하면 V0% 확률로 V1초 빙결 (같은 적은 V2초에 한 번)
public class SlowedFreezeHeroCore : HeroCoreItem
{
    readonly Dictionary<Enemy, float> next = new Dictionary<Enemy, float>();

    public override void AfterHit(ItemHitContext hit)
    {
        Enemy e = hit?.enemy;
        if (e == null || e.CurHp <= 0f || !(hit.bySlime || hit.byElite) || IsItemDamage(hit.data) || !IsSlowed(e) || IsFrozen(e))
            return;
        if (next.TryGetValue(e, out float t) && Time.time < t)
            return;
        if (!Roll(Value(0, 10f)))
            return;
        next[e] = Time.time + Value(2, 4f);
        e.ApplyStatusEffect(new FreezeEffect(Value(1, 1f)));
        EffectManager.Instance?.Play(EffectType.SmallExplosion, PosOf(e), 0.6f, ICE);
        Proc();
    }

    public override void OnWaveEnd(int waveIdx) => next.Clear();
}

// 행운의 일격(확률): 스킬이 적을 새로 스턴(빙결 포함)시킬 때마다 V1초 동안 용사·정예 치명타 확률 +V0% (최대 V2중첩)
public class SkillProcCritHeroCore : HeroCoreItem
{
    ItemBuff buff;
    readonly List<float> stacks = new List<float>();
    readonly Dictionary<ItemHitContext, bool> wasStunned = new Dictionary<ItemHitContext, bool>();

    protected override void OnEquipEpic() => buff = NewBuff(StatType.CritChance, false, true, true);

    public override void BeforeHit(ItemHitContext hit)
    {
        if (IsSkillHit(hit))
            wasStunned[hit] = IsStunned(hit.enemy);
    }

    public override void AfterHit(ItemHitContext hit)
    {
        if (hit == null || !wasStunned.TryGetValue(hit, out bool before))
            return;
        wasStunned.Remove(hit);
        if (before || hit.enemy == null || !IsStunned(hit.enemy))
            return;
        if (stacks.Count >= Mathf.Max(1, Mathf.RoundToInt(Value(2, 5f))))
            stacks.RemoveAt(0);
        stacks.Add(Time.time + Value(1, 5f));
        Proc();
    }

    public override void Tick(float dt)
    {
        stacks.RemoveAll(t => Time.time >= t);
        buff?.Set(stacks.Count * Value(0, 3f));
        if (wasStunned.Count > 64)
            wasStunned.Clear();
    }

    public override ItemStatus GetStatus() => new ItemStatus { count = stacks.Count > 0 ? stacks.Count.ToString() : null };
}

// 군중 폭발(범위): 스킬 한 번이 서로 다른 적 V0기 이상을 맞히면 그 중심에 폭발 (반경 V1, 공격력 V2%, 쓸 때마다 한 번)
public class SkillCrowdBlastHeroCore : HeroCoreItem
{
    readonly HashSet<Enemy> hitSet = new HashSet<Enemy>();
    readonly List<Vector2> hitPos = new List<Vector2>();
    int castIdx = -1;
    bool triggered;

    protected override void OnHeroSkill(int skillIndex)
    {
        if (!IsMainSkill(skillIndex))
            return;
        castIdx = skillIndex;
        triggered = false;
        hitSet.Clear();
        hitPos.Clear();
    }

    public override void AfterHit(ItemHitContext hit)
    {
        if (triggered || castIdx < 0 || SkillIndexOf(hit?.data) != castIdx || !hit.bySlime || hit.enemy == null)
            return;
        if (!hitSet.Add(hit.enemy))
            return;
        hitPos.Add(PosOf(hit.enemy));
        if (hitSet.Count < Mathf.Max(1, Mathf.RoundToInt(Value(0, 5f))))
            return;
        triggered = true;
        Vector2 c = Vector2.zero;
        foreach (Vector2 p in hitPos)
            c += p;
        c /= hitPos.Count;
        float radius = Value(1, 1.2f), dmg = Ap(2, 150f);
        HeroSkillVisual.Delay(0.1f, () =>
        {
            if (slime == null)
                return;
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(c, radius);
            EffectManager.Instance?.Play(EffectType.MortarExplosion, c, radius);
            Shock(c, radius, FIRE, hits);
            foreach (Enemy e in hits)
                DealItemDamage(e, dmg);
            Proc();
        });
    }
}

// 파편(피해): 스킬 1·2로 적을 처치하면 그 자리에서 파편 V0개가 가까운 적에게 튐 (각 공격력 V1%)
public class SkillKillShardHeroCore : HeroCoreItem
{
    const float RANGE = 2.5f;

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (enemy == null || SkillIndexOf(enemy.killedBy) < 0)
            return;
        Vector2 pos = PosOf(enemy);
        int n = Mathf.Max(1, Mathf.RoundToInt(Value(0, 3f)));
        float dmg = Ap(1, 40f);
        HeroSkillVisual.Delay(0.05f, () =>
        {
            if (slime == null)
                return;
            foreach (Enemy e in NearestEnemies(pos, RANGE, enemy, n))
            {
                PlayLine(pos, e.transform.position, GOLD);
                DealItemDamage(e, dmg);
            }
            Proc();
        });
    }
}

// 표적 지정(지점): 스킬을 쓴 자리 반경 V0 안 적은 V1초 동안 용사·정예에게 받는 피해 +V2%
public class SkillPointMarkHeroCore : HeroCoreItem
{
    readonly Dictionary<Enemy, float> marks = new Dictionary<Enemy, float>();

    public override void OnSkillUsedAt(HeroSkillUsedEvent e)
    {
        if (e == null || !e.hasPos || !IsMainSkill(e.skill))
            return;
        float radius = Value(0, 1.5f);
        float until = Time.time + Value(1, 4f);
        foreach (Enemy en in HeroSlimeAbility.EnemiesInRange(e.pos, radius))
            marks[en] = until;
        HeroSkillVisual.PlayRing(e.pos, radius, BLOOD, 0.35f);
        Proc();
    }

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.enemy == null || !(hit.bySlime || hit.byElite) || IsItemDamage(hit.data))
            return;
        if (marks.TryGetValue(hit.enemy, out float t) && Time.time < t)
            hit.damageMul *= 1f + Value(2, 20f) / 100f;
    }

    public override void OnWaveEnd(int waveIdx) => marks.Clear();
}

// =====================================================================
// Legend (wave 40): "용사가 될거야!" 발동 시 (EpicItem.OnBeHero / BeHeroActive)
// =====================================================================

// 각성: 지속 동안 기본 공격마다 맞은 적 자리에 충격파 (반경 V0, 공격력 V1%)
public class Skill3AwakenHeroCore : HeroCoreItem
{
    int lastAttackId = int.MinValue;

    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage)
    {
        if (!BeHeroActive || enemy == null || !IsHeroBasicHit(damage) || damage.slimeAttackId == lastAttackId)
            return;
        lastAttackId = damage.slimeAttackId;
        Vector2 pos = PosOf(enemy);
        float radius = Value(0, 1f), dmg = Ap(1, 50f);
        HeroSkillVisual.Delay(0.02f, () =>
        {
            if (slime == null)
                return;
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
            Shock(pos, radius, GOLD, hits);
            foreach (Enemy e in hits)
                DealItemDamage(e, dmg);
        });
    }
}

// 광란: 지속 동안 용사 공격이 V0번 (추가 공격) + 공격마다 주변 360° 베기 (반경 V1, 공격력 V2%)
public class Skill3FrenzyHeroCore : HeroCoreItem
{
    public override void OnSlimeAttack(Weapon weapon)
    {
        if (!BeHeroActive || weapon == null || slime == null)
            return;
        int extra = Mathf.Max(0, Mathf.RoundToInt(Value(0, 3f)) - 1);
        if (extra > 0)
            weapon.QueueExtraAttacks(extra, 0.12f);
        Vector2 c = SlimePos;
        float radius = Value(1, 1.5f), dmg = Ap(2, 80f);
        HeroSkillVisual.PlaySlashMark(c, 0f, GOLD, radius * 1.6f, 0.15f, 0.2f);
        HeroSkillVisual.PlaySlashMark(c, 90f, GOLD, radius * 1.6f, 0.15f, 0.2f);
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(c, radius))
            DealItemDamage(e, dmg);
    }
}

// 메아리: 용사가 될거야!를 쓰면 용사·정예 스킬 쿨타임 V0% 즉시 충전
public class Skill3EchoHeroCore : HeroCoreItem
{
    protected override void OnBeHero()
    {
        float ratio = Value(0, 50f) / 100f;
        ChargeHeroEnergy(ratio);
        List<Minion> elites = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (elites == null)
            return;
        foreach (Minion m in elites)
            if (m != null)
            {
                m.ChargeSkillRatio(ratio);
                EffectManager.Instance?.Play(EffectType.CommonBuff, m.transform.position);
            }
    }
}

// 망치비: 용사가 될거야!를 쓰면 가까운 적 자리에 망치 V0개 낙하 (반경 V1, 공격력 V2%, V3초 스턴, 강적 절반)
public class Skill3HammerHeroCore : HeroCoreItem
{
    static readonly Color HAMMER = new Color(1f, 0.75f, 0.3f);

    protected override void OnBeHero()
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(Value(0, 5f)));
        List<Enemy> targets = NearestToSlime(n, HeroRange * 2f);
        for (int i = 0; i < n; i++)
        {
            Vector2 pos = i < targets.Count ? PosOf(targets[i])
                : SlimePos + (Vector2)(Quaternion.Euler(0, 0, 360f / n * i) * Vector2.right) * 1.2f;
            HeroSkillVisual.Delay(0.15f + 0.15f * i, () => Drop(pos));
        }
    }

    void Drop(Vector2 pos)
    {
        if (slime == null)
            return;
        float radius = Value(1, 1.2f);
        PlayDrop(pos, HAMMER, 0.45f);
        HeroSkillVisual.Delay(0.1f, () =>
        {
            if (slime == null)
                return;
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
            EffectManager.Instance?.Play(EffectType.MortarExplosion, pos, radius);
            HeroImpact.Play(HeroImpact.Kind.Heavy, pos, radius, HAMMER, hits);
            SoundManager.Play(SFXType.GuardianSlam);
            float dmg = Ap(2, 300f);
            foreach (Enemy e in hits)
            {
                DealItemDamage(e, dmg);
                Stun(e, Value(3, 1.5f));
            }
        });
    }
}

// 천둥 일격: 용사가 될거야!를 쓰면 가까운 적 V0기에게 천둥이 차례로 낙하 (공격력 V1%, 전기, V2초 스턴, 강적 절반)
public class Skill3ThunderHeroCore : HeroCoreItem
{
    const float RADIUS = 1.2f;

    protected override void OnBeHero()
    {
        List<Enemy> targets = NearestToSlime(Mathf.Max(1, Mathf.RoundToInt(Value(0, 6f))));
        for (int i = 0; i < targets.Count; i++)
        {
            Vector2 pos = PosOf(targets[i]);
            HeroSkillVisual.Delay(0.12f + 0.15f * i, () => Strike(pos));
        }
    }

    void Strike(Vector2 pos)
    {
        if (slime == null)
            return;
        PlayDrop(pos, BOLT, 0.3f);
        List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, RADIUS);
        EffectManager.Instance?.Play(EffectType.ThunderBlue, pos, RADIUS);
        EffectManager.Instance?.Play(EffectType.ThunderBlueExplosion, pos, RADIUS);
        Shock(pos, RADIUS, BOLT, hits);
        SoundManager.Play(SFXType.ThunderCloudStrike);
        float dmg = Ap(1, 250f);
        foreach (Enemy e in hits)
        {
            DealElectricDamage(e, dmg);
            Stun(e, Value(2, 1f));
        }
    }
}

// 무한 시전: 용사가 될거야! 동안 스킬 1·2 에너지 소모 0 (같은 스킬 간격 = GameSetting.HERO_SKILL_COOLDOWN, V0는 표시용)
public class Skill3FreeCastHeroCore : HeroCoreItem
{
    public override bool FreeSkillCast => BeHeroActive;
}

// 번개 연쇄(화상): 용사가 될거야!를 쓰면 화상 걸린 모든 적에게 번개가 차례로 (공격력 V0%, 전기)
public class Skill3BurnChainHeroCore : HeroCoreItem
{
    protected override void OnBeHero()
    {
        var burning = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
            if (e != null && e.CurHp > 0f && !e.IsDying && IsBurning(e))
                burning.Add(e);
        Vector2 c = SlimePos;
        burning.Sort((a, b) => (PosOf(a) - c).sqrMagnitude.CompareTo((PosOf(b) - c).sqrMagnitude));
        float dmg = Ap(0, 150f);
        Vector2 from = c;
        for (int i = 0; i < burning.Count; i++)
        {
            Enemy e = burning[i];
            Vector2 f = from;
            HeroSkillVisual.Delay(0.04f * i, () =>
            {
                if (e == null || e.CurHp <= 0f || slime == null)
                    return;
                PlayLine(f, e.transform.position, BOLT);
                EffectManager.Instance?.Play(EffectType.SmallExplosion, e.transform.position, 0.7f);
                DealElectricDamage(e, dmg);
            });
            from = PosOf(e);
        }
        if (burning.Count > 0)
            ElementHeroCores.Sfx(SFXType.LightningChain, 0.08f, ElementHeroCores.HERO_BOLT_VOL); // (2026-12-20 사용자) 용사 번개 = 미니언보다 작게
    }
}

// 절대영도(슬로우): 용사가 될거야!를 쓰면 용사 공격 범위 안 적 V0초 빙결 (강적 절반)
public class Skill3FreezeHeroCore : HeroCoreItem
{
    protected override void OnBeHero()
    {
        Vector2 c = SlimePos;
        float range = HeroRange;
        List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(c, range);
        HeroSkillVisual.PlayRing(c, range, ICE, 0.4f);
        Shock(c, range, ICE, hits);
        float t = Value(0, 2f);
        foreach (Enemy e in hits)
            e.ApplyStatusEffect(new FreezeEffect(IsStrong(e) ? t * 0.5f : t));
    }
}

// 피의 축제(출혈): 용사가 될거야!를 쓰면 출혈 걸린 모든 적 피 폭발 (남은 출혈 피해 × V0)
public class Skill3BloodBurstHeroCore : HeroCoreItem
{
    protected override void OnBeHero()
    {
        var list = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
            if (e != null && IsBleeding(e))
                list.Add(e);
        float mul = Value(0, 2f);
        for (int i = 0; i < list.Count; i++)
        {
            Enemy e = list[i];
            HeroSkillVisual.Delay(0.03f * i, () => BurstBleed(e, mul));
        }
    }
}

// 거대 회전(회전체): 용사가 될거야! 동안 회전체 회전 속도 × V1 (크기 V0는 아직 연결 안 됨: 가디언 방패 크기 = OrcGuardianHero.shieldScale)
public class Skill3OrbitGiantHeroCore : HeroCoreItem
{
    public override float OrbitSpeedMul => BeHeroActive ? Mathf.Max(0.1f, Value(1, 1.5f)) : 1f;
}
