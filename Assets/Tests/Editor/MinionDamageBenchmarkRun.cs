using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-02) 미니언 피해 측정 자동 실행 (테스트 복사본에서 돌려 메인 에디터를 건드리지 않음). 평소 테스트엔 안 낌 (Explicit)
// 실행: Tools/run-tests.sh "MinionDamageBenchmarkRun" → 결과 = 테스트 복사본 Library/MinionDamageTest.json + Assets/MinionDamageTest/*.xlsx
// 게임에서 쓰는 미니언 전부 × 머지 레벨 0~4, wave 30, 칸 (3,3), 엘리트·보스 없이, 상성 무시 / 상성 포함 두 번
[Explicit]
public class MinionDamageBenchmarkRun : InGamePlayTestBase
{
    const int WAVE = 30;
    static readonly Vector2Int TILE = new Vector2Int(3, 3);

    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave30_Tile33_AllMinions()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body(new[] { true, false });
    }

    // 상성 무시만
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave30_Tile33_AllMinions_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body(new[] { true });
    }

    // (2026-12-03) wave 49 (마지막 보스 전 일반 전투), 상성 무시
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave49_Tile33_AllMinions_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body(new[] { true }, 49);
    }

    // (2026-12-12 사용자) wave 49 · 칸 (3,2) · 상성 무시 (Tools/bench-minions.sh에서 TILE=32)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave49_Tile32_AllMinions_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body(new[] { true }, 49, new Vector2Int(3, 2));
    }

    // (2026-12-03 사용자) Lv.5(머지 4)만 wave 49 · 진화 안 함 / 진화 두 번 (상성 무시)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave49_Tile33_Lv5_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        MinionDamageBenchmark.Levels = new[] { MinionData.MAX_MERGE_LEVEL };
        MinionDamageBenchmark.Evolve = false;
        yield return Body(new[] { true }, 49);
        MinionDamageBenchmark.Evolve = true;
        yield return Body(new[] { true }, 49);
        MinionDamageBenchmark.Levels = null;
        MinionDamageBenchmark.Evolve = false;
    }

    // (2026-12-12 사용자) wave 49 · 칸 (3,2) · Lv.1~4(진화 안 함) + Lv.5 진화형 · 상성 무시 (Tools/bench-minions.sh에서 TILE=32 EVO=1)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave49_Tile32_Lv1To4_Lv5Evolved_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        var tile = new Vector2Int(3, 2);
        MinionDamageBenchmark.Levels = new[] { 0, 1, 2, 3 };
        MinionDamageBenchmark.Evolve = false;
        yield return Body(new[] { true }, 49, tile);
        MinionDamageBenchmark.Levels = null;
        MinionDamageBenchmark.Evolve = true; // 진화 = 최대 머지 레벨(Lv.5)만
        yield return Body(new[] { true }, 49, tile);
        MinionDamageBenchmark.Evolve = false;
    }

    // (2026-12-10 사용자) wave 20 고정 · Lv.1~4(진화 안 함) + Lv.5 진화형 · 상성 무시 → 총 피해 비교
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave20_Tile33_Lv1To4_Lv5Evolved_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        MinionDamageBenchmark.Levels = new[] { 0, 1, 2, 3 };
        MinionDamageBenchmark.Evolve = false;
        yield return Body(new[] { true }, 20);
        MinionDamageBenchmark.Levels = null;
        MinionDamageBenchmark.Evolve = true; // 진화 = 최대 머지 레벨(Lv.5)만
        yield return Body(new[] { true }, 20);
        MinionDamageBenchmark.Evolve = false;
    }

    // (2026-12-10 사용자) wave 19, 20 차례로 · Lv.1~4 + Lv.5 진화형 · 상성 무시
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave19And20_Tile33_Lv1To4_Lv5Evolved_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        foreach (int wave in new[] { 19, 20 })
        {
            MinionDamageBenchmark.Levels = new[] { 0, 1, 2, 3 };
            MinionDamageBenchmark.Evolve = false;
            yield return Body(new[] { true }, wave);
            MinionDamageBenchmark.Levels = null;
            MinionDamageBenchmark.Evolve = true;
            yield return Body(new[] { true }, wave);
            MinionDamageBenchmark.Evolve = false;
        }
    }

    // (2026-12-14 사용자) 칸 (3,2) · wave 19, 20 차례로 · Lv.1~5(진화 안 함) · wave 20 엘리트 포함(실제 게임처럼) · 상성 무시 (Tools/bench-minions.sh에서 WAVE=1920)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave19And20_Tile32_Lv1To5_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        foreach (int wave in new[] { 19, 20 })
            yield return Body(new[] { true }, wave, new Vector2Int(3, 2), withoutEliteBoss: false);
    }

    // (2026-12-10 사용자) 모든 미니언 · 칸 (3,2) · wave 19, 20 차례로 · Lv.1~4(진화 안 함) + Lv.5 진화형 · 상성 무시
    //   실제 게임처럼 wave 20(엘리트 wave)의 엘리트 포함 → 두 wave 피해 차이 비교
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave19And20_Tile32_AllMinions_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        Vector2Int tile = new Vector2Int(3, 2);
        foreach (int wave in new[] { 19, 20 })
        {
            MinionDamageBenchmark.Levels = new[] { 0, 1, 2, 3 };
            MinionDamageBenchmark.Evolve = false;
            yield return Body(new[] { true }, wave, tile, withoutEliteBoss: false);
            MinionDamageBenchmark.Levels = null;
            MinionDamageBenchmark.Evolve = true; // 진화 = 최대 머지 레벨(Lv.5)만
            yield return Body(new[] { true }, wave, tile, withoutEliteBoss: false);
            MinionDamageBenchmark.Evolve = false;
        }
    }

    // (2026-12-03 사용자) 진화한 Lv.5만 wave 49 + 엘리트 1마리 (상성 무시)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave49_Tile33_Lv5Evolved_Elite1_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        MinionDamageBenchmark.Evolve = true;
        MinionDamageBenchmark.ExtraEliteCount = 1;
        yield return Body(new[] { true }, 49);
        MinionDamageBenchmark.Evolve = false;
        MinionDamageBenchmark.ExtraEliteCount = 0;
    }

    // (2026-12-03 사용자) 진화한 Lv.5 · wave 47, 48(엘리트 1마리 추가), 49 차례로 (상성 무시) → 세 wave 합으로 비교
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave47To49_Tile33_Lv5Evolved_Elite48_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        MinionDamageBenchmark.Evolve = true;
        foreach (int wave in new[] { 47, 48, 49 })
        {
            MinionDamageBenchmark.ExtraEliteCount = wave == 48 ? 1 : 0;
            yield return Body(new[] { true }, wave);
        }
        MinionDamageBenchmark.Evolve = false;
        MinionDamageBenchmark.ExtraEliteCount = 0;
    }

    // (2026-12-02) 용사 전부 × Lv.1~12, 미니언 없이 슬라임 혼자 칸 (3,3), wave 30, 엘리트·보스 없이, 상성 무시, 스킬 안 씀(기본 공격만)
    // 결과 = 테스트 복사본 Library/HeroDamageTest.json + Assets/MinionDamageTest/HeroDamage_{난이도}_Wave30_Tile33.xlsx
    [UnityTest, Timeout(5400000)]
    public IEnumerator Heroes_Wave30_Tile33_Lv1To12()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return HeroBody();
    }

    // (2026-12-03) 용사 기본 공격만 wave 49
    [UnityTest, Timeout(5400000)]
    public IEnumerator Heroes_Wave49_Tile33_Lv1To12()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return HeroBody(49);
    }

    IEnumerator HeroBody(int wave = WAVE, int[] levels = null)
    {
        var heroes = SlimeGrowthSetting.Instance.heroAbilities.Where(h => h != null && h.prefab is HeroSlimeAbility).ToList();
        // (2026-12-03 사용자) 바뀐 용사만: Library/HeroDamageKeys.txt("Necromancer,Gunslinger" = HeroData.csv key)가 있으면 그 용사만
        string onlyPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Library/HeroDamageKeys.txt");
        if (System.IO.File.Exists(onlyPath))
        {
            var only = System.IO.File.ReadAllText(onlyPath).Split(',', '\n', ' ').Select(k => k.Trim()).Where(k => k.Length > 0).ToHashSet();
            if (only.Count > 0)
                heroes = heroes.Where(h => only.Contains(((HeroSlimeAbility)h.prefab).HeroDataKey)).ToList();
        }
        Assert.IsNotEmpty(heroes);
        Debug.Log($"[HeroDamageRun] {heroes.Count}명: {string.Join(",", heroes.Select(h => h.key))}");
        HeroDamageBenchmark.TileIndex = TILE;
        HeroDamageBenchmark.UseSkills = false; // (2026-12-02 사용자) 스킬 빼고 기본 공격만
        HeroDamageBenchmark.Run(heroes, wave, levels ?? Enumerable.Range(1, GameSetting.SLIME_MAX_LEVEL).ToArray(), enhanceSkills: false, withoutEliteBoss: true, ignoreDefence: true);
        Assert.IsTrue(HeroDamageBenchmark.IsRunning, "측정이 시작되지 않음");
        while (HeroDamageBenchmark.IsRunning)
        {
            EditorApplication.isPaused = false;
            yield return null;
        }
        HeroDamageBenchmark.TileIndex = MinionDamageBenchmark.DEFAULT_TILE;
        HeroDamageBenchmark.UseSkills = true;
    }

    // (2026-12-02) 용사 칸 (3,3) + 정예 칸 (2,2)·(3,2) 고정 + 정예 칸마다 랜덤 미니언 Lv.1 (시드 고정, 모든 용사·레벨 같은 미니언)
    //   용사 Lv.1~12, 스킬 안 씀, wave 30, 엘리트·보스 없이, 상성 무시 → HeroDamage_{난이도}_Wave30_Tile33_Elite.xlsx (합산 / 용사만 / 미니언만)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Heroes_Wave30_Tile33_EliteMinions_Lv1To12()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        HeroDamageBenchmark.EliteOffsets = new[] { new Vector2Int(-1, -1), new Vector2Int(0, -1) }; // (2,2), (3,2)
        HeroDamageBenchmark.EliteMinionKeys = null; // 랜덤
        HeroDamageBenchmark.EliteMinionLevel = 0;   // Lv.1
        yield return HeroBody();
        HeroDamageBenchmark.EliteOffsets = null;
    }

    // (2026-12-03 사용자) 정예 버프 측정: wave 49, 용사 Lv.12만, 칸 (3,3), 스킬 안 씀,
    //   정예 칸 (2,2)·(3,2)에 랜덤 미니언 Lv.3(머지 레벨 2, 시드 고정 = 모든 용사 같은 미니언)
    //   → HeroDamage_{난이도}_Wave49_Tile33_Elite.xlsx (합산 / 용사만 / 미니언만)
    [UnityTest, Timeout(5400000)]
    public IEnumerator Heroes_Wave49_Tile33_EliteMinionsLv3_Lv12()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        HeroDamageBenchmark.EliteOffsets = new[] { new Vector2Int(-1, -1), new Vector2Int(0, -1) }; // (2,2), (3,2)
        // (2026-12-03) Library/EliteMinionKeys.txt("Random,Random" = 칸 순서대로)가 있으면 그 미니언, 없으면 랜덤
        string keysPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Library/EliteMinionKeys.txt");
        string[] fixedKeys = System.IO.File.Exists(keysPath)
            ? System.IO.File.ReadAllText(keysPath).Split(',', '\n', ' ').Select(k => k.Trim()).Where(k => k.Length > 0).ToArray() : null;
        HeroDamageBenchmark.EliteMinionKeys = fixedKeys != null && fixedKeys.Length > 0 ? fixedKeys : null;
        HeroDamageBenchmark.EliteMinionLevel = 2;   // 표시 Lv.3
        // (2026-12-03) Library/ExtraElite.txt(숫자)가 있으면 wave 시작 때 엘리트 그만큼 추가
        string elitePath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Library/ExtraElite.txt");
        HeroDamageBenchmark.ExtraEliteCount = System.IO.File.Exists(elitePath) && int.TryParse(System.IO.File.ReadAllText(elitePath).Trim(), out int ec) ? ec : 0;
        yield return HeroBody(49, new[] { GameSetting.SLIME_MAX_LEVEL });
        HeroDamageBenchmark.EliteOffsets = null;
        HeroDamageBenchmark.EliteMinionKeys = null;
        HeroDamageBenchmark.EliteMinionLevel = 0;
        HeroDamageBenchmark.ExtraEliteCount = 0;
    }

    IEnumerator Body(bool[] noDefenceCases, int wave = WAVE, Vector2Int? tile = null, bool withoutEliteBoss = true)
    {
        var keys = MinionManager.Instance.minionDataDic.Values
            .Where(d => GameSetting.IsUsedMinion(d.key))
            .OrderBy(d => GameSetting.GetMinionOrder(d.key)).ThenBy(d => d.key).Select(d => d.key).ToList();
        // (2026-12-03 사용자) 바뀐 미니언만: 프로젝트 Library/MinionDamageKeys.txt("Iron,Orbit")가 있으면 그 종만 잼
        //   결과는 종·레벨별로 Library/MinionDamageTest.json에 쌓이므로 엑셀에는 나머지 종의 지난 결과가 그대로 같이 나옴
        string onlyPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Library/MinionDamageKeys.txt");
        if (System.IO.File.Exists(onlyPath))
        {
            var only = System.IO.File.ReadAllText(onlyPath).Split(',', '\n', ' ').Select(k => k.Trim()).Where(k => k.Length > 0).ToHashSet();
            if (only.Count > 0)
                keys = keys.Where(only.Contains).ToList();
        }
        Assert.IsNotEmpty(keys);
        Debug.Log($"[MinionDamageRun] {keys.Count}종: {string.Join(",", keys)}");
        MinionDamageBenchmark.TileIndex = tile ?? TILE;
        foreach (bool noDefence in noDefenceCases)
        {
            MinionDamageBenchmark.Run(keys, wave, withoutEliteBoss: withoutEliteBoss, ignoreDefence: noDefence);
            Assert.IsTrue(MinionDamageBenchmark.IsRunning, "측정이 시작되지 않음");
            while (MinionDamageBenchmark.IsRunning)
            {
                EditorApplication.isPaused = false; // 콘솔 Error Pause로 멈추지 않게
                yield return null;
            }
        }
        MinionDamageBenchmark.TileIndex = MinionDamageBenchmark.DEFAULT_TILE;
    }
}
