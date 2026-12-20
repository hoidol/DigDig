using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 상점 아이템 효과의 부모. 아이템 하나 = 이 클래스(또는 하위 클래스) 인스턴스 하나 (산 동안만 존재)
//   새 아이템 = Items/ 에 하위 클래스 + ItemManager.FACTORY에 Class 이름 등록 + ItemData.csv 행 + 번역 Item_{Key}_Name/_Desc
//   호출 시점 (ItemSupply이 보유 아이템 전부에 전달):
//     OnEquip/OnUnequip = 살 때 / 버릴 때 (버릴 때 NewBuff로 만든 버프는 자동으로 빠짐)
//     Tick = 매 프레임 (Slime.Update) · OnSlimeAttack = 용사(슬라임) 기본 공격마다 (추가 공격 제외) · OnBulletFired = 슬라임 탄 발사
//     BeforeHit/AfterHit = 슬라임·정예 칸 미니언 직접 공격이 적에게 들어가기 전/후 (피해 배율·치명타 조정, 치명타 여부 확인)
//     OnAllyHit = 아군 직접 공격이 맞고 적이 살아 있을 때 (대상 = CSV Target) · OnSlimeDamaged = 슬라임이 피해를 입을 때
//     OnEnemyKilled = 적 처치 (killer = 마지막으로 때린 아군) · OnEnemyLeaked = 적이 경로 끝 도착
//     OnSlimeMoved = 웨이브 중 슬라임이 다른 칸으로 옮김 · OnSkillUsed = 용사 스킬 사용
//     OnWaveStart / OnWaveEnd / OnBreakTimeStart = 웨이브 흐름
//     ChargeTimeMul = 용사 스킬 에너지 충전 시간 배율 · 그 외 수치(ExtraEnemyCount 등) = ItemSupply이 모아서 씀
//     (2026-12-15) OnMinionSkillUsed = 미니언 스킬 발동 (MinionSkillUsedEvent) · DotDamageMul = 화상·출혈·속박 지속 피해 배율 (StackDotEffect·RootEffect)
public class Item
{
    public ItemData Data { get; private set; }
    protected Slime slime;
    readonly List<ItemBuff> buffs = new List<ItemBuff>();

    public string Key => Data?.key;
    public string Name => Data?.Name;

    // (2026-12-16 사용자) 발동 표시: 효과가 실제로 터질 때 Proc() → HUD 아이템 줄(HeroCoreStatusBar)이 아이콘을 통 튀게 함
    //   시간 버프(ItemBuff.SetFor)는 자동으로 Proc. 확률·조건 효과는 하위 클래스가 터진 순간 직접 부름
    public float LastProcTime { get; private set; } = -999f;
    public int ProcCount { get; private set; }
    protected internal void Proc()
    {
        LastProcTime = Time.time;
        ProcCount++;
        ComboOwner?.Proc(); // (2026-12-18) 에픽 안의 효과가 터지면 에픽 칸도 튐
    }

    // (2026-12-18 사용자) 에픽(ComboItem) 안에 든 효과면 그 에픽 (아니면 null)
    public ComboItem ComboOwner { get; internal set; }

    // (2026-12-16 사용자) HUD에 보일 상태 (발동 중 남은 시간 · 다음 발동까지 쿨타임 · 남은 횟수 등)
    //   기본 = 시간 버프 중 가장 오래 남은 것. 주기·횟수가 있는 아이템은 override
    public virtual ItemStatus GetStatus()
    {
        var st = new ItemStatus();
        foreach (ItemBuff b in buffs)
            if (b.IsActive && b.Remaining > st.activeRemain)
            {
                st.activeRemain = b.Remaining;
                st.activeDuration = b.Duration;
            }
        return st;
    }

    public void Init(ItemData data, Slime slime)
    {
        Data = data;
        this.slime = slime;
    }

    protected float Value(int index, float defaultValue = 0f) => Data != null ? Data.GetValue(index, defaultValue) : defaultValue;

    // ItemSupply이 부름 (버릴 때 버프 정리까지)
    public void Unequip()
    {
        OnUnequip();
        foreach (ItemBuff b in buffs)
            b.Clear();
    }

    public void TickBuffs(float dt)
    {
        for (int i = 0; i < buffs.Count; i++)
            buffs[i].Tick(dt);
    }

    public virtual void OnEquip() { }
    public virtual void OnUnequip() { }
    public virtual void Tick(float dt) { }
    public virtual void OnSlimeAttack(Weapon weapon) { }
    public virtual void OnBulletFired(SlimeBulletObject bullet) { }
    public virtual void BeforeHit(ItemHitContext hit) { }
    public virtual void AfterHit(ItemHitContext hit) { }
    public virtual void OnAllyHit(Enemy enemy, AllyUnitDamageData damage) { }
    public virtual void OnSlimeDamaged(float amount) { }
    public virtual void OnEnemyKilled(Enemy enemy, IAllyUnit killer) { }
    public virtual void OnEnemyLeaked(Enemy enemy) { }
    public virtual void OnSlimeMoved() { }
    public virtual void OnSkillUsed(int skillIndex) { }
    public virtual void OnWaveStart(int waveIdx) { }
    public virtual void OnWaveEnd(int waveIdx) { }
    public virtual void OnBreakTimeStart(int nextWaveIdx) { }
    public virtual void OnMinionSkillUsed(Minion minion) { }
    public virtual float DotDamageMul(Enemy enemy) => 1f;
    // (2026-12-19 사용자) 각인 연결
    //   SkillValueMul/Add = 스킬 1·2 수치 종류(HeroData.csv SkillNValueKinds: 지속·스턴·슬로우·화상·출혈·확률·자기강화·약화·타수·대상수 + 피해·범위)마다 배율·더하기
    //   OnSkillUsedAt = 스킬 사용 (누른 자리 포함, OnSkillUsed 다음) · OnSkillEnded = 발동 중이던 스킬 1·2가 끝남 (HeroSlimeAbility.IsSkillRunning이 꺼질 때)
    public virtual float SkillValueMul(string kind) => 1f;
    public virtual float SkillValueAdd(string kind) => 0f;
    public virtual void OnSkillUsedAt(HeroSkillUsedEvent e) { }
    public virtual void OnSkillEnded(int skillIndex) { }
    public virtual bool FreeSkillCast => false; // 3단계 "무한 시전" 동안 스킬 1·2 에너지 소모 0

    public virtual float ChargeTimeMul => 1f;
    public virtual int ExtraEnemyCount => 0;
    public virtual int SwingBonusHits => 0;
    public virtual int OrbitBonusCount => 0;
    public virtual float OrbitSpeedMul => 1f;
    public virtual float FreeRefreshChance => 0f;

    // ---- 도우미
    protected HeroSlimeAbility Hero => slime != null ? slime.abilityInventory?.Get<HeroSlimeAbility>() : null;
    protected static bool IsWave => GameManager.Instance != null && GameManager.Instance.isPlaying && !GameManager.Instance.isBreakTime;
    protected float HpRatio => slime != null && slime.MaxHp > 0f ? slime.CurHp / slime.MaxHp : 1f;
    protected float AttackPower => slime != null && slime.statMgr != null ? slime.statMgr.AttackPower : 0f;

    // 스탯 버프 하나 (값 0 = 꺼짐). 대상 = CSV Target (Hero/None = 용사, Elite = 정예 칸, Both = 둘 다)
    //   multiply = 값이 % 곱하기(1 + v/100), 아니면 더하기 (공격 범위는 화면 값 → /100)
    protected ItemBuff NewBuff(StatType stat, bool multiply)
    {
        ItemTarget t = Data != null ? Data.target : ItemTarget.Hero;
        return NewBuff(stat, multiply, t != ItemTarget.Elite, t == ItemTarget.Elite || t == ItemTarget.Both);
    }

    protected ItemBuff NewBuff(StatType stat, bool multiply, bool toHero, bool toElite)
    {
        var b = new ItemBuff(this, slime, stat, multiply, toHero, toElite);
        buffs.Add(b);
        return b;
    }

    // 정예 칸 미니언인지 (지금 정예 칸에 놓인 미니언)
    protected static bool IsEliteMinion(IAllyUnit unit)
        => unit is Minion m && EliteArea.Current != null && EliteArea.Current.IsEliteMinion(m);

    // 이 공격이 CSV Target 대상의 공격인지 (Hero = 슬라임, Elite = 정예 칸 미니언)
    protected bool IsTargetAttacker(AllyUnitDamageData damage) => IsTargetUnit(damage?.Attacker);

    protected bool IsTargetUnit(IAllyUnit attacker)
    {
        bool hero = attacker is Slime;
        bool elite = IsEliteMinion(attacker);
        return Data == null ? hero : Data.target switch
        {
            ItemTarget.Elite => elite,
            ItemTarget.Both => hero || elite,
            _ => hero,
        };
    }

    // 아이템이 주는 추가 피해 (슬라임 출처, 치명타 없음). 이 피해로 다시 아이템 효과가 연쇄되지 않게 meterTag = ITEM_TAG
    public const string ITEM_TAG = "Item";
    protected void DealItemDamage(Enemy e, float damage)
    {
        if (e == null || e.CurHp <= 0f || damage <= 0f || slime == null)
            return;
        HeroSlimeAbility hero = Hero;
        if (hero != null)
        {
            hero.DamageEnemy(e, damage, false, false, default, ITEM_TAG);
            return;
        }
        var data = new AllyUnitDamageData();
        data.Init(slime);
        data.damage = damage;
        data.meterTag = ITEM_TAG;
        e.TakeDamage(data);
    }

    // (2026-12-18 사용자) 아이템이 대신 해 주는 용사 기본 공격 피해 (연속 베기·추가 궤도를 공격 형태가 다른 용사가 쓸 때)
    //   = 기본 공격과 같게 치명타·슬라임 칸 룬 적용, 아이템 효과(BeforeHit/AfterHit isBasic)도 기본 공격으로 받음
    protected void DealBasicDamage(Enemy e, float damage, Vector2 dir)
    {
        if (e == null || e.CurHp <= 0f || damage <= 0f || slime == null)
            return;
        HeroSlimeAbility hero = Hero;
        if (hero != null)
        {
            hero.DamageEnemy(e, damage, true, true, dir, HeroSlimeAbility.TAG_BASIC);
            return;
        }
        var data = new AllyUnitDamageData();
        data.Init(slime);
        data.damage = damage;
        data.meterTag = HeroSlimeAbility.TAG_BASIC;
        if (slime.statMgr != null)
        {
            data.critChance = slime.statMgr.CritChance;
            data.critPower = slime.statMgr.CritPower;
        }
        e.TakeDamage(data);
    }

    public static bool IsItemDamage(AllyUnitDamageData d) => d != null && d.meterTag == ITEM_TAG;
    protected static bool IsItemKill(Enemy e) => e != null && IsItemDamage(e.killedBy);

    // ---- (2026-12-15) 4등급 합성 아이템 공용 도우미
    protected static bool IsBurning(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.HasEffect("Flame");
    protected static bool IsBleeding(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.HasEffect(BleedEffect.EFFECT_KEY);
    protected static bool IsFrozen(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.HasEffect(FreezeEffect.EFFECT_KEY);
    protected static bool IsSlowed(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.SlowRate < 0.999f;
    protected static bool Roll(float percent) => Random.Range(0f, 100f) < percent;

    // 에너지 비율만큼 충전 (1 = 지금 충전 중인 1개를 바로 채움). 가득이거나 스킬 해방 전이면 아무 일 없음
    protected void ChargeHeroEnergy(float ratio)
    {
        HeroSlimeAbility hero = Hero;
        if (hero == null || hero.IsFull || ratio <= 0f)
            return;
        hero.AddChargeTime(hero.ChargeTime * ratio);
    }

    // 용사 기본 공격의 추가 대상: 공격 범위 안에서 (지금 노리는 적 다음) count기에게 공격력만큼 기본 공격 피해 (치명타 적용, 탄·연출 = 빛줄기)
    static readonly Color EXTRA_HIT_COLOR = new Color(1f, 0.95f, 0.6f);
    protected void HitExtraTargets(int count)
    {
        if (count <= 0 || slime == null || slime.statMgr == null)
            return;
        HeroSlimeAbility hero = Hero;
        if (hero == null)
            return;
        Vector2 from = slime.transform.position;
        List<Transform> targets = InGameUtil.FindTargets(from, slime.statMgr.AttackRange + 0.3f, 1 << 3, slime.EffectiveFindTargetType, count + 1);
        for (int i = 1; i < targets.Count; i++)
        {
            Enemy e = targets[i] != null ? targets[i].GetComponentInParent<Enemy>() : null;
            if (e == null || e.CurHp <= 0f)
                continue;
            PlayLine(from, e.transform.position, EXTRA_HIT_COLOR);
            hero.DamageEnemy(e, AttackPower, true, false, default, HeroSlimeAbility.TAG_BASIC);
        }
    }

    protected static void PlayLine(Vector2 from, Vector2 to, Color color)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("ItemLine", color, 0.05f);
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        HeroSkillVisual.Run(lr.gameObject, 0.15f, t => HeroSkillVisual.SetAlpha(lr, color, 1f - t));
    }

    // 주변 범위 피해 (아이템 피해 = 연쇄 없음)
    protected void DealAreaDamage(Vector2 pos, float radius, float damage, Enemy except = null)
    {
        EffectManager.Instance?.Play(EffectType.SmallExplosion, pos);
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, radius))
            if (e != except)
                DealItemDamage(e, damage);
    }

    // ---- (2026-12-16 사용자) 상태이상 강화 아이템 공용 도우미 (Items/StatusUpgradeItems.cs)
    // 전기 공격 = 전기(Electric) 태그 미니언의 공격 + 아이템 번개(벼락·천벌). 아이템 번개는 피해를 주는 동안만 표시 (OnAllyHit이 TakeDamage 안에서 바로 불림)
    static bool dealingElectric;
    protected void DealElectricDamage(Enemy e, float damage)
    {
        dealingElectric = true;
        try { DealItemDamage(e, damage); }
        finally { dealingElectric = false; }
    }

    protected static bool IsElectricAttack(AllyUnitDamageData d)
    {
        if (d == null)
            return false;
        if (IsItemDamage(d))
            return dealingElectric;
        return d.Attacker is Minion m && m != null && m.MinionData != null && MinionTags.Has(m.MinionData.tags, MinionTag.Electric);
    }

    // 강적 = 엘리트·보스
    protected static bool IsStrong(Enemy e) => e != null && e.IsEliteOrBoss;
    protected static bool IsChilled(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.HasEffect("Chill");
    protected static bool IsStunned(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.IsStunned; // 빙결 포함

    // 걸린 상태이상 종류 수 (같은 표시 key는 하나로, 보호막 제외)
    static readonly List<string> ailmentKeys = new List<string>();
    protected static int AilmentCount(Enemy e)
    {
        if (e == null || e.statusEffectHandler == null)
            return 0;
        ailmentKeys.Clear();
        IReadOnlyList<StatusEffect> list = e.statusEffectHandler.Effects;
        for (int i = 0; i < list.Count; i++)
        {
            StatusEffect s = list[i];
            if (s == null || s.isBuff || s.IsExpired || s is ShieldEffect)
                continue;
            string k = s.EffectKey ?? s.GetType().Name;
            if (!ailmentKeys.Contains(k))
                ailmentKeys.Add(k);
        }
        return ailmentKeys.Count;
    }

    protected static T FindEffect<T>(Enemy e) where T : StatusEffect
    {
        if (e == null || e.statusEffectHandler == null)
            return null;
        IReadOnlyList<StatusEffect> list = e.statusEffectHandler.Effects;
        for (int i = 0; i < list.Count; i++)
            if (list[i] is T t)
                return t;
        return null;
    }

    // 살아 있는 적 중 pos에서 radius 안, 가까운 순서
    protected static List<Enemy> NearestEnemies(Vector2 pos, float radius, Enemy except, int count)
    {
        var list = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, radius))
            if (e != null && e != except && e.CurHp > 0f && !e.IsDying)
                list.Add(e);
        list.Sort((a, b) => ((Vector2)a.transform.position - pos).sqrMagnitude.CompareTo(((Vector2)b.transform.position - pos).sqrMagnitude));
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }
}

// (2026-12-16 사용자) HUD 아이템 칸 상태 (Item.GetStatus)
public struct ItemStatus
{
    public float activeRemain, activeDuration;     // 발동 중 남은 초 / 전체 초 (0 = 발동 중 아님)
    public float cooldownRemain, cooldownDuration; // 다음 발동까지 남은 초 / 전체 초 (0 = 쿨타임 없음)
    public string count;                           // 칸 오른쪽 위 숫자 (남은 횟수·카운터, null = 없음)
    public bool IsActive => activeRemain > 0f;
    public bool IsCooling => cooldownRemain > 0f;
}

// 피격 전후 정보 (Enemy.TakeDamage → ItemSupply.BeforeHit / AfterHit)
public class ItemHitContext
{
    public Enemy enemy;
    public AllyUnitDamageData data;
    public bool bySlime;              // 슬라임(용사) 공격
    public bool byElite;              // 정예 칸 미니언 공격
    public bool isBasic;              // 슬라임 기본 공격 (스킬·아이템 피해 아님)
    public float typeMultiplier = 1f; // 상성 표 배율 (>1 상성, <1 역상성)
    public float hpBefore, maxHp;
    public float damageMul = 1f;      // BeforeHit에서 곱함
    public bool crit;                 // AfterHit: 치명타였는지
    internal float savedCritChance, savedCritPower;
}

// 아이템 스탯 버프: 값을 바꾸면 그 값으로 다시 걸림, 0이면 빠짐. SetFor = 시간 버프
public class ItemBuff
{
    public readonly Item owner;
    readonly Slime slime;
    readonly StatType stat;
    readonly bool multiply, toHero, toElite;
    Buff heroBuff;
    bool eliteApplied;
    float applied;
    float timer;

    public ItemBuff(Item owner, Slime slime, StatType stat, bool multiply, bool toHero, bool toElite)
    {
        this.owner = owner;
        this.slime = slime;
        this.stat = stat;
        this.multiply = multiply;
        this.toHero = toHero;
        this.toElite = toElite;
    }

    public bool IsActive => applied != 0f;
    public float Remaining => timer > 0f ? timer : 0f; // (2026-12-16) 시간 버프 남은 초 (HUD)
    public float Duration { get; private set; }

    Buff Make(float v)
    {
        if (multiply)
            return new Buff(stat, 1f + v / 100f, StatOpType.Multiply);
        return new Buff(stat, stat == StatType.AttackRange ? v / StatData.RANGE_DISPLAY_MUL : v, StatOpType.Add);
    }

    public void Set(float value)
    {
        if (Mathf.Approximately(value, applied))
            return;
        Remove();
        applied = value;
        if (value == 0f || slime == null)
            return;
        if (toHero)
        {
            heroBuff = Make(value);
            slime.AddBuff(heroBuff);
        }
        if (toElite)
        {
            EliteArea.GetOrCreate(slime).SetEliteBuffs(this, new List<Buff> { Make(value) });
            eliteApplied = true;
        }
    }

    public void SetFor(float duration, float value)
    {
        Set(value);
        timer = duration;
        Duration = duration;
        if (value != 0f && duration > 0f)
            owner?.Proc(); // HUD 발동 표시
    }

    public void Tick(float dt)
    {
        if (timer <= 0f)
            return;
        timer -= dt;
        if (timer <= 0f)
            Set(0f);
    }

    public void Clear()
    {
        timer = 0f;
        Set(0f);
    }

    void Remove()
    {
        if (heroBuff != null && slime != null)
            slime.RemoveBuff(heroBuff);
        heroBuff = null;
        if (eliteApplied && slime != null)
            EliteArea.GetOrCreate(slime).RemoveEliteBuffs(this);
        eliteApplied = false;
        applied = 0f;
    }
}
