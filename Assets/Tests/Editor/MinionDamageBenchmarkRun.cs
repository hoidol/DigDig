using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-02) 미니언·용사 피해 측정 자동 실행 (테스트 복사본에서 돌려 메인 에디터를 건드리지 않음). 평소 테스트엔 안 낌 (Explicit)
// 미니언: Tools/bench-minions.sh → 결과 = 테스트 복사본 Library/MinionDamageResults.json + Assets/MinionDamageTest/*.xlsx
[Explicit]
public class MinionDamageBenchmarkRun : InGamePlayTestBase
{
    // 용사 측정 기본값
    const int WAVE = 30;
    static readonly Vector2Int TILE = new Vector2Int(3, 3);

    // (2026-12-18 사용자) 미니언 피해 측정은 이것 하나: 칸 (3,2) · wave 19, 20 · Lv.1~4 기본형 + Lv.5 진화형 · 상성 무시 · wave 20 엘리트 포함
    //   (Tools/bench-minions.sh) 결과 = 테스트 복사본 Assets/MinionDamageTest/MinionDamage_{난이도}_Wave19_20_Tile32.xlsx
    [UnityTest, Timeout(5400000)]
    public IEnumerator Wave19And20_Tile32_Lv1To4_Lv5Evolved_NoDefence()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        var keys = MinionManager.Instance.minionDataDic.Values
            .Where(d => GameSetting.IsUsedMinion(d.key))
            .OrderBy(d => GameSetting.GetMinionOrder(d.key)).ThenBy(d => d.key).Select(d => d.key).ToList();
        // (2026-12-03 사용자) 바뀐 미니언만: 프로젝트 Library/MinionDamageKeys.txt("Iron,Orbit")가 있으면 그 종만 잼
        //   결과는 종·wave·레벨별로 쌓이므로 엑셀에는 나머지 종의 지난 결과가 그대로 같이 나옴
        string onlyPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Library/MinionDamageKeys.txt");
        if (System.IO.File.Exists(onlyPath))
        {
            var only = System.IO.File.ReadAllText(onlyPath).Split(',', '\n', ' ').Select(k => k.Trim()).Where(k => k.Length > 0).ToHashSet();
            if (only.Count > 0)
                keys = keys.Where(only.Contains).ToList();
        }
        Assert.IsNotEmpty(keys);
        Debug.Log($"[MinionDamageRun] {keys.Count}종: {string.Join(",", keys)}");
        MinionDamageBenchmark.Run(keys);
        Assert.IsTrue(MinionDamageBenchmark.IsRunning, "측정이 시작되지 않음");
        while (MinionDamageBenchmark.IsRunning)
        {
            EditorApplication.isPaused = false; // 콘솔 Error Pause로 멈추지 않게
            yield return null;
        }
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
        HeroDamageBenchmark.TileIndex = HeroDamageBenchmark.DEFAULT_TILE;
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
}
