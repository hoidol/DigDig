using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-27) 판 상태 저장·복구 (브레이크타임 시작 = 그 wave를 준비하기 전, 레벨업·카드 사용 전)
// 쓰는 곳: 기기 테스트 패널 웨이브 전환(WaveSnapshotSystem). (2026-11-27 로컬 판 이어하기는 삭제)
// 저장: 슬라임(칸·레벨·경험치·체력·주사위 코인·성장 능력(용사·정예 칸·스킬 해방·에너지·강화 카드)) · 미니언(칸·종·머지 레벨·진화 갈래·타겟/회전/버프 범위)
//   · 룬(칸·종·레벨) · 막힌 칸 · 미니언 강화 카드 레벨 · 필드 최대 미니언 수
// 복구하면 그 wave 브레이크타임으로 가서 저장한 카드·주사위 코인·골드로 맞춤 (2026-12-15 이전: 카드는 새로 받음)
// 저장 안 함: 성장 룬 누적 공격력 · 미션 진행 · 피해 집계 · 받지 않은 룬 보상 · 박격포 깃발 위치
// JsonUtility로 파일 저장 가능 (능력 = AbilityData key, nullable 대신 has 플래그)
// (2026-12-15 사용자) 싱글 판 이어하기(SingleGameSave)에도 씀 → 추가 저장: 골드 · 받은 카드(오퍼) 그대로 · 무료 다시 뽑기 · 다시 뽑기 남은 횟수
//   · 상점(진열 3개·보유 칸·누적 횟수) · 스테이지·난이도 · 방어 타입 순서. 소비(골드·주사위 코인·카드·아이템)는 모두 브레이크 시작 시점으로
//   여전히 저장 안 함: 결과 화면 통계(플레이 시간·처치 수·피해 집계) · 아이템 안의 다음 wave 대기 효과(거인 처치 → 다음 wave 공격력 등)
[System.Serializable]
public class GameSnapshot
{
    [System.Serializable]
    public class AbilitySnap
    {
        public string dataKey;
        public int level;
        public List<Vector2Int> heroOffsets = new List<Vector2Int>(); // 용사 정예 칸
        public int unlockedSkills;                                    // 용사 스킬 해방 수
        public int charges;                                           // 용사 에너지
        public List<Vector2Int> expandOffsets = new List<Vector2Int>(); // 정예 칸 추가 카드 (레벨마다 칸 하나)
    }

    [System.Serializable]
    public class MinionSnap
    {
        public Vector2Int tile;
        public string key;
        public int mergeLevel;
        public bool evolved;
        public string evolutionKey;
        public FindTargetType findTarget;
        public bool hasRotation;
        public RotationDirection rotation;
        public bool hasBuffShape;
        public BuffRangeShape buffShape;
    }

    [System.Serializable]
    public class RuneSnap
    {
        public Vector2Int tile;
        public string key;
        public int level;
    }

    [System.Serializable]
    public class EnhanceSnap
    {
        public string key;
        public StatType stat;
        public int lv;
    }

    [System.Serializable]
    public class CardSnap
    {
        public bool used;   // 사용한 칸 (자리 유지)
        public string key;
        public int mergeLevel;
        public int discount;
    }

    public const int VERSION = 1;
    public int version = VERSION;
    public long savedAtUtcTicks;
    public int stageOrder;
    public DifficultyType difficulty;
    public List<DefenceType> defenceOrder = new List<DefenceType>();
    public int coin;
    public bool hasHand;
    public List<CardSnap> hand = new List<CardSnap>();
    public int freeRerolls;
    public int breakOfferFree, breakOfferAd, enhanceFree, enhanceAd;
    public bool hasShop;
    public ItemSupplySave shop;

    public int nextWaveIdx;
    public bool hasSlimeTile;
    public Vector2Int slimeTile;
    public int lv, exp, diceCoin, minionMaxCount;
    public float curHp;
    public List<AbilitySnap> abilities = new List<AbilitySnap>();
    public List<MinionSnap> minions = new List<MinionSnap>();
    public List<RuneSnap> runes = new List<RuneSnap>();
    public List<Vector2Int> blocked = new List<Vector2Int>();
    public List<EnhanceSnap> enhances = new List<EnhanceSnap>();
    // (2026-12-28 사용자) [마계로 가는 길] 열쇠 수·진입 여부
    public int demonKeys;
    public bool demonEntered;

    #region 저장
    public static GameSnapshot Capture(int nextWaveIdx)
    {
        Slime slime = Slime.Instance;
        TileManager tm = TileManager.Instance;
        if (slime == null || tm == null)
            return null;
        var s = new GameSnapshot
        {
            nextWaveIdx = nextWaveIdx,
            savedAtUtcTicks = System.DateTime.UtcNow.Ticks,
            stageOrder = UserDataManager.stageOrder,
            difficulty = UserDataManager.difficultyType,
            coin = slime.coin,
            breakOfferFree = RerollCounter.BreakOffer.FreeLeft,
            breakOfferAd = RerollCounter.BreakOffer.AdLeft,
            enhanceFree = RerollCounter.MinionEnhance.FreeLeft,
            enhanceAd = RerollCounter.MinionEnhance.AdLeft,
            lv = slime.lv,
            exp = slime.exp,
            diceCoin = slime.diceCoin,
            curHp = slime.health != null ? slime.health.curHp : 0f,
            minionMaxCount = MinionFieldController.Instance != null ? MinionFieldController.Instance.minionMaxCount : 0,
        };
        Tile slimeTile = tm.GetTile(slime);
        if (slimeTile != null)
        {
            s.hasSlimeTile = true;
            s.slimeTile = slimeTile.index;
        }

        foreach (SlimeAbility a in slime.abilityInventory.Abilities)
        {
            if (a == null || a.data == null || string.IsNullOrEmpty(a.data.key))
                continue;
            var snap = new AbilitySnap { dataKey = a.data.key, level = a.level };
            if (a is HeroSlimeAbility hero)
            {
                if (hero.eliteOffsets != null)
                    snap.heroOffsets = new List<Vector2Int>(hero.eliteOffsets);
                snap.unlockedSkills = hero.UnlockedSkillCount;
                snap.charges = hero.Charges;
            }
            if (a is EliteAreaExpandSlimeAbility expand)
                snap.expandOffsets = new List<Vector2Int>(expand.Offsets);
            s.abilities.Add(snap);
        }

        foreach (Tile t in tm.tiles)
        {
            if (t == null)
                continue;
            if (t.isBlocked)
                s.blocked.Add(t.index);
            if (t.tileObject is Minion m)
            {
                var ms = new MinionSnap
                {
                    tile = t.index,
                    key = m.key,
                    mergeLevel = m.mergeLevel,
                    evolved = m.isEvolved,
                    evolutionKey = m.evolution != null ? m.evolution.key : null,
                    findTarget = m.findTargetType,
                };
                if (m is IRotationDirectionUnit r)
                {
                    ms.hasRotation = true;
                    ms.rotation = r.RotationDirection;
                }
                if (m is IBuffRangeUnit b)
                {
                    ms.hasBuffShape = true;
                    ms.buffShape = b.BuffRangeShape;
                }
                s.minions.Add(ms);
            }
            if (t.tileRune is TileRune rune)
                s.runes.Add(new RuneSnap { tile = t.index, key = rune.key, level = rune.upgradeLevel });
        }
        foreach (var e in MinionEnhanceSystem.GetAllLevels())
            s.enhances.Add(new EnhanceSnap { key = e.key, stat = e.stat, lv = e.lv });

        if (GameManager.Instance != null && GameManager.Instance.defenceOrder != null)
            s.defenceOrder.AddRange(GameManager.Instance.defenceOrder);
        MinionOfferSystem offer = MinionOfferSystem.Instance;
        if (offer != null)
        {
            s.hasHand = true;
            s.freeRerolls = offer.freeRerolls;
            foreach (MinionOfferSystem.OfferCard c in offer.hand)
                s.hand.Add(c == null ? new CardSnap { used = true } : new CardSnap { key = c.key, mergeLevel = c.mergeLevel, discount = c.discount });
        }
        if (slime.itemSupply != null)
        {
            s.hasShop = true;
            s.shop = slime.itemSupply.Capture();
        }
        s.demonKeys = DemonRoad.Keys;
        s.demonEntered = DemonRoad.Entered;
        return s;
    }
    #endregion

    #region 복구
    public static bool IsRestoring { get; private set; }

    // 저장한 그 wave 브레이크타임으로 되돌림 (게임이 시작된 상태여야 함)
    public bool Apply()
    {
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        TileManager tm = TileManager.Instance;
        if (gm == null || slime == null || tm == null)
            return false;

        IsRestoring = true;
        try
        {
            CloseOpenWindows(slime);

            // 1) 판 비우기
            GameTestUtil.ClearFieldMinions();
            foreach (TileRune r in slime.runeInventory.curRunes.OfType<TileRune>().ToList())
                slime.RemoveRune(r);
            foreach (Tile t in tm.tiles)
            {
                if (t == null)
                    continue;
                bool block = blocked.Contains(t.index);
                if (block && !t.isBlocked && t.IsEmpty)
                    t.Block();
                else if (!block && t.isBlocked)
                    t.Unblock();
            }

            // (2026-12-28) [마계로 가는 길] 마지막 wave(50)가 브레이크타임 이동보다 먼저 정해져야 함
            DemonRoad.Restore(demonKeys, demonEntered);

            // 2) 슬라임 칸
            if (hasSlimeTile)
            {
                Tile kt = tm.GetTile(slimeTile);
                Tile cur = tm.GetTile(slime);
                if (kt != null && kt != cur && kt.IsEmpty)
                {
                    tm.RemoveTileObject(slime);
                    kt.SetTileObject(slime);
                }
            }

            // 3) 슬라임 레벨·성장 능력 (용사가 레벨을 보므로 레벨 먼저)
            SlimeAbilityInventory inv = slime.abilityInventory;
            foreach (SlimeAbility a in inv.Abilities.ToList())
                inv.Remove(a.data);
            slime.lv = lv;
            slime.exp = exp;
            slime.pendingLevelUps = 0;
            foreach (AbilitySnap a in abilities)
                RestoreAbility(inv, a);
            inv.Get<HeroSlimeAbility>()?.RefreshHeroLevel();

            // 4) 미니언 강화 카드 → 미니언 (UpdateMinion이 강화 레벨을 읽음)
            MinionEnhanceSystem.RestoreLevels(enhances.Select(e => (e.key, e.stat, e.lv)));
            foreach (MinionSnap m in minions)
                RestoreMinion(tm, m);

            // 5) 룬
            foreach (RuneSnap r in runes)
            {
                Tile t = tm.GetTile(r.tile);
                if (t == null || t.tileRune != null)
                    continue;
                slime.AddRune(r.key, t).Forget();
                if (t.tileRune is TileRune installed)
                    while (installed.upgradeLevel < r.level && installed.ForceUpgrade()) { }
            }

            // 6) 그 wave 브레이크타임으로 이동 → 카드·주사위 코인 새로 지급 후 저장한 코인으로 맞춤
            slime.bonusDiceCoinNextBreak = 0;
            slime.pendingRuneRewards = 0;
            if (defenceOrder != null && defenceOrder.Count > 0)
                gm.defenceOrder = defenceOrder.ToArray(); // 다음 wave 준비(PrepareForWave) 전에
            MinionOfferSystem.Instance?.ResetDealForTest();
            gm.GoToBreakTimeForTest(nextWaveIdx);
            slime.AddDiceCoin(diceCoin - slime.diceCoin);
            slime.AddCoin(coin - slime.coin);

            // 7) (2026-12-15) 받은 카드 그대로 · 다시 뽑기 횟수 · 상점
            MinionOfferSystem offer = MinionOfferSystem.Instance;
            if (hasHand && offer != null)
            {
                offer.RestoreHand(hand.Select(c => c.used ? null : new MinionOfferSystem.OfferCard(c.key, c.mergeLevel, c.discount)).ToList());
                offer.freeRerolls = freeRerolls;
                RerollCounter.BreakOffer.Restore(breakOfferFree, breakOfferAd);
                RerollCounter.MinionEnhance.Restore(enhanceFree, enhanceAd);
            }
            if (hasShop && slime.itemSupply != null)
            {
                slime.itemSupply.Restore(shop);
                ItemSupplySystem.TryOpen(); // (2026-12-16) 고르지 않은 보급이 있으면 창 열기
            }
            if (MinionFieldController.Instance != null)
                MinionFieldController.Instance.minionMaxCount = minionMaxCount;
            if (slime.health != null)
                slime.health.curHp = Mathf.Min(curHp, slime.MaxHp);
            slime.UpdateCharacter();
            if (demonEntered)
            {
                if (DemonRoadController.Instance != null)
                    DemonRoadController.Instance.RestoreEntered();
                else
                    Debug.LogWarning("[GameSnapshot] DemonRoadController 없음 → 마계 맵 복구 못 함");
            }
            GameEventBus.Publish(new ExpChangedEvent(slime.exp, slime.MaxExp, slime.lv));
            SlimeManageCanvas.Instance?.UpdateCanvas();
        }
        finally
        {
            IsRestoring = false;
        }
        return true;
    }

    // 능력 key → AbilityData (용사·용사 강화 카드, 그 밖은 Resources/SlimeGrowth 아래 전부)
    public static AbilityData FindAbilityData(string key)
    {
        if (string.IsNullOrEmpty(key))
            return null;
        SlimeGrowthSetting setting = SlimeGrowthSetting.Instance;
        if (setting != null)
        {
            foreach (AbilityData[] list in new[] { setting.heroAbilities, setting.heroBoostAbilities })
                if (list != null)
                    foreach (AbilityData d in list)
                        if (d != null && d.key == key)
                            return d;
        }
        return Resources.LoadAll<AbilityData>("SlimeGrowth").FirstOrDefault(d => d != null && d.key == key);
    }

    static void RestoreAbility(SlimeAbilityInventory inv, AbilitySnap a)
    {
        AbilityData data = FindAbilityData(a.dataKey);
        if (data == null || data.prefab == null)
        {
            Debug.LogWarning($"[GameSnapshot] 능력 '{a.dataKey}'을(를) 찾지 못해 건너뜀");
            return;
        }
        if (a.expandOffsets != null && a.expandOffsets.Count > 0)
        {
            // 정예 칸 추가: 레벨마다 칸 하나 (추가 전에 extraOffset 지정)
            for (int i = 0; i < a.expandOffsets.Count; i++)
            {
                Vector2Int off = a.expandOffsets[i];
                if (i == 0)
                    inv.Add(data, ab => { if (ab is EliteAreaExpandSlimeAbility e) e.extraOffset = off; });
                else
                {
                    if (inv.Get(data) is EliteAreaExpandSlimeAbility e)
                        e.extraOffset = off;
                    inv.Add(data);
                }
            }
            return;
        }
        inv.Add(data, ab =>
        {
            if (ab is HeroSlimeAbility h && a.heroOffsets != null && a.heroOffsets.Count > 0)
                h.eliteOffsets = a.heroOffsets.ToArray();
        });
        for (int lv = 1; lv < a.level; lv++)
            inv.Add(data);
        if (inv.Get(data) is HeroSlimeAbility hero)
        {
            for (int i = 0; i < a.unlockedSkills; i++)
                hero.UnlockNextSkill();
            hero.SetChargesForTest(a.charges);
        }
    }

    static void RestoreMinion(TileManager tm, MinionSnap m)
    {
        Tile t = tm.GetTile(m.tile);
        if (t == null || !t.IsEmpty || MinionManager.Instance == null || !MinionManager.Instance.minionDataDic.ContainsKey(m.key))
            return;
        Minion minion = Slime.Instance.AddMinion(m.key, m.mergeLevel);
        t.SetTileObject(minion);
        if (m.evolved && minion.CanEvolve)
        {
            var branches = minion.minionData.GetEvolutions();
            MinionEvolutionData branch = branches.FirstOrDefault(b => b != null && b.key == m.evolutionKey);
            minion.Evolve(branch != null ? branch : (branches.Count > 0 ? branches[0] : null));
        }
        minion.SetFindTargetType(m.findTarget);
        if (m.hasRotation && minion is IRotationDirectionUnit r)
            r.SetRotationDirection(m.rotation);
        if (m.hasBuffShape && minion is IBuffRangeUnit b)
            b.SetBuffRangeShape(m.buffShape);
    }

    // 열려 있는 레벨업·룬 선택 창 닫기 (밀린 레벨업은 버림)
    static void CloseOpenWindows(Slime slime)
    {
        slime.pendingLevelUps = 0;
        if (InGame.LevelUpCanvas.Instance != null && InGame.LevelUpCanvas.Instance.gameObject.activeSelf)
            InGame.LevelUpCanvas.Instance.gameObject.SetActive(false);
        if (SelectRuneCanvas.Instance != null && SelectRuneCanvas.Instance.gameObject.activeSelf)
            SelectRuneCanvas.Instance.gameObject.SetActive(false);
    }
    #endregion
}
