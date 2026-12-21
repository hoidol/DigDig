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

    // (2026-12-21 사용자) 테스트3 = wave 20 · 용사 Lv.12 · 칸 (3,2) · 상성 무시 · 기본 공격만 (총 피해량)
    [UnityTest, Timeout(3600000)]
    public IEnumerator Test3_Wave20_Lv12_Tile32_NoDefence() => Run(20, GameSetting.SLIME_MAX_LEVEL, new Vector2Int(3, 2), true, false);

    IEnumerator Run(int wave, int level, Vector2Int? tile = null, bool ignoreDefence = false, bool useSkills = false)
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        HeroDamageBenchmark.TileIndex = tile ?? TILE;
        HeroDamageBenchmark.UseSkills = useSkills; // false = 기본 공격만
        HeroDamageBenchmark.TimeScaleOverride = 5f;
        HeroDamageBenchmark.EliteOffsets = null;
        HeroDamageBenchmark.ExtraEliteCount = 0;
        AbilityData[] heroes = GameTestUtil.Heroes();
        // (2026-12-21) 일부 용사 빼기: HERO_SKIP="DragonSlayer,FireMage" (용사 key에 들어간 글자, 쉼표로 여러 개)
        heroes = SkipHeroes(heroes, System.Environment.GetEnvironmentVariable("HERO_SKIP"));
        Assert.IsNotEmpty(heroes);
        HeroDamageBenchmark.Run(heroes, wave, level, false, true, ignoreDefence);
        while (HeroDamageBenchmark.IsRunning)
            yield return null;
        HeroDamageBenchmark.TimeScaleOverride = 0f;
        HeroDamageBenchmark.UseSkills = true;
        HeroDamageBenchmark.TileIndex = HeroDamageBenchmark.DEFAULT_TILE;
    }

    // 이터레이터 안 람다는 NRE가 나서 따로 (CoreDamageRun과 같은 문제)
    static AbilityData[] SkipHeroes(AbilityData[] heroes, string skip)
    {
        if (string.IsNullOrEmpty(skip))
            return heroes;
        var list = new System.Collections.Generic.List<AbilityData>();
        foreach (AbilityData h in heroes)
        {
            bool drop = false;
            foreach (string k in skip.Split(','))
                if (k.Trim() != "" && h != null && h.key != null && h.key.Contains(k.Trim()))
                    drop = true;
            if (!drop)
                list.Add(h);
        }
        return list.ToArray();
    }
}
