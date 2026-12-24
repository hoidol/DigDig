using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
public class GameManager : MonoSingleton<GameManager>
{
    public int killEnemyCount { get; private set; }
    public StageData stageData;

    public bool isPlaying;
    EnemySpawnerContainer enemySpawnerContainer;
    // public WaveTimer waveTimer;
    // (2026-12-13 사용자) 하단 게임 UI(카드 창·스킬 바·멀티 탭) = 싱글/멀티 씬 분리 (GameBottomUI). 싱글은 여기서, 멀티는 MultiMatchManager가 불러옴
    public const string SINGLE_UI_SCENE_NAME = "SingleGameUI";
    static string GameUiSceneName => MultiGame.IsActive ? MultiMatchManager.UI_SCENE_NAME : SINGLE_UI_SCENE_NAME;

    protected void Awake()
    {
        GameEventBus.Clear();
        if (!MultiGame.IsActive)
        {
            if (Application.CanStreamedLevelBeLoaded(SINGLE_UI_SCENE_NAME))
                UnityEngine.SceneManagement.SceneManager.LoadScene(SINGLE_UI_SCENE_NAME, UnityEngine.SceneManagement.LoadSceneMode.Additive);
            else
                Debug.LogWarning($"[GameManager] {SINGLE_UI_SCENE_NAME} 씬이 빌드 설정에 없음 (메뉴 Tools/InGame/Split Game UI Scenes)");
        }
        // (2026-12-13 사용자) 멀티 = 방 공용 시드 → 같은 방 모두 같은 순서 (같은 wave에 같은 방어 타입, 보기 화면도 맞음)
        int? roomSeed = MultiGame.RoomSeed("DefenceOrder");
        defenceOrder = StageData.MakeRandomDefenceOrder(roomSeed.HasValue ? new System.Random(roomSeed.Value) : new System.Random());
        Debug.Log($"[GameManager] 방어 타입 순서: {string.Join(" → ", defenceOrder)}");
    }

    void OnDestroy()
    {
        GameAnalytics.OnStageExit(); // (2026-12-21) stage_end (clear/dead/quit)
        HeroUpgradeSystem.End();
        PlayRecorder.End();
        SingleGameSave.End();
        GamePause.Clear(); // (2026-12-24) 레벨업·룬 창으로 멈춘 채 나가도 배속 되돌림
    }


    [field: SerializeField]
    public float gameTimer
    {
        get;
        private set;
    }
    public float mainWaveTimer;
    // public bool isBreak; // 웨이브 종료 후 다음 웨이브까지 휴식 중
    // public float breakTimer;
    public int waveIdx;
    // (2026-12-13 사용자) 이번 판 일반 적 방어 타입 순서 (4종을 무작위로 섞음, wave마다 한 칸씩 반복). 씬이 열릴 때 정함 → 부활해도 같은 순서
    public DefenceType[] defenceOrder;
    public int minionSpawnCount;
    public MinionChancePity minionChancePity = new MinionChancePity(); // 슬라임 확률 연속 실패 보정 (한 판 동안 유지)

    // (2026-12-15 사용자) 로비 [이어하기]로 들어온 판의 저장 내용 (StartGame에서 첫 브레이크타임 뒤 Apply)
    GameSnapshot resumeSnapshot;

    async void Start()
    {
        Lobby.LobbyManager.ReturnedFromInGame = true; // (2026-12-06) 다음 로비 진입 = 인게임에서 돌아옴 → 레벨업·해금 창을 보여 줌
        resumeSnapshot = SingleGameSave.TakePendingResume(MultiGame.IsActive); // 멀티면 버림
        await UniTask.WhenAll(
            StageManager.Instance.LoadTask,
            BulletManager.Instance.LoadTask,
            RuneManager.Instance.LoadTask,
            EnemyManager.Instance.LoadTask,
            MinionManager.Instance.LoadTask
        );
        // 하단 게임 UI 씬이 다 불러와질 때까지 (카드 창을 MinionOfferSystem.Create가 찾음). 빌드 설정에 없거나 5초가 지나면 그냥 진행
        string uiScene = GameUiSceneName;
        float waitUntil = Time.realtimeSinceStartup + 5f;
        while (Application.CanStreamedLevelBeLoaded(uiScene) && !UnityEngine.SceneManagement.SceneManager.GetSceneByName(uiScene).isLoaded
            && Time.realtimeSinceStartup < waitUntil)
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken).SuppressCancellationThrow())
                return;
        }

        PlayInGameBGM();
        FeelWarmup.Run(this); // (2026-12-08) 쇼크웨이브·히트플래시·폭발 이펙트를 미리 준비 (처음 쓸 때 살짝 멈추던 것)
        GameEventBus.Subscribe<EnemyDeadEvent>(EnemyDeadEventListener);
        GameEventBus.Subscribe<SlimeHpChangedEvent>(OnCharacterHpChangedEvent);
        GameEventBus.Subscribe<SpawnMinionEvent>(OnSpawnMinieEvent);

        Debug.Log($"[GameManager] 스테이지 {UserDataManager.stageOrder} / {UserDataManager.difficultyType}");
        // (2026-12-13 사용자) 멀티 = StageData.csv Key "MultiGame" (없으면 아래처럼 스테이지 1 보통)
        stageData = MultiGame.IsActive && StageManager.Instance.multiStageData != null
            ? StageManager.Instance.multiStageData
            : StageManager.Instance.GetCurrentStageData();
        if (MultiGame.IsActive && StageManager.Instance.multiStageData == null)
            Debug.LogWarning("[GameManager] 멀티 StageData(MultiGame.asset) 없음 → 스테이지 1 보통");
        if (stageData == null)
        {
            // 선택한 스테이지·난이도 데이터가 없으면 스테이지 1 같은 난이도 → 스테이지 1 Normal
            Debug.LogWarning($"[GameManager] 스테이지 데이터 없음 ({UserDataManager.stageOrder}_{UserDataManager.difficultyType}) → 스테이지 1로");
            UserDataManager.stageOrder = StageData.FIRST_STAGE_ORDER;
            stageData = StageManager.Instance.GetCurrentStageData()
                ?? StageManager.Instance.GetStageData(StageData.FIRST_STAGE_ORDER, DifficultyType.Normal);
        }
        stageData.Init();
        enemySpawnerContainer = Instantiate(stageData.enemySpawnerContainerPrefab);
        enemySpawnerContainer.Init();

        // 타일 위치는 GridLayoutGroup이 정함. 로드가 바로 끝나면 첫 레이아웃 계산 전이라 먼저 강제 계산
        Canvas.ForceUpdateCanvases();
        TileManager.Instance.AssignTileIndices();

        // 캐릭터를 임의의 빈 타일 위에 배치
        Tile characterTile = TileManager.Instance.GetRandomEmptyTile();
        if (characterTile != null)
            characterTile.SetTileObject(Slime.Instance);
        else
            Debug.LogWarning("GameManager 캐릭터를 올릴 빈 타일 없음");

        MinionFieldController.Instance.minionMaxCount += (int)Slime.Instance.statMgr.GetValue(StatType.MaxMinionCount);

        // (2026-11-24) 용사 강화 능력 (타일·슬라임 배치 후, 첫 브레이크타임 전): 시작 주사위 코인·막힌 칸 해제·시작 룬 등
        HeroUpgradeSystem.Begin();

        // wave 카드 소환 (골드 소환 대신). wave 시작 이벤트보다 먼저 만들어 첫 wave 카드도 받게 함
        if (GameSetting.USE_WAVE_MINION_OFFER)
        {
            MinionOfferSystem.Create();
            // 인게임 미션 (보상 = 브레이크타임 주사위 코인이라 카드 소환 모드에서만)
            InGameMissionSystem.Begin();
        }

        GameEventBus.Publish(new StartGameEvent(stageData));
        // 기존 Start() 로직 (이벤트 구독, FadeIn → StartGame) 이어서 진행
        // 첫 플레이 튜토리얼: 페이드 전에 시작해 슬라임 위치 지정 같은 준비가 화면이 밝아지기 전에 끝나게 한다
        if (TutorialManager.Instance != null && !MultiGame.IsActive && resumeSnapshot == null)
            TutorialManager.Instance.TryBegin(TutorialType.FirstPlay);

        // 페이드 글씨는 일단 비워 둠 (글씨가 있으면 기기에서 2초 더 기다림). 다시 쓰려면 stageData.Title
        FadeCanvs.Instance.FadeIn("", () =>
        {
            // PlayInGameBGM(); // InGame 씬에서 바로 시작하면 SoundManager.Start(로비 BGM)가 위 호출보다 늦을 수 있어 한 번 더 (이미 재생 중이면 무시)
            StartGameAfterTutorial().Forget();
        });
    }

    static void PlayInGameBGM()
    {
        SoundManager soundManager = SoundManager.Instance;
        if (soundManager != null)
            soundManager.PlayBGM(BGMType.InGame);
    }

    // 튜토리얼이 진행 중이면 끝나거나 튜토리얼이 wave 시작을 요청할 때(StartWaveTutorialStep)까지 대기
    async UniTaskVoid StartGameAfterTutorial()
    {
        while (!isGameStarted && TutorialManager.Instance != null && TutorialManager.Instance.IsPlaying)
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken).SuppressCancellationThrow())
                return;
        }
        // (2026-11-27) 멀티: Ready 창 카운트다운이 끝날 때까지 (모두 같은 시각에 시작)
        while (MultiGame.IsActive && !MultiGame.CanStart)
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken).SuppressCancellationThrow())
                return;
        }
        StartGame();
        if (!SingleGameSave.IsResumedGame)
            PlayRecorder.Begin(this); // (2026-11-27) 플레이 기록 (브레이크타임마다). 이어한 판은 기록 안 함
    }

    bool isGameStarted;
    public bool IsGameStarted => isGameStarted;

    // wave 0 시작. 한 판에 한 번만 (튜토리얼이 먼저 불렀으면 페이드 뒤 호출은 무시)
    public void StartGame()
    {
        if (isGameStarted)
            return;
        isGameStarted = true;
        DamageMeterSystem.Clear(); // 피해 집계는 한 판 누적
        GameResultStats.Clear(); // (2026-11-27) 결과 화면 통계 (플레이 시간·처치 수 등)
        MinionEnhanceSystem.Clear(); // (2026-11-25) 레벨업 미니언 강화는 한 판

        waveIdx = 0;
        gameTimer = 0;
        isPlaying = true;

        Slime.Instance.AddCoin((int)Slime.Instance.statMgr.GetValue(StatType.StartGold));
        if (MultiGame.IsRuleActive)
        {
            // (2026-12-13 사용자) 멀티: 브레이크타임 없이 주사위 코인 5개 + 카드 3장을 받고 바로 wave 1
            MinionOfferSystem.Instance?.BeginContinuous();
            StartWave(0);
        }
        else if (GameSetting.USE_WAVE_MINION_OFFER && WaveFlow.IsSingleContinuous)
        {
            SingleGameSave.Begin();
            StartSingleContinuous();
        }
        else if (GameSetting.USE_WAVE_MINION_OFFER)
        {
            if (!MultiGame.IsActive)
                SingleGameSave.Begin(); // (2026-12-15 사용자) 싱글 판 이어하기: 브레이크타임마다 저장
            StartBreakTime(0); // 첫 wave 전에도 카드를 받고 배치 → Next
            if (resumeSnapshot != null)
            {
                // (2026-12-15 사용자) 이어하기: 저장한 wave의 브레이크 시작 시점으로
                if (!resumeSnapshot.Apply())
                    Debug.LogWarning("[GameManager] 이어하기 복구 실패 → 처음부터");
                else
                    Debug.Log($"[GameManager] 이어하기: Wave {resumeSnapshot.nextWaveIdx + 1} 브레이크타임");
                resumeSnapshot = null;
            }
        }
        else
            StartWave(waveIdx);
        ProcessWaveTimer().Forget();
        if (!SingleGameSave.IsResumedGame) // 이어한 판은 저장한 에너지 그대로
            RetryEnergyBuff.OnGameStart(); // (2026-11-30) 지난 판 실패 → 광고 보면 용사 에너지 최대 6
        GameAnalytics.OnStageStart(SingleGameSave.IsResumedGame); // (2026-12-21) stage_start
    }

    #region (2026-12-24 사용자) 싱글 연속 진행 (WaveFlow): 브레이크타임·Next 없이 일반 적을 다 잡으면 바로 다음 wave
    // 시작: 주사위 코인 SINGLE_START_DICE_COIN + 카드 3장 → 바로 wave 1. 이어하기면 저장한 wave부터 (저장 = 그 wave 시작 직전)
    void StartSingleContinuous()
    {
        MinionOfferSystem offer = MinionOfferSystem.Instance;
        offer?.BeginContinuous();
        int startIdx = 0;
        if (resumeSnapshot != null)
        {
            // Apply = 그 wave 브레이크타임으로 옮김(GoToBreakTimeForTest) → 브레이크타임은 바로 끝내고 그 wave 시작
            if (resumeSnapshot.Apply())
            {
                startIdx = resumeSnapshot.nextWaveIdx;
                Debug.Log($"[GameManager] 이어하기: Wave {startIdx + 1}부터 (연속 진행)");
            }
            else
                Debug.LogWarning("[GameManager] 이어하기 복구 실패 → 처음부터");
            isBreakTime = false;
            offer?.SyncContinuousWave(startIdx - 1); // 저장 시점 = 앞 wave를 막 끝낸 때 → 이번 wave 시작 때 그 wave 보상·코인·스핀
            resumeSnapshot = null;
        }
        StartWave(startIdx);
    }

    // 일반 적을 다 잡음 → 겹친 wave까지 끝내고 바로 다음 wave (남은 엘리트는 필드에 그대로)
    void OnSingleContinuousWaveCleared()
    {
        int idx = waveIdx;
        foreach (Wave w in accWaves.ToArray())
            if (w != null && !w.isEnd)
                w.EndWave();
        EndWave(idx); // 이미 끝났으면 무시
        if (IsLastWave(idx))
        {
            isCleared = true;
            EndGame(true);
            return;
        }
        DestroyEndedWaves();
        SingleGameSave.SaveBeforeWave(idx + 1); // 이어하기 = 다음 wave 시작 직전 상태
        StartWave(idx + 1);
        ForcedAdSystem.ShowOnWaveClear(idx + 1, null); // 강제 광고 (광고 동안 timeScale 0)
    }

    int singlePreparedWaveIdx = -1;

    // 이번 wave 소환이 끝나면 다음 wave 적·그림을 미리 준비 (버벅임 방지, 멀티 UpdateMultiWave와 같음)
    void PrepareNextWaveIfReady()
    {
        Wave wave = CurrentWave;
        if (wave != null && wave.isSpawnEnd && singlePreparedWaveIdx < waveIdx + 1 && !IsLastWave(waveIdx))
        {
            singlePreparedWaveIdx = waveIdx + 1;
            EnemyFieldController.Instance?.PrepareForWave(waveIdx + 1);
        }
    }
    #endregion

    #region wave 사이 브레이크타임 (카드 소환 모드, 2026-11-19)
    // wave의 적을 모두 소환했고 필드에 적이 없으면(처치 또는 경로 끝) wave 클리어 → 브레이크타임: 카드 3장 + Next 버튼
    // Next(EndBreakTime)를 눌러야 다음 wave 시작. 시간으로는 넘어가지 않음
    public bool isBreakTime;
    public int breakTimeNextWaveIdx; // Next를 누르면 시작할 wave

    void StartBreakTime(int nextWaveIdx)
    {
        isBreakTime = true;
        breakTimeNextWaveIdx = nextWaveIdx;
        waveIdx = nextWaveIdx;
        mainWaveTimer = 0;
        GameEventBus.Publish(new BreakTimeStartEvent(nextWaveIdx));
        // (2026-12-11) 웨이브 시작 버벅임 수정: 다음 wave 적·그림을 브레이크타임에 조금씩 미리 준비, 끝난 Wave 오브젝트 정리
        DestroyEndedWaves();
        EnemyFieldController.Instance?.PrepareForWave(nextWaveIdx);
    }

    // 끝난 wave 오브젝트는 꺼지기만 하고 계속 쌓였음 → 브레이크타임에 지움 (클리어 기록은 clearWaveIdxes에 있음)
    void DestroyEndedWaves()
    {
        for (int i = accWaves.Count - 1; i >= 0; i--)
        {
            Wave w = accWaves[i];
            if (w != null && !w.isEnd)
                continue;
            accWaves.RemoveAt(i);
            if (w != null)
                Destroy(w.gameObject);
        }
    }

    public void EndBreakTime()
    {
        if (!isPlaying || !isBreakTime)
            return;
        isBreakTime = false;
        StartWave(breakTimeNextWaveIdx);
    }

    #region 테스트 전용 (기기 테스트 패널 MobileTestPanel 웨이브 전환, 2026-11-26)
    // 진행 중인 wave를 즉시 끝냄: 남은 소환 취소 + 적(보스 포함) 보상 없이 제거 → 평소 클리어처럼 다음 wave 브레이크타임. 브레이크타임이면 false
    public bool StopWaveForTest()
    {
        if (!isPlaying || isBreakTime || CurrentWave == null)
            return false;
        EndActiveWavesForTest();
        OnWaveCleared();
        return true;
    }

    // nextWaveIdx의 브레이크타임으로 바로 이동 (진행 중 wave·적 정리). 그 wave 이후의 클리어 기록은 지움
    public void GoToBreakTimeForTest(int nextWaveIdx)
    {
        if (!isPlaying)
            return;
        nextWaveIdx = Mathf.Clamp(nextWaveIdx, 0, GameSetting.LAST_WAVE - 1);
        EndActiveWavesForTest();
        clearWaveIdxes.RemoveAll(i => i >= nextWaveIdx);
        isBreakTime = false;
        StartBreakTime(nextWaveIdx);
        // (2026-12-08) 위쪽 WAVE 글씨는 wave 시작 때만 바뀌어서 테스트 이동 뒤 예전 번호가 남았음 → 이동한 wave로
        // (2026-12-16) 이제 GameCanvas가 BreakTimeStartEvent로 "WAVE N 전투 준비"를 띄움 → 여기서 따로 안 바꿈
    }

    void EndActiveWavesForTest()
    {
        foreach (Wave w in accWaves)
        {
            if (w == null || w.isEnd)
                continue;
            w.isSpawnEnd = true;
            w.EndWave();
        }
        EnemyFieldController.Instance?.ClearAllForTest();
    }
    #endregion

    // 현재 wave를 다 소환했고 살아 있는 적이 없음 (보스 wave는 보스 처치 시 isSpawnEnd)
    bool IsCurrentWaveCleared()
    {
        Wave wave = CurrentWave;
        if (wave == null || !wave.isSpawnEnd)
            return false;
        // (2026-12-13 사용자) 멀티: 엘리트는 안 잡아도 일반 적만 다 잡으면 다음 wave (남은 엘리트는 필드에 계속 남음)
        // (2026-12-24 사용자) 싱글 연속 진행도 같음
        if (WaveFlow.IsContinuous)
        {
            // (2026-12-20) 따라잡기로 여러 wave를 한꺼번에 시작했으면 모든 wave 소환이 끝나야 함
            foreach (Wave w in accWaves)
                if (w != null && !w.isEnd && !w.isSpawnEnd)
                    return false;
            return EnemyFieldController.Instance.CountActiveNonElite() == 0;
        }
        return EnemyFieldController.Instance.ActiveEnemyCount == 0;
    }

    // (2026-11-24) wave 시간 제한(90초 지나면 남은 적 제거 + 슬라임 피해) 삭제 → 적을 모두 처리해야 wave 클리어

    void OnWaveCleared()
    {
        if (MultiGame.IsRuleActive)
        {
            OnMultiWaveCleared();
            return;
        }
        if (WaveFlow.IsSingleContinuous)
        {
            OnSingleContinuousWaveCleared();
            return;
        }
        Wave wave = CurrentWave;
        if (!wave.isEnd)
            wave.EndWave();
        EndWave(wave.waveIdx); // 이미 종료 처리됐으면 무시됨 (부활 시작 wave 기준)
        if (IsLastWave(wave.waveIdx))
        {
            isCleared = true;
            EndGame(true);
            return;
        }
        StartBreakTime(wave.waveIdx + 1);
        // (2026-12-18) 강제 광고: 10 wave마다(2일차~)·5 wave마다(5일차~), 싱글만. 브레이크타임이 시작된 뒤 (광고 동안 timeScale 0)
        ForcedAdSystem.ShowOnWaveClear(wave.waveIdx + 1, null);
    }
    #endregion

    #region (2026-12-13 사용자) 멀티 진행 방식: 브레이크타임 없음, 8명이 같은 wave (MultiGame 상수·설명)
    // 내가 지금 wave까지 쌓인 적을 모두 처치 → 방 wave +1 요청 (가장 먼저면 8명 모두 다음 wave, 나도 바로)
    // 방 wave가 내 wave보다 크면 다음 wave 시작 (못 잡은 적은 남은 채 겹침). 아무도 못 잡으면 60초 뒤 방 wave +1 (MultiMatchManager)
    int multiClearedWaveIdx = -1; // 내가 정리를 마친 wave (같은 wave를 두 번 보고하지 않음)
    int multiPreparedWaveIdx = -1;

    void UpdateMultiWave()
    {
        if (isBreakTime)
            return;
        Wave wave = CurrentWave;
        if (wave != null && multiClearedWaveIdx < waveIdx && IsCurrentWaveCleared())
            OnMultiWaveCleared();
        if (!isPlaying)
            return;
        // 다음 wave 적을 미리 준비 (이번 wave 소환이 끝난 뒤, 버벅임 방지)
        if (wave != null && wave.isSpawnEnd && multiPreparedWaveIdx < waveIdx + 1 && !IsLastWave(waveIdx))
        {
            multiPreparedWaveIdx = waveIdx + 1;
            EnemyFieldController.Instance?.PrepareForWave(waveIdx + 1);
        }
        int roomWave = MultiGame.RoomWaveIdx;
        if (roomWave > waveIdx + 1 && !IsLastWave(waveIdx))
        {
            // (2026-12-20 사용자) 앱을 내렸다 돌아오는 등으로 방 wave가 2 이상 앞섬 → 놓친 wave를 모두 한꺼번에 시작 (적이 몰려옴, 버벅여도 됨)
            //   wave마다 WaveStartEvent → 주사위 코인·슬롯 스핀·룬/보급품도 wave 수만큼 (이전: 2026-12-13 놓친 wave 건너뜀)
            int target = Mathf.Min(roomWave, GameSetting.LAST_WAVE - 1);
            int missed = target - waveIdx - 1;
            Debug.Log($"[GameManager] 멀티 wave 따라잡기: {waveIdx} → {target} (놓친 wave {missed}개 한꺼번에)");
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("Multi_AwaySkipped"), missed, target + 1));
            for (int i = waveIdx + 1; i <= target; i++)
                StartWave(i);
        }
        else if (roomWave > waveIdx && !IsLastWave(waveIdx))
            StartWave(waveIdx + 1);
        else if (!IsLastWave(waveIdx)
            && Time.realtimeSinceStartup - multiWaveStartRealtime >= MultiGame.MULTI_WAVE_TIMEOUT_SEC + MultiGame.MULTI_LOCAL_FALLBACK_GRACE_SEC)
        {
            // (2026-12-15) 방 wave가 60초가 지나도 안 오름 (서버 쓰기 실패 등) → 혼자라도 다음 wave (판이 멈추지 않게)
            Debug.LogWarning($"[GameManager] 멀티 방 wave가 안 오름 (방 {roomWave}, 나 {waveIdx}) → 혼자 다음 wave");
            MultiGame.MarkAdvanced(waveIdx + 1);
            StartWave(waveIdx + 1);
        }
    }

    float multiWaveStartRealtime; // 멀티: 내 wave가 시작된 실제 시각 (방 wave가 안 오를 때 혼자 넘기는 기준)

    void OnMultiWaveCleared()
    {
        int idx = waveIdx;
        multiClearedWaveIdx = idx;
        // 겹쳐 있던 이전 wave까지 모두 끝냄 (각 wave의 WaveEndEvent → 미션 등)
        foreach (Wave w in accWaves.ToArray())
            if (w != null && !w.isEnd)
                w.EndWave();
        EndWave(idx); // 이미 끝났으면 무시
        if (IsLastWave(idx))
        {
            isCleared = true;
            EndGame(true);
            return;
        }
        DestroyEndedWaves();
        if (MultiMatchManager.Exists)
            MultiMatchManager.Instance.AdvanceWave(idx).Forget(); // 가장 먼저면 MultiGame.RoomWaveIdx가 바로 올라 다음 프레임에 시작
    }
    #endregion

    public List<Wave> accWaves = new List<Wave>();//누적 웨이브
    public List<int> clearWaveIdxes = new List<int>();
    // mainWaveTimer를 WAVE_TIME → 0으로 낮춤 (StartWave에서 다시 WAVE_TIME으로 리셋), 0이 되면 다음 wave 시작
    // 게임 정지(사망 등) 중에는 멈춤. 보스 wave는 시간으로 넘어가지 않고 0에서 대기 → 보스 처치 시 BossWave가 다음 wave 시작
    public async UniTaskVoid ProcessWaveTimer()
    {
        var token = destroyCancellationToken;
        while (true)
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return;
            if (!isPlaying)
                continue;

            // (2026-12-13 사용자) 멀티: 방 wave를 따라감 (내가 다 잡으면 방 wave +1 요청, 방 wave가 오르면 다음 wave 시작)
            if (MultiGame.IsRuleActive)
            {
                // (2026-12-15) 예외가 한 번 나도 이 루프(wave 진행)가 끝나 버리지 않게
                try { UpdateMultiWave(); }
                catch (System.Exception ex) { Debug.LogException(ex); }
                continue;
            }

            // 카드 소환 모드: 적을 다 처리하면 브레이크타임 (시간 제한 없음, 2026-11-24)
            if (GameSetting.USE_WAVE_MINION_OFFER)
            {
                if (WaveFlow.IsSingleContinuous)
                {
                    // (2026-12-24) 브레이크타임 중 연속 진행이 됨(첫 플레이 튜토리얼이 끝남·테스트 wave 이동·이어하기) → 바로 그 wave 시작
                    if (isBreakTime)
                    {
                        EndBreakTime();
                        continue;
                    }
                    PrepareNextWaveIfReady();
                }
                if (isPlaying && !isBreakTime && IsCurrentWaveCleared())
                {
                    OnWaveCleared();
                    continue;
                }
                // (2026-12-24 사용자) 싱글 연속 진행: 90초 안에 다 못 잡아도 다음 wave (남은 적은 겹침)
                if (WaveFlow.IsSingleContinuous && isPlaying && !isBreakTime && !IsLastWave(waveIdx))
                {
                    mainWaveTimer -= Time.deltaTime;
                    if (mainWaveTimer <= 0f)
                    {
                        Debug.Log($"[GameManager] Wave {waveIdx + 1} 시간 초과 ({GameSetting.SINGLE_WAVE_TIME_LIMIT}초) → 다음 wave (남은 적 {EnemyFieldController.Instance?.CountActiveNonElite()})");
                        StartWave(waveIdx + 1);
                    }
                }
                continue;
            }

            if (mainWaveTimer <= 0)
                continue;

            mainWaveTimer -= Time.deltaTime;
            if (mainWaveTimer <= 0)
            {
                mainWaveTimer = 0;
                if (CurrentWave == null || CurrentWave.waveType != WaveType.Boss)
                    StartNextWave();
            }
        }
    }

    // (2026-11-22) 테스트(미니언 피해 측정) 전용: 켜면 엘리트·보스 wave도 일반 전투로 진행. 기본 false
    public static bool forceBattleWaveForTest;

    public void StartWave(int waveIdx)
    {
        this.waveIdx = waveIdx;
        mainWaveTimer = WaveFlow.IsSingleContinuous ? GameSetting.SINGLE_WAVE_TIME_LIMIT : GameSetting.WAVE_TIME;
        multiWaveStartRealtime = Time.realtimeSinceStartup;
        EnemyFieldController.Instance?.StopPrepare(); // 브레이크타임 미리 준비 중이면 남은 건 버림 (wave 중엔 필요할 때 만듦)

        WaveType waveType = GetWaveType(waveIdx);
        if (forceBattleWaveForTest)
            waveType = WaveType.Battle; // 피해 측정: 엘리트·보스 없이
        DefenceType waveDefenceType = GetWaveDefenceType(waveIdx);

        // 웨이브 진행/종료는 각 Wave가 담당 (종료 시 Wave.MoveNextWave → EndWave)
        Debug.Log($"GameManager StartWave {waveIdx}");
        Wave wave = enemySpawnerContainer.GetWave(waveType);
        wave.gameObject.SetActive(true);
        accWaves.Add(wave);
        wave.StartWave(waveIdx, waveDefenceType);
        GameEventBus.Publish(new WaveStartEvent(waveIdx, waveType));
        PlayWaveStartSound();
    }

    // (2026-12-11 사용자) wave 시작 소리 "둥둥둥 + 뿌우" = WaveStart를 waveStartSoundCount번 waveStartSoundInterval초(실제 시간) 간격으로,
    //   마지막 둥 뒤 waveStartHornDelay초에 WaveStartHorn(호른) 1번 (호른 칸이 비면 안 남)
    //   소리 자체(둥 = 지금 캐주얼 팩 05)·볼륨·피치는 Sound Picker "진행 · wave 시작" / "진행 · wave 시작 호른".
    //   간격을 SoundManager 칸 minInterval(0.2)보다 짧게 하면 일부가 안 남
    [Header("wave 시작 소리 (둥둥둥 + 호른)")]
    [Min(1)] public int waveStartSoundCount = 3;
    [Min(0f)] public float waveStartSoundInterval = 0.5f;
    [Min(0f)] public float waveStartHornDelay = 0.5f;

    void PlayWaveStartSound() => PlayWaveStartSoundRoutine().Forget();

    async UniTaskVoid PlayWaveStartSoundRoutine()
    {
        var token = this.GetCancellationTokenOnDestroy();
        for (int i = 0; i < waveStartSoundCount; i++)
        {
            if (i > 0 && await UniTask.Delay(System.TimeSpan.FromSeconds(waveStartSoundInterval), DelayType.Realtime, cancellationToken: token).SuppressCancellationThrow())
                return;
            SoundManager.Play(SFXType.WaveStart);
        }
        if (!SoundManager.HasClip(SFXType.WaveStartHorn))
            return;
        if (await UniTask.Delay(System.TimeSpan.FromSeconds(waveStartHornDelay), DelayType.Realtime, cancellationToken: token).SuppressCancellationThrow())
            return;
        SoundManager.Play(SFXType.WaveStartHorn);
    }

    // wave 1~LAST_WAVE(싱글 45·멀티 60). 마지막 wave = 보스, wave 번호(waveIdx + 1)가 ELITE_WAVE_INTERVAL 배수면 엘리트, 나머지는 일반 전투
    // (2026-12-23 사용자) 보스는 마지막 wave만 (이전: BOSS_WAVE_INTERVAL 50의 배수 → 싱글 45에선 보스가 안 나옴, 멀티 50도 보스가 됨)
    public static WaveType GetWaveType(int waveIdx)
    {
        int waveNum = waveIdx + 1;
        if (IsLastWave(waveIdx))
            return WaveType.Boss;
        if (waveNum % GameSetting.ELITE_WAVE_INTERVAL == 0)
            return WaveType.Elite;
        return WaveType.Battle;
    }

    // 일반 적 방어 타입 = 이번 판 defenceOrder를 wave 1부터 순서대로 반복 (GameManager가 없으면 기본 순서)
    public static DefenceType GetWaveDefenceType(int waveIdx)
    {
        // (2026-12-10 사용자) 상성 무시 측정 = 모든 wave 같은 적(중갑 Normal 프리팹). 방어 타입마다 프리팹 충돌 박스 크기가 달라
        //   (경갑·중장갑·영체 1.38, 중갑 1.02) 배율만 1로 해도 범위 판정이 좁은 미니언(기니 등)은 wave마다 피해가 크게 달라졌음
        if (DefenceInfo.ignoreForTest)
            return DefenceType.Normal;
        return StageData.GetDefenceType(Instance != null ? Instance.defenceOrder : null, waveIdx);
    }

    // 현재 진행 중인 wave (가장 마지막에 시작한 wave)
    public Wave CurrentWave => accWaves.Count > 0 ? accWaves[^1] : null;

    // 타이머 종료 시 호출 → endWaveIdx wave만 종료(스폰 중지), 현재 wave였으면 휴식 후 다음 wave 시작
    public void EndWave(int endWaveIdx)
    {
        if (!isPlaying)
            return;

        // 이미 종료된 wave면 리턴 (중복 호출로 wave를 두 칸 건너뛰는 것 방지)
        if (clearWaveIdxes.Contains(endWaveIdx))
            return;

        clearWaveIdxes.Add(endWaveIdx);
        Slime.Instance.AddCoin((int)Slime.Instance.statMgr.GetValue(StatType.WaveClearGold));
        GameEventBus.Publish(new WaveEndEvent(endWaveIdx));
        GameAnalytics.OnWaveEnd(endWaveIdx); // (2026-12-21) 5 wave마다 wave_reach
    }


    // 다음 wave 시작. 이전 wave는 끄지 않으므로 남은 적은 다음 wave와 겹쳐서 진행
    // 마지막 wave(LAST_WAVE, 보스)를 넘기면 다음 wave 대신 게임 클리어
    public void StartNextWave()
    {
        if (!isPlaying)
            return;
        if (IsLastWave(waveIdx))
        {
            isCleared = true;
            EndGame(true);
            return;
        }
        StartWave(waveIdx + 1);
    }

    public bool isCleared; // 마지막 wave까지 깬 판 (결과 화면 보상·클리어 기록)
    public static bool IsLastWave(int waveIdx) => waveIdx + 1 >= GameSetting.LAST_WAVE;


    // 스킵 가능(다음 wave 바로 시작): 현재 wave의 적이 모두 소환된 뒤 (Wave.isSpawnEnd, 2026-11-15)
    // 필드에 남은 적은 그대로 진행. 보스 wave는 안 나옴 (보스 처치 시 자동으로 다음 wave)
    public bool CanSkipWave()
    {
        if (!isPlaying || CurrentWave == null)
            return false;
        if (GameSetting.USE_WAVE_MINION_OFFER)
            return false; // 카드 소환 모드는 wave 클리어 후 Next 버튼
        return CanSkipWave(CurrentWave.waveType, CurrentWave.isSpawnEnd);
    }

    public static bool CanSkipWave(WaveType waveType, bool isSpawnEnd)
    {
        return waveType != WaveType.Boss && isSpawnEnd;
    }

    void Update()
    {
        if (!isPlaying)
            return;

        gameTimer += Time.deltaTime;
        GameResultStats.AddPlayTime(Mathf.Min(Time.unscaledDeltaTime, 1f)); // 실제 시간 (앱 백그라운드 복귀 프레임은 1초까지만)
    }


    const string ACCEPT_REVIEW_KEY = "ACCEPT_REVIEW_KEY";
    const string DECLINE_REVIEW_KEY = "DECLINE_REVIEW_KEY"; // [아니요] 누른 횟수
    const int MAX_REVIEW_DECLINE = 3;                         // 3번 거절하면 더 안 물어봄

    // (2026-12-23 사용자) 클리어하면 리뷰 요청 창: [예] = 스토어 인앱 리뷰(안드로이드 Play 인앱 리뷰 / iOS 기본 창) 후 다시 안 물어봄,
    //   [아니요] = 다음 클리어 때 다시 물어봄, 3번 거절하면 더 안 나옴
    void TryAskReview()
    {
        if (PlayerPrefs.GetInt(ACCEPT_REVIEW_KEY, 0) != 0)
            return;
        if (PlayerPrefs.GetInt(DECLINE_REVIEW_KEY, 0) >= MAX_REVIEW_DECLINE)
            return;
        if (YesOrNoCanvas.Instance == null)
            return;

        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("review_title"), TranslateManager.GetText("review_body"), accept =>
        {
            if (accept)
            {
                PlayerPrefs.SetInt(ACCEPT_REVIEW_KEY, 1);
                new Review().Request();
            }
            else
                PlayerPrefs.SetInt(DECLINE_REVIEW_KEY, PlayerPrefs.GetInt(DECLINE_REVIEW_KEY, 0) + 1);
            PlayerPrefs.Save();
        });
    }

    public void EndGame(bool clear)
    {
        if (!isPlaying)
            return;

        isPlaying = false;
        GameAnalytics.OnGameEnd(clear); // (2026-12-21) 사망이면 stage_fail
        if (!MultiGame.IsActive)
            SingleGameSave.Delete(); // (2026-12-15 사용자) 판이 끝나면 이어하기 저장 삭제 (부활하면 다음 브레이크타임에 다시 저장)
        // 도전 횟수는 결과 화면이 나올 때 (부활하면 한 판으로 이어지므로 여기서 세지 않음)

        if (!clear)
        {
            // (2026-12-17 사용자) 멀티는 부활 없음 (부활권은 나중에 유료 판매 예정) → 실패 창 없이 바로 멀티 결과 창
            if (MultiGame.IsActive)
            {
                SoundManager.Play(SFXType.Dead);
                ResultCanvas.Instance.OpenCanvas();
            }
            else
                FailCanvas.Instance.OpenCanvas();
        }
        else
        {
            GameEventBus.Publish(new ClearStageEvent(stageData.key));
            ResultCanvas.Instance.OpenCanvas();
            TryAskReview(); // 결과 창 위에 뜸 (YesOrNoCanvas 정렬 5000 > 결과 창 100)
        }
    }

    // 부활: 필드 정리 후 체력을 가득 채우고, 마지막으로 종료된 wave 다음 wave부터 다시 시작
    // ex) 0 종료, 1 스킵(진행 중), 2 진행 중 사망 → 1, 2 제거 후 1부터 다시
    public void Resume()
    {
        GameAnalytics.OnRevive(); // (2026-12-21) stage_end revive 횟수
        if (MultiGame.IsRuleActive)
        {
            ResumeMulti();
            return;
        }
        if (accWaves.Count > 0)
        {
            waveIdx = clearWaveIdxes.Count > 0 ? clearWaveIdxes[^1] + 1 : 0;
        }

        for (int i = 0; i < accWaves.Count; i++)
        {
            if (accWaves[i].waveIdx >= waveIdx)
            {
                Wave w = accWaves[i];
                accWaves[i].EndWave();
                accWaves.Remove(w);
                Destroy(w.gameObject);
                i--;
            }
        }

        EnemyFieldController.Instance.ClearAllEnemies();

        Slime.Instance.AddHp(Slime.Instance.health.MaxHp);
        isPlaying = true;
        GameEventBus.Publish(new ResumeEvent());

        // 카드 소환 모드: 그 wave의 브레이크타임로 (카드는 이미 받은 wave면 다시 안 줌)
        // (2026-12-24) 싱글 연속 진행 = 브레이크타임 없이 그 wave 바로 다시 시작 (코인·스핀은 이미 받은 wave라 다시 안 줌)
        if (GameSetting.USE_WAVE_MINION_OFFER && !WaveFlow.IsSingleContinuous)
            StartBreakTime(waveIdx);
        else
            StartWave(waveIdx);
    }

    // (2026-12-13 사용자) 멀티 부활: (2026-12-17 지금은 멀티 부활 없음 — 부활권 판매 때 다시 씀) 필드를 비우고 체력을 채운 뒤 지금 방 wave를 처음부터 (방 wave는 다른 사람과 같이 계속 감)
    void ResumeMulti()
    {
        foreach (Wave w in accWaves)
        {
            if (w == null)
                continue;
            w.isEnd = true;
            Destroy(w.gameObject);
        }
        accWaves.Clear();
        EnemyFieldController.Instance.ClearAllEnemies();
        Slime.Instance.AddHp(Slime.Instance.health.MaxHp);
        isPlaying = true;
        GameEventBus.Publish(new ResumeEvent());
        int roomIdx = Mathf.Clamp(MultiGame.RoomWaveIdx, 0, GameSetting.LAST_WAVE - 1);
        multiClearedWaveIdx = roomIdx - 1;
        StartWave(roomIdx);
    }

    void OnCharacterHpChangedEvent(SlimeHpChangedEvent e)
    {
        if (e.curHp <= 0)
        {
            EndGame(false);
        }
    }

    void EnemyDeadEventListener(EnemyDeadEvent e)
    {
        killEnemyCount++;
    }

    public void OnSpawnMinieEvent(SpawnMinionEvent e)
    {
        minionSpawnCount++;
    }
    public Wave GetWave(int wIdx)
    {
        for (int i = 0; i < accWaves.Count; i++)
        {
            if (accWaves[i].waveIdx == wIdx)
                return accWaves[i];
        }
        return null;
    }
}

public class StartGameEvent
{
    public StageData stageData;
    public StartGameEvent(StageData data)
    {
        stageData = data;
    }
}

public class StartBossEvent
{

}

// 카드 소환 모드: wave 클리어(또는 게임 시작·부활) 후 다음 wave 브레이크타임 시작
public class BreakTimeStartEvent
{
    public int nextWaveIdx;
    public BreakTimeStartEvent(int nextWaveIdx) { this.nextWaveIdx = nextWaveIdx; }
}

public class WaveStartEvent
{
    public int waveIdx;
    public WaveType waveType;
    public WaveStartEvent(int p, WaveType waveType)
    {
        waveIdx = p;
        this.waveType = waveType;
    }
}
public class WaveEndEvent
{
    public int waveIdx;
    public WaveType waveType;
    public WaveEndEvent(int p)
    {
        waveIdx = p;
    }
}
public class ClearStageEvent
{
    public string key;
    public ClearStageEvent(string key)
    {
        this.key = key;
    }
}

public class TryStageEvent
{
    public string key;
    public TryStageEvent(string key)
    {
        this.key = key;
    }
}

public class ResumeEvent
{

}

/*
성장2이 있어야되는 이유
뱀서에 각성같은거야... 필요해
그냥 되는게 있고 안되는게 있게 하자 마음 편하게 
모든 얘가 될 수는 없어
양분 슬라임은 없을 수 있는거야 
조커 슬라임도 없을 수 있는거야

- 불량 + 화염 : 폭주 슬라임 
- 라이트닝 + [?] : 토르 슬라임 : 
- 탄성 + 관통 : 새총 슬라임  : 화면 전체로 팅기는 
- 불량 : 궤도 슬라임 커지고 많아지고 
- 화염 얼음 : 
- 폭발 

불량
탄성
화염
궤도
관통
얼음
썬더
라이트닝
도파민
치료
폭발
방패 - 


*/