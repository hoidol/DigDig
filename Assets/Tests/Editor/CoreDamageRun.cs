using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-20 사용자) 코어별 피해 측정: 용사마다 코어 없음 / 각 속성 1단계 / 2단계(갈래마다) / 4단계(코어+갈래+개화+초월) 를 같은 조건으로 싸워 피해 비교
//   조건: 용사 최고 레벨 · 적 8기(체력 무한, 자리 고정 = 공격 범위 안 경로 위에 고르게, 경로가 없으면 용사 둘레) · 시작에 용사가 될거야!(5초) → 스킬 1·2
//         게임 시간 6초 · 3배속 · 구성마다 3번 재서 평균 (스킬 피해가 판마다 출렁임) · 매번 wave 36 (GoToBreakTimeForTest)
//   증가 = (그 구성 피해 - 코어 없음 피해) / 코어 없음 피해. 아이템 피해 = 코어가 직접 준 피해(meterTag Item)
// 결과 = TestResults/CoreDamageReport.txt (용사별 표 + 속성·단계별 평균)
// 실행: Tools/run-tests.sh "CoreDamageRun"   (일부만: CORE_ONLY="Knight|Ice 4단계,Fire 2단계" (구성은 쉼표로 여러 개) = 용사·구성 이름에 들어간 글자, | 앞 = 용사 · 뒤 = 구성 · 코어 없음은 항상)
[Explicit]
public class CoreDamageRun : InGamePlayTestBase
{
    const float FIGHT_TIME = 6f, TIME_SCALE = 3f;
    const int SEED = 1234, REPEATS = 3;
    // 체력은 float라 너무 크면 작은 피해가 안 깎임 (1e9 = 64 미만 피해가 사라졌음) → 100만, 절반 밑이면 다시 채움
    const float HP = 1e6f;
    const int WAVE_IDX = 35; // wave 36에서 잼 (보스 wave 아님)
    static readonly string[] ELEMENTS = { "Fire", "Wind", "Earth", "Ice", "Lightning", "Metal" };

    static string ReportPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "TestResults", "CoreDamageReport.txt");

    class Row { public string hero, config, element; public int stage; public double total, item, basic; }

    [UnityTest, Timeout(3600000)]
    public IEnumerator AllCores()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        Slime slime = Slime.Instance;
        ItemSupply supply = slime.itemSupply;
        var rows = new List<Row>();

        string env = System.Environment.GetEnvironmentVariable("CORE_ONLY") ?? "";
        string onlyHero = env.Contains("|") ? env.Substring(0, env.IndexOf('|')) : env;
        string onlyConfig = env.Contains("|") ? env.Substring(env.IndexOf('|') + 1) : "";
        var heroes = new List<AbilityData>();
        foreach (AbilityData h in SlimeGrowthSetting.Instance.heroAbilities)
            if (h != null && (onlyHero == "" || (h.key ?? "").Contains(onlyHero)))
                heroes.Add(h);
        Debug.Log($"[CoreDamage] CORE_ONLY='{env}' 용사 {heroes.Count}명");
        foreach (AbilityData data in heroes)
        {
            current = data.key;
            supply.ClearForTest();
            HeroSlimeAbility probe = HeroDamageBenchmark.EquipHero(data, GameSetting.SLIME_MAX_LEVEL, false);
            yield return WaitFrames(1);

            var configs = new List<(string name, string element, int stage, string[] keys)> { ("코어 없음", "", 0, new string[0]) };
            foreach (string el in ELEMENTS)
            {
                HeroCoreData core = Find(el);
                if (core == null || !ElementHeroCores.FormOk(core, probe))
                    continue;
                configs.Add(($"{el} 1단계", el, 1, new[] { $"E10:{el}" }));
                HeroCoreData infuse = HeroCoreManager.All.FirstOrDefault(d => d.slot == HeroCoreSlot.Infuse && d.element == el);
                foreach (HeroCoreData br in HeroCoreManager.All.Where(d => d.slot == HeroCoreSlot.Branch && d.element == el && ElementHeroCores.FormOk(d, probe)))
                {
                    string b = br.branches.Length > 0 ? br.branches[0] : br.key;
                    configs.Add(($"{el} 2단계 {b}", el, 2, new[] { $"E10:{el}", $"E20:{br.key}" }));
                    HeroCoreData aw = HeroCoreManager.All.FirstOrDefault(d => d.slot == HeroCoreSlot.Awaken && d.element == el && d.HasBranch(b) && ElementHeroCores.FormOk(d, probe));
                    if (aw == null || infuse == null)
                        continue;
                    configs.Add(($"{el} 4단계 {b} ({aw.Name})", el, 4, new[] { $"E10:{el}", $"E20:{br.key}", $"E30:{infuse.key}", $"E40:{aw.key}" }));
                }
            }

            foreach (var cfg in configs)
            {
                if (onlyConfig != "" && cfg.stage > 0 && !MatchesAny(cfg.name, onlyConfig))
                    continue;
                current = $"{data.key} {cfg.name}";
                Row r = new Row();
                int got = 0;
                for (int rep = 0; rep < REPEATS; rep++)
                {
                    Row one = null;
                    yield return Measure(slime, supply, data, cfg.keys, SEED + rep, x => one = x);
                    if (one == null)
                        continue;
                    r.total += one.total; r.item += one.item; r.basic += one.basic;
                    got++;
                }
                if (got == 0)
                    continue;
                r.total /= got; r.item /= got; r.basic /= got;
                r.hero = data.key;
                r.config = cfg.name;
                r.element = cfg.element;
                r.stage = cfg.stage;
                rows.Add(r);
                Debug.Log($"[CoreDamage] {data.key}\t{cfg.name}\t{r.total:F0}\t(아이템 {r.item:F0})");
            }
        }
        supply.ClearForTest();
        Time.timeScale = 1f;
        WriteReport(rows);
        AssertNoErrors();
    }

    IEnumerator Measure(Slime slime, ItemSupply supply, AbilityData data, string[] keys, int seed, System.Action<Row> done)
    {
        // 매번 같은 wave에서 (적을 정리하면 wave가 넘어가 wave 50 클리어 뒤엔 싸움이 멈췄음, wave마다 적 수치도 다름)
        GameManager.Instance.GoToBreakTimeForTest(WAVE_IDX);
        yield return WaitFrames(2);
        supply.ClearForTest();
        HeroSlimeAbility hero = HeroDamageBenchmark.EquipHero(data, GameSetting.SLIME_MAX_LEVEL, false);
        yield return WaitFrames(1);
        foreach (string k in keys)
        {
            ItemData d = HeroCoreManager.Get(k);
            if (d == null)
            {
                errors.Add($"[{current}] 각인 key 없음: {k}");
                yield break;
            }
            supply.AddForTest(d);
        }
        yield return EnsureWave();
        Vector2 c = PlaceSlimeNearRoute(slime);
        var spots = Spots(c, slime.statMgr.AttackRange * 0.85f);
        var enemies = spots.Select(p => PlaceEnemy(p.pos, p.pathIdx)).ToList();
        yield return WaitFrames(1);

        Random.InitState(seed);
        DamageMeterSystem.Clear();
        Time.timeScale = TIME_SCALE;
        foreach (int idx in new[] { HeroSlimeAbility.COMMON_SKILL_INDEX, 0, 1 })
        {
            hero.FillChargesForTest();
            if (idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx))
                hero.TryUseSkillAt(idx, spots[0].pos);
            else
                hero.TryUseSkill(idx);
        }
        for (float end = Time.time + FIGHT_TIME; Time.time < end;)
        {
            Time.timeScale = TIME_SCALE;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && enemies[i].CurHp > 0)
                {
                    enemies[i].transform.position = spots[i].pos;
                    if (enemies[i].CurHp < HP * 0.5f)
                        enemies[i].curHp = HP; // 안 죽게
                }
            if (slime.health.curHp < slime.MaxHp)
                slime.health.curHp = slime.MaxHp;
            if (GameManager.Instance.isBreakTime)
                GameManager.Instance.EndBreakTime();
            yield return null;
        }
        Time.timeScale = 1f;
        done(new Row
        {
            total = DamageMeterSystem.SlimeTotalDamage,
            item = DamageMeterSystem.GetSlimeDamage(Item.ITEM_TAG),
            basic = DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_BASIC),
        });
        supply.ClearForTest();
        foreach (Enemy e in enemies)
            if (e != null && e.CurHp > 0)
                e.TakeDamage(KILL);
        yield return WaitRealtime(0.3f);
    }

    static HeroCoreData Find(string key) => HeroCoreManager.All.FirstOrDefault(d => d.key == key);

    static void WriteReport(List<Row> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"코어별 피해 (CoreDamageRun) · 용사 최고 레벨 · 적 8기 고정 · 용사가 될거야! → 스킬 1·2 · {FIGHT_TIME}초");
        sb.AppendLine($"적 = 공격 범위 안 경로 위 · 구성마다 {REPEATS}번 평균 · 아이템 피해 = 코어가 직접 준 피해 (화상·출혈 같은 지속 피해는 기본 공격 칸에 들어감)");
        sb.AppendLine();
        sb.AppendLine("■ 속성·단계별 평균 증가 (용사 평균, 코어 없음 대비)");
        sb.AppendLine("구성\t평균 증가\t중앙값\t최소\t최대\t아이템 피해 몫\t용사 수");
        var bases = rows.Where(r => r.stage == 0).ToDictionary(r => r.hero, r => r.total);
        foreach (var g in rows.Where(r => r.stage > 0 && bases.ContainsKey(r.hero)).GroupBy(r => r.config).OrderBy(g => System.Array.IndexOf(ELEMENTS, g.First().element)).ThenBy(g => g.First().stage).ThenBy(g => g.Key))
        {
            var inc = g.Select(r => (r.total - bases[r.hero]) / System.Math.Max(1, bases[r.hero]) * 100).ToList();
            double itemShare = g.Average(r => r.item / System.Math.Max(1, r.total) * 100);
            var sorted = inc.OrderBy(x => x).ToList();
            double median = sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
            sb.AppendLine($"{g.Key}\t{inc.Average():+0.0;-0.0}%\t{median:+0.0;-0.0}%\t{inc.Min():+0;-0}%\t{inc.Max():+0;-0}%\t{itemShare:F0}%\t{g.Count()}");
        }
        sb.AppendLine();
        sb.AppendLine("■ 용사별");
        sb.AppendLine("용사\t구성\t총 피해\t증가\t아이템 피해\t기본 공격");
        foreach (Row r in rows)
        {
            double b = bases.TryGetValue(r.hero, out double v) ? v : 0;
            string inc = r.stage == 0 || b <= 0 ? "-" : $"{(r.total - b) / b * 100:+0.0;-0.0}%";
            sb.AppendLine($"{r.hero}\t{r.config}\t{r.total:F0}\t{inc}\t{r.item:F0}\t{r.basic:F0}");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log($"[CoreDamageRun] 보고 → {ReportPath}");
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

    // 공격 범위 안 주 경로 위에 8곳 고르게 (경로 지점 인덱스 = 다음 지점) · 모자라면 용사 둘레로 채움
    static List<(Vector2 pos, int pathIdx)> Spots(Vector2 c, float radius)
    {
        var result = new List<(Vector2, int)>();
        Transform[] route = EnemyFieldController.Instance.MainRoute;
        var onPath = new List<(Vector2, int)>();
        for (int i = 1; route != null && i < route.Length; i++)
        {
            Vector2 a = route[i - 1].position, b = route[i].position;
            float len = Vector2.Distance(a, b);
            for (float t = 0f; t < len; t += 0.1f)
            {
                Vector2 p = Vector2.MoveTowards(a, b, t);
                if (Vector2.Distance(p, c) <= radius)
                    onPath.Add((p, i));
            }
        }
        for (int k = 0; k < 8 && onPath.Count >= 8; k++)
            result.Add(onPath[(int)((k + 0.5f) / 8f * onPath.Count)]);
        for (int i = result.Count; i < 8; i++)
            result.Add((c + (Vector2)(Quaternion.Euler(0, 0, i * 45f) * Vector2.right) * (0.7f + (i % 2) * 0.5f), 0));
        return result;
    }

    // 용사 자리가 경로에서 멀면 적이 경로 밖(용사 둘레)에 놓여 경로를 쓰는 효과(대화재·지각 붕괴·천검·태풍)가 안 닿음
    //   → 용사를 주 경로 가장 가까운 곳에서 ROUTE_GAP만큼 떨어진 자리로 옮김 (공격 범위 안에 경로가 길게 들어오게)
    const float ROUTE_GAP = 0.5f;
    static Vector2 PlaceSlimeNearRoute(Slime slime)
    {
        Vector2 c = slime.transform.position;
        Transform[] route = EnemyFieldController.Instance.MainRoute;
        if (route == null || route.Length < 2)
            return c;
        Vector2 best = c;
        float bestD = float.MaxValue;
        for (int i = 1; i < route.Length; i++)
        {
            Vector2 a = route[i - 1].position, b = route[i].position;
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(c - a, ab) / ab.sqrMagnitude);
            Vector2 p = a + ab * t;
            float d = (p - c).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = p;
            }
        }
        Vector2 dir = (c - best).sqrMagnitude > 1e-6f ? (c - best).normalized : Vector2.down;
        Vector2 pos = best + dir * ROUTE_GAP;
        slime.transform.position = new Vector3(pos.x, pos.y, slime.transform.position.z);
        return pos;
    }

    static Enemy PlaceEnemy(Vector2 pos, int pathIdx)
    {
        var before = new HashSet<Enemy>(EnemyFieldController.Instance.activeEnemies);
        MinionTestWindow.SpawnEnemies(EnemyType.Normal, DefenceType.Normal, 1);
        Enemy e = EnemyFieldController.Instance.activeEnemies.First(x => !before.Contains(x));
        e.maxHp = e.curHp = HP;
        e.transform.position = pos;
        if (pathIdx > 0)
            e.pathIdx = pathIdx;
        return e;
    }

    // 구성 필터: 쉼표로 여러 개 (예: "4단계,Lightning 2단계 B")
    static bool MatchesAny(string name, string filter)
    {
        foreach (string f in filter.Split(','))
            if (f.Trim() != "" && name.Contains(f.Trim()))
                return true;
        return false;
    }
}
