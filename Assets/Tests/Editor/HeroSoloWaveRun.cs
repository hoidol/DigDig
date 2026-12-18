using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-07 사용자) 용사 혼자 wave를 버티는지 눈으로 보기: 용사 Lv.12 · 스킬 안 씀 · 미니언 없음 · wave 6 · 5배속, 용사 순서대로
// 슬라임 체력은 계속 채움(죽지 않게) → "클리어" = 경로 끝까지 간 적 0 (놓친 적 1마리 = 실제 게임에서 슬라임 피해 1)
// 실행(테스트 복사본 에디터를 열어 두면 Game 창에서 볼 수 있음, Explicit이라 --include-explicit true 필요):
//   unity cmd --project-path ~/KingSlime-Test test run --mode editor --filter "HeroSoloWaveRun" --include-explicit true --async-tests true
// 결과 = 콘솔 [HeroDamage] 줄 + Assets/MinionDamageTest/HeroDamage_*.xlsx
// 바뀐 용사만 돌리려면 KEYS에 HeroData key(Knight 등)를 넣음 (비우면 전체)
[Explicit]
public class HeroSoloWaveRun : InGamePlayTestBase
{
    static readonly Vector2Int TILE = new Vector2Int(3, 2);
    static readonly string[] KEYS = { "Knight", "GuardianShield", "FireMage", "DragonSlayer" };

    [UnityTest, Timeout(3600000)]
    public IEnumerator Heroes_Lv12_NoSkill_Wave6_x5()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        HeroDamageBenchmark.TileIndex = TILE;
        HeroDamageBenchmark.UseSkills = false;
        HeroDamageBenchmark.TimeScaleOverride = 5f;
        HeroDamageBenchmark.EliteOffsets = null;
        HeroDamageBenchmark.ExtraEliteCount = 0;
        AbilityData[] heroes = GameTestUtil.Heroes();
        if (KEYS.Length > 0)
            heroes = heroes.Where(h => KEYS.Any(k => h.key == "Hero" + k)).ToArray();
        Assert.IsNotEmpty(heroes, "용사 key 확인");
        HeroDamageBenchmark.Run(heroes, 6, GameSetting.SLIME_MAX_LEVEL, false, true, false);
        while (HeroDamageBenchmark.IsRunning)
            yield return null;
        HeroDamageBenchmark.TimeScaleOverride = 0f;
        HeroDamageBenchmark.UseSkills = true;
        HeroDamageBenchmark.TileIndex = HeroDamageBenchmark.DEFAULT_TILE;
    }
}
