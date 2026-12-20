using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-19 사용자) 각인 규칙: 진열(카드 3장) · 저장 key 풀기 · 효과 만들기. 데이터·열 설명 = HeroCoreData.cs
public static class HeroCoreManager
{
    // A(스킬 수치) 이름 → HeroData.csv SkillNValueKinds 종류
    public static readonly Dictionary<string, string> LEVER_KINDS = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Damage"] = "피해", ["Duration"] = "지속", ["Range"] = "범위", ["HitCount"] = "타수", ["MaxTargets"] = "대상수",
        ["StunTime"] = "스턴", ["Slow"] = "슬로우", ["Burn"] = "화상", ["Bleed"] = "출혈", ["Chance"] = "확률",
        ["SelfBuff"] = "자기강화", ["Weaken"] = "약화",
    };

    // CSV Class 열 → 효과 클래스 (IL2CPP에서 지워지지 않게 직접 연결)
    static readonly Dictionary<string, Func<Item>> FACTORY = new Dictionary<string, Func<Item>>(StringComparer.OrdinalIgnoreCase)
    {
        // A: 스킬 1·2 강화
        ["SkillLever"] = () => new SkillLeverHeroCore(),
        ["SkillTradeoff"] = () => new SkillTradeoffHeroCore(),
        ["SkillCommon"] = () => new SkillCommonHeroCore(),
        // B: 용사 강화 · 상성
        ["SkillCastBuff"] = () => new SkillCastBuffHeroCore(),
        ["SkillCastCrit"] = () => new SkillCastCritHeroCore(),
        ["SkillCastCharge"] = () => new SkillCastChargeHeroCore(),
        ["DefenceDamage"] = () => new DefenceDamageHeroCore(),
        // Epic: 스킬을 쓸 때 같이 발동
        ["SkillHitBolt"] = () => new SkillHitBoltHeroCore(),
        ["SkillHitVolley"] = () => new SkillHitVolleyHeroCore(),
        ["SkillPointBlast"] = () => new SkillPointBlastHeroCore(),
        ["SkillMoveTrail"] = () => new SkillMoveTrailHeroCore(),
        ["SkillEndShock"] = () => new SkillEndShockHeroCore(),
        ["SkillEndCharge"] = () => new SkillEndChargeHeroCore(),
        ["StunKillShatter"] = () => new StunKillShatterHeroCore(),
        ["BurnKillSpread"] = () => new BurnKillSpreadHeroCore(),
        ["BleedBurst"] = () => new BleedBurstHeroCore(),
        ["SkillActiveBuff"] = () => new SkillActiveBuffHeroCore(),
        ["SlowedFreeze"] = () => new SlowedFreezeHeroCore(),
        ["SkillProcCrit"] = () => new SkillProcCritHeroCore(),
        ["SkillCrowdBlast"] = () => new SkillCrowdBlastHeroCore(),
        ["SkillKillShard"] = () => new SkillKillShardHeroCore(),
        ["SkillPointMark"] = () => new SkillPointMarkHeroCore(),
        // Legend: 용사가 될거야!
        ["Skill3Awaken"] = () => new Skill3AwakenHeroCore(),
        ["Skill3Frenzy"] = () => new Skill3FrenzyHeroCore(),
        ["Skill3Echo"] = () => new Skill3EchoHeroCore(),
        ["Skill3Hammer"] = () => new Skill3HammerHeroCore(),
        ["Skill3Thunder"] = () => new Skill3ThunderHeroCore(),
        ["Skill3FreeCast"] = () => new Skill3FreeCastHeroCore(),
        ["Skill3BurnChain"] = () => new Skill3BurnChainHeroCore(),
        ["Skill3Freeze"] = () => new Skill3FreezeHeroCore(),
        ["Skill3BloodBurst"] = () => new Skill3BloodBurstHeroCore(),
        ["Skill3OrbitGiant"] = () => new Skill3OrbitGiantHeroCore(),
        // (2026-12-20 사용자) 속성 각인 (ElementHeroCoreItems.cs)
        ["ElementCore"] = () => new ElementCoreHeroCore(),
        ["ElementMark"] = () => new ElementMarkHeroCore(),
        ["AwakenInferno"] = () => new AwakenInfernoHeroCore(),
        ["AwakenWildfire"] = () => new AwakenWildfireHeroCore(),
        ["AwakenStorm"] = () => new AwakenStormHeroCore(),
        ["AwakenTyphoon"] = () => new AwakenTyphoonHeroCore(),
        ["AwakenQuake"] = () => new AwakenQuakeHeroCore(),
        ["AwakenSpikes"] = () => new AwakenSpikesHeroCore(),
        ["AwakenFrostWave"] = () => new AwakenFrostWaveHeroCore(),
        ["AwakenIcicle"] = () => new AwakenIcicleHeroCore(),
        ["AwakenChainStorm"] = () => new AwakenChainStormHeroCore(),
        ["AwakenThunderGod"] = () => new AwakenThunderGodHeroCore(),
        ["AwakenHeavenBlade"] = () => new AwakenHeavenBladeHeroCore(),
        ["AwakenBladeStorm"] = () => new AwakenBladeStormHeroCore(),
    };

    public static bool HasClass(string className) => !string.IsNullOrEmpty(className) && FACTORY.ContainsKey(className);

    public static IReadOnlyList<HeroCoreData> All
    {
        get
        {
            HeroCoreDataTable t = HeroCoreDataTable.Instance;
            return t != null ? t.engraves : (IReadOnlyList<HeroCoreData>)Array.Empty<HeroCoreData>();
        }
    }

    public static bool HasData => All.Count > 0;

    public static HeroCoreData Find(string key)
    {
        foreach (HeroCoreData d in All)
            if (d.key == key)
                return d;
        return null;
    }

    // ---- 등급 = 받은 wave (ItemManager.SUPPLY_WAVES 순서: 10 일반 · 20 희귀 · 30 영웅 · 40 전설)
    public static ItemGrade GradeOf(int wave)
    {
        int i = Array.IndexOf(ItemManager.SUPPLY_WAVES, wave);
        return i <= 0 ? ItemGrade.Normal : (ItemGrade)Mathf.Min(i, (int)ItemGrade.Legend);
    }

    // ---- (2026-12-20 사용자) 슬라임 코어 단계 = 받은 wave: 1 개방(10) · 2 연마(20) · 3 개화(30) · 4 초월(40). 0 = 단계 없음
    public static int StageOf(int wave)
    {
        int i = Array.IndexOf(ItemManager.SUPPLY_WAVES, wave);
        return i < 0 ? 0 : i + 1;
    }

    public static string StageName(int wave) => StageOf(wave) > 0 ? TranslateManager.GetText($"Core_Stage{StageOf(wave)}") : "";

    // 코어 선택 창 제목 key ({0} = wave). 단계가 없으면 "슬라임 코어 선택"
    public static string StageTitleKey(int wave) => StageOf(wave) > 0 ? $"Core_Stage{StageOf(wave)}_Title" : "Supply_Title";

    // 카드·칸의 등급 글씨: 코어 카드 = 단계 이름(개방·연마·개화·초월), 그 밖 아이템 = 등급 이름
    public static string GradeLabel(ItemData d)
    {
        if (d == null)
            return "";
        if (d is HeroCoreCardData c && StageOf(c.wave) > 0)
            return StageName(c.wave);
        return ItemManager.GetGradeName(d.grade);
    }

    // wave 10·20 = 짝 카드, 30 = Epic, 40 = Legend
    public static HeroCoreSlot? SingleSlotOf(int wave) => wave >= 40 ? HeroCoreSlot.Legend : wave >= 30 ? HeroCoreSlot.Epic : (HeroCoreSlot?)null;

    // ---- 진열 조건
    public static bool CanOffer(HeroCoreData d, HeroSlimeAbility hero, int wave)
    {
        if (d == null)
            return false;
        switch (d.slot)
        {
            case HeroCoreSlot.A:
                if (!d.HasWave(wave))
                    return false;
                foreach (string t in d.skillTags)
                    if (hero == null || !hero.AnySkillHasTag(t))
                        return false;
                return LeverApplies(d, hero);
            case HeroCoreSlot.B:
                return d.HasWave(wave);
            default:
                if (d.waves.Length > 0 && !d.HasWave(wave))
                    return false;
                bool noCond = d.skillTags.Length == 0 && d.anyTags == MinionTag.None;
                if (noCond)
                    return true;
                foreach (string t in d.skillTags)
                    if (hero != null && hero.AnySkillHasTag(t))
                        return true;
                MinionTag have = (hero != null ? hero.Tags : MinionTag.None) | MinionTags.EquippedUnion();
                return d.anyTags != MinionTag.None && MinionTags.HasAny(have, d.anyTags);
        }
    }

    // A가 실제로 걸리는 자리가 있는지: 피해 = 스킬 피해 전체(DamageEnemy) · 범위 = 범위 태그 스킬의 범위 getter · 나머지 = SkillNValueKinds에 그 종류
    static bool LeverApplies(HeroCoreData d, HeroSlimeAbility hero)
    {
        if (d.className != "SkillLever" && d.className != "SkillTradeoff")
            return true;
        if (hero == null)
            return false;
        foreach (string lever in d.statText.Split('/'))
        {
            if (!LEVER_KINDS.TryGetValue(lever.Trim(), out string kind))
                continue;
            if (kind == HeroSlimeAbility.KIND_DAMAGE)
                continue;
            if (kind == HeroSlimeAbility.KIND_RANGE ? !hero.AnySkillHasTag(kind) && !hero.AnySkillHasValueKind(kind) : !hero.AnySkillHasValueKind(kind))
                return false;
        }
        return true;
    }

    // ---- 카드 3장 (같은 진열 안에서 같은 A·B·각인 안 겹침, 후보가 모자라면 겹침 허용)
    public static List<ItemData> RollOffers(int wave, HeroSlimeAbility hero, int count)
    {
        if (UsesElements)
            return RollElementOffers(wave, hero, count);
        var result = new List<ItemData>();
        HeroCoreSlot? single = SingleSlotOf(wave);
        if (single.HasValue)
        {
            List<HeroCoreData> pool = Pool(single.Value, hero, wave);
            Shuffle(pool);
            for (int i = 0; i < count && pool.Count > 0; i++)
                result.Add(MakeSingle(pool[i % pool.Count], wave));
            return result;
        }
        List<HeroCoreData> aPool = Pool(HeroCoreSlot.A, hero, wave), bPool = Pool(HeroCoreSlot.B, hero, wave);
        Shuffle(aPool);
        Shuffle(bPool);
        if (aPool.Count == 0 || bPool.Count == 0)
        {
            Debug.LogWarning($"[HeroCoreManager] wave {wave} 후보 없음 (A {aPool.Count} · B {bPool.Count}) → HeroCoreData.csv · HeroData.csv 태그 확인");
            return result;
        }
        for (int i = 0; i < count; i++)
            result.Add(MakePair(aPool[i % aPool.Count], bPool[i % bPool.Count], wave));
        return result;
    }

    // ---- (2026-12-20 사용자) 속성 각인 진열: 다음 단계 = 아직 안 받은 가장 앞 단계 (ElementHeroCores.State.NextStage)
    //   1단계 = 속성 3개 중 1 (금 = 원거리 용사만, Form) · 2단계 = 그 속성 갈래 2개 중 1 (Form 맞는 것)
    //   3단계 = 그 속성 Infuse 1장 · 4단계 = 그 속성·고른 갈래의 Awaken 1장 (3·4단계 = 고를 것 없이 알림 카드)
    public static bool UsesElements
    {
        get
        {
            foreach (HeroCoreData d in All)
                if (d.IsElementStage)
                    return true;
            return false;
        }
    }

    static IReadOnlyList<Item> OwnedNow => Slime.Instance != null ? Slime.Instance.itemSupply.Owned : null;

    // 다시 뽑기 = 1단계(속성 고르기)만
    public static bool CanReroll => !UsesElements || ElementHeroCores.Of(OwnedNow).NextStage == 1;

    static List<ItemData> RollElementOffers(int wave, HeroSlimeAbility hero, int count)
    {
        var result = new List<ItemData>();
        ElementHeroCores.State st = ElementHeroCores.Of(OwnedNow);
        var pool = new List<HeroCoreData>();
        switch (st.NextStage)
        {
            case 1:
                foreach (HeroCoreData d in All)
                    if (d.slot == HeroCoreSlot.Element && ElementHeroCores.FormOk(d, hero))
                        pool.Add(d);
                Shuffle(pool);
                break;
            case 2:
                foreach (HeroCoreData d in All)
                    if (d.slot == HeroCoreSlot.Branch && d.element == st.Element && ElementHeroCores.FormOk(d, hero))
                        pool.Add(d);
                count = Mathf.Min(count, 2);
                break;
            case 3:
                foreach (HeroCoreData d in All)
                    if (d.slot == HeroCoreSlot.Infuse && d.element == st.Element)
                        pool.Add(d);
                count = 1;
                break;
            case 4:
                foreach (HeroCoreData d in All)
                    if (d.slot == HeroCoreSlot.Awaken && d.element == st.Element && d.HasBranch(st.Branch))
                        pool.Add(d);
                if (pool.Count == 0)
                    foreach (HeroCoreData d in All)
                        if (d.slot == HeroCoreSlot.Awaken && d.element == st.Element)
                            pool.Add(d);
                count = 1;
                break;
            default:
                return result;
        }
        if (pool.Count == 0)
        {
            Debug.LogWarning($"[HeroCoreManager] wave {wave} 속성 각인 {st.NextStage}단계 후보 없음 (속성 '{st.Element}', 갈래 '{st.Branch}') → HeroCoreData.csv 확인");
            return result;
        }
        for (int i = 0; i < count && i < pool.Count; i++)
            result.Add(MakeSingle(pool[i], wave));
        return result;
    }

    static List<HeroCoreData> Pool(HeroCoreSlot slot, HeroSlimeAbility hero, int wave)
    {
        var list = new List<HeroCoreData>();
        foreach (HeroCoreData d in All)
            if (d.slot == slot && CanOffer(d, hero, wave))
                list.Add(d);
        return list;
    }

    static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ---- 카드 데이터 (실행 중 만듦, 저장 = key)
    public const string KEY_PREFIX = "E";

    public static bool IsHeroCoreKey(string key) => !string.IsNullOrEmpty(key) && key.StartsWith(KEY_PREFIX) && key.IndexOf(':') > 1;

    public static ItemData Get(string key)
    {
        if (!IsHeroCoreKey(key))
            return null;
        int colon = key.IndexOf(':');
        if (!int.TryParse(key.Substring(KEY_PREFIX.Length, colon - KEY_PREFIX.Length), out int wave))
            return null;
        string body = key.Substring(colon + 1);
        int plus = body.IndexOf('+');
        if (plus < 0)
        {
            HeroCoreData d = Find(body);
            return d != null ? MakeSingle(d, wave) : null;
        }
        HeroCoreData a = Find(body.Substring(0, plus)), b = Find(body.Substring(plus + 1));
        return a != null && b != null ? MakePair(a, b, wave) : null;
    }

    static ItemData MakeSingle(HeroCoreData d, int wave) => new HeroCoreCardData(null, wave, d, null)
    {
        key = $"{KEY_PREFIX}{wave}:{d.key}",
        grade = GradeOf(wave),
        sheetName = d.Name,
        sheetDesc = d.Description,
        textKeyPrefix = "HeroCoreCard",
        icon = d.icon,
        target = d.target,
    };

    static ItemData MakePair(HeroCoreData a, HeroCoreData b, int wave)
    {
        var c = new HeroCoreCardData(null, wave, b, a)
        {
            key = $"{KEY_PREFIX}{wave}:{a.key}+{b.key}",
            grade = GradeOf(wave),
            sheetName = $"{b.Name} · {a.Name}",
            sheetDesc = $"{b.Description}\n{a.Description}",
            textKeyPrefix = "HeroCoreCard",
            icon = b.icon != null ? b.icon : a.icon,
            target = ItemTarget.Hero,
        };
        return c;
    }

    // ---- 효과 만들기: 묶음(ComboItem, 칸·이름·저장 key = 카드) 안에 A·B (Epic·Legend는 하나)
    public static Item Create(HeroCoreCardData card, Slime slime)
    {
        var combo = new ComboItem();
        combo.Init(card, slime);
        if (card.second != null)
            combo.AddPart(CreatePart(card.second, slime)); // A
        combo.AddPart(CreatePart(card.main, slime));       // B · Epic · Legend
        return combo;
    }

    static Item CreatePart(HeroCoreData d, Slime slime)
    {
        Item item = d != null && FACTORY.TryGetValue(d.className ?? "", out Func<Item> make) ? make() : new Item();
        item.Init(d, slime);
        return item;
    }
}

// (2026-12-19 사용자) 보급품 창에 보이는 각인 카드 한 장 (짝이면 main = B, second = A). 이름·설명은 만들 때 정해짐
[Serializable]
public class HeroCoreCardData : ItemData
{
    public int wave;
    [NonSerialized] public HeroCoreData main;
    [NonSerialized] public HeroCoreData second;

    public HeroCoreCardData(ItemData copyFrom, int wave, HeroCoreData main, HeroCoreData second)
    {
        if (copyFrom != null)
        {
            key = copyFrom.key;
            className = copyFrom.className;
            grade = copyFrom.grade;
            sheetName = copyFrom.sheetName;
            sheetDesc = copyFrom.sheetDesc;
            textKeyPrefix = copyFrom.textKeyPrefix;
            icon = copyFrom.icon;
            target = copyFrom.target;
        }
        this.wave = wave;
        this.main = main;
        this.second = second;
    }

    public bool IsPair => second != null;
}
