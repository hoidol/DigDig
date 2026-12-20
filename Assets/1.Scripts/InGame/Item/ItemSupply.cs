using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 아이템 한 판 상태 (슬라임이 가짐: Slime.itemSupply). 데이터·수치 = ItemManager / ItemData.csv
//   (2026-12-19 사용자) 전리품 → 보급품 (이름 ItemShop → ItemSupply, LootCanvas → CoreCanvas)
//   - 보급품 얻기 = wave 10·20·30·40이 끝나면 1개 (ItemManager.SUPPLY_WAVES, ItemSupplySystem.OnWavesCleared) → 브레이크 시작에 보급품 창 자동 열림
//     (이전: 보급 적 처치 → 상자. 보급 적·상자 없앰. 룬도 같은 방식 = wave 5·15·25·35·45 끝, RuneRewardSystem.RUNE_WAVES)
//   - 보급품 창: 아이템 3개 중 1개 무료 선택 (TryPick). 안 고르고 닫으면 포기 확인 (멀티는 그냥 닫힘, 하단 버튼으로 다시 열기)
//     다시 뽑기 = 보급품 하나마다 보상형 광고 보고 1번(AD_REROLL_PER_SUPPLY), 싱글·멀티 같음 (2026-12-19 사용자, 이전: 멀티 = 다이스 코인)
//       고르면(다음 보급품) 횟수 처음부터. CurrentRerollMode = 지금 버튼이 할 일 (DiceCoin / Ad / None = 버튼 숨김)
//   - 진열 (2026-12-19 사용자): 칸마다 등급 = ItemManager.RollGrade(행운) (일반 50 · 희귀 35 · 영웅 15, OFFER_RARE_CHANCE / OFFER_EPIC_CHANCE)
//     지금 용사에게 안 맞는 아이템·이미 진열된 아이템 제외. 이미 가진 아이템도 다시 나옴 (고르면 한 번 더 쌓임)
//     보급마다 처음 진열 = 판 시드 + 선택 횟수 (이어하기에도 같은 3개)
//   - (2026-12-19 사용자) 칸 수 제한·합성·버리기 없음 = 고른 아이템 능력이 전부 계속 쌓임 (owned = 얻은 순서)
//     보급품 창 "내 보급품" = GetOwnedStacks (종류마다 개수)
//   - (이전) 보유 칸 5개 · 자동 합성(레시피) · 버리기(행운 +2%p) · 레전드 안내 진열 — 2026-12-19 삭제
//   - 보유 아이템 효과: 게임 이벤트(공격·피격·처치·이동·스킬·웨이브 등)를 아래 함수들이 Item 하위 클래스에 전달
//     이벤트 구독은 생성 때, 해제는 Slime.OnDestroy → Dispose
//   - (2026-12-19 사용자) 아이템 → 각인(HeroCore): HeroCoreData.csv가 있으면 진열 = HeroCoreManager.RollOffers(받은 wave)
//     wave 10·20 = A(스킬 1·2) + B(용사·상성) 짝 카드 · 30 = Epic · 40 = Legend. 고른 각인 = owned에 그대로 (4개 따로 적용)
//     pendingWaves = 아직 안 고른 보급품의 wave (앞에서부터 진열). 스킬 수치 = SkillValueMul/Add (HeroSlimeAbility.SkillValue가 읽음)
public class ItemSupply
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
    readonly List<int> pendingWaves = new List<int>(); // (2026-12-19 사용자) 보급품마다 받은 wave (각인 진열·등급)
    readonly bool[] skillWasRunning = new bool[2];     // 스킬 1·2 끝남 감지 (OnSkillEnded)
    int totalRefreshCount;
    int discardCount;
    int buyCount; // 한 판 누적 선택 횟수 (진열 시드)
    int diceRerolls, adRerolls; // (2026-12-16) 이번 보급품에서 쓴 다시 뽑기 (고르면 0)

    float waveStartTime;
    public bool LastRefreshFree { get; private set; }

    public ItemSupply(Slime slime)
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
        : UseHeroCore && !HeroCoreManager.CanReroll ? RerollMode.None // (2026-12-20 사용자) 속성 각인 2~4단계 = 다시 뽑기 없음
        // (2026-12-19 사용자) 싱글·멀티 모두 보상형 광고만 (이전: 멀티 = 다이스 코인 1번). DiceCoin 경로(TryRefresh)는 안 씀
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

    // (2026-12-18 사용자) 고르기·다시 뽑기를 할 수 있는 때: 싱글 = 브레이크타임, 멀티 = 게임 중 (멀티는 wave 중에 보급품 창이 뜸)
    static bool IsBreakTime => ItemSupplySystem.CanUseNow;
    HeroSlimeAbility CurrentHero => slime != null ? slime.abilityInventory?.Get<HeroSlimeAbility>() : null;

    // (2026-12-19 사용자) wave 10·20·30·40 끝 → 보급 +1 (창은 ItemSupplySystem.TryOpen). wave = 각인 진열·등급
    public void AddSupply(int wave = 0)
    {
        pendingSupply++;
        pendingWaves.Add(wave > 0 ? wave : GuessWave(pendingWaves.Count));
        Publish();
    }

    // 지금 진열 중인 보급품의 wave (없으면 0)
    public int CurrentSupplyWave => pendingSupply > 0 && pendingWaves.Count > 0 ? pendingWaves[0] : 0;

    // wave를 모르는 보급(예전 저장) = 지금까지 고른 횟수로 추정
    int GuessWave(int offset)
    {
        int[] w = ItemManager.SUPPLY_WAVES;
        return w[Mathf.Clamp(buyCount + offset, 0, w.Length - 1)];
    }

    static bool UseHeroCore => HeroCoreManager.HasData;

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

    // 다시 뽑기 = 다이스 코인 (도박꾼 아이템: 확률로 무료). 멀티만, 보급품마다 1번 (싱글은 광고 RefreshByAd)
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

    // (2026-12-19 사용자) 진열 = 칸마다 등급 굴림(일반·레어·에픽, ItemManager.GetGradeChances + 행운) → 그 등급에서 랜덤
    //   이미 가진 아이템도 나옴 (고르면 능력이 한 번 더 중첩). 같은 진열 안에서는 중복 없음. 그 등급에 후보가 없으면 다른 등급에서
    void RollLineup()
    {
        offers.Clear();
        HeroSlimeAbility hero = CurrentHero;
        if (UseHeroCore)
        {
            foreach (ItemData card in HeroCoreManager.RollOffers(CurrentSupplyWave, hero, ItemManager.OFFER_COUNT))
                offers.Add(new Offer { item = card });
            Publish();
            return;
        }
        while (offers.Count < ItemManager.OFFER_COUNT)
        {
            ItemGrade grade = ItemManager.RollGrade(LuckBonus);
            ItemData pick = PickFrom(ItemsOf(grade), hero) ?? PickFrom(ItemManager.All, hero);
            if (pick == null)
                break;
            offers.Add(new Offer { item = pick });
        }
        Publish();
    }

    bool CanOffer(ItemData data, HeroSlimeAbility hero) =>
        data != null && data.CanAppearFor(hero) && !IsOffered(data.key);

    static IEnumerable<ItemData> ItemsOf(ItemGrade grade)
    {
        foreach (ItemData data in ItemManager.All)
            if (data != null && data.grade == grade)
                yield return data;
    }

    // 후보 중 진열 가능한 것(용사 조건·중복 진열 제외)에서 랜덤, 없으면 null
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

    // (2026-12-19 사용자) 보급품 창 [닫기] → 포기 확인 [예] → 남은 보급품 전부 포기
    public void GiveUpSupply()
    {
        if (pendingSupply <= 0)
            return;
        pendingSupply = 0;
        pendingWaves.Clear();
        diceRerolls = adRerolls = 0;
        offers.Clear();
        Publish();
    }

    // 보급품 3개 중 하나 고르기 (무료). (2026-12-19 사용자) 칸·합성 없음 = 고른 아이템 능력이 계속 쌓임 (같은 아이템이면 한 번 더)
    public PickResult TryPick(int offerIndex)
    {
        if (!IsBreakTime)
            return PickResult.NotBreakTime;
        if (pendingSupply <= 0 || offerIndex < 0 || offerIndex >= offers.Count)
            return PickResult.NoSupply;
        ItemData picked = offers[offerIndex].item;

        pendingSupply--;
        if (pendingWaves.Count > 0)
            pendingWaves.RemoveAt(0);
        buyCount++;
        diceRerolls = adRerolls = 0; // 다음 보급품 = 다시 뽑기 처음부터
        Item item = CreateItem(picked);
        owned.Add(item);
        item.OnEquip();
        offers.Clear();
        EnsureLineup(); // 보급품이 더 남았으면 다음 3개 (Publish 포함)
        Publish();
        return PickResult.Ok;
    }

    // (2026-12-19 사용자) 보유 아이템을 종류별로 묶음 (얻은 순서, 같은 아이템은 개수) → 보급품 창 "내 보급품" 칸
    public List<(ItemData data, int count)> GetOwnedStacks()
    {
        var list = new List<(ItemData data, int count)>();
        foreach (Item i in owned)
        {
            if (i.Data == null)
                continue;
            int at = list.FindIndex(x => x.data == i.Data);
            if (at >= 0)
                list[at] = (list[at].data, list[at].count + 1);
            else
                list.Add((i.Data, 1));
        }
        return list;
    }

    void Publish() => GameEventBus.Publish(new ItemSupplyChangedEvent());

    // ---- 테스트용 (HeroCorePlayTest): 보급품 창 없이 바로 넣기 · 전부 빼기
    public Item AddForTest(ItemData data)
    {
        Item item = CreateItem(data);
        owned.Add(item);
        item.OnEquip();
        Publish();
        return item;
    }

    public void ClearForTest()
    {
        foreach (Item i in owned)
            i.Unequip();
        owned.Clear();
        offers.Clear();
        pendingSupply = 0;
        pendingWaves.Clear();
        diceRerolls = adRerolls = 0;
        Publish();
    }

    // 각인 카드면 HeroCoreManager, 아니면 아이템
    Item CreateItem(ItemData data) => data is HeroCoreCardData card ? HeroCoreManager.Create(card, slime) : ItemManager.Create(data, slime);
    static ItemData FindData(string key) => HeroCoreManager.IsHeroCoreKey(key) ? HeroCoreManager.Get(key) : ItemManager.Get(key);

    // (2026-12-19 사용자) "내 각인" 4칸: 그 wave에 받은 각인 (없으면 null)
    public Item GetHeroCoreOfWave(int wave)
    {
        foreach (Item i in owned)
            if (i.Data is HeroCoreCardData c && c.wave == wave)
                return i;
        return null;
    }

    // ---- (2026-12-15 사용자) 판 이어하기: 저장 · 복구 (산 것처럼 골드를 쓰지 않고 칸에 그대로 넣음)
    public ItemSupplySave Capture()
    {
        var s = new ItemSupplySave
        {
            lineupSeed = lineupSeed,
            pendingSupply = pendingSupply,
            totalRefreshCount = totalRefreshCount,
            discardCount = discardCount,
            buyCount = buyCount,
            diceRerolls = diceRerolls,
            adRerolls = adRerolls,
            pendingWaves = new List<int>(pendingWaves),
        };
        foreach (Offer o in offers)
            s.offers.Add(o.item != null ? o.item.key : "");
        foreach (Item i in owned)
            s.slots.Add(i.Key);
        return s;
    }

    public void Restore(ItemSupplySave s)
    {
        if (s == null)
            return;
        foreach (Item i in owned)
            i.Unequip();
        owned.Clear();
        for (int k = 0; k < s.slots.Count; k++)
        {
            ItemData data = FindData(s.slots[k]); // 예전 저장의 빈 칸("")은 건너뜀
            if (data == null)
                continue;
            Item item = CreateItem(data);
            owned.Add(item);
            item.OnEquip();
        }
        offers.Clear();
        pendingSupply = s.pendingSupply;
        buyCount = s.buyCount;
        pendingWaves.Clear();
        for (int k = 0; k < pendingSupply; k++)
            pendingWaves.Add(s.pendingWaves != null && k < s.pendingWaves.Count && s.pendingWaves[k] > 0 ? s.pendingWaves[k] : GuessWave(k));
        if (pendingSupply > 0)
            foreach (string key in s.offers)
            {
                ItemData data = FindData(key);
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
    // (2026-12-19 사용자) 각인 A: 스킬 1·2 수치 (kind = HeroData.csv SkillNValueKinds 종류: 피해·지속·범위…)
    public float SkillValueMul(string kind) => Product(i => i.SkillValueMul(kind));
    public float SkillValueAdd(string kind) => Sum(i => i.SkillValueAdd(kind));
    public bool FreeSkillCast
    {
        get
        {
            for (int i = 0; i < owned.Count; i++)
                if (owned[i].FreeSkillCast)
                    return true;
            return false;
        }
    }
    public int SwingBonusHits => (int)Sum(i => i.SwingBonusHits);
    public int OrbitBonusCount => (int)Sum(i => i.OrbitBonusCount);
    public float OrbitSpeedMul => Product(i => i.OrbitSpeedMul);
    public int ExtraEnemyCountValue => (int)Sum(i => i.ExtraEnemyCount);

    // BattleWave 소환 수에 더함 (저주받은 인형)
    public static int ExtraEnemyCount => Slime.Instance != null ? Slime.Instance.itemSupply.ExtraEnemyCountValue : 0;

    // Slime.Update에서
    public void Tick(float dt)
    {
        for (int i = 0; i < owned.Count; i++)
        {
            owned[i].TickBuffs(dt);
            owned[i].Tick(dt);
        }
        CheckSkillEnded();
    }

    // (2026-12-19 사용자) 스킬 1·2가 켜져 있다가 꺼지면 OnSkillEnded (각인 "마무리")
    void CheckSkillEnded()
    {
        HeroSlimeAbility hero = owned.Count > 0 ? CurrentHero : null;
        for (int k = 0; k < skillWasRunning.Length; k++)
        {
            bool running = hero != null && hero.IsSkillRunning(k);
            if (skillWasRunning[k] && !running && hero != null)
                for (int i = 0; i < owned.Count; i++)
                    owned[i].OnSkillEnded(k);
            skillWasRunning[k] = running;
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
        {
            owned[i].OnSkillUsed(e.skill);
            owned[i].OnSkillUsedAt(e);
        }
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
        List<Item> list = Slime.Instance.itemSupply.owned;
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
        List<Item> list = Slime.Instance.itemSupply.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].OnEnemyKilled(enemy, enemy.LastAttacker);
    }

    // Enemy.ReachPathEnd에서 (적이 경로 끝 도착)
    public static void NotifyEnemyLeaked(Enemy enemy)
    {
        if (enemy == null || Slime.Instance == null)
            return;
        List<Item> list = Slime.Instance.itemSupply.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].OnEnemyLeaked(enemy);
    }

    // Enemy.TakeDamage에서 (직접 공격만, 지속 피해 제외)
    public static void NotifyAllyHit(Enemy enemy, DamageData damage)
    {
        if (enemy == null || damage is not AllyUnitDamageData ally || Slime.Instance == null)
            return;
        List<Item> list = Slime.Instance.itemSupply.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].OnAllyHit(enemy, ally);
    }

    // Enemy.TakeDamage: 피해 계산 직전. 슬라임·정예 칸 미니언의 직접 공격이면 아이템이 피해 배율·치명타를 바꿈 → 반환값을 피해 배율에 곱함
    //   치명타 확률·배율 변경은 이 적중에만 (RestoreHit에서 되돌림). 아이템이 없거나 대상 공격이 아니면 null
    public static ItemHitContext BeforeHit(Enemy enemy, DamageData damage, float typeMultiplier)
    {
        if (enemy == null || damage is not AllyUnitDamageData ad || Slime.Instance == null)
            return null;
        List<Item> list = Slime.Instance.itemSupply.owned;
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
        List<Item> list = Slime.Instance.itemSupply.owned;
        for (int i = 0; i < list.Count; i++)
            list[i].AfterHit(hit);
    }
}

// (2026-12-15 사용자) 판 이어하기 저장 내용 (브레이크 시작 시점): 보급 · 진열 · 보유 칸 · 한 판 누적 횟수
[System.Serializable]
public class ItemSupplySave
{
    public int lineupSeed;
    public int pendingSupply;                             // (2026-12-16) 아직 고르지 않은 보급 수
    public List<string> offers = new List<string>();      // 보급 진열 아이템 key (이미 뽑았으면)
    public List<string> slots = new List<string>();       // 보유 순서 (예전 저장의 빈 칸 = "")
    public int totalRefreshCount, discardCount, buyCount;
    public int diceRerolls, adRerolls;                    // (2026-12-16) 이번 보급품에서 쓴 다시 뽑기
    public List<int> pendingWaves = new List<int>();      // (2026-12-19 사용자) 아직 안 고른 보급품의 wave (각인)
}

// 진열·보유가 바뀜 (상점 창 갱신용)
public class ItemSupplyChangedEvent { }
