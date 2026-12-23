using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 상점 아이템 데이터·규칙 (데이터 = Json/ItemData.csv → Resources/ItemData, 한 판의 진열·보유 상태 = ItemSupply)
//   아이템 = 용사와 정예 칸을 강화. 효과 클래스는 Item을 부모로 (Items/ 폴더), CSV Class 열 → FACTORY
//   진열 등급: 에픽·레전드는 진열 안 됨(합성으로만). 행운 보너스(%p) = 갱신 횟수 × 0.5 + 버린 횟수 × 2 (한 판 동안 누적)
//     (이전 2026-12-15: 레어 확률 = 구매 횟수 × 1 + 행운, 레어는 보유 아이템과 이어진 재료 레어만)
//   (2026-12-15 사용자) 갱신 가격 = 30 + 5 × (이번 판 유료 갱신 횟수) → wave가 바뀌어도 그대로 이어짐
//   보유 칸: (2026-12-17 사용자) 제한 없음 (이전 6칸)
//   (2026-12-17 사용자) 4등급 합성 = 재료 2개: 일반 2 → 레어 · 레어 2 → 에픽 · 에픽 2 → 레전드 (보급엔 일반·레어만)
//     재료 2개가 보유 칸에 모이면 자동 합성 (ItemSupply.AutoMerge, 연쇄 가능)
//     진열 = 칸마다 레어 RARE_OFFER_CHANCE% + 행운(%p), 바로 합성되는 레어는 MERGEABLE_RARE_WEIGHT배 잘 나옴
//     + 레전드가 없는 동안 3칸 중 1칸 = 가장 가까운 레전드로 한 걸음 가는 일반 (GetLegendDistance → ItemSupply.PickGuideNormal)
//     목표(시뮬레이션): 보급 16번에 레전드 0개 ~10% · 1개 ~70% · 2개 ~20%, 첫 레전드 wave 27 전후
public static class ItemManager
{
    public const int OFFER_COUNT = 3;
    // (2026-12-19 사용자, 최신) 보급품 = wave 10·20·30·40이 끝나면 1개 (보급 적·합성·보유 칸 제한 없음, 고른 능력은 계속 쌓임) → ItemSupplySystem.OnWaveCleared
    //   (이전 2026-12-16: wave 3·6·9… 마지막에 보급 적 1기 → 처치하면 보급)
    //   (2026-12-22 사용자) 코어 받는 때 = wave 끝 → 슬라임 레벨업 Lv.3·5·8·11 (CORE_LEVELS, 레벨업 창을 마칠 때 Slime.ConsumeLevelUp)
    //     SUPPLY_WAVES 값(10·20·30·40)은 이제 단계 구분 값(CORE_LEVELS와 같은 순서)으로만 씀 → 저장·CSV(HeroCoreData Waves)·단계 계산 그대로
    //   (2026-12-23 사용자, 테스트 브랜치) 코어 2단계 = Lv.4 개방(10, 속성 3개 중 1) · Lv.11 초월(40, 그 속성 각성 2개 중 1). 20(갈래)·30(Infuse)은 안 씀
    public static readonly int[] SUPPLY_WAVES = { 10, 40 };
    public static readonly int[] CORE_LEVELS = { 4, 11 };

    // 단계 구분 값(10·20·30·40) → 받는 레벨(3·5·8·11). 모르면 0
    public static int CoreLevelOf(int stageWave)
    {
        int i = Array.IndexOf(SUPPLY_WAVES, stageWave);
        return i >= 0 && i < CORE_LEVELS.Length ? CORE_LEVELS[i] : 0;
    }

    // (2026-12-23 사용자) 코어 일단 뺌 = 인게임에서 레벨업으로 코어를 안 받음 (코어 창·에너지 바·오라·HUD 칸 모두 안 뜸). 다시 켜려면 true
    //   테스트 도구 [코어] 탭으로 직접 넣는 건 그대로 됨
    public const bool CORE_ENABLED = false;

    // 받는 레벨 → 단계 구분 값. 코어 레벨이 아니면 0 (CORE_ENABLED 꺼지면 항상 0)
    public static int CoreStageWaveOfLevel(int level)
    {
        if (!CORE_ENABLED)
            return 0;
        int i = Array.IndexOf(CORE_LEVELS, level);
        return i >= 0 && i < SUPPLY_WAVES.Length ? SUPPLY_WAVES[i] : 0;
    }
    public const float OFFER_RARE_CHANCE = 35f; // (2026-12-19) 진열 칸마다 레어 확률(%) + 행운
    public const float OFFER_EPIC_CHANCE = 15f; // (2026-12-19) 진열 칸마다 에픽 확률(%)
    // (2026-12-19 사용자, 최신) 보급품 다시 뽑기 = 싱글·멀티 모두 보급품마다 광고 보고 1번 (다이스 코인 상수는 안 씀)
    // (2026-12-18 사용자) 보급품 다시 뽑기: 보급품(선택 1번)마다 멀티 = 다이스 코인 1개로 1번 · 싱글 = 광고 보고 1번
    //   (이전 2026-12-16: 싱글도 다이스 코인 1번 → 그다음 광고 1번)
    public const int SUPPLY_REROLL_DICE_COIN = 1;
    public const int DICE_REROLL_PER_SUPPLY = 1; // 멀티
    public const int AD_REROLL_PER_SUPPLY = 1;   // 싱글·멀티
    // (2026-12-17 사용자) 보유 칸 수 제한 없음 (이전 6칸). UI 빌더가 처음 만들어 두는 칸 수 (모자라면 실행 중 마지막 칸 복사)
    public const int UI_SLOT_COUNT = MAX_SLOTS;
    // (2026-12-18 사용자) 보유 최대 5개. 꽉 차면 고르는 즉시 합성되는 아이템만 고를 수 있음 (아니면 보유를 버리고 고름)
    public const int MAX_SLOTS = 5;
    public const float RARE_OFFER_CHANCE = 10f; // (2026-12-17) 진열 칸마다 레어 확률(%), + 행운 보너스
    public const float MERGEABLE_RARE_WEIGHT = 4f; // 고르면 바로 에픽이 되는 레어는 이만큼 더 잘 나옴
    const float GUIDE_RARE_COST = 1.5f; // 레전드까지 거리 계산: 레어는 보급에서 바로 나올 수 있어 일반 2개보다 싸게 봄
    public const float LUCK_PER_REFRESH = 0.5f;
    public const float LUCK_PER_DISCARD = 2f;
    public const int REFRESH_BASE_COST = 30;
    public const int REFRESH_COST_STEP = 5;

    // CSV Class 열 → 효과 클래스 (IL2CPP에서 지워지지 않게 리플렉션 대신 직접 연결)
    static readonly Dictionary<string, Func<Item>> FACTORY = new Dictionary<string, Func<Item>>(StringComparer.OrdinalIgnoreCase)
    {
        ["Stat"] = () => new StatItem(),
        ["ExtraAttack"] = () => new ExtraAttackItem(),
        ["ExtraShot"] = () => new ExtraShotItem(), // (2026-12-18) 연사 장치 (원거리 아닌 용사 = 슬라임 탄)
        ["ExtraSlash"] = () => new ExtraSlashItem(), // (2026-12-18) 연속 베기 (근거리 아닌 용사 = 흰 베기)
        ["OnHitSlow"] = () => new OnHitSlowItem(),
        ["OnHitStun"] = () => new OnHitStunItem(),
        ["HurtCharge"] = () => new HurtChargeItem(),
        ["EliteKillCharge"] = () => new EliteKillChargeItem(),
        ["MoveHaste"] = () => new MoveHasteItem(),
        ["MoveCrit"] = () => new MoveCritItem(),
        ["Rooted"] = () => new RootedItem(),
        ["FrontLine"] = () => new FrontLineItem(),
        ["HighGround"] = () => new HighGroundItem(),
        ["LandingShock"] = () => new LandingShockItem(),
        ["SkillCooldown"] = () => new SkillCooldownItem(),
        ["SkillKillRefund"] = () => new SkillKillRefundItem(),
        ["SkillAttackUp"] = () => new SkillAttackUpItem(),
        ["SkillEliteHaste"] = () => new SkillEliteHasteItem(),
        ["FullEnergyAttack"] = () => new FullEnergyAttackItem(),
        ["EmptyEnergyHaste"] = () => new EmptyEnergyHasteItem(),
        ["CrowdCharge"] = () => new CrowdChargeItem(),
        ["CritStun"] = () => new CritStunItem(),
        ["CritChain"] = () => new CritChainItem(),
        ["FocusFire"] = () => new FocusFireItem(),
        ["EveryNth"] = () => new EveryNthItem(),
        ["LowHpCritPower"] = () => new LowHpCritPowerItem(),
        ["FullHpDamage"] = () => new FullHpDamageItem(),
        ["CounterDamage"] = () => new CounterDamageItem(),
        ["Execute"] = () => new ExecuteItem(),
        ["HurtCrit"] = () => new HurtCritItem(),
        ["KillStreakHaste"] = () => new KillStreakHasteItem(),
        ["KillGold"] = () => new KillGoldItem(),
        ["KillStackAttack"] = () => new KillStackAttackItem(),
        ["KillExplode"] = () => new KillExplodeItem(),
        ["KillShards"] = () => new KillShardsItem(),
        ["StrongKillNextWave"] = () => new StrongKillNextWaveItem(),
        ["CounterKillCharge"] = () => new CounterKillChargeItem(),
        ["LowHpAttack"] = () => new LowHpAttackItem(),
        ["LowHpHaste"] = () => new LowHpHasteItem(),
        ["FullHpAttack"] = () => new FullHpAttackItem(),
        ["LeakAttack"] = () => new LeakAttackItem(),
        ["SameEliteRange"] = () => new SameEliteRangeItem(),
        ["WaveStartHaste"] = () => new WaveStartHasteItem(),
        ["WaveTimeAttack"] = () => new WaveTimeAttackItem(),
        ["ExtraEnemies"] = () => new ExtraEnemiesItem(),
        ["GoldAttack"] = () => new GoldAttackItem(),
        ["Interest"] = () => new InterestItem(),
        ["FreeRefresh"] = () => new FreeRefreshItem(),
        ["DiceCoinAttack"] = () => new DiceCoinAttackItem(),
        ["Pierce"] = () => new PierceItem(),
        ["SpinSlash"] = () => new SpinSlashItem(),
        ["WideBlade"] = () => new WideBladeItem(),
        ["ExtraOrbit"] = () => new ExtraOrbitItem(),
        ["OrbitSpeed"] = () => new OrbitSpeedItem(),
        // (2026-12-15 사용자) 4등급 합성 아이템 (Items/TierItems.cs)
        // (2026-12-16 사용자) 상태이상 강화 아이템 (Items/StatusUpgradeItems.cs)
        ["EmberBurst"] = () => new EmberBurstItem(),
        ["DeepFreeze"] = () => new DeepFreezeItem(),
        ["WoundRip"] = () => new WoundRipItem(),
        ["Thunderbolt"] = () => new ThunderboltItem(),
        ["Purgatory"] = () => new PurgatoryItem(),
        ["AbsoluteZero"] = () => new AbsoluteZeroItem(),
        ["Hemorrhage"] = () => new HemorrhageItem(),
        ["StormFront"] = () => new StormFrontItem(),
        ["Judgment"] = () => new JudgmentItem(),
        ["Plague"] = () => new PlagueItem(),
        ["MultiStat"] = () => new MultiStatItem(),
        ["WaveStartAttack"] = () => new WaveStartAttackItem(),
        ["NthCrit"] = () => new NthCritItem(),
        ["SkillProcCharge"] = () => new SkillProcChargeItem(),
        ["ShieldBreak"] = () => new ShieldBreakItem(),
        ["ShieldBreakChance"] = () => new ShieldBreakerItem(), // (2026-12-18) 방패 깨기 (공격력 + 확률로 깨기)
        ["EliteSkillLink"] = () => new EliteSkillLinkItem(),
        ["PeriodicBuff"] = () => new PeriodicBuffItem(),
        ["ExtraTarget"] = () => new ExtraTargetItem(),
        ["SkillKillEnergy"] = () => new SkillKillEnergyItem(),
        ["ShardBurst"] = () => new ShardBurstItem(),
        ["EliteCommand"] = () => new EliteCommandItem(),
        ["Almighty"] = () => new AlmightyItem(),
        ["TripleCrit"] = () => new TripleCritItem(),
        ["FrostFireOrbit"] = () => new FrostFireOrbitItem(),
        ["BleedSlash"] = () => new BleedSlashItem(),
        ["DotAmp"] = () => new DotAmpItem(),
        ["ArchSage"] = () => new ArchSageItem(),
        ["Warlord"] = () => new WarlordItem(),
        ["Reaper"] = () => new ReaperItem(),
        // (2026-12-18 사용자) 에픽 9종 = 기본 효과 + 개방 능력 + 용사가 될거야! 반응 (Items/EpicItems.cs)
        ["GiantCrusher"] = () => new GiantCrusherItem(),
        ["DoubleStrike"] = () => new DoubleStrikeItem(),
        ["ShardOrbit"] = () => new ShardOrbitItem(),
        ["AwakenPulse"] = () => new AwakenPulseItem(),
        ["ManaEcho"] = () => new ManaEchoItem(),
        ["PurgatoryBolt"] = () => new PurgatoryBoltItem(),
        ["ZeroShatter"] = () => new ZeroShatterItem(),
        ["TwinBlood"] = () => new TwinBloodItem(),
        ["ThunderFront"] = () => new ThunderFrontItem(),
    };

    public static bool HasClass(string className) => !string.IsNullOrEmpty(className) && FACTORY.ContainsKey(className);

    public static IReadOnlyList<ItemData> All
    {
        get
        {
            ItemDataTable table = ItemDataTable.Instance;
            if (table == null)
            {
                Debug.LogWarning("[ItemManager] Resources/ItemData 없음 → Tools/Data/Import ItemData");
                return Array.Empty<ItemData>();
            }
            return table.items;
        }
    }

    public static ItemData Get(string key)
    {
        foreach (ItemData d in All)
            if (d.key == key)
                return d;
        return null;
    }

    // ---- (2026-12-17 사용자) 합성 레시피 = 재료 2개: 레어 = 일반 2 · 에픽 = 레어 2 · 레전드 = 에픽 2 (ItemData.recipe, CSV Recipe)
    //   이전 2026-12-16 = 재료 3개(에픽 = 일반 2 + 레어 1, 레어는 뽑기로만)
    public const int RECIPE_COUNT = 2;

    // 합성 결과 후보 (레시피가 있는 아이템, 높은 등급 먼저 → 레전드 재료가 모이면 에픽보다 먼저)
    public static List<ItemData> GetCraftables()
    {
        var list = new List<ItemData>();
        foreach (ItemData d in All)
            if (d != null && d.recipe != null && d.recipe.Length == RECIPE_COUNT)
                list.Add(d);
        list.Sort((a, b) => a.grade != b.grade ? b.grade.CompareTo(a.grade) : IndexOf(a).CompareTo(IndexOf(b)));
        return list;
    }

    // 이 아이템의 재료 (레시피 순서, 같은 재료 반복 그대로, 없는 Key는 뺌)
    public static List<ItemData> GetRecipe(ItemData item)
    {
        var list = new List<ItemData>();
        if (item?.recipe == null)
            return list;
        foreach (string k in item.recipe)
        {
            ItemData m = Get(k);
            if (m != null)
                list.Add(m);
        }
        return list;
    }

    // 이 아이템을 재료로 쓰는 아이템 (중복 없이, 등급 → CSV 순)
    public static List<ItemData> GetCraftableFrom(ItemData item)
    {
        var list = new List<ItemData>();
        if (item == null)
            return list;
        foreach (ItemData d in All)
            if (d.recipe != null && Array.IndexOf(d.recipe, item.key) >= 0 && !list.Contains(d))
                list.Add(d);
        list.Sort((a, b) => a.grade != b.grade ? a.grade.CompareTo(b.grade) : IndexOf(a).CompareTo(IndexOf(b)));
        return list;
    }

    static int IndexOf(ItemData d)
    {
        IReadOnlyList<ItemData> all = All;
        for (int i = 0; i < all.Count; i++)
            if (all[i] == d)
                return i;
        return int.MaxValue;
    }

    // 효과 인스턴스 만들기 (클래스가 없으면 효과 없는 기본 Item)
    public static Item Create(ItemData data, Slime slime)
    {
        if (IsCombo(data))
            return CreateCombo(data, slime);
        return CreateSingle(data, slime);
    }

    // (2026-12-18) 에픽 안에 든 효과 만들기 (EpicItem.AddSub): className 클래스 + data(값만 바꾼 복사본)
    public static Item CreatePart(string className, ItemData data, Slime slime)
    {
        Item item = FACTORY.TryGetValue(className ?? "", out Func<Item> make) ? make() : new Item();
        item.Init(data, slime);
        return item;
    }

    static Item CreateSingle(ItemData data, Slime slime)
    {
        Item item = data != null && FACTORY.TryGetValue(data.className ?? "", out Func<Item> make) ? make() : new Item();
        item.Init(data, slime);
        return item;
    }

    // (2026-12-18 사용자) 에픽 = 자기 효과 + 재료 레어 효과 전부 (합성하면 레어가 사라지므로 그 기능을 에픽이 이어받음)
    //   Values 순서 = [에픽 자기 효과 값들 | 재료1 값들 | 재료2 값들]. 재료 값 개수 = 그 레어의 CSV Values 개수 (뒤에서부터 자름)
    //   자기 효과 값 개수 = 전체 - 재료 값 개수 합. Class "Combo" = 자기 효과 없음
    // (2026-12-18 사용자) 에픽은 이제 자기 클래스(Items/EpicItems.cs)가 효과를 다 가짐 → Class "Combo"일 때만 재료 효과 묶음
    public static bool IsCombo(ItemData data)
    {
        if (data == null || !string.Equals(data.className, "Combo", StringComparison.OrdinalIgnoreCase) || data.recipe == null || data.recipe.Length == 0)
            return false;
        foreach (string k in data.recipe)
        {
            ItemData m = Get(k);
            if (m == null || m.grade != ItemGrade.Rare)
                return false;
        }
        return true;
    }

    static Item CreateCombo(ItemData data, Slime slime)
    {
        var combo = new ComboItem();
        combo.Init(data, slime);
        float[] all = data.values ?? new float[0];
        int partsLen = 0;
        foreach (string k in data.recipe)
            partsLen += Get(k).values?.Length ?? 0;
        int at = Mathf.Max(0, all.Length - partsLen);
        foreach (string k in data.recipe)
        {
            ItemData m = Get(k);
            int n = m.values?.Length ?? 0;
            // 에픽에 값이 모자라면 레어 원래 값
            float[] v = at + n <= all.Length ? Slice(all, at, n) : m.values;
            at += n;
            combo.AddPart(CreateSingle(m.WithValues(v), slime));
        }
        return combo;
    }

    static float[] Slice(float[] a, int start, int count)
    {
        var r = new float[Mathf.Max(0, Mathf.Min(count, a.Length - start))];
        Array.Copy(a, start, r, 0, r.Length);
        return r;
    }

    // ---- 갱신
    public static int GetRefreshCost(int paidRefreshCount) => REFRESH_BASE_COST + REFRESH_COST_STEP * Mathf.Max(0, paidRefreshCount);

    // ---- 등급 확률 (%, ItemGrade 순서). luck = 행운 보너스(%p). 에픽·레전드 = 0 (합성으로만)
    // (2026-12-19 사용자) 합성 없음 → 진열 = 일반·레어·에픽 (칸마다 굴림). 행운(%p)은 일반 → 레어로 옮김
    public static float[] GetGradeChances(float luck)
    {
        float epic = OFFER_EPIC_CHANCE;
        float rare = Mathf.Clamp(OFFER_RARE_CHANCE + Mathf.Max(0f, luck), 0f, 100f - epic);
        return new[] { 100f - epic - rare, rare, epic, 0f };
    }

    public static ItemGrade RollGrade(float luck)
    {
        float[] chances = GetGradeChances(luck);
        float r = UnityEngine.Random.Range(0f, 100f);
        for (int i = 0; i < chances.Length; i++)
        {
            if (r < chances[i])
                return (ItemGrade)i;
            r -= chances[i];
        }
        return ItemGrade.Normal;
    }

    // ---- (2026-12-17 사용자) 레전드 길잡이: 보유 아이템으로 가장 가까운 레전드까지 남은 거리 (일반 1개 = 1, 레어 = 최대 GUIDE_RARE_COST)
    //   canUse = 지금 용사가 얻을 수 있는 아이템인지. 보유 레전드·못 만드는 레전드(재료 트리 중 하나라도 조건 안 맞음)는 뺌. 없으면 float.MaxValue
    public static float GetLegendDistance(IEnumerable<ItemData> owned, Func<ItemData, bool> canUse)
    {
        var have = new Dictionary<string, int>();
        foreach (ItemData o in owned)
            if (o != null)
                have[o.key] = (have.TryGetValue(o.key, out int n) ? n : 0) + 1;
        float best = float.MaxValue;
        foreach (ItemData l in All)
        {
            if (l == null || l.grade != ItemGrade.Epic || have.ContainsKey(l.key) || !CanBuild(l, canUse)) // (2026-12-18 사용자) 레전드 없음 → 목표 = 아직 없는 에픽
                continue;
            best = Mathf.Min(best, Cost(l, new Dictionary<string, int>(have)));
        }
        return best;
    }

    static bool CanBuild(ItemData item, Func<ItemData, bool> canUse)
    {
        if (item == null || !canUse(item))
            return false;
        if (item.grade == ItemGrade.Normal)
            return true;
        List<ItemData> mats = GetRecipe(item);
        if (mats.Count != RECIPE_COUNT)
            return false;
        foreach (ItemData m in mats)
            if (!CanBuild(m, canUse))
                return false;
        return true;
    }

    // 남은 거리: 보유 중이면 0 (한 번만 씀), 일반 = 1, 그 위 = 재료 합 (레어는 GUIDE_RARE_COST 이하)
    static float Cost(ItemData item, Dictionary<string, int> pool)
    {
        if (pool.TryGetValue(item.key, out int n) && n > 0)
        {
            pool[item.key] = n - 1;
            return 0f;
        }
        if (item.grade == ItemGrade.Normal)
            return 1f;
        float sum = 0f;
        foreach (ItemData m in GetRecipe(item))
            sum += Cost(m, pool);
        return item.grade == ItemGrade.Rare ? Mathf.Min(sum, GUIDE_RARE_COST) : sum;
    }

    // ---- 표시
    public static string GetGradeName(ItemGrade grade) => TranslateManager.GetText($"ItemGrade_{grade}");

    public static Color GetGradeColor(ItemGrade grade) => grade switch
    {
        ItemGrade.Rare => new Color(0.35f, 0.65f, 1f),
        ItemGrade.Epic => new Color(0.78f, 0.45f, 1f),
        ItemGrade.Legend => new Color(1f, 0.62f, 0.15f),
        _ => new Color(0.75f, 0.75f, 0.75f),
    };
}
