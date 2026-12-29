using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-27) 에디터·테스트용 가짜 멀티 서버 (에디터엔 Firebase 네이티브가 없음)
// 들어가면 봇이 botJoinInterval초마다 한 명씩 들어와 8명을 채우고, 카운트다운 중 랜덤하게 Ready
// 시작 뒤 봇은 방 wave를 따라감 (2026-12-13, 미니언·슬라임 레벨도 조금씩), 낮은 확률로 탈락, 마지막 wave가 시작되고 조금 뒤 도착
// 시간은 실제 시간(unscaled). 방 번호는 1부터, 코드는 7자리
// 방장: 내가 먼저 들어간 방(빠른 매칭·방만들기)은 내가 방장 → fullAt·startAt은 MultiMatchManager가 씀
//   코드입력 = 봇들이 먼저 있는 남의 방(방장 = 봇) → 가짜 서버가 방장 일을 대신 함. SimulateLeave로 방장이 나가는 상황
public class FakeMultiBackend : IMultiBackend
{
    public static float botJoinInterval = 1.5f;   // 테스트에서 줄일 수 있음
    public static Vector2 botReadyDelay = new Vector2(1f, 5f);
    public static float botReachDelayScale = 1f; // (2026-12-13) 마지막 wave 도착 시간 배율 (테스트에서 줄임). 봇은 방 wave를 따라가서 wave 간격 설정은 없음
    public static float botOutChancePerWave = 0.02f;
    public static float botChatChance = 0.15f;   // (2026-12-13) wave마다 봇이 빠른 채팅을 보낼 확률
    static readonly System.Random chatRng = new System.Random();

    static int nextIndex;
    static readonly string[] BOT_MINIONS = { "Random", "Flame", "Ice", "Lightning", "Orbit", "Bounce", "Ray", "Pierce", "Thunder", "Tair", "Rob", "Mine", "Snap" };
    static readonly string[] BOT_HEROES = { "Knight", "Ranger", "Necromancer", "GuardianShield", "FireMage", "Swordmaster", "Gunslinger", "DragonSlayer" };

    readonly string uid = "me";
    bool botHost; // 방장이 봇 (코드입력으로 들어간 방)
    MultiRoomState room;
    Action<MultiRoomState> listener;
    int version;

    public string MyUid => uid;
    public long ServerNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    MultiRoomState NewRoom(bool isPrivate) =>
        new MultiRoomState { roomId = (++nextIndex).ToString(), createdAt = ServerNowMs, isPrivate = isPrivate, code = UnityEngine.Random.Range(1000000, 10000000).ToString() };

    public UniTask<MultiJoinResult> JoinAsync(string nickname) => UniTask.FromResult(Start(nickname, NewRoom(false), 0));

    public UniTask<MultiJoinResult> CreateRoomAsync(string nickname) => UniTask.FromResult(Start(nickname, NewRoom(false), 0));

    // 코드입력: 봇 3명이 먼저 있는 방 (방장 = 봇1)
    public UniTask<MultiJoinResult> JoinByCodeAsync(string nickname, string code)
    {
        if (!MultiGame.IsValidCode(code))
            return UniTask.FromResult(MultiJoinResult.Fail("Multi_CodeNotFound"));
        MultiRoomState r = NewRoom(false);
        r.code = code;
        return UniTask.FromResult(Start(nickname, r, 3));
    }

    MultiJoinResult Start(string nickname, MultiRoomState r, int botsFirst)
    {
        version++;
        room = r;
        botHost = botsFirst > 0;
        long t = ServerNowMs;
        for (int i = 1; i <= botsFirst; i++)
            room.players.Add(new MultiPlayerState { uid = $"bot{i}", nickname = $"Bot{i}", joinedAt = t - 1000 + i, wave = 1 });
        room.players.Add(new MultiPlayerState { uid = uid, nickname = nickname, joinedAt = t, wave = 1 });
        FillBots(version, botsFirst + 1).Forget();
        return MultiJoinResult.Success(room.roomId);
    }

    // 테스트: 그 유저가 나감 (대기 중 = 자리 비움, 시작 뒤 = online false)
    public void SimulateLeave(string who)
    {
        MultiPlayerState p = room?.players.Find(x => x.uid == who);
        if (p == null)
            return;
        if (room.fullAtMs > 0)
            p.online = false;
        else
            room.players.Remove(p);
        botHost = room.HostUid != uid;
        Notify();
    }

    async UniTaskVoid FillBots(int v, int n)
    {
        while (v == version && room != null && room.players.Count < MultiGame.ROOM_SIZE)
        {
            // 간격을 기다리는 중에 botJoinInterval이 바뀌어도 바로 따름 (테스트)
            float waited = 0f;
            while (waited < botJoinInterval)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(0.05f), ignoreTimeScale: true);
                waited += 0.05f;
                if (v != version || room == null)
                    return;
            }
            room.players.Add(new MultiPlayerState { uid = $"bot{n}", nickname = $"Bot{n}", joinedAt = ServerNowMs + n, wave = 1 });
            n++;
            if (room.players.Count >= MultiGame.ROOM_SIZE)
            {
                if (botHost)
                    room.fullAtMs = ServerNowMs; // 남의 방: 방장(봇)이 씀. 내 방이면 MultiMatchManager(방장 = 나)가 SetFullAtAsync
                foreach (MultiPlayerState p in room.players)
                    if (p.uid != uid)
                    {
                        BotReady(v, p).Forget();
                        BotPlay(v, p).Forget();
                    }
            }
            Notify();
        }
    }

    async UniTaskVoid BotReady(int v, MultiPlayerState bot)
    {
        float delay = (float)(MultiGame.LOAD_BUFFER_MS / 1000.0) + UnityEngine.Random.Range(botReadyDelay.x, botReadyDelay.y);
        await UniTask.Delay(TimeSpan.FromSeconds(delay), ignoreTimeScale: true);
        if (v != version || room == null || UnityEngine.Random.value < 0.3f) // 30%는 Ready 안 누름
            return;
        bot.ready = true;
        if (botHost && room.fullAtMs > 0)
            room.startAtMs = MultiGame.GetStartAtMs(room.fullAtMs, room.ReadyCount); // 방장(봇)이 다시 씀
        Notify();
    }

    // (2026-12-13 사용자) 봇 = 방 wave를 따라감 (멀티 진행 방식: 8명이 같은 wave, 봇은 wave를 먼저 정리하지 않음)
    //   방 wave가 바뀔 때마다 wave·미니언·슬라임 레벨을 올리고 낮은 확률로 탈락, 마지막 wave가 시작되고 AiReachDelaySec 뒤 도착
    async UniTaskVoid BotPlay(int v, MultiPlayerState bot)
    {
        var minions = new List<(string, int)>();
        int seenWave = -1;
        while (v == version && room != null && !bot.ended)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(0.25f), ignoreTimeScale: true);
            if (v != version || room == null)
                return;
            if (room.fullAtMs <= 0 || ServerNowMs < room.StartAtMs)
                continue;
            if (room.waveIdx != seenWave)
            {
                seenWave = room.waveIdx;
                bot.wave = seenWave + 1;
                bot.breakTime = false; // 보기 화면에 적이 나옴
                if (bot.wave % 3 == 0)
                    bot.slimeLv = Mathf.Min(12, bot.slimeLv + 1);
                if (bot.slimeLv >= 1 && string.IsNullOrEmpty(bot.heroKey))
                    bot.heroKey = BOT_HEROES[UnityEngine.Random.Range(0, BOT_HEROES.Length)];
                if (minions.Count < 8)
                    minions.Add((BOT_MINIONS[UnityEngine.Random.Range(0, BOT_MINIONS.Length)], 1));
                else
                {
                    int i = UnityEngine.Random.Range(0, minions.Count);
                    minions[i] = (minions[i].Item1, Mathf.Min(5, minions[i].Item2 + 1));
                }
                bot.minions = MultiGame.FormatMinions(minions);
                bot.board = MultiBoard.MakeBotBoard(minions);
                // (2026-12-17) 봇 체력: wave마다 조금 깎이거나 회복 (참가자 목록 체력 막대 확인용), 탈락이면 0
                bot.hp = Mathf.Clamp(bot.hp + UnityEngine.Random.Range(-25, 11) / MultiGame.HP_STEP * MultiGame.HP_STEP, 5, 100);
                if (seenWave > 0 && UnityEngine.Random.value < botOutChancePerWave)
                {
                    bot.hp = 0;
                    bot.ended = true;
                    bot.endedAt = ServerNowMs;
                }
                else
                {
                    if (!string.IsNullOrEmpty(bot.heroKey)) // (2026-12-02) 용사가 있으면 wave 중에 스킬 한 번 (보기 화면 확인용)
                        bot.lastSkill = MultiGame.FormatSkill(bot.wave, RandomSkillUse());
                    if (UnityEngine.Random.value < botChatChance) // (2026-12-13) 봇이 가끔 빠른 채팅 (말풍선 확인용)
                        bot.chat = $"{ServerNowMs}|{MultiChat.RandomId(chatRng)}";
                }
                Notify();
                continue;
            }
            // 마지막 wave(보스): 시작하고 봇마다 정해진 시간 뒤 도착
            if (GameManager.IsLastWave(seenWave) && (ServerNowMs - room.CurrentWaveAtMs) / 1000f >= MultiGame.AiReachDelaySec(bot.uid) * botReachDelayScale)
            {
                bot.reachedAt = ServerNowMs;
                bot.ended = true;
                bot.endedAt = ServerNowMs;
                room.winnerUid ??= bot.uid;
                Notify();
            }
        }
    }

    // 봇 스킬: 1·2단계 중 하나, 절반은 맵 안 아무 칸 위치 지정 (위치 = 스테이지 맵 원점 기준)
    static PlayRecord.SkillUse RandomSkillUse()
    {
        var use = new PlayRecord.SkillUse { skill = UnityEngine.Random.Range(0, 2), hasPos = UnityEngine.Random.value < 0.5f, radius = 1.5f };
        TileManager tm = TileManager.Instance;
        if (use.hasPos && tm != null && tm.tiles != null && tm.tiles.Length > 0)
        {
            Vector2 p = (Vector2)tm.tiles[UnityEngine.Random.Range(0, tm.tiles.Length)].transform.position - PlayRecorder.StageOrigin;
            use.x = p.x;
            use.y = p.y;
        }
        else
            use.hasPos = false;
        return use;
    }

    public UniTask SetFullAtAsync(string roomId)
    {
        if (room != null && room.fullAtMs <= 0)
        {
            room.fullAtMs = ServerNowMs;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask SetStartAtAsync(string roomId, long startAtMs)
    {
        if (room != null)
        {
            room.startAtMs = startAtMs;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask CleanupOldRoomsAsync() => UniTask.CompletedTask;

    public UniTask LeaveAsync(string roomId)
    {
        version++;
        room = null;
        return UniTask.CompletedTask;
    }

    public void Listen(string roomId, Action<MultiRoomState> onChanged)
    {
        listener = onChanged;
        Notify();
    }

    public void StopListen() => listener = null;

    MultiPlayerState Me => room?.players.Find(p => p.uid == uid);

    public UniTask SetReadyAsync(string roomId)
    {
        if (Me != null)
        {
            Me.ready = true;
            if (botHost && room.fullAtMs > 0)
                room.startAtMs = MultiGame.GetStartAtMs(room.fullAtMs, room.ReadyCount);
            Notify();
        }
        return UniTask.CompletedTask;
    }

    MultiPlayerState Who(string who) => who == null ? Me : room?.players.Find(p => p.uid == who);

    // (2026-12-17) 가짜 서버 = 내가 받아 둔 서버 게임 수치 (없으면 방 값 없음 → 앱 값)
    public UniTask<string> FetchRoomGameDataAsync(string roomId) => UniTask.FromResult(RemoteGameData.OwnRoomPayload());
    public UniTask<string> FetchRoomGameDataVersionAsync(string roomId) => UniTask.FromResult(RemoteGameData.OwnVersion);

    public UniTask<MultiPlayerState> FetchPlayerAsync(string roomId, string uid)
    {
        MultiPlayerState p = room?.players.Find(x => x.uid == uid);
        return UniTask.FromResult(p == null ? null : Copy(p));
    }

    static MultiPlayerState Copy(MultiPlayerState p) => new MultiPlayerState
    {
        uid = p.uid, nickname = p.nickname, ready = p.ready, joinedAt = p.joinedAt, online = p.online, ai = p.ai, aiSlot = p.aiSlot, wave = p.wave, slimeLv = p.slimeLv,
        heroKey = p.heroKey, minions = p.minions, board = p.board, breakTime = p.breakTime, lastSkill = p.lastSkill, chat = p.chat, deck = p.deck, hp = p.hp, hpCur = p.hpCur, hpMax = p.hpMax, reachedAt = p.reachedAt, ended = p.ended, endedAt = p.endedAt,
    };

    public UniTask AddAiPlayerAsync(string roomId, string aiUid, string nickname, int recordSlot)
    {
        if (room != null && room.players.Count < MultiGame.ROOM_SIZE && Who(aiUid) == null)
        {
            room.players.Add(new MultiPlayerState { uid = aiUid, nickname = nickname, ready = true, ai = true, aiSlot = recordSlot, wave = 1, joinedAt = ServerNowMs });
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask SetAwayAsync(string roomId, bool away)
    {
        if (Me != null)
        {
            Me.online = !away;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask LeaveGameAsync(string roomId)
    {
        if (Me != null)
        {
            Me.online = false;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask UpdateStatusAsync(string roomId, MultiStatus status, string who = null, MultiStatus prev = null)
    {
        MultiPlayerState me = Who(who);
        if (me != null && status != null)
        {
            me.wave = status.wave;
            me.slimeLv = status.slimeLv;
            me.heroKey = status.heroKey;
            me.minions = status.minions;
            me.board = status.board;
            me.breakTime = status.breakTime;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask UpdateChatAsync(string roomId, string chat, string who = null)
    {
        MultiPlayerState me = Who(who);
        if (me != null)
        {
            me.chat = chat;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask UpdateHpAsync(string roomId, int hp, string who = null)
    {
        MultiPlayerState me = Who(who);
        if (me != null)
        {
            me.hp = Mathf.Clamp(hp, 0, 100);
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask UpdateHpValueAsync(string roomId, int? cur, int? max)
    {
        MultiPlayerState me = Who(null);
        if (me != null)
        {
            if (cur != null) me.hpCur = Mathf.Max(0, cur.Value);
            if (max != null) me.hpMax = Mathf.Max(0, max.Value);
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask UpdateSkillAsync(string roomId, string skill, string who = null)
    {
        MultiPlayerState me = Who(who);
        if (me != null)
        {
            me.lastSkill = skill;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask<bool> AdvanceWaveAsync(string roomId, int fromIdx)
    {
        if (room == null || room.waveIdx != fromIdx || fromIdx + 1 >= GameSetting.LAST_WAVE)
            return UniTask.FromResult(false);
        room.waveIdx = fromIdx + 1;
        room.waveAtMs = ServerNowMs;
        Notify();
        return UniTask.FromResult(true);
    }

    public UniTask<bool> ClaimAsync(string roomId, string key)
    {
        MultiPlayerState me = Who(null);
        if (room == null || me == null || string.IsNullOrEmpty(key))
            return UniTask.FromResult(false);
        if (!room.claims.ContainsKey(key))
        {
            room.claims[key] = me.uid;
            Notify();
        }
        return UniTask.FromResult(room.claims[key] == me.uid);
    }

    public UniTask UpdateDeckAsync(string roomId, string deck, string who = null)
    {
        MultiPlayerState me = Who(who);
        if (me != null)
        {
            me.deck = deck;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    public UniTask<bool> CreateMarketAsync(string roomId, int wave, string items, string order, long startAtMs)
    {
        if (room == null || room.markets.ContainsKey(wave))
            return UniTask.FromResult(false);
        room.markets[wave] = new MultiMarketState { wave = wave, items = MultiMarket.ParseItems(items), order = MultiMarket.ParseOrder(order), startAtMs = startAtMs };
        Notify();
        return UniTask.FromResult(true);
    }

    public UniTask<bool> PickMarketAsync(string roomId, int wave, int itemIdx, string who)
    {
        MultiMarketState m = room?.GetMarket(wave);
        if (m == null || itemIdx < 0 || m.picks.ContainsKey(itemIdx) || m.HasPicked(who))
            return UniTask.FromResult(false);
        m.picks[itemIdx] = (who, ServerNowMs);
        Notify();
        return UniTask.FromResult(true);
    }

    public UniTask<bool> ReportReachAsync(string roomId, string who = null)
    {
        MultiPlayerState me = Who(who);
        if (me == null)
            return UniTask.FromResult(false);
        me.reachedAt = ServerNowMs;
        room.winnerUid ??= me.uid;
        Notify();
        return UniTask.FromResult(room.winnerUid == me.uid);
    }

    public UniTask ReportEndAsync(string roomId, string who = null)
    {
        MultiPlayerState me = Who(who);
        if (me != null)
        {
            me.ended = true;
            me.endedAt = ServerNowMs;
            Notify();
        }
        return UniTask.CompletedTask;
    }

    void Notify()
    {
        if (room == null || listener == null)
            return;
        // 받는 쪽이 목록을 들고 있어도 다음 변경과 섞이지 않게 복사
        var copy = new MultiRoomState { roomId = room.roomId, createdAt = room.createdAt, fullAtMs = room.fullAtMs, winnerUid = room.winnerUid,
            code = room.code, isPrivate = room.isPrivate, startAtMs = room.startAtMs, waveIdx = room.waveIdx, waveAtMs = room.waveAtMs,
            claims = new Dictionary<string, string>(room.claims) };
        foreach (var kv in room.markets) // (2026-12-29) 시장도 복사 (받는 쪽 목록이 다음 변경과 섞이지 않게)
            copy.markets[kv.Key] = new MultiMarketState { wave = kv.Value.wave, items = new List<MarketItem>(kv.Value.items),
                order = new Dictionary<string, int>(kv.Value.order), startAtMs = kv.Value.startAtMs, picks = new Dictionary<int, (string, long)>(kv.Value.picks) };
        foreach (MultiPlayerState p in room.players)
            copy.players.Add(Copy(p));
        listener(copy);
    }
}
