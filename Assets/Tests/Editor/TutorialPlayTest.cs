using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// 첫 플레이 튜토리얼(TutorialManager가 FirstPlayTutorial 프리팹을 생성)을 처음부터 끝까지 진행
// (2026-11-30) Wave 1 브레이크타임: 슬라임 드래그 → 카드(Orbit·Flame·Lightning) 중 Orbit 드래그 소환 → Start Wave
//              Wave 2 브레이크타임: 레벨업 버튼 2번 → 레벨업 창(용사 → 스탯 화면 → 미니언 강화) → Orbit 카드를 필드 Orbit 위로 합성
// 대화는 대화창 터치, 슬라임 이동은 드롭(MinionFieldController.DropAt), 카드는 TryPlace, 버튼은 onClick, wave 1은 StopWaveForTest로 끝냄
// 확인: 블록 순서대로 진행 / 슬라임 칸 / 카드 종·지정 칸에만 놓임 / Orbit 소환·합성 / 레벨업 / 끝나면 완료 기록·오브젝트 삭제
public class TutorialPlayTest : InGamePlayTestBase
{
    const float STEP_TIMEOUT = 20f; // 실시간(초), 블록 하나

    static readonly MethodInfo DROP_AT = typeof(MinionFieldController).GetMethod("DropAt",
        BindingFlags.NonPublic | BindingFlags.Instance);

    [UnityTest]
    public IEnumerator FirstPlay_RunToEnd()
    {
        if (!Application.isPlaying)
        {
            BeforeEnterPlayMode();
            SessionState.SetBool(TutorialManager.DISABLE_FOR_TEST_KEY, false); // 이 테스트만 튜토리얼 켬
            TutorialManager.SetCompleted(TutorialType.FirstPlay, false);        // 완료 기록은 TearDown에서 복원
            yield return new EnterPlayMode();
        }
        yield return WaitUntilReady(() => TutorialManager.Instance != null && TutorialManager.Instance.IsPlaying, "튜토리얼이 시작되지 않음");
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Tutorial tutorial = TutorialManager.Instance.CurrentTutorial;
        Assert.AreEqual(TutorialType.FirstPlay, tutorial.tutorialType);
        Assert.AreEqual(1, Object.FindObjectsByType<Tutorial>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "튜토리얼은 매니저가 만든 하나만 있어야 함 (씬에 두지 않음)");
        Assert.IsNotNull(DROP_AT, "MinionFieldController.DropAt 없음");
        GameObject tutorialObject = tutorial.gameObject;
        var steps = tutorial.steps.ToList();
        int startWaveIdx = steps.FindIndex(s => s is StartWaveTutorialStep);

        for (int i = 0; i < steps.Count; i++)
        {
            TutorialStep step = steps[i];
            current = $"{i:00} {step.GetType().Name} ({step.name})";
            double timeout = EditorApplication.timeSinceStartup + STEP_TIMEOUT + (step is MoveSlimeTutorialStep delayed ? delayed.startDelay : 0f);
            while (tutorial != null && tutorial.CurrentStep == step)
            {
                Assert.Less(EditorApplication.timeSinceStartup, timeout, $"{current} 블록이 끝나지 않음");
                if (startWaveIdx > i)
                    Assert.IsFalse(GameManager.Instance.isPlaying, $"{current}: wave 시작 블록 전에 wave가 시작됨");
                MinionOfferSystem offer = MinionOfferSystem.Instance;

                switch (step)
                {
                    case DialogueTutorialStep:
                        if (tutorial.canvas.dialogueObject.activeInHierarchy)
                            tutorial.canvas.dialogueTouchButton.onClick.Invoke();
                        break;
                    case MoveSlimeTutorialStep move:
                        if (move.startDelay > 0f && !tutorial.canvas.finger.gameObject.activeInHierarchy)
                            break; // (2026-12-07) 기다리는 동안 (안내 전)
                        Assert.IsFalse(tutorial.canvas.blockObject.activeSelf, $"{current}: 화면 블록이 안 풀림");
                        Assert.IsTrue(tutorial.canvas.finger.gameObject.activeInHierarchy, $"{current}: 손 안내가 안 나옴");
                        yield return Drop(Slime.Instance, TileManager.Instance.GetTile(move.targetTileIndex));
                        break;
                    case MoveMinionTutorialStep moveMinion: // (2026-12-26)
                        moveMinion.DropForTest();
                        yield return WaitFrames(3);
                        break;
                    case PlaceOfferCardTutorialStep place:
                    {
                        int idx = offer.FindHandIdx(place.minionKey);
                        if (idx < 0)
                            break;
                        Tile target = FindCardTarget(place);
                        Assert.IsNotNull(target, $"{current}: 카드를 놓을 칸 없음");
                        Tile wrong = TileManager.Instance.GetRandomEmptyTile();
                        if (wrong != null && wrong != target)
                            Assert.IsFalse(offer.TryPlace(idx, wrong.transform.position), $"{current}: 지정 칸이 아닌 곳에 카드가 놓임");
                        int other = offer.hand.FindIndex(c => c != null && c.key != place.minionKey);
                        if (other >= 0)
                            Assert.IsFalse(offer.CanDragCard(other), $"{current}: 다른 카드도 드래그 가능");
                        placeTarget = target;
                        Assert.IsTrue(offer.TryPlace(idx, target.transform.position), $"{current}: 카드 놓기 실패");
                        yield return WaitFrames(3);
                        break;
                    }
                    case ClickCardInfoTutorialStep clickInfo: // (2026-12-29) 2026-12-21 추가 블록: 카드를 눌러 설명이 뜨면 잠깐 뒤 다음
                    {
                        int idx = offer.FindHandIdx(clickInfo.minionKey);
                        if (idx < 0 || offer.cardInfo.ShownHandIdx == idx)
                            break; // 설명이 떴으면 afterShowDelay(실제 시간) 기다림
                        MinionOfferCard card = offer.GetCardObject(idx);
                        Assert.IsNotNull(card, $"{current}: 카드 오브젝트 없음");
                        card.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                        yield return WaitFrames(2);
                        Assert.AreEqual(idx, offer.cardInfo.ShownHandIdx, $"{current}: 카드를 눌러도 설명이 안 뜸");
                        break;
                    }
                    case PressNextWaveTutorialStep:
                        if (offer.nextButton.gameObject.activeInHierarchy)
                        {
                            offer.nextButton.onClick.Invoke();
                            yield return WaitFrames(2);
                            Assert.IsFalse(YesOrNoCanvas.Instance != null && YesOrNoCanvas.Instance.gameObject.activeInHierarchy, $"{current}: Next 확인 팝업이 뜸");
                        }
                        break;
                    case FocusTutorialStep focusStep: // (2026-12-06) 포커스 안내 = 화면 터치로 넘김 (테스트는 바로 완료)
                        Assert.IsTrue(tutorial.canvas.IsFocusing, $"{current}: 포커스가 안 나옴");
                        focusStep.Complete();
                        break;
                    case WaitTutorialStep wait: // (2026-12-06) 20초 대기 블록은 기다리지 않고 넘김
                        wait.StopAllCoroutines();
                        wait.Complete();
                        break;
                    case PressSpeedUpTutorialStep speed: // (2026-12-06) 배속 버튼이 보이고 눌러서 2배가 되면 다음
                    {
                        SpeedUpButton btn = Object.FindObjectOfType<SpeedUpButton>();
                        Assert.IsNotNull(btn, $"{current}: 배속 버튼이 안 보임");
                        btn.OnClickedBtn();
                        yield return WaitFrames(1);
                        break;
                    }
                    case WaitBreakTimeTutorialStep:
                        Slime.Instance.health.curHp = Slime.Instance.health.MaxHp;
                        if (!GameManager.Instance.isBreakTime)
                            GameManager.Instance.StopWaveForTest();
                        break;
                    case BuyExpTutorialStep:
                        offer.expBuyPanel.buyButton.onClick.Invoke();
                        expBuyCount++;
                        yield return WaitFrames(2);
                        break;
                    case WaitLevelUpTutorialStep:
                        yield return PickLevelUp();
                        break;
                    case WaitWaveStartTutorialStep: // (2026-12-07) 안내 없이 플레이어가 Start를 누름
                        Assert.IsFalse(tutorial.canvas.blockObject.activeSelf, $"{current}: 화면 블록이 안 풀림");
                        if (offer.nextButton.gameObject.activeInHierarchy)
                        {
                            offer.nextButton.onClick.Invoke();
                            yield return WaitFrames(2);
                            if (YesOrNoCanvas.Instance != null && YesOrNoCanvas.Instance.gameObject.activeInHierarchy)
                                YesOrNoCanvas.Instance.OnClickedYes();
                        }
                        break;
                    case MergeMinionTutorialStep merge:
                        Tile from = TileManager.Instance.GetTile(merge.fromTileIndex);
                        if (from.tileObject is Minion fromMinion)
                            yield return Drop(fromMinion, TileManager.Instance.GetTile(merge.toTileIndex));
                        break;
                }
                yield return WaitRealtime(0.05f);
            }

            if (step is MoveSlimeTutorialStep moved)
                Assert.AreSame(TileManager.Instance.GetTile(moved.targetTileIndex), TileManager.Instance.GetTile(Slime.Instance), $"{current}: 슬라임이 목표 칸에 없음");
            if (step is SetSlimeTileTutorialStep set)
                Assert.AreSame(TileManager.Instance.GetTile(set.tileIndex), TileManager.Instance.GetTile(Slime.Instance), $"{current}: 슬라임이 지정 칸에 없음");
            if (step is StartWaveTutorialStep)
                Assert.IsTrue(GameManager.Instance.isPlaying, $"{current}: wave가 시작되지 않음");
            if (step is SpawnMinionTutorialStep spawned) // (2026-11-20) 버튼 없이 바로 소환
            {
                Minion minion = TileManager.Instance.GetTile(spawned.tileIndex).tileObject as Minion;
                Assert.IsNotNull(minion, $"{current}: 소환이 {spawned.tileIndex} 칸에 없음");
                Assert.AreEqual(spawned.minionKey, minion.key, $"{current}: 소환 종");
                Assert.AreEqual(0, minion.mergeLevel, $"{current}: 소환 레벨");
            }
            if (step is SetOfferCardsTutorialStep cardsStep)
                CollectionAssert.AreEqual(cardsStep.minionKeys, MinionOfferSystem.Instance.hand.Select(c => c?.key).ToList(), $"{current}: 카드 종");
            if (step is PlaceOfferCardTutorialStep placed)
            {
                Minion minion = placeTarget.tileObject as Minion;
                Assert.IsNotNull(minion, $"{current}: 카드 미니언이 칸에 없음");
                Assert.AreEqual(placed.minionKey, minion.key, $"{current}: 카드 미니언 종");
                Assert.AreEqual(placed.mergeWithField ? 1 : 0, minion.mergeLevel, $"{current}: 소환/합성 레벨");
                Assert.IsNull(MinionOfferSystem.Instance.cardDropFilter, $"{current}: 카드 제한이 남음");
            }
            if (step is WaitBreakTimeTutorialStep waited)
                Assert.IsTrue(GameManager.Instance.isBreakTime && GameManager.Instance.breakTimeNextWaveIdx >= waited.minNextWaveIdx, $"{current}: 브레이크타임 아님");
            if (step is BuyExpTutorialStep buyStep)
            {
                if (buyStep.buyCount > 0) // (2026-12-07) 1번 사고 → 주사위 코인 안내 → 한 번 더
                {
                    Assert.AreEqual(buyStep.buyCount, expBuyCount, $"{current}: {buyStep.buyCount}번 사고 다음 단계");
                    Assert.AreEqual(0, Slime.Instance.lv, $"{current}: 아직 레벨업 전");
                }
                else
                {
                    Assert.AreEqual(2, expBuyCount, $"{current}: 레벨업 버튼 2번에 레벨업");
                    Assert.AreEqual(1, Slime.Instance.lv, $"{current}: 슬라임 Lv.1");
                }
            }
            if (step is WaitWaveStartTutorialStep)
                Assert.IsTrue(GameManager.Instance.isPlaying && !GameManager.Instance.isBreakTime, $"{current}: wave가 시작되지 않음");
            if (step is WaitLevelUpTutorialStep)
                Assert.AreEqual(0, Slime.Instance.pendingLevelUps, $"{current}: 레벨업이 남음");
            if (step is MergeMinionTutorialStep m)
            {
                Minion merged = TileManager.Instance.GetTile(m.toTileIndex).tileObject as Minion;
                Assert.IsNotNull(merged, $"{current}: 합성 결과가 대상 칸에 없음");
                Assert.AreEqual(1, merged.mergeLevel, $"{current}: 합성 결과 레벨");
                Assert.IsNull(TileManager.Instance.GetTile(m.fromTileIndex).tileObject, $"{current}: 끌어온 칸이 비지 않음");
            }
        }

        yield return WaitFrames(2);
        Assert.IsFalse(TutorialManager.Instance.IsPlaying, "튜토리얼이 끝나지 않음");
        Assert.IsTrue(TutorialManager.IsCompleted(TutorialType.FirstPlay), "완료 기록 없음");
        Assert.IsTrue(tutorialObject == null, "끝난 튜토리얼 오브젝트(Canvas 포함)가 삭제되지 않음");
        Assert.IsTrue(GameManager.Instance.isPlaying, "튜토리얼 뒤 wave 진행 안 됨");
        Assert.IsNull(MinionFieldController.Instance.dragFilter, "드래그 제한이 남음");
    }

    Tile placeTarget;
    int expBuyCount;

    static Tile FindCardTarget(PlaceOfferCardTutorialStep place)
    {
        if (place.mergeWithField)
            return TileManager.Instance.tiles.FirstOrDefault(t => t.tileObject is Minion m && m.key == place.minionKey && m.mergeLevel == 0);
        Tile tile = TileManager.Instance.GetTile(place.targetTileIndex);
        return tile != null && tile.IsEmpty ? tile : null;
    }

    // 레벨업 창: 용사 카드 → 스탯 변화 확인 → (용사 강화) → 미니언 강화 카드, 밀린 레벨업이 없어질 때까지
    static IEnumerator PickLevelUp()
    {
        var canvas = InGame.LevelUpCanvas.Instance;
        if (canvas == null || !canvas.gameObject.activeSelf)
            yield break;
        yield return new WaitForSecondsRealtime(1f); // 카드 튀어나오는 연출 중엔 클릭 무시
        var es = UnityEngine.EventSystems.EventSystem.current;
        switch (canvas.CurrentStep)
        {
            case InGame.LevelUpCanvas.Step.Hero:
                var heroCard = canvas.heroSelectCards.First(c => c != null && c.gameObject.activeInHierarchy);
                UnityEngine.EventSystems.ExecuteEvents.Execute(heroCard.gameObject, new UnityEngine.EventSystems.PointerEventData(es), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                break;
            case InGame.LevelUpCanvas.Step.StatChange:
                canvas.statScreenConfirmButton.onClick.Invoke();
                break;
            default:
                canvas.levelUpStatPanels.First(p => p.gameObject.activeSelf).OnClickedSelect();
                break;
        }
        yield return WaitFrames(2);
    }

    static GameObject RaycastTop(Vector2 screenPos)
    {
        var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        var data = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = screenPos };
        UnityEngine.EventSystems.EventSystem.current.RaycastAll(data, results);
        return results.Count > 0 ? results[0].gameObject : null;
    }

    static IEnumerator Drop(ITileObject source, Tile target)
    {
        Vector3 origin = source.Transform.position;
        source.StartDrag();
        source.Transform.position = target.transform.position;
        DROP_AT.Invoke(MinionFieldController.Instance, new object[] { source, target.transform.position, origin });
        yield return WaitFrames(3);
    }
}
