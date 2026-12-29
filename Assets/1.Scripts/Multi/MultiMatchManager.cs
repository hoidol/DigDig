using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-11-27) 멀티 매칭 (씬을 넘어 살아 있음, 처음 쓸 때 Instance 생성)
// 대기열 참여 → 방 구독 → (2026-11-27) 로비 대기 창(MultiWaitingPanel, 화면 전체를 막음: 가운데 N/8 · 300→0초 · 코드 · 공유)
// → 8명이 차면 "5초 후 시작" → 온라인 게임 InGame(+ MultiGameUI 씬 추가)으로. 대기 중 로컬 게임·이어하기 없음
// 서버 = Firebase (에디터·테스트는 FakeMultiBackend: 봇이 채움)
// (2026-11-27) 들어가는 방법 3가지: 빠른 매칭(Join) · 방만들기(CreateRoom, 코드로만 입장) · 코드입력(JoinByCode)
// 방장 = 접속 중 가장 먼저 들어온 사람 (나가면 다음 사람). 방장이 하는 일: 8명이 차면 fullAt · Ready 수마다 startAt · 오래된 방 정리 (OnRoomChanged)
public class MultiMatchManager : MonoBehaviour
{
    public const string UI_SCENE_NAME = "MultiGameUI";
    public const string INGAME_SCENE_NAME = "InGame";
    public const string LOBBY_SCENE_NAME = "Lobby";

    public enum MatchState { Idle, Joining, Waiting, Starting, InGame } // Starting = 방이 참 → "5초 후 시작합니다"
    public enum JoinMode { Quick, Create, Code }

    static MultiMatchManager instance;
    public static MultiMatchManager Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject(nameof(MultiMatchManager));
                DontDestroyOnLoad(go);
                instance = go.AddComponent<MultiMatchManager>();
            }
            return instance;
        }
    }
    public static bool Exists => instance != null;

    // 테스트·에디터: true면 가짜 서버 (기본 = BuildSetting.UseFakeMultiServer: 에디터이거나 Firebase가 없으면 가짜, 테스트 모드 체크로 바꿈)
    public static bool? ForceFakeBackend;

    public MatchState State { get; private set; }
    public MultiRoomState Room { get; private set; }
    public IMultiBackend Backend { get; private set; }
    public event Action<MultiRoomState> RoomChanged;

    MultiWaitingPanel statusPanel; // 지금 씬(로비)의 대기 창
    int prevStageOrder;
    DifficultyType prevDifficulty;

    public bool IsWaiting => State == MatchState.Joining || State == MatchState.Waiting || State == MatchState.Starting;
    public bool CanCancel => State == MatchState.Joining || State == MatchState.Waiting;
    public bool IsHost => Room != null && Backend != null && Room.HostUid == Backend.MyUid;
    public string RoomCode => Room?.code;
    string cleanedRoomId;      // 방장으로 오래된 방 정리를 한 방
    readonly MultiAiDirector ai = new MultiAiDirector(); // (2026-11-27) 플레이 기록 재생 AI 봇 (방장)
    // 테스트: AI 봇으로 채우기 전 기다리는 시간 (null = MultiGame.AI_FILL_WAIT_SEC)
    public static float? AiFillWaitForTest;
    long lastStartAtWritten;

    IMultiBackend CreateBackend()
    {
        bool fake = ForceFakeBackend ?? BuildSetting.UseFakeMultiServer; // (2026-12-14) BuildSetting 멀티 테스트 체크
        return fake ? new FakeMultiBackend() : new FirebaseMultiBackend();
    }

    // ---- (2026-11-27) 오래된 방 정리: 로비에 들어올 때마다 누구든 (방장이 될 때도). 앱을 켠 동안 CLEANUP_INTERVAL_SEC마다 한 번
    // 서버 자동 삭제가 없어서 누군가 앱을 켜야 지워짐 (아무도 안 켜는 동안은 남음, 정확한 시점이 필요하면 Cloud Functions 예약 작업)
    public const float CLEANUP_INTERVAL_SEC = 600f;
    static float lastCleanupAt = -CLEANUP_INTERVAL_SEC;

    public static void CleanupOldRoomsOnLobby()
    {
        if (UnityEngine.Time.realtimeSinceStartup - lastCleanupAt < CLEANUP_INTERVAL_SEC)
            return;
        lastCleanupAt = UnityEngine.Time.realtimeSinceStartup;
        MultiMatchManager mm = Instance;
        mm.Backend ??= mm.CreateBackend();
        mm.Backend.CleanupOldRoomsAsync().Forget();
    }

    // ---- 대기열
    public UniTask<bool> Join() => Join(JoinMode.Quick, null);
    public UniTask<bool> CreateRoom() => Join(JoinMode.Create, null);
    public UniTask<bool> JoinByCode(string code) => Join(JoinMode.Code, code);

    const int MULTI_AD_NOTICE_MS = 1000; // (2026-12-18) 광고 안내 글씨를 읽을 시간
    bool joinWithAd; // 이번 참여에서 방 찾는 동안 강제 광고가 나오는지
    bool adPhase; // (2026-12-24) 참여 전 광고 안내·광고 중 (대기 창 안 띄움)

    public async UniTask<bool> Join(JoinMode mode, string code)
    {
        if (State != MatchState.Idle)
            return false;
        State = MatchState.Joining;
        GameAnalytics.OnMultiJoin(mode.ToString()); // (2026-12-21) 대기 시작 (multi_matched/multi_cancel의 wait_sec 기준)
        Backend ??= CreateBackend();
        EnsureStatusPanel();
        joinWithAd = ForcedAdSystem.WillShowOnMultiJoin; // 참여 누른 때 한 번 정함
        // (2026-12-24) 강제 광고: 토스트 "잠시 후 멀티 게임에 접속합니다." → 전면 광고 → 끝나면 대기 창(OnlineWaitingCanvas) 열고 방 접속
        //   광고 전·중엔 대기 창 안 띄움. 구매자·마지막 광고 후 7분 안 지남 = 바로 대기 창 "방 찾는 중…"
        if (joinWithAd)
        {
            adPhase = true;
            UpdateStatus(); // 대기 창 닫힌 채로
            ToastCanvas.Toast(TranslateManager.GetText("Multi_JoinAdNotice"));
            await UniTask.Delay(MULTI_AD_NOTICE_MS, ignoreTimeScale: true);
            await ForcedAdSystem.ShowOnMultiJoin();
            adPhase = false;
            if (State != MatchState.Joining)
                return false;
        }
        UpdateStatus(); // 대기 창 열기 "방 찾는 중…"
        string nickname = RankingManager.GetMyNickname(Backend.MyUid);
        MultiJoinResult result = mode == JoinMode.Create ? await Backend.CreateRoomAsync(nickname)
            : mode == JoinMode.Code ? await Backend.JoinByCodeAsync(nickname, code)
            : await Backend.JoinAsync(nickname);
        if (!result.Ok)
        {
            State = MatchState.Idle;
            UpdateStatus();
            GameAnalytics.OnMultiJoinFail(result.error ?? "Multi_JoinFailed");
            ToastCanvas.Toast(TranslateManager.GetText(result.error ?? "Multi_JoinFailed"));
            return false;
        }
        // (2026-12-17) 방 게임 수치 (방을 만들 때의 Firebase gameData) → 멀티 판 시작 때 적용 (EnterMultiGame)
        string roomGameData = await FetchRoomGameDataAsync(result.roomId);
        if (State != MatchState.Joining) // 기다리는 동안 취소
        {
            await Backend.LeaveAsync(result.roomId);
            return false;
        }
        State = MatchState.Waiting;
        MultiGame.RoomId = result.roomId;
        MultiGame.RoomGameData = roomGameData;
        cleanedRoomId = null;
        lastStartAtWritten = 0;
        Backend.Listen(result.roomId, OnRoomChanged);
        UpdateStatus();
        return true;
    }

    // (2026-12-17 사용자) 방 버전이 내 버전과 같으면 방 값을 안 받고 내 서버 값 (다르거나 없으면 방 값을 받음)
    async UniTask<string> FetchRoomGameDataAsync(string roomId)
    {
        string version = await Backend.FetchRoomGameDataVersionAsync(roomId);
        if (!string.IsNullOrEmpty(version) && version == RemoteGameData.OwnVersion)
        {
            Debug.Log($"[Multi] 방 게임 수치 버전 {version} = 내 버전 → 안 받음");
            return RemoteGameData.OwnRoomPayload();
        }
        return await Backend.FetchRoomGameDataAsync(roomId);
    }

    public async UniTask Cancel()
    {
        if (!CanCancel)
            return; // 방이 찬 뒤("5초 후 시작")엔 취소 안 됨
        string roomId = MultiGame.RoomId;
        bool joining = State == MatchState.Joining;
        CountPlayers(Room, out int humans, out int ais);
        GameAnalytics.OnMultiCancel(humans, ais); // (2026-12-21) 얼마나 기다리다 취소했나
        Backend?.StopListen();
        State = MatchState.Idle;
        Room = null;
        MultiGame.Reset();
        UpdateStatus();
        if (!joining && Backend != null)
            await Backend.LeaveAsync(roomId);
    }

    void OnRoomChanged(MultiRoomState room)
    {
        Room = room;
        MultiGame.Room = room;
        if (IsHost)
        {
            DoHostWork(room);
            room = Room; // 방장 일로 방이 바로 바뀌었을 수 있음 (가짜 서버). 안쪽 호출에서 이미 넘어갔으면 State = InGame
        }
        UpdateStatus();
        RoomChanged?.Invoke(room);
        if (State == MatchState.Waiting && room.IsFull)
            State = MatchState.Starting; // "5초 후 시작합니다" → Update에서 넘어감
    }

    // 방장 일 (방장이 바뀌면 새 방장이 이어서 함)
    void DoHostWork(MultiRoomState room)
    {
        string roomId = MultiGame.RoomId;
        if (cleanedRoomId != roomId)
        {
            cleanedRoomId = roomId;
            Backend.CleanupOldRoomsAsync().Forget();
        }
        if (MultiGame.ShouldStartRoom(room, ai.IsFilling, IsFillTimeUp(room))) // 8명이 참 / (2026-12-21) 300초 뒤 AI 채우기 끝남 (8명 미만이어도)
        {
            Backend.SetFullAtAsync(roomId).Forget();
            return;
        }
        if (room.fullAtMs > 0 && Backend.ServerNowMs < room.StartAtMs)
        {
            long startAt = MultiGame.GetStartAtMs(room.fullAtMs, room.ReadyCount);
            if (startAt != room.startAtMs && startAt != lastStartAtWritten)
            {
                lastStartAtWritten = startAt;
                Backend.SetStartAtAsync(roomId, startAt).Forget();
            }
        }
    }

    static void CountPlayers(MultiRoomState room, out int humans, out int ais)
    {
        humans = ais = 0;
        if (room?.players == null)
            return;
        foreach (MultiPlayerState p in room.players)
        {
            if (p == null) continue;
            if (p.ai) ais++; else humans++;
        }
    }

    // ---- 멀티 판 시작/끝
    void EnterMultiGame()
    {
        State = MatchState.InGame;
        UpdateStatus();
        CountPlayers(Room, out int humans, out int ais);
        GameAnalytics.OnMultiMatched(humans, ais); // (2026-12-21) 방이 차기까지 기다린 시간
        // (2026-11-28) 멀티 판 = 에너지 PLAY_COST_ENERGE 소모, InGame으로 들어갈 때 (참여 버튼에서 모자라면 미리 막음)
        if (!EnergeManager.TryUsePlayCost())
            Debug.LogWarning("[Multi] 에너지가 모자란 채로 멀티 판 시작 (차감 안 함)");
        prevStageOrder = UserDataManager.stageOrder;
        prevDifficulty = UserDataManager.difficultyType;
        UserDataManager.stageOrder = MultiGame.MULTI_STAGE_ORDER;
        UserDataManager.difficultyType = MultiGame.MULTI_DIFFICULTY;
        MultiGame.IsActive = true;
        MultiGame.CanStart = false;
        // (2026-12-17) 멀티 판 동안 방 게임 수치 (로비로 돌아오면 RemoteGameData가 내 값으로 되돌림)
        RemoteGameData.UseRoom(MultiGame.RoomGameData);
        Time.timeScale = MultiGame.MULTI_TIME_SCALE;
        SceneManager.sceneLoaded += OnSceneLoaded;
        FadeCanvs.Instance.FadeOut(() => SceneManager.LoadScene(INGAME_SCENE_NAME)); // (2026-12-24) 어두운 채로 → GameManager가 밝힘
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != INGAME_SCENE_NAME || mode != LoadSceneMode.Single)
            return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnUiSceneLoaded;
        new GameObject(nameof(MultiInGameSession)).AddComponent<MultiInGameSession>(); // InGame 씬에 붙어 같이 사라짐
        if (Application.CanStreamedLevelBeLoaded(UI_SCENE_NAME))
            SceneManager.LoadScene(UI_SCENE_NAME, LoadSceneMode.Additive);
        else
        {
            Debug.LogWarning($"[Multi] {UI_SCENE_NAME} 씬이 빌드 설정에 없음 — 메뉴 Tools/Multi/Create MultiGameUI Scene · 카운트다운 없이 바로 시작");
            MultiGame.CanStart = true;
        }
    }

    string fullAtRequestedRoomId; // Update에서 fullAt을 쓴 방 (매 프레임 쓰지 않게)

    public float AiFillWaitSec => AiFillWaitForTest ?? MultiGame.AI_FILL_WAIT_SEC;

    bool IsFillTimeUp(MultiRoomState room) =>
        room != null && room.createdAt > 0 && MultiGame.GetAiFillRemain(room.createdAt, ServerNowMs, AiFillWaitSec) <= 0f;

    // ---- (2026-12-29 사용자) 대기실 방장 버튼 (MultiWaitingPanel)
    public bool IsAiAdding => ai.IsFilling;
    public bool CanAddBot => IsHost && State == MatchState.Waiting && !ai.IsFilling && MultiGame.CanAddAi(Room);
    public bool CanStartNow => IsHost && State == MatchState.Waiting && !ai.IsFilling && MultiGame.CanManualStart(Room);

    // [봇 추가]: 봇 1명 (최대 MultiGame.MAX_AI). 봇만으로는 시작 안 함 → [게임 시작] 또는 300초
    public bool AddBot()
    {
        if (!CanAddBot || Backend == null)
            return false;
        ai.FillAsync(Backend, Room, 1).Forget();
        return true;
    }

    // [게임 시작]: 방 인원 MultiGame.MANUAL_START_MIN명 이상이면 바로 시작 확정 (fullAt → "5초 후 시작")
    public bool StartNow()
    {
        if (!CanStartNow || Backend == null)
            return false;
        fullAtRequestedRoomId = Room.roomId;
        Backend.SetFullAtAsync(Room.roomId).Forget();
        return true;
    }

    // (2026-11-27) 대기 표시 카운트다운 · 방이 차면 5초 뒤 멀티 판 · 방장: 300초 안에 안 차면 AI 봇으로 채움, 판 중엔 봇 상황 올림
    void Update()
    {
        MultiRoomState room = Room;
        if (room == null || Backend == null)
            return;
        if (State == MatchState.Waiting || State == MatchState.Starting)
            UpdateStatus(); // 남은 시간 글씨
        if (State == MatchState.Starting && Backend.ServerNowMs >= MultiGame.GetEnterAtMs(room.fullAtMs))
        {
            EnterMultiGame();
            return;
        }
        if (State == MatchState.InGame)
            CheckWaveTimeout(room);
        if (!IsHost)
            return;
        if (State == MatchState.Waiting && MultiGame.ShouldStartRoom(room, ai.IsFilling, IsFillTimeUp(room)))
        {
            // (2026-12-21) AI를 다 채운 뒤엔 방 변경 알림이 이미 지나갔을 수 있어 여기서도 시작 확정 (방마다 한 번)
            if (fullAtRequestedRoomId != room.roomId)
            {
                fullAtRequestedRoomId = room.roomId;
                Backend.SetFullAtAsync(room.roomId).Forget();
            }
        }
        else if (State == MatchState.Waiting && room.fullAtMs <= 0 && room.players.Count < MultiGame.ROOM_SIZE && room.createdAt > 0
            && MultiGame.GetAiFillRemain(room.createdAt, Backend.ServerNowMs, AiFillWaitSec) <= 0f)
            ai.FillAsync(Backend, room).Forget();
        else if (State == MatchState.InGame)
            ai.Tick(Backend, room, Time.unscaledDeltaTime);
    }

    // (2026-12-13 사용자) 앱을 내렸다(홈 버튼·전화 등) 돌아옴: 판 중이면 online을 바로 바꿈 (방장이면 다음 사람이 봇·wave 시간 관리를 이어받음)
    //   돌아온 뒤 밀린 wave는 GameManager.UpdateMultiWave가 처리 (2 이상 밀렸으면 방 wave로 바로 합류, 놓친 wave 적·코인 없음)
    public bool IsAway { get; private set; }
    public float AwaySeconds { get; private set; } // 마지막으로 자리를 비운 시간 (실제 시간)
    float awayStartRealtime;

    void OnApplicationPause(bool paused) => SetAway(paused);

    public void SetAway(bool away)
    {
        if (State != MatchState.InGame || Backend == null || string.IsNullOrEmpty(MultiGame.RoomId) || IsAway == away)
            return;
        IsAway = away;
        if (away)
            awayStartRealtime = Time.realtimeSinceStartup;
        else
            AwaySeconds = Time.realtimeSinceStartup - awayStartRealtime;
        Debug.Log($"[Multi] 자리 비움 {away}{(away ? "" : $" ({AwaySeconds:0}초)")}");
        Backend.SetAwayAsync(MultiGame.RoomId, away).Forget();
    }

    // MultiGameUI 씬: 씬에서 꺼 둔 채 저장해도 Ready 창·다른 유저 목록은 켬 (꺼진 오브젝트는 스스로 못 켬)
    void OnUiSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != UI_SCENE_NAME)
            return;
        SceneManager.sceneLoaded -= OnUiSceneLoaded;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MultiReadyPanel ready in root.GetComponentsInChildren<MultiReadyPanel>(true))
            {
                ready.gameObject.SetActive(true);
                if (ready.root != null)
                    ready.root.SetActive(true);
            }
            foreach (MultiPlayersPanel players in root.GetComponentsInChildren<MultiPlayersPanel>(true))
                players.gameObject.SetActive(true);
        }
    }

    // 멀티 판을 나감 → 로비 (다음 단계: 결과·전적). 싱글 저장본이 있으면 로비에서 이어하기
    public void ExitMultiGame()
    {
        if (Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            Backend.LeaveGameAsync(MultiGame.RoomId).Forget(); // online = false → 방장이면 다음 사람이 봇을 이어서 움직임
        Backend?.StopListen();
        State = MatchState.Idle;
        Room = null;
        MultiGame.Reset();
        UserDataManager.stageOrder = prevStageOrder;
        UserDataManager.difficultyType = prevDifficulty;
        UpdateStatus();
        Time.timeScale = 1f;
        FadeCanvs.Instance.FadeOutIn(null, () => SceneManager.LoadScene(LOBBY_SCENE_NAME));
    }

    public void SetReady()
    {
        if (State == MatchState.InGame && Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            Backend.SetReadyAsync(MultiGame.RoomId).Forget();
    }

    // ---- 판 진행 (MultiInGameSession)
    public void UpdateStatus(MultiStatus status, MultiStatus prev = null)
    {
        if (State == MatchState.InGame && Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            Backend.UpdateStatusAsync(MultiGame.RoomId, status, null, prev).Forget();
    }

    // (2026-12-02) 내 용사 스킬 사용 (보기 화면 실시간)
    public void UpdateSkill(string skill)
    {
        if (State == MatchState.InGame && Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            Backend.UpdateSkillAsync(MultiGame.RoomId, skill).Forget();
    }

    // (2026-12-17 사용자) 내 슬라임 체력 % (참가자 목록 체력 막대)
    public void UpdateHp(int hp)
    {
        if (State == MatchState.InGame && Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            Backend.UpdateHpAsync(MultiGame.RoomId, hp).Forget();
    }

    // (2026-12-20 사용자) 내 슬라임 체력량 (null = 안 바뀜)
    public void UpdateHpValue(int? cur, int? max)
    {
        if (State == MatchState.InGame && Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            Backend.UpdateHpValueAsync(MultiGame.RoomId, cur, max).Forget();
    }

    // (2026-12-13 사용자) 빠른 채팅 (MultiChat.Send) — 판 중 + (2026-12-29 사용자) 대기실(방에 들어간 뒤)
    public bool CanChat => (State == MatchState.InGame || State == MatchState.Waiting || State == MatchState.Starting)
        && Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId);

    public void SendChat(string chat)
    {
        if (CanChat)
            Backend.UpdateChatAsync(MultiGame.RoomId, chat).Forget();
    }

    // ---- (2026-12-13 사용자) 방 wave 공유 (멀티 진행 방식)
    // 내가 지금 wave 적을 모두 처치함 → 방 wave를 fromIdx + 1로 (가장 먼저면 성공 = 8명 모두 다음 wave). 성공하면 서버 응답 전에 바로 반영
    public async UniTask<bool> AdvanceWave(int fromIdx)
    {
        if (State != MatchState.InGame || Backend == null || string.IsNullOrEmpty(MultiGame.RoomId))
            return false;
        bool ok = await Backend.AdvanceWaveAsync(MultiGame.RoomId, fromIdx);
        if (ok)
        {
            MultiGame.MarkAdvanced(fromIdx + 1);
            Debug.Log($"[Multi] 내가 가장 먼저 wave {fromIdx + 1} 정리 → 방 wave {fromIdx + 2} 시작");
        }
        return ok;
    }

    // 방 wave 시작부터 60초가 지나면 다음 wave (판 중인 모두가 확인, 트랜잭션이라 한 명만 넘김. 내 판이 끝나 결과 창이어도 계속 → 남은 사람·봇 진행)
    float waveTimeoutCooldown;
    void CheckWaveTimeout(MultiRoomState room)
    {
        if (!MultiGame.IsRuleActive || room.fullAtMs <= 0)
            return;
        waveTimeoutCooldown -= Time.unscaledDeltaTime;
        if (waveTimeoutCooldown > 0f)
            return;
        long now = Backend.ServerNowMs;
        // (2026-12-29 사용자) 공용 시장 wave = 시장이 끝난 뒤부터 60초 (시장 중·시장을 기다리는 중엔 안 셈)
        long baseAt = MultiMarket.WaveTimerBaseMs(room, now);
        if (now < room.StartAtMs || baseAt < 0 || !MultiGame.IsWaveTimedOut(room.waveIdx, baseAt, now))
            return;
        waveTimeoutCooldown = 1f; // 응답이 올 때까지 매 프레임 부르지 않음
        Backend.AdvanceWaveAsync(MultiGame.RoomId, room.waveIdx).Forget();
    }

    public async UniTask<bool> ReportReach()
    {
        if (Backend == null || string.IsNullOrEmpty(MultiGame.RoomId))
            return false;
        return await Backend.ReportReachAsync(MultiGame.RoomId);
    }

    public async UniTask ReportEnd()
    {
        if (Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            await Backend.ReportEndAsync(MultiGame.RoomId);
    }

    public long ServerNowMs => Backend != null ? Backend.ServerNowMs : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public string MyUid => Backend?.MyUid;

    // ---- 로비 대기 창 (대기 중에만, 지금 씬에서 찾음 — 꺼 둔 채 저장해도 찾음)
    void EnsureStatusPanel()
    {
        if (statusPanel != null)
            return;
        statusPanel = FindFirstObjectByType<MultiWaitingPanel>(FindObjectsInactive.Include);
        if (statusPanel == null)
            Debug.LogWarning("[Multi] 로비 대기 창(MultiWaitingPanel) 없음 — 메뉴 Tools/Lobby/Add Online Waiting Canvas");
    }

    void UpdateStatus()
    {
        if (statusPanel == null && IsWaiting)
            EnsureStatusPanel();
        if (statusPanel == null)
            return;
        bool show = IsWaiting && !adPhase;
        statusPanel.SetVisible(show);
        if (show)
        {
            long now = ServerNowMs;
            statusPanel.Set(Room != null ? Room.Count : 1, MultiGame.ROOM_SIZE, RoomCode, IsHost);
            if (State == MatchState.Joining)
                statusPanel.SetSearching(false); // (2026-12-24) 광고는 대기 창 열기 전에 끝남 → 광고 안내 문구 없음
            else if (State == MatchState.Starting && Room != null)
                statusPanel.SetStarting(MultiGame.GetRemainSeconds(MultiGame.GetEnterAtMs(Room.fullAtMs), now));
            else
                statusPanel.SetWaiting(Room != null ? MultiGame.GetAiFillRemain(Room.createdAt, now, AiFillWaitSec) : AiFillWaitSec, ai.IsFilling);
        }
    }

    // 테스트: 가짜 서버에서 그 유저가 나감
    public void SimulateLeaveForTest(string uid) => (Backend as FakeMultiBackend)?.SimulateLeave(uid);

    // 테스트: 상태 초기화
    public static void ResetForTest()
    {
        if (instance != null)
        {
            instance.Backend?.StopListen();
            Destroy(instance.gameObject);
        }
        instance = null;
        MultiGame.Reset();
    }
}
