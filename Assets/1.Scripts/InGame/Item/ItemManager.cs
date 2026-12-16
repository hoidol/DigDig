using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 상점 아이템 데이터·규칙 (데이터 = Json/ItemData.csv → Resources/ItemData, 한 판의 진열·보유 상태 = ItemShop)
//   아이템 = 용사와 정예 칸을 강화. 효과 클래스는 Item을 부모로 (Items/ 폴더), CSV Class 열 → FACTORY
//   (2026-12-15 사용자) 진열 등급: 처음엔 일반 100% → 레어 확률 = 구매 횟수 × 1 + 행운 보너스(%p), 에픽은 진열 안 됨(합성으로만)
//     행운 보너스(%p) = 갱신 횟수 × 0.5 + 버린 횟수 × 2 (한 판 동안 누적)
//     레어는 "보유 아이템과 이어진 에픽의 재료 레어"만 (GetLinkedRares), 없으면 그 칸은 일반
//     (이전: 기본 일반 75 · 희귀 22 · 영웅 3, 행운만큼 일반에서 빼서 희귀·영웅에 반씩)
//   (2026-12-15 사용자) 갱신 가격 = 30 + 5 × (이번 판 유료 갱신 횟수) → wave가 바뀌어도 그대로 이어짐
//   (2026-12-15 사용자) 보유 칸 = 처음부터 6칸 (레벨 제한 없음, 이전 4칸)
//   (2026-12-15 사용자) 4등급 합성: 1(일반)+1 → 2(레어) · 1+2 → 3(에픽) · 3+3 → 4(레전드). 상점엔 1·2등급만, 3·4등급은 합성으로만
//     재료 2개가 보유 칸에 모이면 자동 합성 (ItemShop.AutoMerge, 연쇄 가능)
public static class ItemManager
{
    public const int OFFER_COUNT = 3;
    // (2026-12-16 사용자) 보급: wave 3·6·9…(SUPPLY_WAVE_INTERVAL) 마지막에 보급 적 1기 → 처치하면 브레이크에 3개 중 1개 선택
    public const int SUPPLY_WAVE_INTERVAL = 3;
    // (2026-12-16 사용자) 전리품 다시 뽑기: 전리품(선택 1번)마다 다이스 코인 1개로 1번 → 그다음 광고 보고 1번 (멀티 = 광고 없음)
    public const int SUPPLY_REROLL_DICE_COIN = 1;
    public const int DICE_REROLL_PER_SUPPLY = 1;
    public const int AD_REROLL_PER_SUPPLY = 1;
    public const int MAX_SLOT_COUNT = 6;
    public const float RARE_CHANCE_PER_BUY = 1f; // 구매 1번마다 레어 확률 +1%p
    public const float LUCK_PER_REFRESH = 0.5f;
    public const float LUCK_PER_DISCARD = 2f;
    public const int REFRESH_BASE_COST = 30;
    public const int REFRESH_COST_STEP = 5;
    // 칸 i가 열리는 용사 레벨 (전부 처음부터)
    public static readonly int[] SLOT_UNLOCK_LEVELS = { 1, 1, 1, 1, 1, 1 };

    // CSV Class 열 → 효과 클래스 (IL2CPP에서 지워지지 않게 리플렉션 대신 직접 연결)
    static readonly Dictionary<string, Func<Item>> FACTORY = new Dictionary<string, Func<Item>>(StringComparer.OrdinalIgnoreCase)
    {
        ["Stat"] = () => new StatItem(),
        ["ExtraAttack"] = () => new ExtraAttackItem(),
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
        ["ElementResonance"] = () => new ElementResonanceItem(),
        ["Judgment"] = () => new JudgmentItem(),
        ["Plague"] = () => new PlagueItem(),
        ["MultiStat"] = () => new MultiStatItem(),
        ["WaveStartAttack"] = () => new WaveStartAttackItem(),
        ["NthCrit"] = () => new NthCritItem(),
        ["SkillProcCharge"] = () => new SkillProcChargeItem(),
        ["ShieldBreak"] = () => new ShieldBreakItem(),
        ["EliteSkillLink"] = () => new EliteSkillLinkItem(),
        ["PeriodicBuff"] = () => new PeriodicBuffItem(),
        ["SlowSplash"] = () => new SlowSplashItem(),
        ["ExtraTarget"] = () => new ExtraTargetItem(),
        ["SkillKillEnergy"] = () => new SkillKillEnergyItem(),
        ["ShardBurst"] = () => new ShardBurstItem(),
        ["BurnOnHit"] = () => new BurnOnHitItem(),
        ["BleedOnHit"] = () => new BleedOnHitItem(),
        ["EliteCommand"] = () => new EliteCommandItem(),
        ["Almighty"] = () => new AlmightyItem(),
        ["TripleCrit"] = () => new TripleCritItem(),
        ["FrostFireOrbit"] = () => new FrostFireOrbitItem(),
        ["BleedSlash"] = () => new BleedSlashItem(),
        ["DotAmp"] = () => new DotAmpItem(),
        ["ArchSage"] = () => new ArchSageItem(),
        ["Warlord"] = () => new WarlordItem(),
        ["Reaper"] = () => new ReaperItem(),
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

    // ---- (2026-12-16 사용자) 합성 레시피: 재료 3개 → 에픽(일반 2 + 레어 1) · 레전드(에픽 2 + 레어·일반 1). 레어는 합성 없이 뽑기로만
    //   (ItemData.recipe, CSV Recipe). 이전 2026-12-15 = 재료 2개
    public const int RECIPE_COUNT = 3;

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
        Item item = data != null && FACTORY.TryGetValue(data.className ?? "", out Func<Item> make) ? make() : new Item();
        item.Init(data, slime);
        return item;
    }

    // ---- 보유 칸
    public static int GetMaxOwnedCount(int heroLevel)
    {
        int count = 0;
        foreach (int lv in SLOT_UNLOCK_LEVELS)
            if (heroLevel >= lv)
                count++;
        return Mathf.Clamp(count, 1, MAX_SLOT_COUNT);
    }

    public static int GetSlotUnlockLevel(int slotIndex) =>
        slotIndex >= 0 && slotIndex < SLOT_UNLOCK_LEVELS.Length ? SLOT_UNLOCK_LEVELS[slotIndex] : int.MaxValue;

    // ---- 갱신
    public static int GetRefreshCost(int paidRefreshCount) => REFRESH_BASE_COST + REFRESH_COST_STEP * Mathf.Max(0, paidRefreshCount);

    // ---- 등급 확률 (%, ItemGrade 순서). buyCount = 이번 판 구매 횟수, luck = 행운 보너스(%p). 에픽·레전드 = 0 (합성으로만)
    public static float[] GetGradeChances(int buyCount, float luck)
    {
        float rare = Mathf.Clamp(Mathf.Max(0, buyCount) * RARE_CHANCE_PER_BUY + Mathf.Max(0f, luck), 0f, 100f);
        return new[] { 100f - rare, rare, 0f, 0f };
    }

    public static ItemGrade RollGrade(int buyCount, float luck)
    {
        float[] chances = GetGradeChances(buyCount, luck);
        float r = UnityEngine.Random.Range(0f, 100f);
        for (int i = 0; i < chances.Length; i++)
        {
            if (r < chances[i])
                return (ItemGrade)i;
            r -= chances[i];
        }
        return ItemGrade.Normal;
    }

    // ---- (2026-12-15 사용자) 진열될 수 있는 레어 = 보유 아이템과 이어진 에픽·레전드의 재료 레어
    //   (2026-12-16 사용자) 레어는 합성 없이 뽑기로만 → 레시피(에픽·레전드)에 보유 아이템이 하나라도 들어가면 그 레시피의 재료 레어가 후보
    //   예: [검]이 에픽 A의 재료 → A의 재료 레어가 후보 · 에픽 B를 가짐 → B가 들어가는 레전드의 재료 레어가 후보
    public static HashSet<ItemData> GetLinkedRares(IEnumerable<ItemData> owned)
    {
        var result = new HashSet<ItemData>();
        var ownedKeys = new HashSet<string>();
        foreach (ItemData o in owned)
            if (o != null)
                ownedKeys.Add(o.key);
        if (ownedKeys.Count == 0)
            return result;
        foreach (ItemData r in All)
        {
            if (r == null || r.grade < ItemGrade.Epic || !UsesAny(r, ownedKeys))
                continue;
            foreach (ItemData m in GetRecipe(r))
                if (m.grade == ItemGrade.Rare)
                    result.Add(m);
        }
        return result;
    }

    // 레시피 재료에 keys 중 하나가 있는지
    static bool UsesAny(ItemData item, HashSet<string> keys)
    {
        foreach (ItemData m in GetRecipe(item))
            if (keys.Contains(m.key))
                return true;
        return false;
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
