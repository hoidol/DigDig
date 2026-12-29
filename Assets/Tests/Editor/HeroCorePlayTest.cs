using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-19 사용자) 각인(보급품) 자동 테스트
//   1. 데이터·진열·저장: HeroCoreData.csv 전부 효과 클래스 있음 · 용사마다 SUPPLY_WAVES 카드 (2026-12-29 속성 3장 → 각성 2장) · 저장 key 되살리기 · 보급품 고르기 흐름 · 이어하기
//      A(스킬 1·2 강화)는 실제로 스킬 수치가 바뀌는지 (HeroSlimeAbility.SkillValue)
//   2. 싸움: 용사마다 나올 수 있는 각인을 전부 장착 → 스킬 1·2·3 + 싸움 + 스킬로 처치 → 에러 없음, 각인마다 발동 횟수(Item.ProcCount)
//      결과 표 = TestResults/HeroCoreReport.txt (발동 안 된 각인 확인용)
public class HeroCorePlayTest : InGamePlayTestBase
{
    const float FIGHT_TIME = 3f;
    static readonly int[] WAVES = ItemManager.SUPPLY_WAVES;

    static string ReportPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "TestResults", "HeroCoreReport.txt");

    [UnityTest]
    public IEnumerator HeroCore_DataOffersSave()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        Slime slime = Slime.Instance;
        ItemSupply supply = slime.itemSupply;

        Assert.IsTrue(HeroCoreManager.HasData, "HeroCoreData 에셋 없음");
        foreach (HeroCoreData d in HeroCoreManager.All)
            if (!HeroCoreManager.HasClass(d.className))
                errors.Add($"[{d.key}] 효과 클래스 없음: {d.className}");

        foreach (AbilityData data in Heroes())
        {
            current = data.key;
            HeroSlimeAbility hero = HeroDamageBenchmark.EquipHero(data, GameSetting.SLIME_MAX_LEVEL, false);
            Assert.IsNotNull(hero, current);
            yield return WaitFrames(1);

            // 진열 · key 되살리기 · 효과 만들기
            // (2026-12-29) 지금 기획 = 속성 각인 2단계 (SUPPLY_WAVES 10·40, A+B 짝·Epic·Legend 없앰):
            //   1단계 = 속성(Element) 3장 중 1 · 2단계 = 가진 속성의 각성(Awaken) 2장 중 1. 단계는 wave가 아니라 가진 각인으로 정해짐 → 첫 카드를 장착하며 다음 단계 확인
            supply.ClearForTest();
            foreach (int w in WAVES)
            {
                ElementHeroCores.State st = ElementHeroCores.Of(supply.Owned);
                int stage = st.NextStage;
                int expectCount = stage == 1 ? ItemManager.OFFER_COUNT : Mathf.Min(ItemManager.OFFER_COUNT, 2);
                HeroCoreSlot expect = stage == 1 ? HeroCoreSlot.Element : HeroCoreSlot.Awaken;
                List<ItemData> cards = HeroCoreManager.RollOffers(w, hero, ItemManager.OFFER_COUNT);
                if (cards.Count != expectCount)
                    errors.Add($"[{current}] wave {w} ({stage}단계) 카드 {cards.Count}장 (기대 {expectCount})");
                if (cards.Select(c => c.key).Distinct().Count() != cards.Count)
                    errors.Add($"[{current}] wave {w} 같은 카드가 겹침: {string.Join(", ", cards.Select(c => c.key))}");
                foreach (ItemData c in cards)
                {
                    var card = c as HeroCoreCardData;
                    if (card == null) { errors.Add($"[{current}] wave {w} 각인 카드 아님: {c.key}"); continue; }
                    if (card.wave != w || card.grade != HeroCoreManager.GradeOf(w))
                        errors.Add($"[{current}] {c.key} wave·등급 틀림 ({card.wave}, {card.grade})");
                    if (card.IsPair)
                        errors.Add($"[{current}] {c.key} 짝 카드가 나옴 (wave {w})");
                    if (card.main == null || card.main.slot != expect || !ElementHeroCores.FormOk(card.main, hero)
                        || (stage == 2 && card.main.element != st.Element))
                        errors.Add($"[{current}] {c.key} 슬롯·속성 틀림 ({stage}단계, 가진 속성 '{st.Element}')");
                    ItemData back = HeroCoreManager.Get(c.key);
                    if (back == null || back.key != c.key)
                        errors.Add($"[{current}] 저장 key 되살리기 실패: {c.key}");
                    if (string.IsNullOrEmpty(c.Name) || string.IsNullOrEmpty(c.Description) || c.Description.Contains("{"))
                        errors.Add($"[{current}] {c.key} 이름·설명 비었거나 {{}} 남음: '{c.Name}' / '{c.Description}'");
                    Item item = HeroCoreManager.Create(card, slime);
                    if (item is not ComboItem combo || combo.Parts.Count != 1 || combo.Parts.Any(p => p.GetType() == typeof(Item)))
                        errors.Add($"[{current}] {c.key} 효과 만들기 실패");
                }
                if (cards.Count > 0)
                    supply.AddForTest(cards[0]);
            }
            supply.ClearForTest();

            // A: 스킬 수치가 실제로 바뀌는지
            foreach (HeroCoreData a in HeroCoreManager.All.Where(d => d.slot == HeroCoreSlot.A))
            {
                if (!WAVES.Any(w => w < 30 && HeroCoreManager.CanOffer(a, hero, w)))
                    continue;
                CheckLever(slime, supply, hero, a);
            }
        }
        supply.ClearForTest();

        // 보급품 흐름: (2026-12-29) wave 10 → 속성 3장, 40 → 그 속성 각성 2장 · 고르기 · 이어하기 (이전: 10 짝 · 30 Epic · 40 Legend)
        current = "보급품 흐름";
        yield return EnsureBreakTime();
        HeroSlimeAbility h = HeroDamageBenchmark.EquipHero(Heroes().First(), GameSetting.SLIME_MAX_LEVEL, false);
        yield return WaitFrames(1);
        foreach (int w in WAVES)
        {
            supply.AddSupply(w);
            supply.EnsureLineup();
            int expectCount = ElementHeroCores.Of(supply.Owned).NextStage == 1 ? ItemManager.OFFER_COUNT : Mathf.Min(ItemManager.OFFER_COUNT, 2);
            if (supply.CurrentSupplyWave != w)
                errors.Add($"[{current}] 진열 wave {supply.CurrentSupplyWave} (기대 {w})");
            if (supply.Offers.Count != expectCount || supply.Offers.Any(o => o.item is not HeroCoreCardData c || c.wave != w))
                errors.Add($"[{current}] wave {w} 진열 틀림: {string.Join(", ", supply.Offers.Select(o => o.item?.key))}");
            ItemSupply.PickResult r = supply.TryPick(0);
            if (r != ItemSupply.PickResult.Ok)
                errors.Add($"[{current}] wave {w} 고르기 실패: {r} (break {GameManager.Instance.isBreakTime})");
            else if (supply.GetHeroCoreOfWave(w) == null)
                errors.Add($"[{current}] wave {w} 고른 각인이 4칸에 없음");
        }
        ItemSupplySave save = supply.Capture();
        var keys = supply.Owned.Select(i => i.Key).ToList();
        supply.ClearForTest();
        supply.Restore(save);
        if (!supply.Owned.Select(i => i.Key).SequenceEqual(keys))
            errors.Add($"[{current}] 이어하기 후 보유가 다름: {string.Join(",", keys)} → {string.Join(",", supply.Owned.Select(i => i.Key))}");
        foreach (int w in WAVES)
            if (supply.GetHeroCoreOfWave(w) == null)
                errors.Add($"[{current}] 이어하기 후 wave {w} 칸 비었음");
        supply.ClearForTest();
        AssertNoErrors();
    }

    // A 하나 장착 → 그 종류 수치가 있는 스킬 자리 값이 바뀌어야 (피해·범위는 배율만 확인)
    void CheckLever(Slime slime, ItemSupply supply, HeroSlimeAbility hero, HeroCoreData a)
    {
        supply.ClearForTest();
        var kinds = new List<string>();
        foreach (string lever in (a.statText ?? "").Split('/'))
            if (HeroCoreManager.LEVER_KINDS.TryGetValue(lever.Trim(), out string k))
                kinds.Add(k);
        if (kinds.Count == 0)
            return; // 공용(에너지) = 싸움 테스트에서 발동 확인
        var before = new Dictionary<(int, int), float>();
        for (int s = 0; s < 2; s++)
        {
            HeroDataTable.HeroSkill sk = hero.GetSkillDataForTest(s);
            for (int p = 0; sk != null && p < sk.values.Count; p++)
                before[(s, p)] = hero.SkillValueForTest(s, p, -1f);
        }
        supply.AddForTest(HeroCoreManager.Get($"E10:{a.key}+{HeroCoreManager.All.First(d => d.slot == HeroCoreSlot.B).key}"));
        foreach (string kind in kinds)
        {
            if (kind == HeroSlimeAbility.KIND_DAMAGE || kind == HeroSlimeAbility.KIND_RANGE)
            {
                if (Mathf.Approximately(supply.SkillValueMul(kind), 1f))
                    errors.Add($"[{current}] {a.key}: {kind} 배율이 그대로 1");
                continue;
            }
            bool changed = false, any = false;
            foreach (var kv in before)
            {
                if (hero.GetSkillDataForTest(kv.Key.Item1).GetValueKind(kv.Key.Item2) != kind)
                    continue;
                any = true;
                if (!Mathf.Approximately(hero.SkillValueForTest(kv.Key.Item1, kv.Key.Item2, -1f), kv.Value))
                    changed = true;
            }
            if (!any)
                errors.Add($"[{current}] {a.key}: 진열됐는데 '{kind}' 수치 자리가 없음");
            else if (!changed)
                errors.Add($"[{current}] {a.key}: '{kind}' 수치가 안 바뀜");
        }
        supply.ClearForTest();
    }

    [UnityTest]
    public IEnumerator AllHeroes_AllHeroCores_Fight()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        Slime slime = Slime.Instance;
        ItemSupply supply = slime.itemSupply;
        var procs = new Dictionary<string, int>();   // 각인 key → 발동 합
        var offered = new Dictionary<string, List<string>>(); // 각인 key → 장착한 용사
        foreach (HeroCoreData d in HeroCoreManager.All)
        {
            procs[d.key] = 0;
            offered[d.key] = new List<string>();
        }

        foreach (AbilityData data in Heroes())
        {
            current = data.key;
            supply.ClearForTest();
            HeroSlimeAbility hero = HeroDamageBenchmark.EquipHero(data, GameSetting.SLIME_MAX_LEVEL, false);
            yield return WaitFrames(1);

            // 나올 수 있는 각인 전부 (A는 짝 B와 같이 한 장씩, B는 첫 A와)
            var parts = new List<(HeroCoreData d, Item item)>();
            List<HeroCoreData> aList = HeroCoreManager.All.Where(d => d.slot == HeroCoreSlot.A && (HeroCoreManager.CanOffer(d, hero, 10) || HeroCoreManager.CanOffer(d, hero, 20))).ToList();
            List<HeroCoreData> bList = HeroCoreManager.All.Where(d => d.slot == HeroCoreSlot.B).ToList();
            for (int i = 0; i < Mathf.Max(aList.Count, bList.Count); i++)
            {
                HeroCoreData a = aList.Count > 0 ? aList[i % aList.Count] : null, b = bList[i % bList.Count];
                if (a == null)
                    continue;
                Item combo = supply.AddForTest(HeroCoreManager.Get($"E10:{a.key}+{b.key}"));
                var cp = ((ComboItem)combo).Parts;
                if (i < aList.Count) parts.Add((a, cp[0]));
                if (i < bList.Count) parts.Add((b, cp[1]));
            }
            foreach (HeroCoreData d in HeroCoreManager.All.Where(d => d.slot == HeroCoreSlot.Epic || d.slot == HeroCoreSlot.Legend))
            {
                int w = d.slot == HeroCoreSlot.Epic ? 30 : 40;
                if (!HeroCoreManager.CanOffer(d, hero, w))
                    continue;
                Item combo = supply.AddForTest(HeroCoreManager.Get($"E{w}:{d.key}"));
                parts.Add((d, ((ComboItem)combo).Parts[0]));
            }
            foreach (var p in parts)
                offered[p.d.key].Add(data.key);

            yield return EnsureWave();
            Vector2 slimePos = slime.transform.position;
            var spots = new List<Vector2>();
            for (int i = 0; i < 8; i++)
                spots.Add(slimePos + (Vector2)(Quaternion.Euler(0, 0, i * 45f) * Vector2.right) * (0.7f + (i % 2) * 0.5f));
            var enemies = spots.Select(PlaceEnemy).ToList();
            EnsureEliteMinions(slime); // 일제 사격 등 정예 연계
            // 출혈 3중첩을 미리 (상처 폭발 = 출혈 3중첩 적을 스킬로 맞힘, 제일검 출혈은 확률이라 테스트 중 3중첩이 잘 안 됨)
            foreach (Enemy e in enemies)
                for (int k = 0; k < StackDotEffect.MAX_STACK; k++)
                    e.ApplyStatusEffect(new BleedEffect(30f, 1f, slime));

            // 1차: 스킬 1·2·3 + 싸움 (적 체력 많게) / 2차: 적 체력 1 → 스킬 1·2로 처치 (처치 각인)
            for (int round = 0; round < 2; round++)
            {
                if (round == 1)
                    foreach (Enemy e in enemies)
                        if (e != null && e.CurHp > 0)
                            e.curHp = 1f;
                int[] order = round == 0 ? new[] { 0, 1, 2, 0, 1 } : new[] { 0, 1 };
                foreach (int idx in order)
                {
                    hero.FillChargesForTest();
                    HeroSlimeAbility.UseResult r = idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx)
                        ? hero.TryUseSkillAt(idx, spots[0])
                        : hero.TryUseSkill(idx);
                    if (r != HeroSlimeAbility.UseResult.Used && round == 0 && idx == 2)
                        errors.Add($"[{current}] 용사가 될거야! 사용 실패: {r}");
                    yield return Fight(slime, hero, enemies, spots, 0.6f);
                }
                yield return Fight(slime, hero, enemies, spots, FIGHT_TIME);
            }
            yield return WaitUntilSkillsEnd(slime, hero);
            yield return WaitRealtime(0.5f); // 늦게 터지는 효과 (여진 등)
            foreach (var p in parts)
                procs[p.d.key] += p.item.ProcCount;
            foreach (Enemy e in enemies)
                if (e != null && e.CurHp > 0)
                    e.TakeDamage(KILL);
            yield return WaitFrames(2);
        }
        supply.ClearForTest();
        WriteReport(procs, offered);
        AssertNoErrors();
    }

    // 장착은 됐는데 한 번도 안 터진 각인 = 보고서에 표시 (조건이 까다로운 것도 있어 실패로는 안 봄)
    static readonly HashSet<string> NO_PROC = new HashSet<string> { "SkillCommon:A_AllDamage", "SkillLever", "SkillTradeoff", "SkillCastBuff", "DefenceDamage", "SkillActiveBuff", "Skill3FreeCast", "Skill3OrbitGiant", "Skill3Awaken", "Skill3Frenzy" };

    void WriteReport(Dictionary<string, int> procs, Dictionary<string, List<string>> offered)
    {
        var sb = new StringBuilder();
        sb.AppendLine("각인 발동 보고 (HeroCorePlayTest.AllHeroes_AllHeroCores_Fight)");
        sb.AppendLine("Key\tSlot\tClass\t발동\t장착 용사");
        foreach (HeroCoreData d in HeroCoreManager.All)
        {
            string mark = offered[d.key].Count > 0 && procs[d.key] == 0 && !NO_PROC.Contains(d.className) && !NO_PROC.Contains($"{d.className}:{d.key}") ? "  ← 발동 0" : "";
            sb.AppendLine($"{d.key}\t{d.slot}\t{d.className}\t{procs[d.key]}\t{string.Join(",", offered[d.key])}{mark}");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log($"[HeroCorePlayTest] 보고 → {ReportPath}");
    }

    IEnumerator Fight(Slime slime, HeroSlimeAbility hero, List<Enemy> enemies, List<Vector2> spots, float seconds)
    {
        for (double end = UnityEditor.EditorApplication.timeSinceStartup + seconds; UnityEditor.EditorApplication.timeSinceStartup < end;)
        {
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && enemies[i].CurHp > 0)
                    enemies[i].transform.position = spots[i];
            if (hero is SwordmasterHero dashing && dashing.DashPosition.HasValue && enemies[0] != null && enemies[0].CurHp > 0)
                enemies[0].transform.position = dashing.DashPosition.Value;
            if (hero is OrcGuardianHero orcRun && orcRun.AvatarPosition.HasValue && orcRun.PinnedCount == 0 && enemies[0] != null && enemies[0].CurHp > 0)
                enemies[0].transform.position = orcRun.AvatarPosition.Value;
            if (slime.health.curHp < slime.MaxHp)
                slime.health.curHp = slime.MaxHp;
            if (GameManager.Instance.isBreakTime)
                GameManager.Instance.EndBreakTime();
            yield return WaitFrames(1);
        }
    }

    // 정예 칸에 미니언 2기 (없으면). 게임에서 쓰는 미니언 아무거나
    void EnsureEliteMinions(Slime slime)
    {
        EliteArea area = EliteArea.Current;
        if (area == null || area.GetEliteMinions().Count > 0)
            return;
        string key = MinionManager.Instance.minionDataDic.Keys.FirstOrDefault();
        if (key == null)
        {
            errors.Add($"[{current}] 미니언 데이터 없음 (정예 테스트 못 함)");
            return;
        }
        foreach (Tile t in area.GetEliteTiles().Where(t => t.tileObject == null).Take(2))
            t.SetTileObject(slime.AddMinion(key, 0));
    }

    static IEnumerator WaitUntilSkillsEnd(Slime slime, HeroSlimeAbility hero)
    {
        for (double end = UnityEditor.EditorApplication.timeSinceStartup + 10;
             (hero.IsSkillRunning(0) || hero.IsSkillRunning(1)) && UnityEditor.EditorApplication.timeSinceStartup < end;)
        {
            if (slime.health.curHp < slime.MaxHp)
                slime.health.curHp = slime.MaxHp;
            yield return WaitFrames(1);
        }
    }

    static IEnumerator EnsureWave()
    {
        for (int tries = 0; tries < 5; tries++)
        {
            if (GameManager.Instance.isBreakTime)
                GameManager.Instance.EndBreakTime();
            yield return WaitFrames(2);
            if (!GameManager.Instance.isBreakTime)
                break;
        }
    }

    IEnumerator EnsureBreakTime()
    {
        for (int tries = 0; tries < 5 && !ItemSupplySystem.CanUseNow; tries++)
            yield return SkipWave();
        if (!ItemSupplySystem.CanUseNow)
            errors.Add($"[{current}] 브레이크타임이 안 됨");
    }

    static IEnumerable<AbilityData> Heroes() => SlimeGrowthSetting.Instance.heroAbilities.Where(h => h != null);

    static Enemy PlaceEnemy(Vector2 pos)
    {
        var before = new HashSet<Enemy>(EnemyFieldController.Instance.activeEnemies);
        MinionTestWindow.SpawnEnemies(EnemyType.Normal, DefenceType.Normal, 1);
        Enemy e = EnemyFieldController.Instance.activeEnemies.First(x => !before.Contains(x));
        e.maxHp = e.curHp = 1e6f;
        e.transform.position = pos;
        return e;
    }
}
