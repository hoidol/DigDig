using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-23) 엘리트·보스 처치 룬 보상: 보상 적립 → 브레이크타임 시작에 룬 3장 선택 창 → 칸 선택 → 새김
// 반드시 골라야 함(닫으면 룬 3장 화면으로), 고르는 동안 Next 숨김·레벨업 창 대기, 보상 2개면 연속으로 열림
public class RuneRewardPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator RuneReward_NextBreakTime()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Slime slime = Slime.Instance;
        var select = SelectRuneCanvas.Instance;
        Assert.IsTrue(GameManager.Instance.isBreakTime);

        // (2026-12-29) 2026-12-19 변경 반영: 룬 = wave가 끝나면 받는 보급품 → 브레이크타임이면 바로 창 (이전 = 처치 자리에 상자 → 다음 브레이크타임)
        //   필드 상자는 더 이상 안 생김 (RuneRewardChest는 테스트 패널에서만). 테스트는 상자 연출 생략(RewardIntroCanvas.SkipForTest)
        // 1) 룬 보상 2개 → 바로 첫 번째 창, 하나는 대기
        RuneRewardSystem.AddWaveReward();
        RuneRewardSystem.AddWaveReward();
        yield return WaitFrames(2);
        Assert.AreEqual(2, slime.pendingRuneRewards);
        Assert.IsTrue(RuneRewardSystem.IsOpen, "브레이크타임에 받은 룬 보상 창이 바로 안 열림");
        Assert.AreEqual(0, RuneRewardChest.Count, "필드 상자 없음");
        Assert.IsTrue(select.rewardChestRoot != null && select.rewardChestRoot.gameObject.activeInHierarchy, "창에 보상 상자 표시");
        Assert.AreEqual(select.rewardChestSprite, select.rewardChestImage.sprite);
        Assert.IsNotNull(select.rewardChestSprite, "씬에 상자 그림 연결");
        Assert.AreEqual(SelectRuneStep.SelectRune, select.step);
        var shown = select.selectRunePanels.Where(p => p.gameObject.activeSelf).ToList();
        Assert.AreEqual(RuneRewardSystem.CHOICE_COUNT, shown.Count, "룬 3장");
        var nextButton = Object.FindFirstObjectByType<MinionOfferSystem>().nextButton;
        Assert.IsFalse(nextButton.gameObject.activeSelf, "룬을 고르는 동안 Next 숨김");

        // 3) 레벨업은 룬 보상이 끝날 때까지 대기
        slime.AddExp(slime.MaxExp);
        yield return WaitFrames(2);
        Assert.IsFalse(InGame.LevelUpCanvas.Instance.gameObject.activeSelf, "룬 보상 중엔 레벨업 창 대기");

        // 4) 닫으려 해도 룬 3장 화면으로 (반드시 고름)
        select.CloseCanvas();
        yield return WaitFrames(1);
        Assert.IsTrue(select.gameObject.activeSelf && RuneRewardSystem.IsOpen, "룬 보상은 닫히지 않아야 함");

        // 5) 룬 고름 → 칸 선택 → 새김 → 두 번째 보상 창이 바로 열림
        RuneData rune = select.shownRunesForTest.First(d => !(d.runePrefab is PioneerTileRune));
        select.Selected(rune);
        Assert.AreEqual(SelectRuneStep.SelectTile, select.step);
        select.CloseCanvas(); // 칸 선택 취소 → 룬 3장으로
        Assert.AreEqual(SelectRuneStep.SelectRune, select.step, "칸 선택 취소 → 룬 선택으로");
        select.Selected(rune);
        Tile tile = TileManager.Instance.tiles.First(t => t.IsEmpty && t.CanAddTileRune && t.tileObject == null);
        MinionFieldController.Instance.tilePickCallback(tile);
        yield return WaitFrames(3);
        Assert.AreEqual(rune.key, (tile.tileRune as TileRune)?.key, "룬이 새겨지지 않음");
        Assert.AreEqual(1, slime.pendingRuneRewards);
        Assert.IsTrue(RuneRewardSystem.IsOpen, "보상이 남았으면 연속으로 열림");

        // 6) 두 번째 보상 → 끝나면 밀린 레벨업 창
        RuneData rune2 = select.shownRunesForTest.First(d => !(d.runePrefab is PioneerTileRune));
        select.Selected(rune2);
        Tile tile2 = TileManager.Instance.tiles.First(t => t != tile && t.IsEmpty && t.CanAddTileRune && t.tileObject == null);
        MinionFieldController.Instance.tilePickCallback(tile2);
        yield return WaitFrames(3);
        Assert.AreEqual(0, slime.pendingRuneRewards);
        Assert.IsFalse(RuneRewardSystem.IsOpen);
        Assert.IsFalse(select.gameObject.activeSelf);
        Assert.IsTrue(InGame.LevelUpCanvas.Instance.gameObject.activeSelf, "룬 보상이 끝나면 밀린 레벨업 창");
    }
}
