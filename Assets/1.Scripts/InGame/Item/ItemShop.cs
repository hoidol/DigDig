using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 아이템 한 판 상태 (슬라임이 가짐: Slime.itemShop). 데이터·수치 = ItemManager / ItemData.csv
//   (2026-12-16 사용자) 상점(골드 구매) → 보급: 재화는 다이스 코인 하나로. 아이템 = 용사·정예 강화용
//   - 보급 얻기 = 보급 적 처치 (ItemSupplySystem: wave 3·6·9…의 마지막에 1기) → pendingSupply +1 → 브레이크 시작에 보급 창 자동 열림
//   - 보급 창: 아이템 3개 중 1개 무료 선택 (TryPick). 안 고르고 닫으면 보급은 남음 (하단 버튼으로 다시 열기, 다음 브레이크에도 자동으로 열림)
//     다시 뽑기 = 다이스 코인 ItemManager.SUPPLY_REROLL_DICE_COIN개, 행운 +0.5%p (한 판 누적)
//     (2026-12-16 사용자) 전리품 하나마다: 다이스 코인 다시 뽑기 1번(DICE_REROLL_PER_SUPPLY) → 그다음 광고 보고 1번(AD_REROLL_PER_SUPPLY, 멀티는 없음)
//       고르면(다음 전리품) 횟수 처음부터. CurrentRerollMode = 지금 버튼이 할 일 (DiceCoin / Ad / None = 버튼 숨김)
//   - 진열: 칸마다 등급을 굴리고 그 등급 아이템 중 랜덤. 처음엔 일반 100%, 레어 확률 = 선택 횟수 × 1 + 행운(%p), 에픽·레전드는 진열 안 됨(합성으로만)
//     (2026-12-16 사용자) 레어는 합성으로 못 만들고 여기서만 나옴
//     레어는 보유 아이템과 이어진 에픽·레전드의 재료 레어만 (ItemManager.GetLinkedRares), 후보가 없으면 그 칸은 일반
//     (보유 한도·이미 진열된 아이템·지금 용사에게 안 맞는 아이템 제외). 보급마다 처음 진열 = 판 시드 + 선택 횟수 (이어하기에도 같은 3개)
//   - 선택 확인: 보유 칸이 꽉 찼는지 (칸 수 = ItemManager.GetMaxOwnedCount, 지금은 처음부터 6칸). 고르자마자 합성되면 꽉 차도 됨
//   - 보유 칸 자리 고정 (slots): 버려도 다른 아이템 자리 그대로, 새로 얻으면 앞쪽 빈 칸부터
//   - 버리기: 보유 아이템을 누르면 팝업 → 효과 빠짐, 환불 없음, 행운 +2%p (한 판 누적)
//   - (2026-12-15 사용자) 자동 합성 (AutoMerge): 얻을 때마다 레시피 재료가 다 보유 칸에 모이면 위 등급 1개로 (재료 중 앞 칸에 결과, 다른 칸 비움)
//     (2026-12-16 사용자) 재료 3개: 에픽 = 일반 2 + 레어 1 · 레전드 = 에픽 2 + 레어·일반 1. 연쇄 가능(에픽이 만들어져 레전드로), 높은 등급 레시피 먼저
//   - 같은 아이템은 CSV MaxCount개까지 보유 가능 (비우면 1), 다 가지면 진열 안 됨. CSV Price 열은 지금 안 씀
//   - 보유 아이템 효과: 게임 이벤트(공격·피격·처치·이동·스킬·웨이브 등)를 아래 함수들이 Item 하위 클래스에 전달
//     이벤트 구독은 생성 때, 해제는 Slime.OnDestroy → Dispose
public class ItemShop
{
    public enum PickResult { Ok, NotBreakTime, NoSupply, Full }
    public enum RefreshResult { Ok, NotBreakTime, NoSupply, NotEnoughDiceCoin, NoChance }
    public enum RerollMode { None, DiceCoin, Ad }

    public class Offer
    {
        public ItemData item;
    }

    readonly Slime slime;
    readonly List<Offer> offers = new List<Offer>();
    readonly List<Item> owned = new List<Item>(); // 효과 전달용 (순서 상관없음)
    // (2026-12-15 사용자) 보유 칸 자리 고정: 칸 번호 → 아이템 (빈 칸 = null). 버려도 다른 아이템 자리가 안 바뀜, 새로 사면 앞쪽 빈 칸부터
    readonly Item[] slots = new Item[ItemManager.MAX_SLOT_COUNT];
    // (2026-12-15 사용자) 판 이어하기: 보급마다 처음 진열 = 판 시드 + 선택 횟수로 뽑음 → 껐다 켜도 같은 3개 (다시 뽑기는 그냥 랜덤)
    int lineupSeed = Random.Range(1, int.MaxValue);
    int pendingSupply; // (2026-12-16) 아직 고르지 않은 보급 수
    int totalRefreshCount;
    int discardCount;
    int buyCount; // 한 판 누적 선택 횟수 → 레어 확률
    int diceRerolls, adRerolls; // (2026-12-16) 이번 전리품에서 쓴 다시 뽑기 (고르면 0)

    float waveStartTime;
    public bool LastRefreshFree { get; private set; }

    public ItemShop(Slime slime)
    {
        this.slime = slime;
        GameEventBus.Subscribe<TileObjectChangedEvent>(OnTileObjectChanged);
        GameEventBus.Subscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<WaveEndEvent>(OnWaveEnd);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<MinionSkillUsedEvent>(OnMinionSkillUsed);
    }

    public void Dispose()
    {
        GameEventBus.Unsubscribe<TileObjectChangedEvent>(OnTileObjectChanged);
        GameEventBus.Unsubscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<WaveEndEvent>(OnWaveEnd);
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Unsubscribe<MinionSkillUsedEvent>(OnMinionSkillUsed);
    }

    // 이번 웨이브 시작 후 지난 시간(초), 브레이크타임이면 0
    public float WaveElapsed => IsWaveNow ? Time.time - waveStartTime : 0f;
    static bool IsWaveNow => GameManager.Instance != null && GameManager.Instance.isPlaying && !GameManager.Instance.isBreakTime;

    public IReadOnlyList<Offer> Offers => offers;
    public IReadOnlyList<Item> Owned => owned;
    public int OwnedCount => owned.Count;
    public int HeroLevel => HeroSlimeAbility.GetHeroLevel(slime);
    public int MaxOwnedCount => ItemManager.GetMaxOwnedCount(HeroLevel);
    public bool IsFull => owned.Count >= MaxOwnedCount;
    public int RefreshCost => ItemManager.SUPPLY_REROLL_DICE_COIN; // 다이스 코인
    public RerollMode CurrentRerollMode =>
        pendingSupply <= 0 ? RerollMode.None
        : diceRerolls < ItemManager.DICE_REROLL_PER_SUPPLY ? RerollMode.DiceCoin
        : !MultiGame.IsActive && adRerolls < ItemManager.AD_REROLL_PER_SUPPLY ? RerollMode.Ad
        : RerollMode.None;
    public int PendingSupply => pendingSupply;
    public bool HasSupply => pendingSupply > 0;
    // 행운 보너스(%p) = 갱신 × 0.5 + 버리기 × 2 → 좋은 등급 확률
    public float LuckBonus => totalRefreshCount * ItemManager.LUCK_PER_REFRESH + discardCount * ItemManager.LUCK_PER_DISCARD;
    public int BuyCount => buyCount;
    public float[] GradeChances => ItemManager.GetGradeChances(buyCount, LuckBonus);
    public Item GetOwnedItem(int slotIndex) => slotIndex >= 0 && slotIndex < slots.Length ? slots[slotIndex] : null; // (2026-12-16) HUD 아이템 줄
    public ItemData GetOwned(int slotIndex) => slotIndex >= 0 && slotIndex < slots.Length ? slots[slotIndex]?.Data : null;

    // 열린 칸 중 앞쪽 빈 칸 (없으면 -1)
    int FindEmptySlot()
    {
        int max = Mathf.Min(MaxOwnedCount, slots.Length);
        for (int i = 0; i < max; i++)
            if (slots[i] == null)
                return i;
        return -1;
    }

    static bool IsBreakTime => GameManager.Instance != null && GameManager.Instance.isBreakTime;
    HeroSlimeAbility CurrentHero => slime != null ? slime.abilityInventory?.Get<HeroSlimeAbility>() : null;

    // (2026-12-16) 보급 적 처치 → 보급 +1 (창은 브레이크타임에 ItemSupplySystem.TryOpen)
    public void AddSupply()
    {
        pendingSupply++;
        Publish();
    }

    // 고를 보급이 있는데 진열이 비어 있으면 뽑음 (판 시드 + 선택 횟수). 보급이 없으면 진열도 비움
    public void EnsureLineup()
    {
        if (pendingSupply <= 0)
        {
            if (offers.Count > 0)
            {
                offers.Clear();
                Publish();
            }
            return;
        }
        if (offers.Count > 0)
            return;
        Random.State prev = Random.state;
        Random.InitState(unchecked(lineupSeed * 31 + buyCount));
        try { RollLineup(); }
        finally { Random.state = prev; } // 다른 곳의 랜덤 흐름은 그대로
    }

    // 다시 뽑기 = 다이스 코인 (도박꾼 아이템: 확률로 무료). 전리품마다 1번, 그다음은 광고(RefreshByAd)
    public RefreshResult TryRefresh()
    {
        if (!IsBreakTime)
            return RefreshResult.NotBreakTime;
        if (pendingSupply <= 0)
            return RefreshResult.NoSupply;
        if (CurrentRerollMode != RerollMode.DiceCoin)
            return RefreshResult.NoChance;
        int cost = RefreshCost;
        if (slime.diceCoin < cost)
            return RefreshResult.NotEnoughDiceCoin;
        LastRefreshFree = Random.Range(0f, 100f) < Sum(i => i.FreeRefreshChance);
        if (!LastRefreshFree)
            slime.AddDiceCoin(-cost);
        diceRerolls++;
        totalRefreshCount++;
        RollLineup();
        return RefreshResult.Ok;
    }

    // (2026-12-16 사용자) 광고를 다 본 뒤 부름 (광고 띄우기는 창이 함). 멀티·횟수 끝이면 NoChance
    public RefreshResult RefreshByAd()
    {
        if (!IsBreakTime)
            return RefreshResult.NotBreakTime;
        if (pendingSupply <= 0)
            return RefreshResult.NoSupply;
        if (CurrentRerollMode != RerollMode.Ad)
            return RefreshResult.NoChance;
        LastRefreshFree = false;
        adRerolls++;
        totalRefreshCount++;
        RollLineup();
        return RefreshResult.Ok;
    }

    void RollLineup()
    {
        offers.Clear();
        HeroSlimeAbility hero = CurrentHero;
        var ownedData = new List<ItemData>();
        foreach (Item i in owned)
            ownedData.Add(i.Data);
        HashSet<ItemData> linkedRares = ItemManager.GetLinkedRares(ownedData);
        for (int i = 0; i < ItemManager.OFFER_COUNT; i++)
        {
            ItemData pick = null;
            if (ItemManager.RollGrade(buyCount, LuckBonus) == ItemGrade.Rare)
                pick = PickFrom(linkedRares, hero);
            pick ??= PickFrom(NormalItems(), hero);
            if (pick != null)
                offers.Add(new Offer { item = pick });
        }
        Publish();
    }

    static IEnumerable<ItemData> NormalItems()
    {
        foreach (ItemData data in ItemManager.All)
            if (data != null && data.grade == ItemGrade.Normal)
                yield return data;
    }

    // 후보 중 진열 가능한 것(용사 조건·보유 한도·중복 진열 제외)에서 랜덤, 없으면 null
    ItemData PickFrom(IEnumerable<ItemData> candidates, HeroSlimeAbility hero)
    {
        var pool = new List<ItemData>();
        foreach (ItemData data in candidates)
            if (data != null && data.CanAppearFor(hero) && CountOwned(data.key) < data.maxCount && !IsOffered(data.key))
                pool.Add(data);
        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }

    bool IsOffered(string key)
    {
        foreach (Offer o in offers)
            if (o.item.key == key)
                return true;
        return false;
    }

    public bool IsOwned(string key) => CountOwned(key) > 0;

    public int CountOwned(string key)
    {
        int n = 0;
        foreach (Item i in owned)
            if (i.Key == key)
                n++;
        return n;
    }

    // (2026-12-16 사용자) 전리품 창 [닫기] → 포기 확인 [예] → 남은 전리품 전부 포기
    public void GiveUpSupply()
    {
        if (pendingSupply <= 0)
            return;
        pendingSupply = 0;
        diceRerolls = adRerolls = 0;
        offers.Clear();
        Publish();
    }

    // 보급 3개 중 하나 고르기 (무료). 칸이 꽉 차도 고르자마자 합성되면 됨
    public PickResult TryPick(int offerIndex)
    {
        if (!IsBreakTime)
            return PickResult.NotBreakTime;
        if (pendingSupply <= 0 || offerIndex < 0 || offerIndex >= offers.Count)
            return PickResult.NoSupply;
        ItemData picked = offers[offerIndex].item;
        int slotIndex = FindEmptySlot();
        bool mergesNow = FindRecipe(picked) != null;
        if ((IsFull || slotIndex < 0) && !mergesNow)
            return PickResult.Full;

        pendingSupply--;
        buyCount++;
        diceRerolls = adRerolls = 0; // 다음 전리품 = 다시 뽑기 처음부터
        Item item = ItemManager.Create(picked, slime);
        if (slotIndex >= 0)
            slots[slotIndex] = item; // 칸이 없으면(꽉 참) 바로 아래 합성에서 재료로 쓰여 사라짐
        owned.Add(item);
        item.OnEquip();
        AutoMerge();
        offers.Clear();
        EnsureLineup(); // 보급이 더 남았으면 다음 3개 (Publish 포함)
        Publish();
        return PickResult.Ok;
    }

    // ---- (2026-12-15 사용자) 자동 합성
    public ItemData LastMerged { get; private set; } // 이번 구매로 마지막에 만들어진 아이템 (없으면 null)

    // (2026-12-16 사용자) 전리품 카드: 이 아이템을 고르면 바로 합성되는 아이템 (없으면 null, 연쇄 합성은 첫 번째만)
    public ItemData GetMergeResult(ItemData picked) => picked != null ? FindRecipe(picked) : null;

    // 보유 재료(+ extra)로 만들 수 있는 레시피 (높은 등급 먼저, 없으면 null)
    ItemData FindRecipe(ItemData extra = null)
    {
        HeroSlimeAbility hero = CurrentHero;
        foreach (ItemData r in ItemManager.GetCraftables())
            if (r.CanAppearFor(hero) && HasMaterials(r, extra) && CountOwned(r.key) < r.maxCount) // 용사 조건(근접·원거리·회전체 등)에 맞는 결과만
                return r;
        return null;
    }

    bool HasMaterials(ItemData recipe, ItemData extra)
    {
        var need = new Dictionary<string, int>();
        foreach (string k in recipe.recipe)
        {
            need.TryGetValue(k, out int n);
            need[k] = n + 1;
        }
        foreach (var kv in need)
        {
            int have = CountOwned(kv.Key) + (extra != null && extra.key == kv.Key ? 1 : 0);
            if (have < kv.Value)
                return false;
        }
        // extra가 있으면 그 재료가 실제로 들어가는 레시피만 (산 아이템과 상관없는 합성은 칸 계산에서 제외)
        return extra == null || System.Array.IndexOf(recipe.recipe, extra.key) >= 0;
    }

    void AutoMerge()
    {
        LastMerged = null;
        for (int guard = 0; guard < 10; guard++)
        {
            ItemData r = FindRecipe();
            if (r == null)
                return;
            Craft(r);
        }
    }

    void Craft(ItemData result)
    {
        int resultSlot = -1;
        foreach (string k in result.recipe)
        {
            Item m = owned.Find(i => i.Key == k);
            if (m == null)
                continue;
            int s = System.Array.IndexOf(slots, m);
            if (s >= 0)
            {
                slots[s] = null;
                if (resultSlot < 0 || s < resultSlot)
                    resultSlot = s;
            }
            owned.Remove(m);
            m.Unequip();
        }
        if (resultSlot < 0)
            resultSlot = FindEmptySlot();
        Item item = ItemManager.Create(result, slime);
        if (resultSlot >= 0)
            slots[resultSlot] = item;
        owned.Add(item);
        item.OnEquip();
        LastMerged = result;
        SoundManager.Play(SFXType.MinionMerge);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("ItemShop_Merged"), $"<color=#{ColorUtility.ToHtmlStringRGB(ItemManager.GetGradeColor(result.grade))}>{result.Name}</color>"));
    }

    // 칸 번호로 버리기 (그 칸만 비움, 다른 칸은 그대로)
    public void Discard(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= slots.Length || slots[slotIndex] == null)
            return;
        Item item = slots[slotIndex];
        slots[slotIndex] = null;
        owned.Remove(item);
        item.Unequip();
        discardCount++;
        Publish();
    }

    void Publish() => GameEventBus.Publish(new ItemShopChangedEvent());

    // ---- (2026-12-15 사용자) 판 이어하기: 저장 · 복구 (산 것처럼 골드를 쓰지 않고 칸에 그대로 넣음)
    public ItemShopSave Capture()
    {
        var s = new ItemShopSave
        {
            lineupSeed = lineupSeed,
            pendingSupply = pendingSupply,
            totalRefreshCount = totalRefreshCount,
            discardCount = discardCount,
            buyCount = buyCount,
            diceRerolls = diceRerolls,
            adRerolls = adRerolls,
        };
        foreach (Offer o in offers)
            s.offers.Add(o.item != null ? o.item.key : "");
        foreach (Item i in slots)
            s.slots.Add(i != null ? i.Key : "");
        return s;
    }

    public void Restore(ItemShopSave s)
    {
        if (s == null)
            return;
        foreach (Item i in owned)
            i.Unequip();
        owned.Clear();
        for (int k = 0; k < slots.Length; k++)
            slots[k] = null;
        for (int k = 0; k < s.slots.Count && k < slots.Length; k++)
        {
            ItemData data = ItemManager.Get(s.slots[k]);
            if (data == null)
                continue;
            Item item = ItemManager.Create(data, slime);
            slots[k] = item;
            owned.Add(item);
            item.OnEquip();
        }
        offers.Clear();
        pendingSupply = s.pendingSupply;
        if (pendingSupply > 0)
            foreach (string key in s.offers)
            {
                ItemData data = ItemManager.Get(key);
                if (data != null)
                    offers.Add(new Offer { item = data });
            }
        if (s.lineupSeed != 0)
            lineupSeed = s.lineupSeed;
        totalRefreshCount = s.totalRefreshCount;
        discardCount = s.discardCount;
        buyCount = s.buyCount;
        diceRerolls = s.diceRerolls;
        adRerolls = s.adRerolls;
        Publish();
    }

    // ---- 보유 아이템 효과 전달
    float Sum(System.Func<Item, float> f)
    {
        float v = 0f;
        for (int i = 0; i < owned.Count; i++)
            v += f(owned[i]);
        return v;
    }

    float Product(System.Func<Item, float> f)
    {
        float v = 1f;
        for (int i = 0; i < owned.Count; i++)
            v *= f(owned[i]);
        return v;
    }

    public float ChargeTimeMul => Product(i => i.ChargeTimeMul);
    public int SwingBonusHits => (int)Sum(i => i.SwingBonusHits);
    public int OrbitBonusCount => (int)Sum(i => i.OrbitBonusCount);
    public float OrbitSpeedMul => Product(i => i.OrbitSpeedMul);
    public int ExtraEnemyCountValue => (int)Sum(i => i.ExtraEnemyCount);

    // BattleWave 소환 수에 더함 (저주받은 인형)
    public static int ExtraEnemyCount => Slime.Instance != null ? Slime.Instance.itemShop.ExtraEnemyCountValue : 0;

    // Slime.Update에서
    public void Tick(float dt)
    {
        for (int i = 0; i < owned.Count; i++)
        {
            owned[i].TickBuffs(dt);
            owned[i].Tick(dt);
        }
    }

    public void OnSlimeAttack(Weapon weapon)
    {
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnSlimeAttack(weapon);
    }

    // Weapon.Shoot에서 (슬라임 탄 발사)
    public void OnBulletFired(SlimeBulletObject bullet)
    {
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnBulletFired(bullet);
    }

    public void OnSlimeDamaged(float amount)
    {
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnSlimeDamaged(amount);
    }

    void OnTileObjectChanged(TileObjectChangedEvent e)
    {
        if (e == null || !ReferenceEquals(e.cur, slime) || !IsWaveNow)
            return;
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnSlimeMoved();
    }

    void OnHeroSkillUsed(HeroSkillUsedEvent e)
    {
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnSkillUsed(e.skill);
    }

    void OnWaveStart(WaveStartEvent e)
    {
        waveStartTime = Time.time;
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnWaveStart(e.waveIdx);
    }

    void OnWaveEnd(WaveEndEvent e)
    {
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnWaveEnd(e.waveIdx);
    }

    void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnBreakTimeStart(e.nextWaveIdx);
    }

    void OnMinionSkillUsed(MinionSkillUsedEvent e)
    {
        if (e?.minion == null)
            return;
        for (int i = 0; i < owned.Count; i++)
            owned[i].OnMinionSkillUsed(e.minion);
    }

    // (2026-12-15) 화상·출혈·속박 지속 피해 배율 (StackDotEffect·RootEffect가 틱마다 곱함)
    public static float GetDotDamageMul(Enemy enemy)
    {
        if (enemy == null || Slime.Instance == null)
            return 1f;
        List<Item> list = Slime.Instance.itemShop.owned;
        float v = 1f;
        for (int i = 0; i < list.Count; i++)
            v *= list[i].DotDamageMul(enemy);
        return v;
    }

    // Enemy.Destroy에서 (처치일 때만, 경로 끝 도착 제외). killer = 마지막으로 때린 아군 (Enemy.LastAttacker)
    public static void NotifyEnemyKilled(Enemy enemy)
    {
        if (enemy == null || Slime.Instance == null)
            return;
        List<Item> list = Slime.Instance.itemShop.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].OnEnemyKilled(enemy, enemy.LastAttacker);
    }

    // Enemy.ReachPathEnd에서 (적이 경로 끝 도착)
    public static void NotifyEnemyLeaked(Enemy enemy)
    {
        if (enemy == null || Slime.Instance == null)
            return;
        List<Item> list = Slime.Instance.itemShop.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].OnEnemyLeaked(enemy);
    }

    // Enemy.TakeDamage에서 (직접 공격만, 지속 피해 제외)
    public static void NotifyAllyHit(Enemy enemy, DamageData damage)
    {
        if (enemy == null || damage is not AllyUnitDamageData ally || Slime.Instance == null)
            return;
        List<Item> list = Slime.Instance.itemShop.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].OnAllyHit(enemy, ally);
    }

    // Enemy.TakeDamage: 피해 계산 직전. 슬라임·정예 칸 미니언의 직접 공격이면 아이템이 피해 배율·치명타를 바꿈 → 반환값을 피해 배율에 곱함
    //   치명타 확률·배율 변경은 이 적중에만 (RestoreHit에서 되돌림). 아이템이 없거나 대상 공격이 아니면 null
    public static ItemHitContext BeforeHit(Enemy enemy, DamageData damage, float typeMultiplier)
    {
        if (enemy == null || damage is not AllyUnitDamageData ad || Slime.Instance == null)
            return null;
        List<Item> list = Slime.Instance.itemShop.owned;
        if (list.Count == 0)
            return null;
        bool bySlime = ad.Attacker is Slime;
        bool byElite = !bySlime && ad.Attacker is Minion m && EliteArea.Current != null && EliteArea.Current.IsEliteMinion(m);
        if (!bySlime && !byElite)
            return null;
        var hit = new ItemHitContext
        {
            enemy = enemy,
            data = ad,
            bySlime = bySlime,
            byElite = byElite,
            isBasic = bySlime && !Item.IsItemDamage(ad) && ad.meterTag != HeroSlimeAbility.TAG_SKILL1 && ad.meterTag != HeroSlimeAbility.TAG_SKILL2,
            typeMultiplier = typeMultiplier,
            hpBefore = enemy.CurHp,
            maxHp = enemy.MaxHp,
            savedCritChance = ad.critChance,
            savedCritPower = ad.critPower,
        };
        for (int i = 0; i < list.Count; i++)
            list[i].BeforeHit(hit);
        return hit;
    }

    // 피해 계산 직후: 치명타 여부 기록 + 치명타 확률·배율 되돌림
    public static void RestoreHit(ItemHitContext hit)
    {
        if (hit == null)
            return;
        hit.crit = hit.data.lastHitCrit;
        hit.data.critChance = hit.savedCritChance;
        hit.data.critPower = hit.savedCritPower;
    }

    // TakeDamage 끝 (보상·제거까지 끝난 뒤): 치명타 스턴·처형 등
    public static void AfterHit(ItemHitContext hit)
    {
        if (hit == null || Slime.Instance == null)
            return;
        List<Item> list = Slime.Instance.itemShop.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].AfterHit(hit);
    }
}

// (2026-12-15 사용자) 판 이어하기 저장 내용 (브레이크 시작 시점): 보급 · 진열 · 보유 칸 · 한 판 누적 횟수
[System.Serializable]
public class ItemShopSave
{
    public int lineupSeed;
    public int pendingSupply;                             // (2026-12-16) 아직 고르지 않은 보급 수
    public List<string> offers = new List<string>();      // 보급 진열 아이템 key (이미 뽑았으면)
    public List<string> slots = new List<string>();       // 보유 칸 번호 순서 (빈 칸 = "")
    public int totalRefreshCount, discardCount, buyCount;
    public int diceRerolls, adRerolls;                    // (2026-12-16) 이번 전리품에서 쓴 다시 뽑기
}

// 진열·보유가 바뀜 (상점 창 갱신용)
public class ItemShopChangedEvent { }
