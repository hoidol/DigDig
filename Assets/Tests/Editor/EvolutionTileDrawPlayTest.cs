using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// 진화 타일 뽑기 (CLAUDE.md "타일 아이템"): 진화 안 한 최대 레벨 슬라임 수 > 진화 타일 수일 때만,
// 뽑기마다 40%로 선택지 3개에 확정 등장. 같으면 안 나옴
public class EvolutionTileDrawPlayTest : InGamePlayTestBase
{
    const string KEY = "EvolutionTile";
    const int DRAWS = 300;

    [Test]
    public void Rule_CountLimit()
    {
        Assert.IsTrue(EvolutionTileRune.CanDrawFor(5, 4), "5마리 / 4개 → 등장 가능");
        Assert.IsFalse(EvolutionTileRune.CanDrawFor(5, 5), "5마리 / 5개 → 안 나옴");
        Assert.IsFalse(EvolutionTileRune.CanDrawFor(5, 6), "5마리 / 6개 → 안 나옴");
        Assert.IsFalse(EvolutionTileRune.CanDrawFor(0, 0), "최대 레벨 슬라임 없음");
        Assert.AreEqual(40f, EvolutionTileRune.DRAW_CHANCE);
    }

    [UnityTest]
    public IEnumerator Draw_ChanceAndLimit()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Draw_ChanceAndLimitBody();
    }

    // (2026-12-29) 진화 = Lv.5 합성으로 (진화 룬 아님). 진화 룬은 RuneData.csv에 행이 없음 → 룬 뽑기에 안 나옴
    //   (2026-11-30부터 룬 후보 = 시트에 행이 있는 룬만, RuneData.inSheet). 아래 40% 규칙(Rule_CountLimit)은 코드에 남아 있어 그대로 검사
    IEnumerator Draw_ChanceAndLimitBody()
    {
        RuneData data = RuneManager.Instance.GetRuneData(KEY);
        Assume.That(data != null && !data.inSheet, "진화 룬이 시트에 다시 들어오면 이전 검사(약 40% 등장)로 되돌리기");
        MinionFieldController.Instance.minionMaxCount = 99;
        SpawnMinion("Ice", GetFreeTile(), MinionData.MAX_MERGE_LEVEL);
        SpawnMinion("Ice", GetFreeTile(), MinionData.MAX_MERGE_LEVEL);
        yield return WaitFrames(2);
        Assert.AreEqual(2, EvolutionTileRune.EvolvableMinionCount);
        Assert.AreEqual(0, CountAppear(), "시트에 없는 진화 룬이 뽑기에 나옴");
        AssertNoErrors();
    }

    // 뽑기 DRAWS번 중 선택지 3개에 진화 타일이 든 횟수
    static int CountAppear()
    {
        int n = 0;
        for (int i = 0; i < DRAWS; i++)
            if (RuneManager.Instance.GetDrawTileRunes(SelectRuneCanvas.SELECT_ITEM_COUNT).Any(d => d.key == KEY))
                n++;
        return n;
    }
}
