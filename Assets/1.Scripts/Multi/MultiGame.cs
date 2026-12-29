using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-11-27) 멀티 게임 (비동기 대전, 최대 8명, Firebase Realtime Database. 실시간 동기화·Photon 없음)
// 흐름: 로비 [멀티 게임] → 안내(배속 상품 사용 불가) → 대기열 참여(MultiMatchManager) → 기다리는 동안 로컬 게임 가능(오른쪽 위 N/8)
//   → 8명이 차면 InGame(멀티 모드) + MultiGameUI 씬 → 8명 닉네임 + 10초 카운트다운 (Ready 1명당 1초 감소) → 모두 같은 시각에 시작
//   → (다음 단계) 다른 유저 상황·보기·순위(웨이브 50 보스를 가장 빨리 잡은 사람이 우승)·전적
// 멀티 모드 규칙: 배속 상품 효과 없음(UserDataManager.IsGameSpeedUp, 강제 광고 제거는 적용 2026-12-18), 용사 패스는 적용, 시드는 각자 랜덤, 부활 없음(2026-12-17, 부활권 유료 판매 예정)
// 스테이지 = 스테이지 1 보통 (MULTI_STAGE_ORDER·MULTI_DIFFICULTY)
public static class MultiGame
{
    public const int ROOM_SIZE = 8;
    public const int READY_SECONDS = 10;      // 카운트다운 시작 값
    public const int READY_REDUCE_SECONDS = 1; // Ready 1명당 줄어드는 초
    public const long PRE_START_MS = 5000;     // (2026-11-27) 방이 차면 대기 표시에 "5초 후 시작합니다" → 그다음 멀티 판으로
    public const long LOAD_BUFFER_MS = 3000;   // 씬을 불러오는 시간 (Ready 카운트다운은 그 뒤부터)
    public const int GOAL_WAVE = GameSetting.MULTI_LAST_WAVE; // 이 wave 보스를 잡으면 도착 (2026-12-23 사용자 50 → 60)
    public const int MULTI_STAGE_ORDER = StageData.FIRST_STAGE_ORDER;
    public const DifficultyType MULTI_DIFFICULTY = DifficultyType.Normal;

    // ---- (2026-12-13 사용자) 멀티 전용 진행 방식 (싱글과 다름): 8명이 같은 wave를 동시에
    //   - wave당 일반 적 MULTI_WAVE_ENEMY_COUNT(18)마리 (소환 간격은 싱글과 같음)
    //   - 방 wave 공유: 누군가 지금 wave 적을 모두 처치하면 8명 모두 다음 wave 즉시 시작 (가장 먼저 정리한 사람 = 나도 바로),
    //     아무도 못 하면 wave 시작 MULTI_WAVE_TIMEOUT_SEC(60)초 뒤 자동 시작. 아직 못 잡은 사람은 남은 적 위에 다음 wave가 겹침
    //   - 브레이크타임 없음: 카드·주사위 코인·경험치 구매·다시 뽑기 UI를 하단에 계속 보여 줌, Next 버튼 없음, 미니언 드래그 항상 가능
    //   - 주사위 코인: 시작 MULTI_START_DICE_COIN(5)개, 이후 wave가 시작될 때마다 +MULTI_WAVE_DICE_COIN(3)개 (쌓임, 최대 MULTI_MAX_DICE_COIN(10)개, 표시 "7/10")
    //   - (2026-12-22 사용자) 다시 뽑기 버튼 뺌 (MultiGameUI에서 삭제). 예전: 주사위 코인 MULTI_REROLL_DICE_COIN(2)개 (2026-12-13 사용자 1→2, 횟수 제한·광고 없음). 카드를 다 쓰면 자동으로 새로 돌림(무료). 카드 값 2·같은 종 3장 = Lv.2는 싱글과 같음
    //   - (2026-12-17 사용자) wave가 시작될 때마다(wave 2부터) 슬롯머신 자동 스핀 = 손의 카드를 버리고 새 3장 (무료). 끌고 있던 카드는 손에 그대로 들고 있다가
    //     칸에 놓으면 소환(코인 차감), 다른 곳에 놓으면 사라짐. 슬롯 잠금 = 주사위 코인 MULTI_SLOT_LOCK_DICE_COIN(1)개 → 다음 wave 시작 때 한 번 안 돌고 풀림(2026-12-27),
    //     다시 누르면 풀림(코인 돌려주지 않음). 잠긴 채 카드를 다 쓰면 자동 스핀 + 잠금 풀림 (새 카드도 다시 1개로 잠글 수 있음)
    //   - 배속 버튼 없음(MULTI_TIME_SCALE 1.5배 고정), 레벨업·룬 창이 떠도 게임은 멈추지 않음 (wave 중에도 바로 열림)
    public const int MULTI_WAVE_ENEMY_COUNT = 18; // (2026-12-27 사용자) 15 → 20 → 18
    public const float MULTI_WAVE_TIMEOUT_SEC = 60f;
    // (2026-12-15) 서버 방 wave가 안 오를 때(쓰기 거부·통신 끊김 등) 내 판이 멈추지 않게: 내 wave 시작 후 60초 + 이만큼 지나면 혼자 다음 wave
    public const float MULTI_LOCAL_FALLBACK_GRACE_SEC = 10f;
    public const int MULTI_START_DICE_COIN = 5;
    public const int MULTI_WAVE_DICE_COIN = 3;
    public const int MULTI_MAX_DICE_COIN = 10; // (2026-12-27 사용자) 최대 보유 수, 넘치는 코인은 사라짐 (Slime.AddDiceCoin)
    public const int MULTI_REROLL_DICE_COIN = 2;
    public const int MULTI_SLOT_LOCK_DICE_COIN = 1; // (2026-12-17 사용자) 슬롯 잠금 값
    // (2026-12-20 사용자) 내 체력량(현재·최대)은 바뀔 때마다 올림. 한 순간에 여러 번 바뀌면(연속 피해·회복) 이 간격(실제 시간)으로 묶어 마지막 값만, 0은 바로
    public const float HP_MIN_INTERVAL = 0.3f;
    public const int HP_STEP = 5;         // AI 봇: 기록의 체력 비율 %를 이 단위로 반올림해 올림 (0은 정확히 0)
    public static int ToHpPercent(float ratio)
    {
        if (ratio <= 0f)
            return 0;
        int pct = Mathf.RoundToInt(Mathf.Clamp01(ratio) * 100f / HP_STEP) * HP_STEP;
        return Mathf.Clamp(pct, 1, 100); // 살아 있으면 0으로 안 보이게
    }
    // (2026-12-17 사용자) 멀티 판 기본 게임 속도 (배속 버튼 없음, 이 속도로 고정)
    public const float MULTI_TIME_SCALE = 1.5f;

    // 멀티 진행 방식을 쓰는지 (멀티 판 + 카드 소환 모드)
    public static bool IsRuleActive => IsActive && GameSetting.USE_WAVE_MINION_OFFER;
    // wave당 일반 적 수 (멀티 = 18, 싱글 = GameSetting.WAVE_ENEMY_COUNT)
    public static int WaveEnemyCount => IsRuleActive ? MULTI_WAVE_ENEMY_COUNT : GameSetting.WAVE_ENEMY_COUNT;

    // 방 wave (0부터) = 서버 값과 내가 방금 넘긴 값 중 큰 것 (내가 넘기면 서버 응답을 기다리지 않고 바로 시작)
    static int advancedWaveIdx;
    public static int RoomWaveIdx => System.Math.Max(Room != null ? Room.waveIdx : 0, advancedWaveIdx);
    public static void MarkAdvanced(int waveIdx) => advancedWaveIdx = System.Math.Max(advancedWaveIdx, waveIdx);

    // 시간 초과로 다음 wave를 시작할 때인지 (씬 없이 계산): 방 wave 시작부터 MULTI_WAVE_TIMEOUT_SEC 지남, 마지막 wave 아님
    public static bool IsWaveTimedOut(int waveIdx, long waveAtMs, long nowMs) =>
        waveAtMs > 0 && waveIdx + 1 < GameSetting.LAST_WAVE && nowMs - waveAtMs >= (long)(MULTI_WAVE_TIMEOUT_SEC * 1000f);

    // 지금 방 wave의 남은 초 (0 이상)
    public static float GetWaveRemainSec(long waveAtMs, long nowMs) =>
        waveAtMs <= 0 ? MULTI_WAVE_TIMEOUT_SEC : System.Math.Max(0f, MULTI_WAVE_TIMEOUT_SEC - (nowMs - waveAtMs) / 1000f);

    // 지금 InGame이 멀티 판인지 (MultiMatchManager가 멀티 InGame을 불러올 때 켜고, 멀티가 끝나면 끔)
    public static bool IsActive { get; set; }
    public static string RoomId { get; set; }
    public static MultiRoomState Room { get; set; }
    // 카운트다운이 끝나 게임을 시작해도 되는지 (GameManager가 기다림)
    public static bool CanStart { get; set; }

    // 시작 시각(서버 ms) = 방이 찬 시각 + "5초 후 시작" + 씬 로딩 + 10초 - Ready 수 × 1초 (씬 없이 계산)
    public static long GetStartAtMs(long fullAtMs, int readyCount)
    {
        int ready = System.Math.Max(0, System.Math.Min(readyCount, ROOM_SIZE));
        return fullAtMs + PRE_START_MS + LOAD_BUFFER_MS + (READY_SECONDS - READY_REDUCE_SECONDS * ready) * 1000L;
    }

    // 방이 찬 뒤 멀티 판으로 넘어가는 시각
    public static long GetEnterAtMs(long fullAtMs) => fullAtMs + PRE_START_MS;

    // AI로 채우기까지 남은 초 (방 생성부터 AI_FILL_WAIT_SEC, 0 이상) (씬 없이 계산)
    public static float GetAiFillRemain(long createdAt, long nowMs, float waitSec) =>
        createdAt <= 0 ? waitSec : System.Math.Max(0f, waitSec - (nowMs - createdAt) / 1000f);

    // 화면 이름: AI 봇이면 뒤에 [AI]
    public static string DisplayName(MultiPlayerState p) =>
        p == null ? "" : p.ai ? $"{p.nickname} <color=#8FD3FF>[AI]</color>" : p.nickname;

    // 남은 초 (올림, 0 이상, 최대 READY_SECONDS)
    public static int GetRemainSeconds(long startAtMs, long nowMs)
    {
        long remain = startAtMs - nowMs;
        if (remain <= 0)
            return 0;
        return (int)System.Math.Min(READY_SECONDS, (remain + 999) / 1000);
    }

    public const long ROOM_LIFETIME_MS = 5L * 60 * 60 * 1000; // 방은 시작(차기 전이면 생성) 5시간 뒤 지움

    // 지울 때가 됐는지 (씬 없이 계산)
    public static bool IsExpired(long createdAt, long fullAt, long nowMs)
    {
        long baseAt = fullAt > 0 ? fullAt : createdAt;
        return baseAt > 0 && nowMs - baseAt > ROOM_LIFETIME_MS;
    }

    // 미니언 목록 "Key:표시레벨,…" ↔ (key, lv) — 같은 종·레벨끼리 묶지 않고 칸마다 (보이는 순서 = 레벨 높은 순)
    public static string FormatMinions(IEnumerable<(string key, int lv)> minions) =>
        string.Join(",", minions.OrderByDescending(m => m.lv).Select(m => $"{m.key}:{m.lv}"));

    public static List<(string key, int lv)> ParseMinions(string text)
    {
        var list = new List<(string, int)>();
        if (string.IsNullOrEmpty(text))
            return list;
        foreach (string part in text.Split(','))
        {
            string[] kv = part.Split(':');
            if (kv.Length == 2 && int.TryParse(kv[1], out int lv) && kv[0].Length > 0)
                list.Add((kv[0], lv));
        }
        return list;
    }

    // 순위: 도착한 사람(빠른 순) → 아직 하는 사람·탈락한 사람(높은 wave 순, 같으면 진행 중 > 늦게 탈락 > 먼저 탈락) (씬 없이 계산)
    public static List<MultiPlayerState> Rank(IEnumerable<MultiPlayerState> players) =>
        players.OrderByDescending(p => p.HasReached)
            .ThenBy(p => p.HasReached ? p.reachedAt : 0)
            .ThenByDescending(p => p.wave)
            .ThenBy(p => p.IsOut)
            .ThenByDescending(p => p.IsOut ? p.endedAt : 0)
            .ThenBy(p => p.joinedAt)
            .ToList();

    // 방장 고르기 (씬 없이 계산): online 중 joinedAt이 가장 이른 사람 (모두 오프라인이면 가장 이른 사람)
    public static string PickHost(IEnumerable<MultiPlayerState> players)
    {
        var list = players.Where(p => p != null && !p.ai).OrderBy(p => p.joinedAt).ThenBy(p => p.uid).ToList();
        MultiPlayerState host = list.FirstOrDefault(p => p.online) ?? list.FirstOrDefault();
        return host?.uid;
    }

    // ---- (2026-11-27) AI 봇: 방이 AI_FILL_WAIT_SEC(300초) 안에 안 차면 방장이 남은 자리를 플레이 기록 재생 봇으로 채움 (모든 방 같음)
    public const float AI_FILL_WAIT_SEC = 300f;
    // (2026-12-21 사용자) AI 봇은 한 방에 최대 MAX_AI명 → 혼자면 6명 판, 8명을 채우려면 친구 초대 (지인 초대 유도)
    //   AI를 채우면 8명이 안 돼도 바로 시작 (방장이 fullAt을 씀, ShouldStartRoom)
    public const int MAX_AI = 5;

    // 이번에 채울 AI 수 = 빈자리와 (MAX_AI - 이미 있는 AI) 중 작은 쪽 (씬 없이 계산)
    public static int AiFillCount(int playerCount, int aiCount) =>
        System.Math.Max(0, System.Math.Min(ROOM_SIZE - playerCount, MAX_AI - aiCount));

    // (2026-12-29 사용자) 대기실 방장 버튼: [봇 추가] = 누를 때마다 봇 1명(최대 MAX_AI), [게임 시작] = 방 인원 MANUAL_START_MIN명 이상이면 바로 시작
    //   300초(AI_FILL_WAIT_SEC) 자동 채우기·시작은 그대로 (방장이 아무것도 안 눌러도 방이 멈추지 않게)
    public const int MANUAL_START_MIN = 5;

    public static int AiCount(MultiRoomState room) => room?.players == null ? 0 : room.players.Count(p => p != null && p.ai);

    // [봇 추가]를 누를 수 있는지 (씬 없이 계산): 시작 전 · 빈자리 있음 · 봇 MAX_AI명 미만
    public static bool CanAddAi(MultiRoomState room) =>
        room != null && room.fullAtMs <= 0 && room.players.Count < ROOM_SIZE && AiCount(room) < MAX_AI;

    // [게임 시작]을 누를 수 있는지 (씬 없이 계산): 시작 전 · 방 인원(사람 + 봇) MANUAL_START_MIN명 이상
    public static bool CanManualStart(MultiRoomState room) =>
        room != null && room.fullAtMs <= 0 && room.players.Count >= MANUAL_START_MIN;

    // 방장이 판 시작(fullAt)을 자동으로 확정할 때: 8명이 참 / 300초가 지나 AI 채우기가 끝남(AI가 1명 이상, 채우는 중 아님)
    //   (2026-12-29) 방장이 [봇 추가]로 넣은 봇만으로는 시작 안 함 (fillTimeUp = 300초 지남) → 방장이 [게임 시작]을 누르거나 300초
    public static bool ShouldStartRoom(MultiRoomState room, bool aiFilling, bool fillTimeUp)
    {
        if (room == null || room.fullAtMs > 0)
            return false;
        if (room.players.Count >= ROOM_SIZE)
            return true;
        return fillTimeUp && !aiFilling && AiCount(room) > 0;
    }
    public const float AI_TICK_SEC = 2f;          // 방장이 봇 상황을 올리는 간격
    public const float AI_BREAK_SEC = 8f;         // (2026-12-02) 봇 기록 장면(브레이크타임 시작)부터 이 시간 동안 브레이크타임, 그 뒤 wave 진행으로 올림

    // 봇이 지금 브레이크타임인지 (장면 시각부터 AI_BREAK_SEC 안) (씬 없이 계산)
    public static bool IsAiBreakTime(PlayRecord.Frame frame, float elapsed) => frame != null && elapsed - frame.t < AI_BREAK_SEC;
    public const string AI_UID_PREFIX = "ai_";
    // (2026-11-30) AI 봇 닉네임 = 언어별 목록. 방장 언어 목록에서 70%, 나머지 30%는 다른 언어 목록 → 여러 나라 유저가 섞인 방처럼 보임
    //   형태 = 이름만 / 이름 + 숫자 (닉네임 규칙 2~10자·글자·숫자만을 지킴)
    static readonly Dictionary<LanguageType, string[]> AI_NAMES = new Dictionary<LanguageType, string[]>
    {
        [LanguageType.kr] = new[] { "슬라임", "꼬마용사", "마왕지망생", "도깨비", "불꽃슬라임", "얼음왕자", "번개맨", "달빛", "별빛소녀", "초코", "말랑이", "젤리킹", "용사호소인", "말랑말랑", "탱탱볼", "몰캉", "새벽감성", "고양이집사", "떡볶이", "치즈볼", "감자칩", "구름빵", "꿀벌", "흑염룡" },
        [LanguageType.en] = new[] { "Slimey", "TinyHero", "Gooey", "Jelly", "Bouncy", "DarkLord", "NoobSlayer", "MrSquish", "Wobble", "Pudding", "Blobby", "SirSlime", "Mochi", "Sparky", "Frosty", "Nova", "Pixel", "Lucky", "Zappy", "Biscuit", "Nugget", "Sprout", "Shadow", "Captain" },
        [LanguageType.ja] = new[] { "すらいむ", "スライム", "ぷるぷる", "もちもち", "ゆうしゃ", "まおう見習い", "ぽよぽよ", "ゼリー", "こむぎ", "おにぎり", "たまご", "ねこまる", "ひよこ", "さくら", "ほのお", "こおり", "いなずま", "つきみ", "ほしぞら", "プリン", "だんご", "勇者見習い", "魔王様", "ぷにぷに" },
        [LanguageType.zh] = new[] { "史莱姆", "小勇者", "果冻", "软糖", "弹弹球", "魔王候补", "布丁", "小火苗", "冰冰", "闪电侠", "月光", "星星", "奶茶", "麻薯", "饺子", "汤圆", "小白", "胖虎", "咸鱼", "大白兔", "小笼包", "勇者大人", "糯米团", "熊猫" },
        [LanguageType.zhTw] = new[] { "史萊姆", "小勇者", "果凍", "軟糖", "彈彈球", "魔王候補", "布丁", "小火苗", "冰冰", "閃電俠", "月光", "星星", "珍奶", "麻糬", "鳳梨酥", "湯圓", "小白", "胖虎", "鹹魚", "滷肉飯", "小籠包", "勇者大人", "雞排", "熊貓" },
        [LanguageType.vi] = new[] { "Slime", "DũngSĩNhí", "ThạchDừa", "BánhFlan", "MaVương", "TiaChớp", "BăngGiá", "Lửa", "TrăngSáng", "SaoĐêm", "BéBi", "Mochi", "BánhBao", "TràSữa", "PhởBò", "BánhMì", "MèoMun", "CúnCon", "GàCon", "ChèXôi", "KẹoDẻo", "ĐậuĐậu", "CaoThủ", "SiêuNhân" }, // (2026-12-24) 베트남어
    };
    public const float AI_NAME_HOST_LANG_CHANCE = 0.7f;
    public static string RandomAiNickname(System.Random rng) => RandomAiNickname(rng, TranslateManager.GetLanguageType());
    public static string RandomAiNickname(System.Random rng, LanguageType hostLang)
    {
        if (!AI_NAMES.ContainsKey(hostLang))
            hostLang = LanguageType.en;
        LanguageType lang = hostLang;
        if (rng.NextDouble() >= AI_NAME_HOST_LANG_CHANCE)
        {
            var others = AI_NAMES.Keys.Where(k => k != hostLang).ToList();
            lang = others[rng.Next(others.Count)];
        }
        string[] list = AI_NAMES[lang];
        string name = list[rng.Next(list.Length)];
        if (rng.NextDouble() < 0.5) // 절반은 숫자 붙임 (10자 넘지 않게)
        {
            string num = rng.Next(1, 1000).ToString();
            if (name.Length + num.Length <= UserMyInfoManager.NICKNAME_MAX)
                name += num;
        }
        return name;
    }
    public static IEnumerable<string> AllAiNames => AI_NAMES.Values.SelectMany(v => v);
    public static bool IsAiUid(string uid) => uid != null && uid.StartsWith(AI_UID_PREFIX);

    // 기록 재생: 판 시작부터 elapsed초일 때의 장면 (그 시각까지 지난 마지막 브레이크타임, 아직 없으면 첫 장면) (씬 없이 계산)
    public static PlayRecord.Frame FrameAt(PlayRecord record, float elapsed)
    {
        if (record == null || record.frames == null || record.frames.Count == 0)
            return null;
        PlayRecord.Frame found = record.frames[0];
        foreach (PlayRecord.Frame f in record.frames)
        {
            if (f.t > elapsed)
                break;
            found = f;
        }
        return found;
    }

    // AI 봇으로 쓸 기록 고르기 (씬 없이 계산), 장면 3장 이상, 각 묶음 안에서는 랜덤
    //   (2026-12-20 사용자) 순서 = ① 서버의 실제 유저 멀티 기록(멀티 맵·난이도) ② 앱에 넣은 AI 플레이어 기록(library, AiPlayRecordLibrary)
    //   ③ 그래도 모자라면 나머지 서버 기록(예전 싱글 기록 등, 멀티 맵 먼저) — 싱글은 진행 방식이 달라 마지막 수단
    public static List<PlayRecordSummary> PickAiRecords(IEnumerable<PlayRecordSummary> all, int count, System.Random rng, IEnumerable<PlayRecordSummary> library = null)
    {
        var ok = all.Where(s => s != null && s.frameCount >= 3).ToList();
        bool SameMap(PlayRecordSummary s) => s.stageOrder == MULTI_STAGE_ORDER && s.difficulty == MULTI_DIFFICULTY;
        var real = ok.Where(s => SameMap(s) && s.mode == PlayRecord.MODE_MULTI).OrderBy(_ => rng.Next()).ToList();
        var lib = (library ?? Enumerable.Empty<PlayRecordSummary>()).Where(s => s != null && s.frameCount >= 3).OrderBy(_ => rng.Next()).ToList();
        var rest = ok.Except(real).OrderBy(s => SameMap(s) ? 0 : 1).ThenBy(_ => rng.Next()).ToList();
        return real.Concat(lib).Concat(rest).Take(count).ToList();
    }

    // ---- (2026-12-02) 용사 스킬 사용 (멀티 보기 화면 실시간): players/{uid}/lastSkill = "번호|스킬|위치지정(0/1)|x|y|범위"
    //   번호 = 그 판에서 몇 번째 사용인지 (바뀌면 보기 화면이 연출), 위치 = 스테이지 맵 원점 기준 (씬 없이 계산)
    public static string FormatSkill(int seq, PlayRecord.SkillUse u)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return $"{seq}|{u.skill}|{(u.hasPos ? 1 : 0)}|{u.x.ToString("0.##", ci)}|{u.y.ToString("0.##", ci)}|{u.radius.ToString("0.##", ci)}";
    }

    public static bool TryParseSkill(string text, out int seq, out PlayRecord.SkillUse use)
    {
        seq = 0;
        use = null;
        if (string.IsNullOrEmpty(text))
            return false;
        string[] p = text.Split('|');
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var ns = System.Globalization.NumberStyles.Float;
        if (p.Length < 6 || !int.TryParse(p[0], out seq) || !int.TryParse(p[1], out int skill)
            || !float.TryParse(p[3], ns, ci, out float x) || !float.TryParse(p[4], ns, ci, out float y) || !float.TryParse(p[5], ns, ci, out float r))
            return false;
        use = new PlayRecord.SkillUse { skill = skill, hasPos = p[2] == "1", x = x, y = y, radius = r };
        return true;
    }

    // 기록 재생: (from, to] 시각에 쓴 스킬 중 마지막 (번호 = 목록 순번 + 1, 없으면 -1) (씬 없이 계산)
    public static int LastSkillIndexIn(PlayRecord record, float from, float to)
    {
        if (record?.skillUses == null)
            return -1;
        int found = -1;
        for (int i = 0; i < record.skillUses.Count; i++)
        {
            float t = record.skillUses[i].t;
            if (t > to)
                break;
            if (t > from)
                found = i;
        }
        return found;
    }

    public const int CODE_LENGTH = 7;
    public static bool IsValidCode(string code) =>
        !string.IsNullOrEmpty(code) && code.Length == CODE_LENGTH && code.All(char.IsDigit) && code[0] != '0';

    // (2026-12-17) 방 게임 수치 (방을 만들 때 Firebase에 있던 gameData JSON, RemoteGameData.FetchRoomPayloadAsync). 들어갈 때 받아 두고 멀티 판 시작 때 적용
    public static string RoomGameData { get; set; }

    public static void Reset()
    {
        IsActive = false;
        RoomId = null;
        RoomGameData = null;
        Room = null;
        CanStart = false;
        advancedWaveIdx = 0;
    }

    // ---- (2026-12-13) AI 봇 = 방 wave를 따라감 (wave를 먼저 정리하지는 않음)
    // 방 wave 번호(1부터)일 때 봇 기록의 장면 = 그 wave 이하인 마지막 장면 (없으면 첫 장면) (씬 없이 계산)
    public static PlayRecord.Frame FrameForWave(PlayRecord record, int wave)
    {
        if (record == null || record.frames == null || record.frames.Count == 0)
            return null;
        PlayRecord.Frame found = record.frames[0];
        foreach (PlayRecord.Frame f in record.frames)
        {
            if (f.wave > wave)
                break;
            found = f;
        }
        return found;
    }

    // (2026-12-23 사용자) 멀티 끝(GOAL_WAVE)까지 깬 기록인지. 예전 50 클리어·싱글 45 클리어 기록은 아님 → 그 기록이 끝난 wave 뒤 탈락
    //   (이전: cleared면 끝까지 살아 있어 51~60 동안 50 장면 그대로 멈춰 있다가 도착)
    public static bool IsFullClear(PlayRecord record) => record != null && record.cleared && record.finalWave >= GOAL_WAVE;
    public static bool IsFullClear(PlayRecordSummary s) => s != null && s.cleared && s.finalWave >= GOAL_WAVE;

    // 봇 탈락: 멀티 끝까지 깬 기록이 아니면 방 wave가 기록의 마지막 장면 wave를 넘을 때 (씬 없이 계산)
    public static bool IsAiOut(PlayRecord record, int wave)
    {
        if (record == null || IsFullClear(record) || record.frames == null || record.frames.Count == 0)
            return false;
        return wave > record.frames[record.frames.Count - 1].wave;
    }

    // 봇 도착: 클리어한 기록이면 마지막 wave가 시작되고 이만큼 뒤 (봇마다 다르지만 방장이 바뀌어도 같은 값) (씬 없이 계산)
    public const float AI_REACH_MIN_SEC = 40f;
    public const float AI_REACH_MAX_SEC = 100f;
    // 기기·플랫폼과 상관없이 같은 값 (string.GetHashCode는 런타임마다 다를 수 있음)
    public static int StableHash(string s)
    {
        int h = 17;
        foreach (char c in s ?? "")
            h = unchecked(h * 31 + c);
        return h & 0x7fffffff;
    }

    // (2026-12-13 사용자) 방 공용 무작위 시드: 같은 방 = 모든 유저 같은 값, 방마다 다름 (예: 막힌 칸 위치). 멀티가 아니면 null
    //   (2026-12-29 사용자) 막힌 칸은 이제 유저마다 랜덤 (방 공용 아님)
    public static int? RoomSeed(string purpose) =>
        IsActive && !string.IsNullOrEmpty(RoomId) ? StableHash(RoomId + "/" + purpose) : null;

    public static float AiReachDelaySec(string uid)
    {
        float t = StableHash(uid) % 1000 / 999f;
        return AI_REACH_MIN_SEC + (AI_REACH_MAX_SEC - AI_REACH_MIN_SEC) * t;
    }
}

// 유저 한 명 (방 players/{uid})
public class MultiPlayerState
{
    public string uid;
    public string nickname;
    public bool ready;
    public long joinedAt;
    public bool online = true; // (2026-11-27) 앱이 꺼지면 false (onDisconnect) → 방장은 online인 사람 중 가장 먼저 들어온 사람
    public bool ai;            // (2026-11-27) 플레이 기록을 재생하는 AI 봇 (방장이 움직임, 방장이 될 수 없음)
    public int aiSlot = -1;    // 재생하는 기록 칸 (PlayRecordStore)
    // ---- 판 상황 (MultiStatusReporter가 브레이크타임·wave 시작마다 씀)
    public int wave;          // 지금 wave (브레이크타임이면 다음 wave)
    public int slimeLv;
    public string heroKey;    // HeroData key (없으면 빈칸)
    public string minions;    // "Key:표시레벨,..." (MultiGame.FormatMinions)
    public string board;      // 판 배치 JSON (MultiBoard, 보기 화면)
    public bool breakTime;    // (2026-12-02) 브레이크타임 중 (false = wave 진행 중 → 보기 화면에 적이 나옴)
    public string lastSkill;  // (2026-12-02) 마지막 용사 스킬 사용 (MultiGame.FormatSkill) → 보기 화면이 번호가 바뀌면 연출
    public string chat;       // (2026-12-13 사용자) 마지막 빠른 채팅 "시각ms|id" (MultiChat) → 바뀌면 말풍선
    public string deck;       // (2026-12-29 사용자) 이번 판 덱 "Key,…" (공용 미니언 교환 뒤, MultiMarket.FormatDeck) → 시장 미니언 후보
    public int hp = 100;      // (2026-12-17 사용자) 슬라임 체력 % (0~100, 아직 안 올렸으면 100). AI 봇(기록엔 비율만)·예전 앱
    // (2026-12-20 사용자) 체력량 (현재·최대). 사람 유저는 바뀔 때마다 이 값만 씀 (hpMax 0 = 안 올림 → hp %)
    public int hpCur;
    public int hpMax;
    public int HpPercent => hpMax > 0 ? (hpCur <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(100f * hpCur / hpMax), 1, 100)) : Mathf.Clamp(hp, 0, 100);
    public long reachedAt;   // 웨이브 50 보스 처치 서버 시각 (0 = 아직)
    public bool ended;        // 내 판이 끝남 (도착 또는 탈락)
    public long endedAt;
    public bool HasReached => reachedAt > 0;
    public bool IsOut => ended && !HasReached; // 탈락 (2026-12-17 사용자: 참가자 목록에 표시)
}

// 방 (multiRooms/{roomIndex})
public class MultiRoomState
{
    public string roomId;
    public long createdAt;
    public long fullAtMs;               // 시작이 확정된 서버 시각 = 8명이 참 또는 AI 채움 (0 = 아직)
    public string winnerUid;            // 가장 먼저 도착한 사람 (트랜잭션)
    public string code;                 // (2026-11-27) 7자리 방 코드 (codes/{code} = 방 번호, 친구가 코드로 입장)
    public bool isPrivate;              // 방만들기로 만든 방 (빠른 매칭 대기열에 안 들어감)
    public long startAtMs;              // 방장이 정한 시작 시각 (0 = 아직, 그 전엔 계산값)
    // (2026-12-13 사용자) 방 wave (rooms/{id}/wave = { idx, at }): 8명이 같은 wave. 가장 먼저 정리한 사람 또는 60초 초과로 +1 (트랜잭션)
    public int waveIdx;                 // 지금 wave (0부터, 없으면 0)
    public long waveAtMs;               // 그 wave가 시작된 서버 시각 (0 = 아직 안 넘김 → 판 시작 시각)
    // (2026-12-29 사용자) 첫 wave = 판 시작 + 공용 미니언 교환 시간(MultiMarket.COMMON_SWAP_MS)
    public long CurrentWaveAtMs => waveAtMs > 0 ? waveAtMs : (fullAtMs > 0 ? StartAtMs + MultiMarket.COMMON_SWAP_MS : 0);
    public List<MultiPlayerState> players = new List<MultiPlayerState>();
    // (2026-12-13 사용자) 방에서 한 명만 받는 것 (rooms/{id}/claims/{key} = uid, IMultiBackend.ClaimAsync). 예: "firstElite"
    public Dictionary<string, string> claims = new Dictionary<string, string>();
    public string GetClaim(string key) => claims != null && claims.TryGetValue(key, out string u) ? u : null;
    // (2026-12-29 사용자) 공용 시장 (rooms/{id}/market/{wave}, wave = 1부터) → MultiMarket
    public Dictionary<int, MultiMarketState> markets = new Dictionary<int, MultiMarketState>();
    public MultiMarketState GetMarket(int wave) => markets != null && markets.TryGetValue(wave, out MultiMarketState m) ? m : null;

    public int Count => players.Count;
    public bool IsFull => fullAtMs > 0; // (2026-12-21) 시작 확정 (AI 최대 5명이라 8명이 안 돼도 시작)
    public int ReadyCount => players.Count(p => p.ready);
    // 시작 시각: 방장이 쓴 값이 있으면 그것, 없으면 계산 (방장이 Ready 수가 바뀔 때마다 다시 씀)
    public long StartAtMs => startAtMs > 0 ? startAtMs : MultiGame.GetStartAtMs(fullAtMs, ReadyCount);
    // (2026-11-27) 방장 = 접속 중인 사람 중 가장 먼저 들어온 사람 (방장이 나가면 그다음 사람)
    public string HostUid => MultiGame.PickHost(players);
    public bool IsReady(string uid) => players.Any(p => p.uid == uid && p.ready);
    public MultiPlayerState Get(string uid) => players.FirstOrDefault(p => p.uid == uid);
}

// 보기 화면용 판 배치 (문자열로 저장)
// (2026-12-20 사용자) 통신량 줄이기: 짧은 글자 형식(ToText) "~x,y,표시[,미니언,레벨[,룬,룬레벨]];..." (표시 = s 슬라임·b 막힌 칸·e 진화)
//   예전 JSON 형식(예전 앱·예전 플레이 기록)도 Parse가 읽음
[System.Serializable]
public class MultiBoard
{
    public const char TEXT_PREFIX = '~';

    public string ToText()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(TEXT_PREFIX);
        for (int i = 0; i < cells.Count; i++)
        {
            Cell c = cells[i];
            if (c == null)
                continue;
            if (sb.Length > 1)
                sb.Append(';');
            string flags = (c.slime ? "s" : "") + (c.blocked ? "b" : "") + (c.evolved ? "e" : "");
            bool hasRune = !string.IsNullOrEmpty(c.rune);
            bool hasMinion = !string.IsNullOrEmpty(c.minion);
            sb.Append(c.x).Append(',').Append(c.y).Append(',').Append(flags);
            if (hasMinion || hasRune)
                sb.Append(',').Append(c.minion ?? "").Append(',').Append(hasMinion ? c.lv : 0);
            if (hasRune)
                sb.Append(',').Append(c.rune).Append(',').Append(c.runeLv);
        }
        return sb.ToString();
    }

    // 짧은 형식·JSON 모두 읽음 (못 읽으면 null)
    public static MultiBoard Parse(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        try
        {
            if (text[0] != TEXT_PREFIX)
                return JsonUtility.FromJson<MultiBoard>(text);
            var board = new MultiBoard();
            foreach (string part in text.Substring(1).Split(';'))
            {
                if (string.IsNullOrEmpty(part))
                    continue;
                string[] f = part.Split(',');
                if (f.Length < 2)
                    continue;
                var c = new Cell { x = int.Parse(f[0]), y = int.Parse(f[1]) };
                string flags = f.Length > 2 ? f[2] : "";
                c.slime = flags.IndexOf('s') >= 0;
                c.blocked = flags.IndexOf('b') >= 0;
                c.evolved = flags.IndexOf('e') >= 0;
                if (f.Length > 4)
                {
                    c.minion = f[3];
                    c.lv = int.Parse(f[4]);
                }
                if (f.Length > 6)
                {
                    c.rune = f[5];
                    c.runeLv = int.Parse(f[6]);
                }
                board.cells.Add(c);
            }
            return board;
        }
        catch (System.Exception)
        {
            return null;
        }
    }

    [System.Serializable]
    public class Cell
    {
        public int x, y;
        public string minion;   // 미니언 key (없으면 빈칸)
        public int lv;          // 표시 레벨 (머지 레벨 + 1)
        public bool evolved;
        public string rune;     // 룬 key
        public int runeLv;
        public bool slime;
        public bool blocked;
    }
    public List<Cell> cells = new List<Cell>();

    // (2026-12-13) 봇(가짜 서버 봇·샘플 기록) 판 = 멀티 맵의 실제 칸 좌표에 슬라임 + 미니언 배치 → 보기 화면에 보임
    //   (예전엔 0~5 × 0~1 격자에 놓아 맵 칸과 안 맞으면 안 보였고, 샘플 기록엔 슬라임 칸이 없었음)
    //   슬라임 = 맵 가운데에 가장 가까운 칸, 미니언 = 슬라임에서 가까운 칸부터. 맵을 못 찾으면 예전 격자
    public static string MakeBotBoard(List<(string key, int lv)> minions)
    {
        var board = new MultiBoard();
        List<Vector2Int> cells = BotCells();
        // (2026-12-29 사용자) 막힌 칸 = 유저마다 랜덤 → 봇 판의 막힌 칸은 보기 화면이 봇 uid 시드로 정함 (미니언·슬라임 칸은 뺌)
        if (cells.Count == 0)
        {
            for (int i = 0; i < minions.Count; i++)
                board.cells.Add(new Cell { x = i % 6, y = i / 6, minion = minions[i].key, lv = minions[i].lv });
            board.cells.Add(new Cell { x = 3, y = 4, slime = true });
            return board.ToText();
        }
        board.cells.Add(new Cell { x = cells[0].x, y = cells[0].y, slime = true });
        for (int i = 0; i < minions.Count && i + 1 < cells.Count; i++)
            board.cells.Add(new Cell { x = cells[i + 1].x, y = cells[i + 1].y, minion = minions[i].key, lv = minions[i].lv });
        return board.ToText();
    }

    static List<Vector2Int> botCells;

    static List<Vector2Int> BotCells()
    {
        if (botCells != null && botCells.Count > 0)
            return botCells;
        var indices = new List<Vector2Int>();
        // 게임 중이면 지금 맵(보기 화면도 같은 맵), 아니면 멀티 스테이지 맵 프리팹
        Tile[] tiles = TileManager.Instance != null && TileManager.Instance.tiles != null && TileManager.Instance.tiles.Length > 0
            ? TileManager.Instance.tiles
            : TileManager.LoadStagePrefab(MultiGame.MULTI_STAGE_ORDER)?.GetComponentsInChildren<Tile>(true);
        if (tiles != null)
            foreach (Tile t in tiles)
                if (t != null && !indices.Contains(t.index))
                    indices.Add(t.index);
        if (indices.Count == 0)
            return indices;
        Vector2 center = Vector2.zero;
        foreach (Vector2Int v in indices)
            center += v;
        center /= indices.Count;
        Vector2Int slime = indices.OrderBy(v => (v - center).sqrMagnitude).ThenBy(v => v.y).ThenBy(v => v.x).First();
        botCells = indices.OrderBy(v => (v - slime).sqrMagnitude).ThenBy(v => v.y).ThenBy(v => v.x).ToList();
        return botCells;
    }
}
