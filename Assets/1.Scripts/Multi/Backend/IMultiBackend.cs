using System;
using Cysharp.Threading.Tasks;

// (2026-11-27) 멀티 서버 통신 (Firebase / 에디터용 가짜). MultiMatchManager가 고름
public interface IMultiBackend
{
    string MyUid { get; }
    // 서버 시각(ms) 추정 (기기 시각 + 서버 시각 차이)
    long ServerNowMs { get; }

    // 빠른 매칭: 사람을 모으는 공개 방에 들어감 → 방 번호 (실패하면 error key)
    UniTask<MultiJoinResult> JoinAsync(string nickname);
    // 방만들기: 새 방(코드로만 입장)
    UniTask<MultiJoinResult> CreateRoomAsync(string nickname);
    // 코드입력: 그 코드의 방에 들어감
    UniTask<MultiJoinResult> JoinByCodeAsync(string nickname, string code);
    // 대기 중 나가기 (방이 차기 전만)
    UniTask LeaveAsync(string roomId);
    // 방 상태 구독 (바뀔 때마다 onChanged, 메인 스레드)
    void Listen(string roomId, Action<MultiRoomState> onChanged);
    void StopListen();
    UniTask SetReadyAsync(string roomId);
    // (2026-12-02) 보기 화면: 그 유저 상황을 서버에서 바로 받음 (없으면 null)
    UniTask<MultiPlayerState> FetchPlayerAsync(string roomId, string uid);
    // (2026-12-17) 방 게임 수치 (방을 만들 때 Firebase gameData를 rooms/{id}/gameData에 넣은 JSON, 없으면 null) → RemoteGameData.UseRoom
    UniTask<string> FetchRoomGameDataAsync(string roomId);
    // (2026-12-17 사용자) 방 게임 수치 버전 (rooms/{id}/gameDataVersion, 없으면 null). 내 버전과 같으면 방 값을 안 받고 내 값
    UniTask<string> FetchRoomGameDataVersionAsync(string roomId);

    // ---- 방장이 하는 일 (MultiMatchManager가 방장일 때만 부름)
    UniTask SetFullAtAsync(string roomId);                 // 8명이 차면 시작 기준 시각 (서버 시각)
    UniTask SetStartAtAsync(string roomId, long startAtMs); // Ready 수가 바뀔 때마다 시작 시각
    UniTask CleanupOldRoomsAsync();                         // 시작 5시간 지난 방 지우기

    UniTask AddAiPlayerAsync(string roomId, string aiUid, string nickname, int recordSlot); // AI 봇 자리 + 정보 (Ready 상태)

    // 판 상황 (wave·슬라임·미니언·배치). uid = null이면 나, 아니면 그 AI 봇 (방장)
    //   (2026-12-20 사용자) prev = 지난번에 올린 값 → 바뀐 칸만 씀 (null = 모두). 바뀐 게 없으면 안 보냄
    UniTask UpdateStatusAsync(string roomId, MultiStatus status, string uid = null, MultiStatus prev = null);
    // (2026-12-02) 마지막 용사 스킬 사용 (MultiGame.FormatSkill) → 보기 화면이 그 자리에 연출. uid = null이면 나, 아니면 그 AI 봇
    UniTask UpdateSkillAsync(string roomId, string skill, string uid = null);
    // (2026-12-13 사용자) 빠른 채팅 (MultiChat "시각ms|id"). uid = null이면 나, 아니면 그 AI 봇
    UniTask UpdateChatAsync(string roomId, string chat, string uid = null);
    // (2026-12-17 사용자) 슬라임 체력 % (0~100) → 참가자 목록 체력 막대. uid = null이면 나, 아니면 그 AI 봇
    UniTask UpdateHpAsync(string roomId, int hp, string uid = null);
    // (2026-12-20 사용자) 내 슬라임 체력량 (현재·최대, 정수). null = 안 바뀜 → 바뀐 값만 씀 (봇은 기록에 비율만 있어 UpdateHpAsync %)
    UniTask UpdateHpValueAsync(string roomId, int? cur, int? max);
    // (2026-12-13 사용자) 방 wave를 fromIdx → fromIdx + 1로 (트랜잭션: 지금 방 wave가 fromIdx일 때만). 내가 넘겼으면 true
    //   부르는 때 = 내가 wave 적을 모두 처치함 / 방 wave 시작부터 60초 지남 (누구든 먼저 부른 한 명만 넘김)
    UniTask<bool> AdvanceWaveAsync(string roomId, int fromIdx);
    // (2026-12-13 사용자) 방에서 한 명만 받는 것 차지 (rooms/{id}/claims/{key} = uid, 트랜잭션). 내가 차지했으면(이미 내 것이어도) true
    //   예: "firstElite" = 가장 먼저 엘리트·보스 처치 미션 (다른 유저는 못 받음)
    UniTask<bool> ClaimAsync(string roomId, string key);
    // (2026-12-29 사용자) 이번 판 덱 (공용 미니언 교환 뒤, "Key,…") → 시장 미니언 후보. uid = null이면 나, 아니면 그 AI 봇
    UniTask UpdateDeckAsync(string roomId, string deck, string uid = null);
    // (2026-12-29 사용자) 공용 시장 만들기 (방장, rooms/{id}/market/{wave}: 이미 있으면 안 씀). 내가 만들었으면 true
    UniTask<bool> CreateMarketAsync(string roomId, int wave, string items, string order, long startAtMs);
    // (2026-12-29 사용자) 시장 물건 고르기 (picks 트랜잭션: 그 물건이 비어 있고 who가 아직 안 골랐을 때만). who = 고르는 사람 (나 / 방장이 대신 = 봇·시간 초과)
    UniTask<bool> PickMarketAsync(string roomId, int wave, int itemIdx, string who);
    // 웨이브 50 보스 처치 → 도착 시각 기록 + 가장 먼저면 우승(true)
    UniTask<bool> ReportReachAsync(string roomId, string uid = null);
    // 판이 끝남 (도착 또는 탈락)
    UniTask ReportEndAsync(string roomId, string uid = null);
    // (2026-12-13 사용자) 앱을 내림(away = true) / 돌아옴(false): online을 바로 바꿈 → 자리 비운 사람이 방장이면 다음 사람이 이어받음
    //   돌아오면 online = true + 끊김 대비(onDisconnect → online false)를 다시 걸어 둠
    UniTask SetAwayAsync(string roomId, bool away);
    // 멀티 판을 나감 (online = false → 방장이면 다음 사람이 이어받음)
    UniTask LeaveGameAsync(string roomId);
}

public class MultiJoinResult
{
    public string roomId;
    public string error; // 번역 key (Multi_JoinFailed · Multi_CodeNotFound · Multi_RoomFull · Multi_RoomStarted)
    public bool Ok => !string.IsNullOrEmpty(roomId);
    public static MultiJoinResult Fail(string error) => new MultiJoinResult { error = error };
    public static MultiJoinResult Success(string roomId) => new MultiJoinResult { roomId = roomId };
}

public class MultiStatus
{
    public int wave;
    public int slimeLv;
    public string heroKey;
    public string minions;
    public string board;
    public bool breakTime;

    public MultiStatus Clone() => (MultiStatus)MemberwiseClone();

    // (2026-12-20 사용자) 통신량 줄이기: prev와 다른 칸만 (서버 칸 이름 → 값). prev = null이면 모두
    public System.Collections.Generic.Dictionary<string, object> Diff(MultiStatus prev)
    {
        var d = new System.Collections.Generic.Dictionary<string, object>();
        if (prev == null || prev.wave != wave) d["wave"] = wave;
        if (prev == null || prev.slimeLv != slimeLv) d["slimeLv"] = slimeLv;
        if (prev == null || (prev.heroKey ?? "") != (heroKey ?? "")) d["heroKey"] = heroKey ?? "";
        if (prev == null || (prev.minions ?? "") != (minions ?? "")) d["minions"] = minions ?? "";
        if (prev == null || (prev.board ?? "") != (board ?? "")) d["board"] = board ?? "";
        if (prev == null || prev.breakTime != breakTime) d["breakTime"] = breakTime;
        return d;
    }

    public static MultiStatus From(MultiPlayerState p) => p == null ? null : new MultiStatus
    {
        wave = p.wave, slimeLv = p.slimeLv, heroKey = p.heroKey, minions = p.minions, board = p.board, breakTime = p.breakTime,
    };
}
