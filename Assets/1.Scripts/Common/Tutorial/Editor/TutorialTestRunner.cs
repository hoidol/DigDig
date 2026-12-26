using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// (2026-12-26 사용자) 튜토리얼 창(TutorialWindow)의 플레이 담당
// - Play(종류, 단계): 지금 열린 씬은 그대로 두고 InGame으로 플레이 → 그 튜토리얼이 나오는 상황을 만들고(룬 창 열기·엘리트 wave·첫 스킬을 얻은 용사)
//   → 고른 단계 앞까지 플레이어 조작을 대신해 자동으로 넘김
// - 이 창으로 플레이하는 동안은 고른 종류만 나오고, 완료 기록·BuildSetting.skipTutorial은 보지도 바꾸지도 않음
// 단계 종류를 새로 만들면 SkipStep에 "플레이어 대신 할 일"을 추가 (없으면 그냥 다음 단계로 넘김)
[InitializeOnLoad]
public static class TutorialTestRunner
{
    const string TARGET_KEY = "TutorialTest.TargetStep";   // 이 단계 앞까지 자동 진행 (0 = 안 함)
    const string SCENE_CHANGED_KEY = "TutorialTest.SceneChanged";
    const string PREV_SCENE_KEY = "TutorialTest.PrevStartScene";
    const string INGAME_SCENE_PATH = "Assets/4.Scenes/InGame.unity";
    const double STEP_TIMEOUT = 20;

    static double nextActionTime;
    static double stepStartTime;
    static TutorialStep watchedStep;
    static GameManager oldGame;      // 플레이 중 다시 시작: 이 판이 사라질 때까지 기다림
    static GameManager preparedGame; // 상황을 이미 만든 판

    public static bool IsActive => TutorialManager.ForcedType != TutorialType.None;
    public static int TargetStep
    {
        get => SessionState.GetInt(TARGET_KEY, 0);
        private set => SessionState.SetInt(TARGET_KEY, value);
    }

    static TutorialTestRunner()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Tick;
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            Clear();
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredEditMode)
            Clear();
    }

    static void Clear()
    {
        SessionState.EraseInt(TutorialManager.FORCE_TYPE_KEY);
        SessionState.EraseInt(TARGET_KEY);
        TutorialManager.forcedTypeDone = false;
        oldGame = preparedGame = null;
        watchedStep = null;
        if (!SessionState.GetBool(SCENE_CHANGED_KEY, false))
            return;
        string prev = SessionState.GetString(PREV_SCENE_KEY, "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prev) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prev);
        SessionState.EraseBool(SCENE_CHANGED_KEY);
        SessionState.EraseString(PREV_SCENE_KEY);
    }

    // targetStep = 여기부터 직접 해 봄 (앞 단계는 자동). 플레이 중이면 InGame을 처음부터 다시
    public static void Play(TutorialType type, int targetStep)
    {
        if (!EditorApplication.isPlaying)
        {
            if (EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed)
            {
                Debug.LogWarning("[Tutorial] 컴파일 중이거나 컴파일 에러가 있어 플레이할 수 없음");
                return;
            }
            SceneAsset scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(INGAME_SCENE_PATH);
            if (scene == null)
            {
                Debug.LogError($"[Tutorial] 씬 없음: {INGAME_SCENE_PATH}");
                return;
            }
            if (!SessionState.GetBool(SCENE_CHANGED_KEY, false))
            {
                SceneAsset prev = EditorSceneManager.playModeStartScene;
                SessionState.SetString(PREV_SCENE_KEY, prev != null ? AssetDatabase.GetAssetPath(prev) : "");
                SessionState.SetBool(SCENE_CHANGED_KEY, true);
            }
            EditorSceneManager.playModeStartScene = scene;
        }

        SessionState.SetInt(TutorialManager.FORCE_TYPE_KEY, (int)type);
        TargetStep = targetStep;
        TutorialManager.forcedTypeDone = false;
        watchedStep = null;
        preparedGame = null;

        if (!EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = true;
            return;
        }
        if (TutorialManager.Instance != null)
            TutorialManager.Instance.StopForTest();
        oldGame = GameManager.Instance;
        Time.timeScale = 1f;
        SceneManager.LoadScene("InGame");
    }

    // 게임 상태는 그대로 두고, 방금 고친 프리팹으로 이 단계부터 다시
    public static void ReplayFrom(TutorialType type, int step)
    {
        if (!Application.isPlaying || TutorialManager.Instance == null || GameManager.Instance == null)
            return;
        SessionState.SetInt(TutorialManager.FORCE_TYPE_KEY, (int)type);
        TargetStep = 0;
        TutorialManager.forcedTypeDone = false;
        preparedGame = GameManager.Instance; // 상황을 새로 만들지 않음
        TutorialManager.Instance.BeginForTest(type, step);
    }

    // 지금 단계를 플레이어 대신 하고 다음 단계로
    public static void SkipCurrent()
    {
        Tutorial tutorial = Current;
        if (tutorial == null)
            return;
        TargetStep = tutorial.StepIdx + 1;
        nextActionTime = 0;
        watchedStep = null;
    }

    public static void CancelSkip() => TargetStep = 0;

    public static Tutorial Current => Application.isPlaying && TutorialManager.Instance != null ? TutorialManager.Instance.CurrentTutorial : null;

    static void Tick()
    {
        if (!Application.isPlaying || EditorApplication.isPaused || !IsActive)
            return;
        double now = EditorApplication.timeSinceStartup;
        if (now < nextActionTime)
            return;
        nextActionTime = now + 0.1;

        GameManager gm = GameManager.Instance;
        if (gm == null || gm == oldGame || TutorialManager.Instance == null)
            return;
        oldGame = null;

        Tutorial tutorial = TutorialManager.Instance.CurrentTutorial;
        if (tutorial == null)
        {
            if (preparedGame != gm && !TutorialManager.forcedTypeDone && gm.IsGameStarted)
                PrepareSituation(gm);
            return;
        }
        AutoSkip(tutorial, now);
    }

    // 튜토리얼이 시작되는 상황 만들기 (FirstPlay는 판이 시작될 때 알아서 나옴)
    static void PrepareSituation(GameManager gm)
    {
        TutorialType type = TutorialManager.ForcedType;
        if (type == TutorialType.FirstPlay)
        {
            preparedGame = gm;
            return;
        }
        if (!gm.isBreakTime || Slime.Instance == null || (FadeCanvs.Instance != null && FadeCanvs.Instance.gameObject.activeInHierarchy))
            return;
        preparedGame = gm;

        // 지난 판 실패 광고 팝업이 떠 있으면 닫음
        if (RetryEnergyBuff.OfferedThisGame && YesOrNoCanvas.Instance != null && YesOrNoCanvas.Instance.gameObject.activeInHierarchy)
            YesOrNoCanvas.Instance.OnClickedNo();

        switch (type)
        {
            case TutorialType.Rune:
                SelectRuneCanvas.Instance.OpenRuneReward(RuneRewardSystem.PickChoices(), null);
                break;
            case TutorialType.Elite:
                int eliteIdx = Enumerable.Range(0, GameSetting.LAST_WAVE).First(i => GameManager.GetWaveType(i) == WaveType.Elite);
                gm.GoToBreakTimeForTest(eliteIdx);
                gm.EndBreakTime();
                break;
            case TutorialType.Skill:
                HeroSlimeAbility hero = GameTestUtil.EquipHero(GameTestUtil.Heroes().FirstOrDefault(), LevelUpChoiceRule.GetSkillUnlockLevel(0), false);
                gm.EndBreakTime();
                if (hero == null)
                    Debug.LogError("[Tutorial] 용사를 장착하지 못해 스킬 튜토리얼을 시작할 수 없음");
                break;
            default:
                TutorialManager.Instance.BeginForTest(type, 0); // 새 종류: 상황 없이 바로 시작
                break;
        }
    }

    static void AutoSkip(Tutorial tutorial, double now)
    {
        if (TargetStep <= 0)
            return;
        TutorialStep step = tutorial.CurrentStep;
        if (step == null || tutorial.StepIdx >= TargetStep)
        {
            TargetStep = 0;
            watchedStep = null;
            return;
        }
        if (step != watchedStep)
        {
            watchedStep = step;
            stepStartTime = now;
        }
        else if (now - stepStartTime > STEP_TIMEOUT)
        {
            Debug.LogWarning($"[Tutorial] 자동 진행이 '{step.name}' 단계에서 멈춤 → 여기부터 직접 진행하세요");
            TargetStep = 0;
            return;
        }
        SkipStep(tutorial, step, now);
    }

    // 플레이어가 할 일을 대신 함. 결과가 다음 프레임에 나오는 단계는 스스로 끝나길 기다림 (0.1초마다 다시 불림)
    static void SkipStep(Tutorial tutorial, TutorialStep step, double now)
    {
        GameManager gm = GameManager.Instance;
        MinionOfferSystem offer = MinionOfferSystem.Instance;
        switch (step)
        {
            // 스스로 끝나는 단계
            case WaitFadeEndTutorialStep:
                return;

            case MoveSlimeTutorialStep move:
                Tile slimeTile = TileManager.Instance.GetTile(move.targetTileIndex);
                if (slimeTile != null)
                    SetSlimeTileTutorialStep.PlaceSlime(slimeTile);
                break;

            case MoveMinionTutorialStep moveMinion:
                moveMinion.DropForTest();
                return;

            case PlaceOfferCardTutorialStep place:
            {
                int idx = offer.FindHandIdx(place.minionKey);
                if (idx < 0 || offer.cardDropFilter == null)
                    return; // 이미 놓음
                Tile target = TileManager.Instance.tiles.FirstOrDefault(t => t != null && offer.cardDropFilter(idx, t));
                if (target != null)
                    offer.TryPlace(idx, target.transform.position);
                return;
            }

            case PressNextWaveTutorialStep:
            case WaitWaveStartTutorialStep:
                gm.EndBreakTime();
                return;

            case WaitBreakTimeTutorialStep:
                if (!gm.isBreakTime)
                    gm.StopWaveForTest();
                return;

            case BuyExpTutorialStep:
                offer.expBuyPanel.buyButton.onClick.Invoke();
                return;

            case WaitLevelUpTutorialStep:
                PickLevelUp();
                nextActionTime = now + 1; // 카드가 튀어나오는 연출 중엔 클릭이 무시됨
                return;

            case WaitRuneSelectTutorialStep rune:
                PickRune(rune);
                return;

            case MergeMinionTutorialStep merge:
                Minion from = TileManager.Instance.GetTile(merge.fromTileIndex)?.tileObject as Minion;
                Minion to = TileManager.Instance.GetTile(merge.toTileIndex)?.tileObject as Minion;
                if (from != null && to != null)
                {
                    MinionFieldController.Instance.RemoveFieldMinion(from);
                    MinionFieldController.Instance.ReplaceMinion(to, to.key, to.mergeLevel + 1);
                }
                break;

            case PressSpeedUpTutorialStep:
                Object.FindFirstObjectByType<SpeedUpButton>()?.OnClickedBtn();
                return;
        }

        // 대화·포커스·대기 등: 바로 다음 단계
        if (!step.IsActive)
            return;
        if (tutorial.canvas != null)
            tutorial.canvas.SetBlock(true); // 기다리는 동안 풀어 둔 화면 블록 되돌림
        step.Complete();
    }

    // 레벨업 창에서 첫 번째 카드를 고름 (용사 → 스탯 변화 확인 → 강화 카드)
    static void PickLevelUp()
    {
        InGame.LevelUpCanvas canvas = InGame.LevelUpCanvas.Instance;
        if (canvas == null || !canvas.gameObject.activeSelf)
            return;
        switch (canvas.CurrentStep)
        {
            case InGame.LevelUpCanvas.Step.Hero:
                HeroSelectCard card = canvas.heroSelectCards.FirstOrDefault(c => c != null && c.gameObject.activeInHierarchy);
                if (card != null)
                    ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
                break;
            case InGame.LevelUpCanvas.Step.StatChange:
                canvas.statScreenConfirmButton.onClick.Invoke();
                break;
            default:
                canvas.levelUpStatPanels.FirstOrDefault(p => p != null && p.gameObject.activeSelf)?.OnClickedSelect();
                break;
        }
    }

    static void PickRune(WaitRuneSelectTutorialStep step)
    {
        SelectRuneCanvas canvas = SelectRuneCanvas.Instance;
        if (canvas == null || !canvas.gameObject.activeInHierarchy)
            return;
        if (canvas.step == SelectRuneStep.SelectRune)
        {
            RuneData rune = canvas.shownRunesForTest.FirstOrDefault(d => !(d.runePrefab is PioneerTileRune)); // 개척 = 막힌 칸이 필요해서 뺌
            if (rune != null)
                canvas.Selected(rune);
            return;
        }
        if (step.waitFor != WaitRuneSelectTutorialStep.WaitFor.PickTile)
            return;
        Tile tile = TileManager.Instance.tiles.FirstOrDefault(t => t != null && t.IsEmpty && t.CanAddTileRune);
        if (tile != null)
            MinionFieldController.Instance.tilePickCallback?.Invoke(tile);
    }
}
