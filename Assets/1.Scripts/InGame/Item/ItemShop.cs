using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 아이템 한 판 상태 (슬라임이 가짐: Slime.itemShop). 데이터·수치 = ItemManager / ItemData.csv
//   (2026-12-16 사용자) 상점(골드 구매) → 보급: 재화는 다이스 코인 하나로. 아이템 = 용사·정예 강화용
//   - 보급 얻기 = 보급 적 처치 (ItemSupplySystem: wave 3·6·9…의 마지막에 1기) → pendingSupply +1 → 브레이크 시작에 보급 창 자동 열림
//   - 보급 창: 아이템 3개 중 1개 무료 선택 (TryPick). 안 고르고 닫으면 보급은 남음 (하단 버튼으로 다시 열기, 다음 브레이크에도 자동으로 열림)
//     다시 뽑기 = 다이스 코인 ItemManager.SUPPLY_REROLL_DICE_COIN개, 행운 +0.5%p (한 판 누적)
//     (2026-12-18 사용자) 전리품 하나마다: 멀티 = 다이스 코인 다시 뽑기 1번(DICE_REROLL_PER_SUPPLY) · 싱글 = 광고 보고 1번(AD_REROLL_PER_SUPPLY)
//       (이전 2026-12-16: 싱글도 다이스 코인 1번 → 그다음 광고 1번)
//       고르면(다음 전리품) 횟수 처음부터. CurrentRerollMode = 지금 버튼이 할 일 (DiceCoin / Ad / None = 버튼 숨김)
//   - 진열 (2026-12-17 사용자): 칸마다 레어 확률 = ItemManager.RARE_OFFER_CHANCE + 행운(%p), 나머지 일반. 에픽·레전드는 진열 안 됨(합성으로만)
//     레어 중 고르면 바로 에픽이 되는 것은 MERGEABLE_RARE_WEIGHT배 가중치 (PickRare)
//     레전드를 가지기 전까지 3칸 중 1칸(자리 랜덤) = 가장 가까운 레전드까지 거리를 줄이는 일반 (PickGuideNormal) → 레전드 1개는 거의 확실, 2개는 운
//     (보유 한도·이미 진열된 아이템·지금 용사에게 안 맞는 아이템 제외). 보급마다 처음 진열 = 판 시드 + 선택 횟수 (이어하기에도 같은 3개)
//   - (2026-12-17 사용자) 보유 칸 수 제한 없음 (이전 6칸 · 꽉 차면 못 고름). 보유 순서 = owned 리스트 순서 (빈 칸 없음)
//     (2026-12-17 사용자) 보유 순서 = 등급 높은 것부터 (같은 등급은 얻은 순서, SortOwned), 버리면 뒤가 앞으로 당겨짐
//   - 버리기: 보유 아이템을 누르면 팝업 → 효과 빠짐, 환불 없음, 행운 +2%p (한 판 누적)
//   - (2026-12-15 사용자) 자동 합성 (AutoMerge): 얻을 때마다 레시피 재료가 다 보유 칸에 모이면 위 등급 1개로 (재료 중 앞 칸에 결과, 다른 칸 비움)
//     (2026-12-17 사용자) 재료 2개: 레어 = 일반 2 · 에픽 = 레어 2 · 레전드 = 에픽 2. 연쇄 가능(레어 → 에픽 → 레전드), 높은 등급 레시피 먼저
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
    readonly List<Item> owned = new List<Item>(); // 보유 아이템 = 칸 순서 (2026-12-17 칸 수 제한 없음)
    // (2026-12-15 사용자) 판 이어하기: 보급마다 처음 진열 = 판 시드 + 선택 횟수로 뽑음 → 껐다 켜도 같은 3개 (다시 뽑기는 그냥 랜덤)
    int lineupSeed = Random.Range(1, int.MaxValue);
    int pendingSupply; // (2026-12-16) 아직 고르지 않은 보급 수
    int totalRefreshCount;
    int discardCount;
    int buyCount; // 한 판 누적 선택 횟수 (진열 시드)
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
    public int RefreshCost => ItemManager.SUPPLY_REROLL_DICE_COIN; // 다이스 코인
    public RerollMode CurrentRerollMode =>
        pendingSupply <= 0 ? RerollMode.None
        : MultiGame.IsActive ? (diceRerolls < ItemManager.DICE_REROLL_PER_SUPPLY ? RerollMode.DiceCoin : RerollMode.None)
        : adRerolls < ItemManager.AD_REROLL_PER_SUPPLY ? RerollMode.Ad
        : RerollMode.None;
    public int PendingSupply => pendingSupply;
    public bool HasSupply => pendingSupply > 0;
    // 행운 보너스(%p) = 갱신 × 0.5 + 버리기 × 2 → 좋은 등급 확률
    public float LuckBonus => totalRefreshCount * ItemManager.LUCK_PER_REFRESH + discardCount * ItemManager.LUCK_PER_DISCARD;
    public int BuyCount => buyCount;
    public float[] GradeChances => ItemManager.GetGradeChances(LuckBonus);
    public Item GetOwnedItem(int slotIndex) => slotIndex >= 0 && slotIndex < owned.Count ? owned[slotIndex] : null; // (2026-12-16) HUD 아이템 줄
    public ItemData GetOwned(int slotIndex) => GetOwnedItem(slotIndex)?.Data;

    // (2026-12-18 사용자) 고르기·다시 뽑기를 할 수 있는 때: 싱글 = 브레이크타임, 멀티 = 게임 중 (멀티는 wave 중에 전리품 창이 뜸)
    static bool IsBreakTime => ItemSupplySystem.CanUseNow;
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

    // 다시 뽑기 = 다이스 코인 (도박꾼 아이템: 확률로 무료). 멀티만, 전리품마다 1번 (싱글은 광고 RefreshByAd)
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
        // (2026-12-17) 레전드가 없으면 1칸 = 레전드 길잡이 일반 (자리는 랜덤)
        ItemData guide = HasLegend() ? null : PickGuideNormal(ownedData, hero);
        if (guide != null)
            offers.Add(new Offer { item = guide });
        while (offers.Count < ItemManager.OFFER_COUNT)
        {
            ItemData pick = null;
            if (ItemManager.RollGrade(LuckBonus) == ItemGrade.Rare)
                pick = PickRare(hero);
            pick ??= PickFrom(NormalItems(), hero);
            if (pick == null)
                break;
            offers.Add(new Offer { item = pick });
        }
        if (guide != null && offers.Count > 1)
        {
            int to = Random.Range(0, offers.Count);
            (offers[0], offers[to]) = (offers[to], offers[0]);
        }
        Publish();
    }

    bool HasLegend()
    {
        foreach (Item i in owned)
            if (i.Data != null && i.Data.grade == ItemGrade.Legend)
                return true;
        return false;
    }

    bool CanOffer(ItemData data, HeroSlimeAbility hero) =>
        data != null && data.CanAppearFor(hero) && CountOwned(data.key) < data.maxCount && !IsOffered(data.key);

    // 레어: 고르면 바로 합성되는 레어(보유 레어와 짝)는 가중치 ItemManager.MERGEABLE_RARE_WEIGHT
    ItemData PickRare(HeroSlimeAbility hero)
    {
        var pool = new List<ItemData>();
        var weights = new List<float>();
        float total = 0f;
        foreach (ItemData data in ItemManager.All)
        {
            if (data == null || data.grade != ItemGrade.Rare || !CanOffer(data, hero))
                continue;
            float w = FindRecipe(data) != null ? ItemManager.MERGEABLE_RARE_WEIGHT : 1f;
            pool.Add(data);
            weights.Add(w);
            total += w;
        }
        float r = Random.Range(0f, total);
        for (int i = 0; i < pool.Count; i++)
        {
            if (r < weights[i])
                return pool[i];
            r -= weights[i];
        }
        return pool.Count > 0 ? pool[pool.Count - 1] : null;
    }

    // 레전드 길잡이: 넣으면 가장 가까운 레전드까지 거리가 가장 많이 줄어드는 일반 (같으면 랜덤, 줄어드는 게 없으면 null)
    ItemData PickGuideNormal(List<ItemData> ownedData, HeroSlimeAbility hero)
    {
        System.Func<ItemData, bool> canUse = d => d.CanAppearFor(hero);
        float now = ItemManager.GetLegendDistance(ownedData, canUse);
        if (now == float.MaxValue)
            return null;
        var best = new List<ItemData>();
        float bestDist = now;
        foreach (ItemData data in NormalItems())
        {
            if (!CanOffer(data, hero))
                continue;
            ownedData.Add(data);
            float d = ItemManager.GetLegendDistance(ownedData, canUse);
            ownedData.RemoveAt(ownedData.Count - 1);
            if (d < bestDist - 0.001f)
            {
                bestDist = d;
                best.Clear();
            }
            if (d < now - 0.001f && Mathf.Abs(d - bestDist) < 0.001f)
                best.Add(data);
        }
        return best.Count > 0 ? best[Random.Range(0, best.Count)] : null;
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
            if (CanOffer(data, hero))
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

    // 보급 3개 중 하나 고르기 (무료, 칸 제한 없음)
    public PickResult TryPick(int offerIndex)
    {
        if (!IsBreakTime)
            return PickResult.NotBreakTime;
        if (pendingSupply <= 0 || offerIndex < 0 || offerIndex >= offers.Count)
            return PickResult.NoSupply;
        ItemData picked = offers[offerIndex].item;
        if (IsFullFor(picked))
            return PickResult.Full;

        pendingSupply--;
        buyCount++;
        diceRerolls = adRerolls = 0; // 다음 전리품 = 다시 뽑기 처음부터
        Item item = ItemManager.Create(picked, slime);
        owned.Add(item);
        item.OnEquip();
        AutoMerge();
        offers.Clear();
        EnsureLineup(); // 보급이 더 남았으면 다음 3개 (Publish 포함)
        Publish();
        return PickResult.Ok;
    }

    // (2026-12-18 사용자) 보유 MAX_SLOTS개 제한: 꽉 찼고, 고르는 즉시 합성되지도 않으면 못 고름
    public bool IsFull => owned.Count >= ItemManager.MAX_SLOTS;
    public bool IsFullFor(ItemData picked) => picked != null && IsFull && FindRecipe(picked) == null;

    // ---- (2026-12-15 사용자) 자동 합성
    public ItemData LastMerged { get; private set; } // 이번 구매로 마지막에 만들어진 아이템 (없으면 null)

    // (2026-12-16 사용자) 전리품 카드: 이 아이템을 고르면 바로 합성되는 아이템 (없으면 null, 연쇄 합성은 첫 번째만)
    public ItemData GetMergeResult(ItemData picked) => picked != null ? FindRecipe(picked) : null;

    // (2026-12-17 사용자) 전리품 카드 합성 미리보기: 고르면 자동 합성으로 최종 무엇이 되는지 (연쇄 포함, 없으면 null)
    public class MergePreview
    {
        public ItemData result;   // 최종 결과 (연쇄면 마지막)
        public ItemData first;    // 첫 합성 결과
        public ItemData material; // 첫 합성에 같이 쓰이는 보유 아이템
        public int steps;         // 합성 횟수 (2 이상 = 연쇄)
    }

    public MergePreview GetMergePreview(ItemData picked)
    {
        ItemData first = picked != null ? FindRecipe(picked) : null;
        if (first == null)
            return null;
        var counts = new Dictionary<string, int>();
        foreach (Item i in owned)
            Add(counts, i.Key, 1);
        Add(counts, picked.key, 1);
        var p = new MergePreview { first = first, result = first, steps = 0 };
        foreach (string k in first.recipe)
            if (k != picked.key || System.Array.FindAll(first.recipe, x => x == k).Length > 1)
            {
                p.material = ItemManager.Get(k);
                break;
            }
        HeroSlimeAbility hero = CurrentHero;
        ItemData next = first;
        for (int guard = 0; guard < 10 && next != null; guard++)
        {
            foreach (string k in next.recipe)
                Add(counts, k, -1);
            Add(counts, next.key, 1);
            p.result = next;
            p.steps++;
            next = null;
            foreach (ItemData r in ItemManager.GetCraftables())
                if (r.CanAppearFor(hero) && HasMaterials(r, counts) && (counts.TryGetValue(r.key, out int n) ? n : 0) <= r.maxCount - 1)
                {
                    next = r;
                    break;
                }
        }
        return p;
    }

    static void Add(Dictionary<string, int> counts, string key, int delta)
    {
        counts.TryGetValue(key, out int n);
        counts[key] = n + delta;
    }

    static bool HasMaterials(ItemData recipe, Dictionary<string, int> counts)
    {
        var need = new Dictionary<string, int>();
        foreach (string k in recipe.recipe)
            Add(need, k, 1);
        foreach (var kv in need)
            if ((counts.TryGetValue(kv.Key, out int have) ? have : 0) < kv.Value)
                return false;
        return true;
    }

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
                break;
            Craft(r);
        }
        SortOwned();
    }

    // (2026-12-17 사용자) 보유 순서 = 등급 높은 것부터, 같은 등급은 지금 순서 그대로 (안정 정렬)
    void SortOwned()
    {
        var sorted = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderByDescending(owned, i => i.Data != null ? (int)i.Data.grade : -1));
        owned.Clear();
        owned.AddRange(sorted);
    }

    void Craft(ItemData result)
    {
        int at = int.MaxValue; // 결과 자리 = 재료 중 앞 칸
        foreach (string k in result.recipe)
        {
            Item m = owned.Find(i => i.Key == k);
            if (m == null)
                continue;
            at = Mathf.Min(at, owned.IndexOf(m));
            owned.Remove(m);
            m.Unequip();
        }
        Item item = ItemManager.Create(result, slime);
        owned.Insert(Mathf.Clamp(at, 0, owned.Count), item);
        item.OnEquip();
        LastMerged = result;
        SoundManager.Play(SFXType.MinionMerge);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("ItemShop_Merged"), $"<color=#{ColorUtility.ToHtmlStringRGB(ItemManager.GetGradeColor(result.grade))}>{result.Name}</color>"));
    }

    // 칸 번호로 버리기 (뒤 칸이 앞으로 당겨짐)
    public void Discard(int slotIndex)
    {
        Item item = GetOwnedItem(slotIndex);
        if (item == null)
            return;
        owned.RemoveAt(slotIndex);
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
        foreach (Item i in owned)
            s.slots.Add(i.Key);
        return s;
    }

    public void Restore(ItemShopSave s)
    {
        if (s == null)
            return;
        foreach (Item i in owned)
            i.Unequip();
        owned.Clear();
        for (int k = 0; k < s.slots.Count; k++)
        {
            ItemData data = ItemManager.Get(s.slots[k]); // 예전 저장의 빈 칸("")은 건너뜀
            if (data == null)
                continue;
            Item item = ItemManager.Create(data, slime);
            owned.Add(item);
            item.OnEquip();
        }
        SortOwned();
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
    public List<string> slots = new List<string>();       // 보유 순서 (예전 저장의 빈 칸 = "")
    public int totalRefreshCount, discardCount, buyCount;
    public int diceRerolls, adRerolls;                    // (2026-12-16) 이번 전리품에서 쓴 다시 뽑기
}

// 진열·보유가 바뀜 (상점 창 갱신용)
public class ItemShopChangedEvent { }
