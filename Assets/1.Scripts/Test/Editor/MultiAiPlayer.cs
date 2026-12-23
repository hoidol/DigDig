using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-12-20 사용자) 멀티 판을 사람처럼 플레이하는 AI (오프라인 기록 만들기 MultiAiRecordRun 전용, 앱에는 안 들어감)
// - 화면의 버튼·드래그가 부르는 것과 같은 함수만 씀 (카드 놓기 TryPlace, 미니언 끌기 DropOnTile, 경험치 구매, 다시 뽑기, 슬롯 잠금,
//   레벨업·룬·보급품 창 고르기, 용사 스킬) → 게임 규칙은 사람과 같음
// - 사람처럼: 행동 사이 반응 시간, 가끔 멍때림, 실수(최선 대신 아무거나), 성향(Persona)마다 다른 운영 → 기록마다 다른 판·다른 탈락 wave
// - 한 번에 행동 하나 (Tick이 반응 시간마다 하나 고름)
public class MultiAiPlayer
{
    // 판마다 뽑는 성향. skill 0 = 서툰 사람, 1 = 잘하는 사람
    [System.Serializable]
    public class Persona
    {
        public float skill;
        public Vector2 reactionSec;     // 행동 사이 시간 (게임 시간, 최소~최대)
        public float idleChance;        // 행동 대신 멍때림 (몇 초 아무것도 안 함)
        public Vector2 idleSec;
        public float mistakeChance;     // 최선 대신 아무 행동·아무 칸
        public int coinReserve;         // 이만큼은 남겨 둠 (경험치·다시 뽑기 때)
        public float expBuyChance;      // 코인이 남을 때 카드 대신 경험치를 살 확률
        public float rerollChance;      // 쓸 카드가 없을 때 다시 뽑기
        public float fieldMergeChance;  // 필드에 같은 미니언 2기가 있으면 합성
        public float eliteSortChance;   // 강한 미니언을 정예 칸으로 옮김
        public float slotLockChance;    // 합성 카드를 살 코인이 모자라면 잠그고 다음 wave
        public Vector2 skillDelaySec;   // 용사 스킬 에너지가 찬 뒤 쓰기까지
        public string[] favoriteHeroes; // 용사 카드에 있으면 먼저 고름 (HeroData key, 비면 아무거나)

        public static Persona Random(System.Random rng, float? fixedSkill = null)
        {
            float s = fixedSkill ?? (float)rng.NextDouble();
            float J(float a, float b) => Mathf.Lerp(a, b, s) * (0.8f + 0.4f * (float)rng.NextDouble()); // 성향 값 ±20%
            string[] heroes = { "Knight", "Ranger", "Necromancer", "GuardianShield", "FireMage", "Swordmaster", "Gunslinger", "DragonSlayer" };
            return new Persona
            {
                skill = s,
                reactionSec = new Vector2(J(1.2f, 0.4f), J(3.5f, 1.2f)),
                idleChance = J(0.12f, 0.02f),
                idleSec = new Vector2(2f, J(10f, 4f)),
                mistakeChance = J(0.35f, 0.04f),
                coinReserve = rng.Next(0, 3),
                expBuyChance = Mathf.Clamp01(J(0.25f, 0.4f)),
                rerollChance = Mathf.Clamp01(J(0.2f, 0.7f)),
                fieldMergeChance = Mathf.Clamp01(J(0.5f, 1f)),
                eliteSortChance = Mathf.Clamp01(J(0.1f, 0.8f)),
                slotLockChance = Mathf.Clamp01(J(0f, 0.5f)),
                skillDelaySec = new Vector2(J(3f, 0.3f), J(15f, 3f)),
                favoriteHeroes = heroes.OrderBy(_ => rng.Next()).Take(rng.Next(0, 3)).ToArray(),
            };
        }

        public override string ToString() =>
            $"skill {skill:0.00} · 반응 {reactionSec.x:0.0}~{reactionSec.y:0.0}초 · 실수 {mistakeChance:P0} · 경험치 {expBuyChance:P0} · 다시 뽑기 {rerollChance:P0} · 정예 정리 {eliteSortChance:P0} · 좋아하는 용사 {string.Join(",", favoriteHeroes)}";
    }

    public readonly Persona persona;
    readonly System.Random rng;
    float waitUntil;      // 다음 행동 시각 (Time.time)
    float skillReadyAt = -1f;
    RuneData pickedRune;  // 룬 보상에서 고른 룬 (칸 고를 때)
    public int actions;   // 한 행동 수 (로그)
    float spinSeenAt = -1f; // 슬롯이 도는 걸 처음 본 시각 (Time.time)
    const float SPIN_WATCH_SEC = 2f; // 슬롯 연출을 보는 시간 (게임 시간 = 실제 멀티 1.5배속에서 약 1.3초)

    public MultiAiPlayer(Persona persona, int seed)
    {
        this.persona = persona;
        rng = new System.Random(seed);
    }

    float Range(Vector2 r) => Mathf.Lerp(r.x, r.y, (float)rng.NextDouble());
    bool Chance(float p) => rng.NextDouble() < p;
    T Pick<T>(IList<T> list) => list[rng.Next(list.Count)];

    // 매 프레임 (게임 중에만)
    public void Tick()
    {
        Slime slime = Slime.Instance;
        GameManager gm = GameManager.Instance;
        if (slime == null || gm == null || !gm.isPlaying || slime.CurHp <= 0)
            return;
        TickSkill(slime); // 스킬은 다른 행동과 따로 (사람도 위기 때 바로 누름)
        if (Time.time < waitUntil)
            return;
        if (Chance(persona.idleChance))
        {
            waitUntil = Time.time + Range(persona.idleSec);
            return;
        }
        if (Act(slime))
            actions++;
        waitUntil = Time.time + Range(persona.reactionSec);
    }

    // 창이 열려 있으면 창부터 (레벨업 → 룬 → 보급품), 아니면 카드·코인·미니언 정리
    bool Act(Slime slime)
    {
        if (InGame.LevelUpCanvas.IsBusy)
            return ActLevelUp();
        if (RuneRewardSystem.IsOpen)
            return ActRune();
        CoreCanvas supplyCanvas = CoreCanvas.Instance;
        ItemSupply supply = slime.itemSupply;
        if (supplyCanvas != null && supplyCanvas.gameObject.activeSelf)
            return ActSupply(supplyCanvas, supply);
        if (supply != null && supply.HasSupply && ItemSupplySystem.CanOpenWindow())
        {
            ItemSupplySystem.TryOpen(); // 멀티: 닫아 둔 보급품 창을 [보급품] 버튼으로 다시 엶
            return true;
        }
        if (slime.pendingLevelUps > 0 && InGame.LevelUpCanvas.CanOpen)
        {
            InGame.LevelUpCanvas.OpenPending();
            return true;
        }
        MinionOfferSystem offer = MinionOfferSystem.Instance;
        if (offer != null && offer.IsSpinningOrPending)
        {
            // (2026-12-23) 슬롯 연출은 실제 시간으로 돌아 배속(8배)에선 게임 시간 10초 넘게 멈춰 있었음 (기록 판이 W4~15에서 탈락)
            //   → 사람처럼 게임 시간 SPIN_WATCH_SEC만 보고 카드를 눌러 멈춤 (카드를 누르면 FinishAllSpins = 게임과 같음)
            if (spinSeenAt < 0f)
                spinSeenAt = Time.time;
            if (Time.time - spinSeenAt < SPIN_WATCH_SEC)
                return false;
            offer.FinishAllSpins();
        }
        spinSeenAt = -1f;
        return ActField(slime, offer);
    }

    #region 창
    bool ActLevelUp()
    {
        var canvas = InGame.LevelUpCanvas.Instance;
        if (canvas == null)
            return false;
        if (canvas.CurrentStep == InGame.LevelUpCanvas.Step.StatChange)
        {
            canvas.OnClickedStatScreenConfirm();
            return true;
        }
        var heroCards = (canvas.heroSelectCards ?? new HeroSelectCard[0]).Where(c => c != null && c.gameObject.activeInHierarchy && c.Data != null).ToList();
        if (heroCards.Count > 0)
        {
            HeroSelectCard fav = heroCards.FirstOrDefault(c => persona.favoriteHeroes.Any(h => c.Data.key == "Hero" + h));
            (fav != null && !Chance(persona.mistakeChance) ? fav : Pick(heroCards)).OnClickedSelect();
            return true;
        }
        var panels = (canvas.levelUpStatPanels ?? new LevelUpStatPanel[0]).Where(p => p != null && p.gameObject.activeInHierarchy && p.Data != null).ToList();
        if (panels.Count == 0)
            return false;
        // 미니언 강화 카드 = 필드에 많은 종 먼저 (실수면 아무거나), 나머지(용사 강화 등) = 아무거나
        LevelUpStatPanel best = null;
        if (!Chance(persona.mistakeChance))
        {
            var counts = FieldMinions().GroupBy(m => m.key).ToDictionary(g => g.Key, g => g.Sum(m => m.mergeLevel + 1));
            best = panels.Where(p => p.Data.IsMinionEnhance).OrderByDescending(p => counts.TryGetValue(p.Data.minionKey, out int c) ? c : 0).FirstOrDefault();
        }
        (best ?? Pick(panels)).OnClickedSelect();
        return true;
    }

    bool ActRune()
    {
        SelectRuneCanvas canvas = SelectRuneCanvas.Instance;
        MinionFieldController field = MinionFieldController.Instance;
        if (canvas == null || field == null)
            return false;
        if (canvas.step == SelectRuneStep.SelectRune || field.tilePickCallback == null)
        {
            var runes = canvas.shownRunesForTest;
            if (runes == null || runes.Count == 0)
                return false;
            pickedRune = runes[rng.Next(runes.Count)];
            canvas.Selected(pickedRune);
            return true;
        }
        Tile tile = PickRuneTile(pickedRune);
        if (tile == null)
            return false;
        field.tilePickCallback(tile);
        return true;
    }

    // 같은 룬 칸이 있으면 강화, 아니면 강한 미니언 칸 → 슬라임 가까운 칸 (실수면 아무 칸)
    Tile PickRuneTile(RuneData data)
    {
        var tiles = Tiles().ToList();
        TileRune prefab = data != null ? data.runePrefab as TileRune : null;
        if (data != null)
        {
            var same = tiles.Where(t => t.tileRune is TileRune r && r.key == data.key && r.CanUpgrade && !r.IsMaxLevel).ToList();
            if (same.Count > 0 && Chance(0.6f))
                return Pick(same);
        }
        var ok = tiles.Where(t => prefab != null ? prefab.CanPickTile(t) : t.CanAddTileRune).ToList();
        if (ok.Count == 0)
            return null;
        if (Chance(persona.mistakeChance))
            return Pick(ok);
        Tile slimeTile = TileManager.Instance.GetTile(Slime.Instance);
        return ok.OrderByDescending(t => t.tileObject is Minion m ? m.mergeLevel + 2 : 0)
            .ThenBy(t => slimeTile != null ? (t.index - slimeTile.index).sqrMagnitude : 0)
            .First();
    }

    bool ActSupply(CoreCanvas canvas, ItemSupply supply)
    {
        if (supply == null || !supply.HasSupply || supply.Offers.Count == 0)
        {
            canvas.OnClickClose();
            return true;
        }
        int idx = rng.Next(supply.Offers.Count);
        if (!Chance(persona.mistakeChance))
            idx = Enumerable.Range(0, supply.Offers.Count).OrderByDescending(i => (int)supply.Offers[i].item.grade).ThenBy(_ => rng.Next()).First();
        canvas.OnClickBuy(idx);
        return true;
    }
    #endregion

    #region 카드·코인·미니언
    static IEnumerable<Tile> Tiles() =>
        TileManager.Instance.tiles.Where(t => t != null && t.gameObject.activeInHierarchy);

    static IEnumerable<Minion> FieldMinions() =>
        Tiles().Select(t => t.tileObject as Minion).Where(m => m != null && m.gameObject.activeInHierarchy);

    static HashSet<Tile> EliteTiles()
    {
        EliteArea area = EliteArea.Current;
        return area != null ? new HashSet<Tile>(area.GetEliteTiles()) : new HashSet<Tile>();
    }

    static bool CanMerge(Minion a, Minion b) =>
        a != b && Minion.CanMerge(a.key, a.mergeLevel, a.MinionData.growth, b.key, b.mergeLevel, b.MinionData.growth);

    static bool CardMergesWith(MinionOfferSystem.OfferCard card, Minion m) =>
        Minion.CanMerge(card.key, card.mergeLevel, MinionManager.Instance.GetMinionData(card.key).growth, m.key, m.mergeLevel, m.MinionData.growth);

    bool ActField(Slime slime, MinionOfferSystem offer)
    {
        MinionFieldController field = MinionFieldController.Instance;
        if (field == null || offer == null)
            return false;
        HashSet<Tile> elite = EliteTiles();
        List<Minion> minions = FieldMinions().ToList();
        TileManager tm = TileManager.Instance;

        // 1) 필드 합성 (같은 종·레벨 2기 → 정예 칸 쪽으로)
        if (Chance(persona.fieldMergeChance))
        {
            var pairs = (from a in minions from b in minions where CanMerge(a, b) select (a, b)).ToList();
            if (pairs.Count > 0)
            {
                var (src, dst) = Chance(persona.mistakeChance) ? Pick(pairs)
                    : pairs.OrderByDescending(p => elite.Contains(tm.GetTile(p.b)) ? 1 : 0).ThenByDescending(p => p.b.mergeLevel).First();
                field.DropOnTile(src, tm.GetTile(dst));
                return true;
            }
        }

        // 2) 카드: 합성되는 카드 먼저 (정예 칸·높은 레벨 미니언 위), 아니면 빈 칸 (정예 칸 → 슬라임 가까운 칸)
        var hand = offer.hand;
        int coin = slime.diceCoin;
        var playable = new List<(int idx, Tile tile, int score)>();
        bool unaffordableMerge = false;
        for (int i = 0; i < hand.Count; i++)
        {
            MinionOfferSystem.OfferCard card = hand[i];
            if (card == null)
                continue;
            bool afford = coin >= card.Price;
            foreach (Minion m in minions)
            {
                if (!CardMergesWith(card, m))
                    continue;
                if (!afford) { unaffordableMerge = true; continue; }
                Tile t = tm.GetTile(m);
                playable.Add((i, t, 100 + (elite.Contains(t) ? 20 : 0) + m.mergeLevel * 5));
            }
            if (afford && field.CountedMinionCount < field.minionMaxCount)
            {
                Tile empty = PickEmptyTile(elite);
                if (empty != null)
                    playable.Add((i, empty, 50 + (elite.Contains(empty) ? 10 : 0) - card.Price));
            }
        }

        // 경험치: 코인이 남으면 가끔 (최대 레벨 아님)
        bool canBuyExp = !slime.IsMaxLv && coin - GameSetting.BUY_EXP_DICE_COIN_PRICE >= persona.coinReserve;
        // (2026-12-23) wave에 맞는 목표 레벨보다 낮으면 카드보다 경험치 먼저 (사람은 Lv.2 스킬 해방·용사 성장을 서두름)
        //   이전: 카드에 먼저 쓰고 남을 때만 25~40% → 10판 중 5판이 Lv.1에 멈춰 스킬을 한 번도 못 씀
        //   단 필드 미니언이 EXP_FIRST_MIN_MINIONS기 이상일 때만 (wave 1부터 경험치 먼저 → 미니언 1~2기로 W3·4 탈락했음)
        if (canBuyExp && minions.Count >= EXP_FIRST_MIN_MINIONS && slime.lv < TargetLevel() && !Chance(persona.mistakeChance) && slime.TryBuyExp())
            return true;
        if (canBuyExp && (playable.Count == 0 || Chance(persona.expBuyChance)) && Chance(playable.Count == 0 ? 0.7f : 1f))
        {
            if (slime.TryBuyExp())
                return true;
        }

        if (playable.Count > 0)
        {
            var choice = Chance(persona.mistakeChance) ? Pick(playable) : playable.OrderByDescending(p => p.score).First();
            if (offer.TryPlace(choice.idx, choice.tile.transform.position))
                return true;
        }

        // 3) 강한 미니언을 정예 칸으로 (빈 정예 칸으로 옮기거나 약한 정예 칸 미니언과 자리 바꿈)
        if (elite.Count > 0 && Chance(persona.eliteSortChance) && TrySortElite(field, minions, elite))
            return true;

        // 4) 쓸 카드가 없음: 잠그기(합성 카드가 비쌈) / 다시 뽑기
        if (unaffordableMerge && !offer.slotLocked && coin >= MultiGame.MULTI_SLOT_LOCK_DICE_COIN && Chance(persona.slotLockChance))
        {
            offer.OnClickedSlotLock();
            return true;
        }
        if (playable.Count == 0 && !unaffordableMerge && coin - MultiGame.MULTI_REROLL_DICE_COIN >= persona.coinReserve && Chance(persona.rerollChance))
        {
            offer.OnClickedReroll();
            return true;
        }
        return false;
    }

    // 목표 레벨: 최소 Lv.2(1단계 스킬), wave 6마다 +1 정도 (잘하는 성향일수록 빠름). 예: skill 0.5 → W12 Lv.3, W30 Lv.6, W60 Lv.11
    const int EXP_FIRST_MIN_MINIONS = 4;
    int TargetLevel()
    {
        int wave = GameManager.Instance != null ? GameManager.Instance.waveIdx + 1 : 1;
        float pace = 0.7f + 0.6f * persona.skill;
        return Mathf.Clamp(Mathf.RoundToInt(1f + wave / 6f * pace), 2, GameSetting.SLIME_MAX_LEVEL);
    }

    Tile PickEmptyTile(HashSet<Tile> elite)
    {
        var empty = Tiles().Where(t => t.IsEmpty).ToList();
        if (empty.Count == 0)
            return null;
        if (Chance(persona.mistakeChance))
            return Pick(empty);
        Tile slimeTile = TileManager.Instance.GetTile(Slime.Instance);
        return empty.OrderByDescending(t => elite.Contains(t) ? 1 : 0)
            .ThenBy(t => slimeTile != null ? (t.index - slimeTile.index).sqrMagnitude + (float)rng.NextDouble() : 0f)
            .First();
    }

    static bool TrySortElite(MinionFieldController field, List<Minion> minions, HashSet<Tile> elite)
    {
        TileManager tm = TileManager.Instance;
        Minion strongOutside = minions.Where(m => !elite.Contains(tm.GetTile(m))).OrderByDescending(m => m.mergeLevel).FirstOrDefault();
        if (strongOutside == null)
            return false;
        Tile emptyElite = elite.FirstOrDefault(t => t.IsEmpty);
        if (emptyElite != null)
        {
            field.DropOnTile(strongOutside, emptyElite);
            return true;
        }
        Minion weakInside = minions.Where(m => elite.Contains(tm.GetTile(m))).OrderBy(m => m.mergeLevel).FirstOrDefault();
        if (weakInside == null || weakInside.mergeLevel >= strongOutside.mergeLevel || CanMerge(strongOutside, weakInside))
            return false;
        field.DropOnTile(strongOutside, tm.GetTile(weakInside)); // 합성이 안 되는 미니언끼리 = 자리 교체
        return true;
    }
    #endregion

    #region 용사 스킬 (에너지가 차면 성향 시간 뒤, 높은 단계부터, 위치 지정 = 적이 가장 몰린 곳)
    void TickSkill(Slime slime)
    {
        HeroSlimeAbility hero = slime.abilityInventory.Get<HeroSlimeAbility>();
        if (hero == null || hero.UnlockedSkillCount <= 0 || EnemyFieldController.Instance == null || EnemyFieldController.Instance.ActiveEnemyCount == 0)
        {
            skillReadyAt = -1f;
            return;
        }
        int idx = -1;
        for (int i = hero.UnlockedSkillCount - 1; i >= 0 && idx < 0; i--)
            if (hero.Charges >= hero.GetSkillCost(i))
                idx = i;
        if (idx < 0)
        {
            skillReadyAt = -1f;
            return;
        }
        if (skillReadyAt < 0f)
            skillReadyAt = Time.time + Range(persona.skillDelaySec);
        if (Time.time < skillReadyAt)
            return;
        skillReadyAt = -1f;
        if (idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx))
        {
            if (!HeroSlimeAbility.FindDensest(Mathf.Max(1f, hero.GetTargetRadius(idx)), out Vector2 pos))
                return;
            hero.TryUseSkillAt(idx, pos);
            hero.UseAllPendingPicksAt(idx, pos); // 여러 번 누르는 스킬 (레인저 매의 눈)
        }
        else
            hero.TryUseSkill(idx);
    }
    #endregion
}
