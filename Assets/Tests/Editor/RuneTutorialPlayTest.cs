using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-07) 룬 튜토리얼: 룬 선택 창이 처음 열리면 시작 → 대화(룬 = 타일 강화) → 룬 고르기 → 칸 고르기 → 끝(완료 기록), 두 번째부터는 안 나옴
public class RuneTutorialPlayTest : InGamePlayTestBase
{
    [Ignore("(2026-12-26 사용자) 룬 튜토리얼을 꺼 둠 (TutorialManager.OFF_TYPES)")]
    [UnityTest]
    public IEnumerator Rune_RunToEnd()
    {
        if (!Application.isPlaying)
        {
            BeforeEnterPlayMode();
            SessionState.SetBool(TutorialManager.DISABLE_FOR_TEST_KEY, false);
            TutorialManager.SetCompleted(TutorialType.FirstPlay, true); // 첫 플레이는 건너뜀 (기록은 TearDown에서 복원)
            TutorialManager.SetCompleted(TutorialType.Rune, false);
            yield return new EnterPlayMode();
        }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Assert.IsFalse(TutorialManager.Instance.IsPlaying, "룬 창을 열기 전에 튜토리얼이 시작됨");
        SelectRuneCanvas select = SelectRuneCanvas.Instance;
        select.OpenRuneReward(RuneRewardSystem.PickChoices(), null);
        yield return WaitFrames(2);

        Tutorial tutorial = TutorialManager.Instance.CurrentTutorial;
        Assert.IsNotNull(tutorial, "룬 창이 열렸는데 룬 튜토리얼이 시작되지 않음");
        Assert.AreEqual(TutorialType.Rune, tutorial.tutorialType);
        GameObject tutorialObject = tutorial.gameObject;

        // 1) 대화
        current = "대화";
        Assert.IsInstanceOf<DialogueTutorialStep>(tutorial.CurrentStep);
        Assert.IsTrue(tutorial.canvas.dialogueObject.activeInHierarchy, "대화창이 안 보임");
        Assert.IsFalse(tutorial.canvas.speakerNameText != null && tutorial.canvas.speakerNameText.gameObject.activeSelf, "화자 이름이 보임");
        while (tutorial.CurrentStep is DialogueTutorialStep)
        {
            tutorial.canvas.dialogueTouchButton.onClick.Invoke();
            yield return WaitFrames(1);
        }

        // 2) 룬 고르기
        current = "룬 고르기";
        Assert.IsInstanceOf<WaitRuneSelectTutorialStep>(tutorial.CurrentStep);
        Assert.IsFalse(tutorial.canvas.blockObject.activeSelf, "화면 블록이 안 풀림");
        Assert.IsTrue(tutorial.canvas.hintObject.activeInHierarchy, "안내가 안 보임");
        RuneData rune = select.shownRunesForTest.First(d => !(d.runePrefab is PioneerTileRune));
        select.Selected(rune);
        yield return WaitFrames(2);

        // 3) 칸 고르기
        current = "칸 고르기";
        Assert.AreEqual(WaitRuneSelectTutorialStep.WaitFor.PickTile, ((WaitRuneSelectTutorialStep)tutorial.CurrentStep).waitFor);
        Assert.AreEqual(TranslateManager.GetText("Tutorial_RuneTile"), tutorial.canvas.hintText.text);
        Tile tile = TileManager.Instance.tiles.First(t => t.IsEmpty && t.CanAddTileRune && t.tileObject == null);
        MinionFieldController.Instance.tilePickCallback(tile);
        yield return WaitFrames(3);
        Assert.AreEqual(rune.key, (tile.tileRune as TileRune)?.key, "룬이 새겨지지 않음");

        Assert.IsFalse(TutorialManager.Instance.IsPlaying, "튜토리얼이 끝나지 않음");
        Assert.IsTrue(TutorialManager.IsCompleted(TutorialType.Rune), "완료 기록 없음");
        Assert.IsTrue(tutorialObject == null, "끝난 튜토리얼 오브젝트가 삭제되지 않음");

        // 두 번째부터는 안 나옴
        current = "두 번째";
        select.OpenRuneReward(RuneRewardSystem.PickChoices(), null);
        yield return WaitFrames(2);
        Assert.IsFalse(TutorialManager.Instance.IsPlaying, "두 번째 룬 창에서 튜토리얼이 또 나옴");
        select.Selected(select.shownRunesForTest.First(d => !(d.runePrefab is PioneerTileRune)));
        Tile tile2 = TileManager.Instance.tiles.First(t => t != tile && t.IsEmpty && t.CanAddTileRune && t.tileObject == null);
        MinionFieldController.Instance.tilePickCallback(tile2);
        yield return WaitFrames(2);
    }
}
