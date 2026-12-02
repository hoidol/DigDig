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

    // (2026-12-02) 용사 전부 × Lv.1~12, 미니언 없이 슬라임 혼자 칸 (3,3), wave 30, 엘리트·보스 없이, 상성 무시, 스킬 안 씀(기본 공격만)
    // 결과 = 테스트 복사본 Library/HeroDamageTest.json + Assets/MinionDamageTest/HeroDamage_{난이도}_Wave30_Tile33.xlsx
    [UnityTest, Timeout(5400000)]
    public IEnumerator Heroes_Wave30_Tile33_Lv1To12()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return HeroBody();
    }

    IEnumerator HeroBody()
    {
        var heroes = SlimeGrowthSetting.Instance.heroAbilities.Where(h => h != null && h.prefab is HeroSlimeAbility).ToList();
        Assert.IsNotEmpty(heroes);
        Debug.Log($"[HeroDamageRun] {heroes.Count}명: {string.Join(",", heroes.Select(h => h.key))}");
        HeroDamageBenchmark.TileIndex = TILE;
        HeroDamageBenchmark.UseSkills = false; // (2026-12-02 사용자) 스킬 빼고 기본 공격만
        HeroDamageBenchmark.Run(heroes, WAVE, Enumerable.Range(1, GameSetting.SLIME_MAX_LEVEL), enhanceSkills: false, withoutEliteBoss: true, ignoreDefence: true);
        Assert.IsTrue(HeroDamageBenchmark.IsRunning, "측정이 시작되지 않음");
        while (HeroDamageBenchmark.IsRunning)
        {
            EditorApplication.isPaused = false;
            yield return null;
        }
        HeroDamageBenchmark.TileIndex = MinionDamageBenchmark.DEFAULT_TILE;
        HeroDamageBenchmark.UseSkills = true;
    }

    IEnumerator Body(bool[] noDefenceCases)
    {
        var keys = MinionManager.Instance.minionDataDic.Values
            .Where(d => GameSetting.IsUsedMinion(d.key))
            .OrderBy(d => GameSetting.GetMinionOrder(d.key)).ThenBy(d => d.key).Select(d => d.key).ToList();
        Assert.IsNotEmpty(keys);
        Debug.Log($"[MinionDamageRun] {keys.Count}종: {string.Join(",", keys)}");
        MinionDamageBenchmark.TileIndex = TILE;
        foreach (bool noDefence in noDefenceCases)
        {
            MinionDamageBenchmark.Run(keys, WAVE, withoutEliteBoss: true, ignoreDefence: noDefence);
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
