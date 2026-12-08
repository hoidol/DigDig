using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-08 사용자) 모든 용사 비교: 미니언 없이 용사 혼자 칸 (3,3), 스킬 안 씀(기본 공격만), 용사를 한 명씩 차례로, 엘리트·보스 없음, 5배속
//   테스트1 = wave 1 · 용사 Lv.1 / 테스트2 = wave 6 · 용사 Lv.12
// 결과 = 콘솔 [HeroDamage] 줄 + Assets/MinionDamageTest/HeroDamage_*.xlsx
// 실행: unity cmd --project-path ~/KingSlime-Test test run --mode editor --filter "HeroCompareRun" --include-explicit true --async-tests true
[Explicit]
public class HeroCompareRun : InGamePlayTestBase
{
    static readonly Vector2Int TILE = new Vector2Int(3, 3);

    [UnityTest, Timeout(3600000)]
    public IEnumerator Test1_Wave1_Lv1() => Run(1, 1);

    [UnityTest, Timeout(3600000)]
    public IEnumerator Test2_Wave6_Lv12() => Run(6, GameSetting.SLIME_MAX_LEVEL);

    IEnumerator Run(int wave, int level)
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        HeroDamageBenchmark.TileIndex = TILE;
        HeroDamageBenchmark.UseSkills = false; // 스킬 안 씀 = 기본 공격만
        HeroDamageBenchmark.TimeScaleOverride = 5f;
        HeroDamageBenchmark.EliteOffsets = null;
        HeroDamageBenchmark.ExtraEliteCount = 0;
        AbilityData[] heroes = GameTestUtil.Heroes();
        Assert.IsNotEmpty(heroes);
        HeroDamageBenchmark.Run(heroes, wave, level, false, true, false);
        while (HeroDamageBenchmark.IsRunning)
            yield return null;
        HeroDamageBenchmark.TimeScaleOverride = 0f;
        HeroDamageBenchmark.UseSkills = true;
        HeroDamageBenchmark.TileIndex = MinionDamageBenchmark.DEFAULT_TILE;
    }
}
