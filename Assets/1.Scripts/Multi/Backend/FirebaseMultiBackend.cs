using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Firebase.Database;
using UnityEngine;

// (2026-11-27) 멀티 서버 = Firebase Realtime Database 멀티 전용 인스턴스 (FirebaseDatabaseConfig.Multi, 보안 규칙 = firebase/multi.rules.json)
// 경로
//   counter = 마지막 방 번호 (트랜잭션 +1 → 방 번호 1, 2, 3 … 고유)
//   lobby/roomId = 빠른 매칭으로 지금 사람을 모으는 공개 방 (차면 다음 사람이 새 방으로 바꿈)
//   codes/{7자리 코드} = 방 번호 (방을 만든 사람이 만듦, 친구는 코드입력으로 입장)
//   rooms/{방 번호} = { createdAt, code, isPrivate(안 씀, 모든 방 같음), seats{uid:true}(자리, 트랜잭션 8명), fullAt(방장이 8명 차면 서버 시각 = 시작 기준),
//                     startAt(방장이 Ready 수마다 다시 씀), winnerUid(가장 먼저 도착, 트랜잭션),
//                     wave{idx, at}(2026-12-13 방 wave 공유: 가장 먼저 정리한 사람·60초 초과가 +1, 트랜잭션),
//                     market/{wave}{items, order, startAt, picks/{idx}}(2026-12-29 공용 시장: 방장이 만들고, 고르기는 트랜잭션),
//                     players/{uid} = { nickname, ready, joinedAt, online, wave, slimeLv, heroKey, minions, board, breakTime, lastSkill, chat, hp, deck, reachedAt, ended, endedAt } }
// 방장 = online인 사람 중 가장 먼저 들어온 사람 (MultiRoomState.HostUid, 방장이 나가거나 끊기면 다음 사람) → fullAt·startAt·오래된 방 정리 (MultiMatchManager)
// 지우기: 방은 시작(fullAt, 안 찼으면 createdAt) 5시간 뒤 삭제 (방장이 될 때 CleanupOldRoomsAsync, 규칙도 5시간 지난 방만 삭제 허용). 코드도 같이 지움
// 대기 중 앱이 꺼지면 자리·유저를 비움(onDisconnect). 방이 차면 그 대신 online = false
public class FirebaseMultiBackend : IMultiBackend
{
    const string COUNTER_PATH = "counter";
    const string LOBBY_ROOM_PATH = "lobby/roomId";
    const string CODES_PATH = "codes";
    const string ROOMS_PATH = "rooms";
    const int CLEANUP_BATCH = 20;
    const int JOIN_RETRY = 4;

    string uid;
    string lastNickname; // 대기 중 연결이 끊겼다 돌아오면 다시 들어갈 때 씀
    bool rejoining;
    long serverOffsetMs;
    DatabaseReference listenRef;
    EventHandler<ValueChangedEventArgs> listenHandler;
    bool offsetListening;

    static Firebase.Database.FirebaseDatabase Db => FirebaseDatabaseConfig.Multi;
    static DatabaseReference Root => Db.RootReference;
    static DatabaseReference Room(string roomId) => Root.Child(ROOMS_PATH).Child(roomId);
    DatabaseReference Me(string roomId) => Room(roomId).Child("players").Child(uid);
    static DatabaseReference Player(string roomId, string who) => Room(roomId).Child("players").Child(who);
    DatabaseReference MySeat(string roomId) => Room(roomId).Child("seats").Child(uid);

    public string MyUid => uid;
    public long ServerNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + serverOffsetMs;

    async UniTask<bool> EnsureUid()
    {
        if (!string.IsNullOrEmpty(uid))
            return true;
        if (FirebaseManager.Instance == null || FirebaseManager.Instance.firebaseAuth == null)
            return false;
        uid = await FirebaseManager.Instance.firebaseAuth.EnsureSignedInAsync();
        if (!offsetListening && !string.IsNullOrEmpty(uid))
        {
            offsetListening = true;
            Db.GetReference(".info/serverTimeOffset").ValueChanged += (s, e) =>
            {
                if (e.Snapshot?.Value != null)
                    serverOffsetMs = Convert.ToInt64(e.Snapshot.Value);
            };
        }
        return !string.IsNullOrEmpty(uid);
    }

    // (2026-12-17) Firebase는 트랜잭션을 Abort하면 작업을 실패(예외)로 끝냄 → 우리가 Abort한 경우는 정상 결과로 처리
    //   update: true = 고친 값으로 확정, false = Abort. 반환 = 확정했는지
    static async UniTask<bool> TransactAsync(DatabaseReference reference, Func<MutableData, bool> update)
    {
        bool aborted = false;
        try
        {
            await reference.RunTransaction(data =>
            {
                aborted = !update(data);
                return aborted ? TransactionResult.Abort() : TransactionResult.Success(data);
            }).AsUniTask();
            return true;
        }
        catch (Exception) when (aborted)
        {
            return false;
        }
    }

    // ---- 방 만들기 (번호 + 코드)
    async UniTask<string> NewRoomAsync(bool isPrivate)
    {
        long index = 0;
        await Root.Child(COUNTER_PATH).RunTransaction(data =>
        {
            index = (data.Value != null ? Convert.ToInt64(data.Value) : 0) + 1;
            data.Value = index;
            return TransactionResult.Success(data);
        }).AsUniTask();
        string roomId = index.ToString();
        string code = null;
        var rng = new System.Random(Guid.NewGuid().GetHashCode());
        for (int i = 0; i < 6 && code == null; i++)
        {
            string tryCode = rng.Next(1000000, 10000000).ToString();
            bool ok = await TransactAsync(Root.Child(CODES_PATH).Child(tryCode), data =>
            {
                if (data.Value != null)
                    return false;
                data.Value = roomId;
                return true;
            });
            if (ok)
                code = tryCode;
        }
        await Room(roomId).UpdateChildrenAsync(new Dictionary<string, object>
        {
            { "createdAt", ServerValue.Timestamp },
            { "code", code ?? "" },
            { "isPrivate", isPrivate },
        }).AsUniTask();
        // (2026-12-17) 방 게임 수치 = 지금 Firebase(게임 수치 DB)에 있는 gameData (대기열·코드로 방이 알려지기 전에 씀)
        //   따로 쓰는 이유: 보안 규칙(multi.rules.json gameData)이 아직 게시 전이어도 방 만들기는 되게. 실패하면 모두 각자 값
        try
        {
            string payload = await RemoteGameData.FetchRoomPayloadAsync();
            if (payload != null)
                await Room(roomId).UpdateChildrenAsync(new Dictionary<string, object>
                {
                    { "gameData", payload },
                    { "gameDataVersion", RemoteGameData.GetPayloadVersion(payload) ?? "" },
                }).AsUniTask();
        }
        catch (Exception e) { Debug.LogWarning($"[Multi] 방 게임 수치 올리기 실패 (multi.rules.json gameData 규칙 확인) : {e.Message}"); }
        Debug.Log($"[Multi] {roomId}번 방 생성 (코드 {code}, {(isPrivate ? "방만들기" : "빠른 매칭")})");
        return roomId;
    }

    // 자리 잡기: 들어가면 인원 수, 꽉 찼으면 -1
    async UniTask<int> TakeSeatAsync(string roomId, string who = null)
    {
        string myUid = who ?? uid;
        int count = -1;
        bool ok = await TransactAsync(Room(roomId).Child("seats"), data =>
        {
            var seats = data.Value as Dictionary<string, object>;
            seats = seats != null ? new Dictionary<string, object>(seats) : new Dictionary<string, object>();
            if (!seats.ContainsKey(myUid))
            {
                if (seats.Count >= MultiGame.ROOM_SIZE)
                    return false; // 꽉 참
                seats[myUid] = true;
            }
            count = seats.Count;
            data.Value = seats;
            return true;
        });
        return ok ? count : -1;
    }

    // 자리를 잡은 뒤 유저 정보 + 끊김 처리
    async UniTask EnterRoomAsync(string roomId, string nickname)
    {
        await Me(roomId).SetValueAsync(new Dictionary<string, object>
        {
            { "nickname", nickname },
            { "ready", false },
            { "online", true },
            { "joinedAt", ServerValue.Timestamp },
        }).AsUniTask();
        // 차기 전에 앱이 꺼지면 자리·유저 비움 (차면 Listen에서 online = false로 바꿈)
        await Me(roomId).OnDisconnect().RemoveValue().AsUniTask();
        await MySeat(roomId).OnDisconnect().RemoveValue().AsUniTask();
    }

    static async UniTask<bool> IsStartedAsync(string roomId)
    {
        DataSnapshot full = await Room(roomId).Child("fullAt").GetValueAsync().AsUniTask();
        return full.Exists;
    }

    public async UniTask<MultiJoinResult> JoinAsync(string nickname)
    {
        try
        {
            if (!await EnsureUid())
                return MultiJoinResult.Fail("Multi_JoinFailed");
            lastNickname = nickname;
            for (int i = 0; i < JOIN_RETRY; i++)
            {
                DataSnapshot lobby = await Root.Child(LOBBY_ROOM_PATH).GetValueAsync().AsUniTask();
                string roomId = lobby.Value != null ? Convert.ToString(lobby.Value) : null;
                if (string.IsNullOrEmpty(roomId) || !await IsJoinableLobbyRoomAsync(roomId))
                    roomId = await SwapLobbyRoomAsync(roomId);
                int count = await TakeSeatAsync(roomId);
                if (count < 0)
                {
                    await SwapLobbyRoomAsync(roomId); // 꽉 참 → 다음 사람부터 새 방
                    continue;
                }
                await EnterRoomAsync(roomId, nickname);
                Debug.Log($"[Multi] {roomId}번 방 참여 ({count}/{MultiGame.ROOM_SIZE})");
                return MultiJoinResult.Success(roomId);
            }
            return MultiJoinResult.Fail("Multi_JoinFailed");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 빠른 매칭 실패 : {e.Message}");
            return MultiJoinResult.Fail("Multi_JoinFailed");
        }
    }

    // (2026-12-17) 빠른 매칭 대기열 방에 들어가도 되는지
    //   AI 봇 대기 시간(300초)은 방 생성(createdAt)부터 세므로, 모두 나가 빈 방·이미 300초가 지난 방에 들어가면 바로 봇으로 채워짐
    //   → 시작한 방·지워진 방(createdAt 없음)·빈 방·대기 시간이 끝난 방은 새 방으로
    async UniTask<bool> IsJoinableLobbyRoomAsync(string roomId)
    {
        DataSnapshot room = await Room(roomId).GetValueAsync().AsUniTask();
        if (room == null || !room.Exists)
            return false;
        long createdAt = ToLong(room.Child("createdAt").Value);
        if (createdAt <= 0 || room.Child("fullAt").Exists || room.Child("seats").ChildrenCount == 0)
            return false;
        return MultiGame.GetAiFillRemain(createdAt, ServerNowMs, MultiGame.AI_FILL_WAIT_SEC) > 0f;
    }

    // 대기열 방이 expected(없음·찬 방)면 새 공개 방으로 바꿈. 이미 다른 사람이 바꿨으면 그 방
    async UniTask<string> SwapLobbyRoomAsync(string expected)
    {
        string newRoom = await NewRoomAsync(false);
        string result = newRoom;
        await TransactAsync(Root.Child(LOBBY_ROOM_PATH), data =>
        {
            string cur = data.Value != null ? Convert.ToString(data.Value) : null;
            if (!string.IsNullOrEmpty(cur) && cur != expected)
            {
                result = cur;
                return false;
            }
            data.Value = newRoom;
            result = newRoom;
            return true;
        });
        return result; // 안 쓴 새 방은 5시간 뒤 정리
    }

    public async UniTask<MultiJoinResult> CreateRoomAsync(string nickname)
    {
        try
        {
            if (!await EnsureUid())
                return MultiJoinResult.Fail("Multi_JoinFailed");
            lastNickname = nickname;
            // (2026-11-27) 방만들기 = 새 방을 만들어 빠른 매칭 대기열의 방으로 (다른 방과 똑같음, 코드로도 입장)
            string roomId = await NewRoomAsync(false);
            await Root.Child(LOBBY_ROOM_PATH).SetValueAsync(roomId).AsUniTask();
            if (await TakeSeatAsync(roomId) < 0)
                return MultiJoinResult.Fail("Multi_JoinFailed");
            await EnterRoomAsync(roomId, nickname);
            return MultiJoinResult.Success(roomId);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 방만들기 실패 : {e.Message}");
            return MultiJoinResult.Fail("Multi_JoinFailed");
        }
    }

    public async UniTask<MultiJoinResult> JoinByCodeAsync(string nickname, string code)
    {
        try
        {
            if (!MultiGame.IsValidCode(code))
                return MultiJoinResult.Fail("Multi_CodeNotFound");
            if (!await EnsureUid())
                return MultiJoinResult.Fail("Multi_JoinFailed");
            lastNickname = nickname;
            DataSnapshot snap = await Root.Child(CODES_PATH).Child(code).GetValueAsync().AsUniTask();
            string roomId = snap.Value != null ? Convert.ToString(snap.Value) : null;
            if (string.IsNullOrEmpty(roomId))
                return MultiJoinResult.Fail("Multi_CodeNotFound");
            if (await IsStartedAsync(roomId))
                return MultiJoinResult.Fail("Multi_RoomStarted");
            if (await TakeSeatAsync(roomId) < 0)
                return MultiJoinResult.Fail("Multi_RoomFull");
            await EnterRoomAsync(roomId, nickname);
            return MultiJoinResult.Success(roomId);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 코드 입장 실패 : {e.Message}");
            return MultiJoinResult.Fail("Multi_JoinFailed");
        }
    }

    // ---- 방장
    public async UniTask AddAiPlayerAsync(string roomId, string aiUid, string nickname, int recordSlot)
    {
        try
        {
            if (await TakeSeatAsync(roomId, aiUid) < 0)
                return;
            await Player(roomId, aiUid).SetValueAsync(new Dictionary<string, object>
            {
                { "nickname", nickname },
                { "ready", true },
                { "online", true },
                { "ai", true },
                { "aiSlot", recordSlot },
                { "wave", 1 },
                { "joinedAt", ServerValue.Timestamp },
            }).AsUniTask();
        }
        catch (Exception e) { Debug.LogWarning($"[Multi] AI 봇 추가 실패 : {e.Message}"); }
    }

    public async UniTask SetAwayAsync(string roomId, bool away)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return;
        try
        {
            if (away)
            {
                await Me(roomId).Child("online").SetValueAsync(false).AsUniTask();
                return;
            }
            await Me(roomId).Child("online").OnDisconnect().SetValue(false).AsUniTask();
            await Me(roomId).Child("online").SetValueAsync(true).AsUniTask();
        }
        catch (Exception e) { Debug.LogWarning($"[Multi] 자리 비움 {away} 실패 : {e.Message}"); }
    }

    public async UniTask LeaveGameAsync(string roomId)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return;
        try { await Me(roomId).Child("online").SetValueAsync(false).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 나가기(online) 실패 : {e.Message}"); }
    }

    public async UniTask SetFullAtAsync(string roomId)
    {
        try { await Room(roomId).Child("fullAt").SetValueAsync(ServerValue.Timestamp).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] fullAt 실패 : {e.Message}"); }
    }

    public async UniTask SetStartAtAsync(string roomId, long startAtMs)
    {
        try { await Room(roomId).Child("startAt").SetValueAsync(startAtMs).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] startAt 실패 : {e.Message}"); }
    }

    // 시작 5시간이 지난 방 지우기 (오래된 순으로 최대 CLEANUP_BATCH개, 코드도 같이, 실패해도 무시)
    public async UniTask CleanupOldRoomsAsync()
    {
        try
        {
            long now = ServerNowMs;
            DataSnapshot snap = await Root.Child(ROOMS_PATH).OrderByChild("createdAt")
                .EndAt(now - MultiGame.ROOM_LIFETIME_MS).LimitToFirst(CLEANUP_BATCH).GetValueAsync().AsUniTask();
            foreach (DataSnapshot room in snap.Children)
            {
                if (!MultiGame.IsExpired(ToLong(room.Child("createdAt").Value), ToLong(room.Child("fullAt").Value), now))
                    continue;
                string code = room.Child("code").Value as string;
                if (!string.IsNullOrEmpty(code))
                    await Root.Child(CODES_PATH).Child(code).RemoveValueAsync().AsUniTask();
                await room.Reference.RemoveValueAsync().AsUniTask();
                Debug.Log($"[Multi] 오래된 방 {room.Key} 삭제");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 오래된 방 정리 실패 : {e.Message}");
        }
    }

    public async UniTask LeaveAsync(string roomId)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return;
        try
        {
            if (await IsStartedAsync(roomId))
                return; // 시작한 방은 자리 유지
            await MySeat(roomId).RemoveValueAsync().AsUniTask();
            await Me(roomId).RemoveValueAsync().AsUniTask();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 나가기 실패 : {e.Message}");
        }
    }

    public void Listen(string roomId, Action<MultiRoomState> onChanged)
    {
        StopListen();
        listenRef = Root.Child(ROOMS_PATH).Child(roomId);
        bool canceledDisconnect = false;
        listenHandler = (s, e) =>
        {
            if (e.DatabaseError != null)
            {
                Debug.LogWarning($"[Multi] 방 구독 오류 : {e.DatabaseError.Message}");
                return;
            }
            MultiRoomState state = Parse(roomId, e.Snapshot);
            // (2026-12-17) 대기 중 앱을 내렸다가(친구 초대 공유 창 등) 연결이 끊기면 onDisconnect로 내 자리·정보가 지워짐
            //   → 돌아와도 방에 내가 없어 인원·방장이 어긋남(방장이 없으면 봇도 안 채움). 아직 시작 전이면 다시 들어감
            if (state.fullAtMs <= 0 && state.createdAt > 0 && !string.IsNullOrEmpty(uid) && state.Get(uid) == null)
                RejoinAsync(roomId).Forget();
            if (state.fullAtMs > 0 && !canceledDisconnect && !string.IsNullOrEmpty(uid))
            {
                canceledDisconnect = true; // 시작한 판은 끊겨도 자리 유지, 대신 online = false (방장이 다음 사람으로)
                Me(roomId).OnDisconnect().Cancel();
                MySeat(roomId).OnDisconnect().Cancel();
                Me(roomId).Child("online").OnDisconnect().SetValue(false);
                Me(roomId).Child("online").SetValueAsync(true);
            }
            onChanged?.Invoke(state);
        };
        listenRef.ValueChanged += listenHandler;
    }

    async UniTask RejoinAsync(string roomId)
    {
        if (rejoining)
            return;
        rejoining = true;
        try
        {
            if (await TakeSeatAsync(roomId) < 0)
            {
                Debug.LogWarning($"[Multi] {roomId}번 방 다시 들어가기 실패 (꽉 참)");
                return;
            }
            if (listenRef == null || listenRef.Key != roomId)
            {
                await MySeat(roomId).RemoveValueAsync().AsUniTask(); // 그 사이 취소함
                return;
            }
            await EnterRoomAsync(roomId, lastNickname ?? "");
            Debug.Log($"[Multi] 연결이 끊겼다 돌아와 {roomId}번 방에 다시 들어감");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 방 다시 들어가기 실패 : {e.Message}");
        }
        finally
        {
            rejoining = false;
        }
    }

    public void StopListen()
    {
        if (listenRef != null && listenHandler != null)
            listenRef.ValueChanged -= listenHandler;
        listenRef = null;
        listenHandler = null;
    }

    public async UniTask SetReadyAsync(string roomId)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return;
        try { await Me(roomId).Child("ready").SetValueAsync(true).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] Ready 실패 : {e.Message}"); }
    }

    public async UniTask UpdateStatusAsync(string roomId, MultiStatus status, string who = null, MultiStatus prev = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || status == null)
            return;
        Dictionary<string, object> changed = status.Diff(prev); // (2026-12-20 사용자) 바뀐 칸만
        if (changed.Count == 0)
            return;
        try { await Player(roomId, who ?? uid).UpdateChildrenAsync(changed).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 상황 올리기 실패 : {e.Message}"); }
    }

    public async UniTask UpdateSkillAsync(string roomId, string skill, string who = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(skill))
            return;
        try { await Player(roomId, who ?? uid).Child("lastSkill").SetValueAsync(skill).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 스킬 올리기 실패 : {e.Message}"); }
    }

    public async UniTask UpdateHpAsync(string roomId, int hp, string who = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return;
        try { await Player(roomId, who ?? uid).Child("hp").SetValueAsync(Mathf.Clamp(hp, 0, 100)).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 체력 올리기 실패 : {e.Message}"); }
    }

    public async UniTask UpdateHpValueAsync(string roomId, int? cur, int? max)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || (cur == null && max == null))
            return;
        var changed = new Dictionary<string, object>();
        if (cur != null) changed["hpCur"] = Mathf.Max(0, cur.Value);
        if (max != null) changed["hpMax"] = Mathf.Max(0, max.Value);
        try { await Me(roomId).UpdateChildrenAsync(changed).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 체력 올리기 실패 : {e.Message}"); }
    }

    public async UniTask UpdateChatAsync(string roomId, string chat, string who = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(chat))
            return;
        try { await Player(roomId, who ?? uid).Child("chat").SetValueAsync(chat).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 채팅 올리기 실패 : {e.Message}"); }
    }

    // (2026-12-13 사용자) rooms/{id}/wave = { idx, at } (트랜잭션). 서버 시각 값은 트랜잭션에 못 넣어서 ServerNowMs(추정)
    public async UniTask<bool> AdvanceWaveAsync(string roomId, int fromIdx)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || fromIdx + 1 >= GameSetting.LAST_WAVE)
            return false;
        bool advanced = false;
        try
        {
            advanced = await TransactAsync(Room(roomId).Child("wave"), data =>
            {
                var cur = data.Value as Dictionary<string, object>;
                // 로컬 캐시가 비었으면(처음) fromIdx라고 가정하고 씀 → 서버 값이 다르면 Firebase가 실제 값으로 다시 부름
                int idx = cur != null && cur.TryGetValue("idx", out object v) ? (int)ToLong(v) : fromIdx;
                if (idx != fromIdx)
                    return false;
                data.Value = new Dictionary<string, object> { { "idx", fromIdx + 1 }, { "at", ServerNowMs } };
                return true;
            });
            return advanced;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] wave 넘기기 실패 : {e.Message}");
            return false;
        }
    }

    public async UniTask<bool> ClaimAsync(string roomId, string key)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(key))
            return false;
        bool mine = false;
        try
        {
            await TransactAsync(Room(roomId).Child("claims").Child(key), data =>
            {
                if (data.Value != null)
                {
                    mine = Convert.ToString(data.Value) == uid;
                    return false;
                }
                data.Value = uid;
                mine = true;
                return true;
            });
            return mine;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 차지 실패 ({key}) : {e.Message}");
            return false;
        }
    }

    public async UniTask UpdateDeckAsync(string roomId, string deck, string who = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || deck == null)
            return;
        try { await Player(roomId, who ?? uid).Child("deck").SetValueAsync(deck).AsUniTask(); }
        catch (Exception e) { Debug.LogWarning($"[Multi] 덱 올리기 실패 : {e.Message}"); }
    }

    // (2026-12-29 사용자) rooms/{id}/market/{wave} = { items, order, startAt, picks/{idx} = "uid|시각ms" }
    public async UniTask<bool> CreateMarketAsync(string roomId, int wave, string items, string order, long startAtMs)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return false;
        try
        {
            return await TransactAsync(Room(roomId).Child("market").Child(wave.ToString()), data =>
            {
                if (data.Value != null)
                    return false; // 이미 있음 (다른 방장이 먼저 만듦)
                data.Value = new Dictionary<string, object> { { "items", items }, { "order", order }, { "startAt", startAtMs } };
                return true;
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 시장 만들기 실패 : {e.Message}");
            return false;
        }
    }

    public async UniTask<bool> PickMarketAsync(string roomId, int wave, int itemIdx, string who)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(who) || itemIdx < 0)
            return false;
        try
        {
            return await TransactAsync(Room(roomId).Child("market").Child(wave.ToString()).Child("picks"), data =>
            {
                var cur = data.Value as Dictionary<string, object>;
                var picks = cur != null ? new Dictionary<string, object>(cur) : new Dictionary<string, object>();
                string key = itemIdx.ToString();
                if (picks.ContainsKey(key))
                    return false; // 이미 누가 가져감
                foreach (object v in picks.Values)
                    if (MultiMarketState.TryParsePick(Convert.ToString(v), out string u, out _) && u == who)
                        return false; // 이미 고름
                picks[key] = MultiMarketState.FormatPick(who, ServerNowMs);
                data.Value = picks;
                return true;
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 시장 고르기 실패 : {e.Message}");
            return false;
        }
    }

    public async UniTask<bool> ReportReachAsync(string roomId, string who = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return false;
        string myUid = who ?? uid;
        try
        {
            await Player(roomId, myUid).Child("reachedAt").SetValueAsync(ServerValue.Timestamp).AsUniTask();
            bool won = false;
            await TransactAsync(Root.Child(ROOMS_PATH).Child(roomId).Child("winnerUid"), data =>
            {
                if (data.Value != null)
                {
                    won = Convert.ToString(data.Value) == myUid;
                    return false;
                }
                data.Value = myUid;
                won = true;
                return true;
            });
            return won;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 도착 기록 실패 : {e.Message}");
            return false;
        }
    }

    public async UniTask ReportEndAsync(string roomId, string who = null)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(roomId))
            return;
        try
        {
            await Player(roomId, who ?? uid).UpdateChildrenAsync(new Dictionary<string, object>
            {
                { "ended", true },
                { "endedAt", ServerValue.Timestamp },
            }).AsUniTask();
        }
        catch (Exception e) { Debug.LogWarning($"[Multi] 종료 기록 실패 : {e.Message}"); }
    }

    static MultiRoomState Parse(string roomId, DataSnapshot snap)
    {
        var state = new MultiRoomState { roomId = roomId };
        if (snap == null || !snap.Exists)
            return state;
        state.createdAt = ToLong(snap.Child("createdAt").Value);
        state.fullAtMs = ToLong(snap.Child("fullAt").Value);
        state.winnerUid = snap.Child("winnerUid").Value as string;
        state.code = snap.Child("code").Value as string;
        state.isPrivate = snap.Child("isPrivate").Value is bool pv && pv;
        state.startAtMs = ToLong(snap.Child("startAt").Value);
        state.waveIdx = (int)ToLong(snap.Child("wave").Child("idx").Value);
        state.waveAtMs = ToLong(snap.Child("wave").Child("at").Value);
        foreach (DataSnapshot c in snap.Child("claims").Children)
            if (c.Value is string cu)
                state.claims[c.Key] = cu;
        foreach (DataSnapshot m in snap.Child("market").Children)
            if (int.TryParse(m.Key, out int mw))
                state.markets[mw] = ParseMarket(mw, m);
        foreach (DataSnapshot p in snap.Child("players").Children)
            state.players.Add(ParsePlayer(p));
        state.players = state.players.OrderBy(p => p.joinedAt).ToList();
        return state;
    }

    // (2026-12-02) 보기 화면: 그 유저 상황만 서버에서 받음
    public async UniTask<MultiPlayerState> FetchPlayerAsync(string roomId, string who)
    {
        if (string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(who))
            return null;
        try
        {
            DataSnapshot snap = await Player(roomId, who).GetValueAsync().AsUniTask();
            return snap != null && snap.Exists ? ParsePlayer(snap) : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 유저 상황 받기 실패 : {e.Message}");
            return null;
        }
    }

    public async UniTask<string> FetchRoomGameDataAsync(string roomId)
    {
        if (string.IsNullOrEmpty(roomId))
            return null;
        try
        {
            DataSnapshot snap = await Room(roomId).Child("gameData").GetValueAsync().AsUniTask();
            return snap != null && snap.Exists ? snap.Value as string : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 방 게임 수치 받기 실패 : {e.Message}");
            return null;
        }
    }

    public async UniTask<string> FetchRoomGameDataVersionAsync(string roomId)
    {
        if (string.IsNullOrEmpty(roomId))
            return null;
        try
        {
            DataSnapshot snap = await Room(roomId).Child("gameDataVersion").GetValueAsync().AsUniTask();
            string v = snap != null && snap.Exists ? snap.Value as string : null;
            return string.IsNullOrEmpty(v) ? null : v;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Multi] 방 게임 수치 버전 받기 실패 : {e.Message}");
            return null;
        }
    }

    static MultiMarketState ParseMarket(int wave, DataSnapshot m)
    {
        var market = new MultiMarketState
        {
            wave = wave,
            items = MultiMarket.ParseItems(m.Child("items").Value as string),
            order = MultiMarket.ParseOrder(m.Child("order").Value as string),
            startAtMs = ToLong(m.Child("startAt").Value),
        };
        foreach (DataSnapshot pk in m.Child("picks").Children)
            if (int.TryParse(pk.Key, out int idx) && MultiMarketState.TryParsePick(pk.Value as string, out string u, out long at))
                market.picks[idx] = (u, at);
        return market;
    }

    static MultiPlayerState ParsePlayer(DataSnapshot p) => new MultiPlayerState
            {
                uid = p.Key,
                nickname = p.Child("nickname").Value as string ?? "",
                ready = p.Child("ready").Value is bool b && b,
                online = !(p.Child("online").Value is bool on) || on,
                ai = p.Child("ai").Value is bool isAi && isAi,
                aiSlot = p.Child("aiSlot").Value != null ? (int)ToLong(p.Child("aiSlot").Value) : -1,
                joinedAt = ToLong(p.Child("joinedAt").Value),
                wave = (int)ToLong(p.Child("wave").Value),
                slimeLv = (int)ToLong(p.Child("slimeLv").Value),
                heroKey = p.Child("heroKey").Value as string ?? "",
                minions = p.Child("minions").Value as string ?? "",
                board = p.Child("board").Value as string ?? "",
                breakTime = p.Child("breakTime").Value is bool bt && bt,
                lastSkill = p.Child("lastSkill").Value as string ?? "",
                chat = p.Child("chat").Value as string ?? "",
                deck = p.Child("deck").Value as string ?? "",
                hp = p.Child("hp").Value != null ? (int)ToLong(p.Child("hp").Value) : 100,
                hpCur = (int)ToLong(p.Child("hpCur").Value),
                hpMax = (int)ToLong(p.Child("hpMax").Value),
                reachedAt = ToLong(p.Child("reachedAt").Value),
                ended = p.Child("ended").Value is bool en && en,
                endedAt = ToLong(p.Child("endedAt").Value),
            };

    static long ToLong(object v) => v == null ? 0 : Convert.ToInt64(v);
}
