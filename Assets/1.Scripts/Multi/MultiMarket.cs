using System.Collections.Generic;
using System.Linq;

// (2026-12-29 사용자) 멀티 새 규칙: 공용 미니언 · 공용 시장 (브랜치 feature/multi-market, 기획 = docs/기획노트_전체.md "멀티 새 규칙")
// 이 파일 = 씬 없이 계산하는 규칙만 (테스트 가능). 진행 = MultiMarketController · MultiCommonMinionFlow, 서버 = IMultiBackend
//
// ■ 공용 미니언: 판마다 방 시드로 1종(쓰는 미니언 전체 중, 보유 여부 상관없음) → 판 시작 직후 COMMON_SWAP_SEC초 안에 내 덱 5종 중 1종과 교환
//   (안 고르면 랜덤, 이미 덱에 있으면 교환 없음). 방 전체가 같은 시간 → 첫 wave = 판 시작 + COMMON_SWAP_SEC초
// ■ 공용 시장: wave 15·30·45가 시작되자마자 방 전체 정지 → 살아 있는 인원 수만큼 물건 → 체력 낮은 순 차례(같으면 동시, 먼저 누른 사람)
//   차례마다 최대 TURN_SEC초, 다 고르면 바로 다음 차례, 시간이 지나면 랜덤 자동. 서버 rooms/{id}/market/{wave}
public static class MultiMarket
{
    // ---- 공용 미니언
    public const int COMMON_SWAP_SEC = 20;
    public const long COMMON_SWAP_MS = COMMON_SWAP_SEC * 1000L;

    // 방 공용 미니언 key (같은 방 = 모두 같음). pool = 쓰는 미니언 (GameSetting.IsUsedMinion, 표시 순서)
    public static string CommonMinionKey(string roomId, IList<string> pool)
    {
        if (pool == null || pool.Count == 0)
            return null;
        var sorted = pool.Where(k => !string.IsNullOrEmpty(k)).Distinct().OrderBy(k => k, System.StringComparer.Ordinal).ToList();
        if (sorted.Count == 0)
            return null;
        int seed = MultiGame.StableHash((roomId ?? "") + "/CommonMinion");
        return sorted[seed % sorted.Count];
    }

    // 덱 문자열 "Key,Key,…" (서버 players/{uid}/deck)
    public static string FormatDeck(IEnumerable<string> keys) => string.Join(",", keys.Where(k => !string.IsNullOrEmpty(k)));
    public static List<string> ParseDeck(string text) =>
        string.IsNullOrEmpty(text) ? new List<string>() : text.Split(',').Where(k => k.Length > 0).ToList();

    // ---- 공용 시장
    public static readonly int[] MARKET_WAVES = { 15, 30, 45 }; // 이 wave(1부터)가 시작되자마자 열림
    public const float TURN_SEC = 7f;
    public const long TURN_MS = (long)(TURN_SEC * 1000);
    public const long HOST_AUTO_PICK_GRACE_MS = 1500;   // 차례 시간이 지나도 안 고른 사람(끊김 등)은 방장이 이만큼 뒤 대신 랜덤
    public const long CREATE_WAIT_MS = 15000;           // 시장 wave가 시작되고 이만큼 지나도 시장이 안 만들어지면 건너뜀 (방장 끊김 등)
    public const float BOT_PICK_MIN_SEC = 1f, BOT_PICK_MAX_SEC = 3f; // 봇은 차례가 오고 이만큼 뒤 랜덤
    public static readonly int[] COIN_VALUES = { 5, 6, 8 };   // 주사위 코인 (시장 순번 0·1·2 = wave 15·30·45), 최대 보유 수를 넘어도 받음
    public static readonly int[] HEAL_VALUES = { 5, 8, 10 };  // 슬라임 체력 회복
    public const int UNBLOCK_LAST_MARKET = 1;                 // 막힌 칸 해제는 시장 순번 0~1(wave 15·30)만
    public const int FALLBACK_COIN = 3;                       // 받을 수 없는 물건(막힌 칸 없음·미니언 놓을 칸 없음) 대신 주사위 코인

    public static bool IsMarketWave(int waveNum) => System.Array.IndexOf(MARKET_WAVES, waveNum) >= 0;
    public static int MarketIndex(int waveNum) => System.Array.IndexOf(MARKET_WAVES, waveNum);
    static int ValueAt(int[] values, int marketIdx) => values[System.Math.Max(0, System.Math.Min(values.Length - 1, marketIdx))];
    public static int CoinValue(int marketIdx) => ValueAt(COIN_VALUES, marketIdx);
    public static int HealValue(int marketIdx) => ValueAt(HEAL_VALUES, marketIdx);

    // 물건 만들기 (방장). 꼭 넣는 순서 = 미니언 · 룬 · 장비 · 코인, 나머지는 랜덤 (같은 물건 겹치지 않음). 보이는 순서는 섞음
    //   미니언 = minionPool(방 참가자 덱 + 공용 미니언) 중, 레벨 = Lv.1/Lv.2 랜덤 (wave 상관없음)
    public static List<MarketItem> GenerateItems(int count, int marketIdx, IList<string> minionPool, IList<string> runePool, IList<string> gearPool, System.Random rng)
    {
        var items = new List<MarketItem>();
        if (count <= 0)
            return items;
        var minions = Shuffle(minionPool, rng);
        var runes = Shuffle(runePool, rng);
        var gears = Shuffle(gearPool, rng);
        bool coinUsed = false, healUsed = false, unblockUsed = false;

        MarketItem Make(MarketItemType type)
        {
            switch (type)
            {
                case MarketItemType.Minion:
                    if (minions.Count == 0) return null;
                    string mk = minions[0];
                    minions.RemoveAt(0);
                    return new MarketItem(MarketItemType.Minion, mk, rng.Next(2)); // value = 머지 레벨 0(Lv.1)·1(Lv.2)
                case MarketItemType.Rune:
                    if (runes.Count == 0) return null;
                    string rk = runes[0];
                    runes.RemoveAt(0);
                    return new MarketItem(MarketItemType.Rune, rk, 1);
                case MarketItemType.Gear:
                    if (gears.Count == 0) return null;
                    string gk = gears[0];
                    gears.RemoveAt(0);
                    return new MarketItem(MarketItemType.Gear, gk, 1);
                case MarketItemType.Coin:
                    if (coinUsed) return null;
                    coinUsed = true;
                    return new MarketItem(MarketItemType.Coin, "", CoinValue(marketIdx));
                case MarketItemType.Heal:
                    if (healUsed) return null;
                    healUsed = true;
                    return new MarketItem(MarketItemType.Heal, "", HealValue(marketIdx));
                case MarketItemType.Unblock:
                    if (unblockUsed || marketIdx > UNBLOCK_LAST_MARKET) return null;
                    unblockUsed = true;
                    return new MarketItem(MarketItemType.Unblock, "", 1);
            }
            return null;
        }

        foreach (MarketItemType must in new[] { MarketItemType.Minion, MarketItemType.Rune, MarketItemType.Gear, MarketItemType.Coin })
        {
            if (items.Count >= count)
                break;
            MarketItem it = Make(must);
            if (it != null)
                items.Add(it);
        }
        var extras = new[] { MarketItemType.Minion, MarketItemType.Rune, MarketItemType.Gear, MarketItemType.Heal, MarketItemType.Unblock, MarketItemType.Coin };
        int guard = 0;
        while (items.Count < count && guard++ < 200)
        {
            var open = extras.Where(CanMake).ToList();
            if (open.Count == 0)
            {
                // 더 넣을 게 없음 (방이 크고 풀이 작음) → 미니언을 다시 넣음 (같은 종 다른 레벨일 수 있음)
                minions = Shuffle(minionPool, rng);
                if (minions.Count == 0)
                    break;
                items.Add(Make(MarketItemType.Minion));
                continue;
            }
            MarketItem it = Make(open[rng.Next(open.Count)]);
            if (it != null)
                items.Add(it);
        }
        // 보이는 순서만 섞음 (Shuffle은 중복을 지우므로 쓰지 않음: 풀이 작아 다시 넣은 같은 미니언이 사라지면 인원보다 적어짐)
        return items.OrderBy(_ => rng.Next()).ToList();

        bool CanMake(MarketItemType t) => t switch
        {
            MarketItemType.Minion => minions.Count > 0,
            MarketItemType.Rune => runes.Count > 0,
            MarketItemType.Gear => gears.Count > 0,
            MarketItemType.Coin => !coinUsed,
            MarketItemType.Heal => !healUsed,
            MarketItemType.Unblock => !unblockUsed && marketIdx <= UNBLOCK_LAST_MARKET,
            _ => false,
        };
    }

    static List<T> Shuffle<T>(IEnumerable<T> src, System.Random rng) =>
        src == null ? new List<T>() : src.Where(x => x != null).Distinct().OrderBy(_ => rng.Next()).ToList();

    // 차례 정하기 (방장): 체력 낮은 순, 같으면 같은 차례 (차례 번호 0부터, 빈 번호 없음)
    public static Dictionary<string, int> BuildOrder(IEnumerable<(string uid, int hp)> players)
    {
        var order = new Dictionary<string, int>();
        int turn = -1;
        int? lastHp = null;
        foreach (var p in players.Where(p => !string.IsNullOrEmpty(p.uid)).OrderBy(p => p.hp).ThenBy(p => p.uid, System.StringComparer.Ordinal))
        {
            if (lastHp != p.hp)
            {
                turn++;
                lastHp = p.hp;
            }
            order[p.uid] = turn;
        }
        return order;
    }

    public static string FormatOrder(Dictionary<string, int> order) => string.Join(",", order.Select(kv => $"{kv.Key}:{kv.Value}"));

    public static Dictionary<string, int> ParseOrder(string text)
    {
        var order = new Dictionary<string, int>();
        if (string.IsNullOrEmpty(text))
            return order;
        foreach (string part in text.Split(','))
        {
            int i = part.LastIndexOf(':');
            if (i > 0 && int.TryParse(part.Substring(i + 1), out int t))
                order[part.Substring(0, i)] = t;
        }
        return order;
    }

    public static string FormatItems(IEnumerable<MarketItem> items) => string.Join(";", items.Select(i => i.Encode()));

    public static List<MarketItem> ParseItems(string text)
    {
        var list = new List<MarketItem>();
        if (string.IsNullOrEmpty(text))
            return list;
        foreach (string part in text.Split(';'))
        {
            MarketItem it = MarketItem.Decode(part);
            if (it != null)
                list.Add(it);
        }
        return list;
    }

    // 방 wave 자동 넘김(60초) 기준 시각 (씬 없이 계산). -1 = 지금은 세지 않음 (시장 중·시장을 기다리는 중)
    //   시장 wave: 시장이 끝난 시각부터 60초. 아직 시장이 없으면 CREATE_WAIT_MS 동안 기다림(그 뒤엔 시장 없이 wave 시작 시각 기준)
    public static long WaveTimerBaseMs(MultiRoomState room, long nowMs)
    {
        if (room == null)
            return -1;
        long baseAt = room.CurrentWaveAtMs;
        int waveNum = room.waveIdx + 1;
        if (!IsMarketWave(waveNum))
            return baseAt;
        MultiMarketState m = room.GetMarket(waveNum);
        if (m == null)
            return nowMs - baseAt < CREATE_WAIT_MS ? -1 : baseAt;
        if (!m.IsDone)
            return -1;
        return System.Math.Max(baseAt, m.DoneAtMs);
    }
}

public enum MarketItemType { Minion, Rune, Gear, Coin, Heal, Unblock }

// 시장 물건 한 개. 저장 = "M|Flame|1" (종류|key|값)
public class MarketItem
{
    public MarketItemType type;
    public string key;  // 미니언·룬·장비 key (나머지는 빈칸)
    public int value;   // 미니언 = 머지 레벨(0 = Lv.1), 코인·회복 = 양

    public MarketItem(MarketItemType type, string key, int value)
    {
        this.type = type;
        this.key = key ?? "";
        this.value = value;
    }

    static readonly string[] CODES = { "M", "R", "G", "C", "H", "U" };

    public string Encode() => $"{CODES[(int)type]}|{key}|{value}";

    public static MarketItem Decode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        string[] f = text.Split('|');
        if (f.Length < 3)
            return null;
        int t = System.Array.IndexOf(CODES, f[0]);
        if (t < 0 || !int.TryParse(f[2], out int v))
            return null;
        return new MarketItem((MarketItemType)t, f[1], v);
    }

    public override bool Equals(object obj) => obj is MarketItem o && o.type == type && o.key == key && o.value == value;
    public override int GetHashCode() => Encode().GetHashCode();
}

// 시장 한 번 (rooms/{id}/market/{wave}) = { items, order, startAt, picks/{물건 번호} = "uid|시각ms" }
public class MultiMarketState
{
    public int wave;
    public List<MarketItem> items = new List<MarketItem>();
    public Dictionary<string, int> order = new Dictionary<string, int>(); // uid → 차례 (0부터)
    public long startAtMs;
    public Dictionary<int, (string uid, long at)> picks = new Dictionary<int, (string, long)>();

    public int TurnOf(string uid) => uid != null && order.TryGetValue(uid, out int t) ? t : -1;
    public int MaxTurn => order.Count == 0 ? -1 : order.Values.Max();
    public List<string> Members(int turn) => order.Where(kv => kv.Value == turn).Select(kv => kv.Key).OrderBy(u => u, System.StringComparer.Ordinal).ToList();

    public int PickOf(string uid)
    {
        foreach (var kv in picks)
            if (kv.Value.uid == uid)
                return kv.Key;
        return -1;
    }

    public bool HasPicked(string uid) => PickOf(uid) >= 0;
    public bool IsTaken(int itemIdx) => picks.ContainsKey(itemIdx);
    public int RemainingItems => items.Count - picks.Count(kv => kv.Key >= 0 && kv.Key < items.Count);
    public List<int> FreeItems() => Enumerable.Range(0, items.Count).Where(i => !picks.ContainsKey(i)).ToList();

    // 지금 차례 (-1 = 끝남)와 그 차례가 시작된 시각: 앞 차례는 모두 골랐을 때 마지막으로 고른 시각에 끝남
    public int CurrentTurn(out long turnStartMs)
    {
        turnStartMs = startAtMs;
        if (RemainingItems <= 0)
            return -1;
        for (int t = 0; t <= MaxTurn; t++)
        {
            List<string> members = Members(t);
            if (members.Count == 0)
                continue;
            if (members.All(HasPicked))
            {
                foreach (string u in members)
                    turnStartMs = System.Math.Max(turnStartMs, picks[PickOf(u)].at);
                if (RemainingItems <= 0)
                    return -1;
                continue;
            }
            return t;
        }
        return -1;
    }

    public int CurrentTurn() => CurrentTurn(out _);
    public bool IsDone => CurrentTurn() < 0;

    // 끝난 시각 (끝나지 않았으면 0)
    public long DoneAtMs
    {
        get
        {
            if (!IsDone)
                return 0;
            long at = startAtMs;
            foreach (var kv in picks)
                at = System.Math.Max(at, kv.Value.at);
            return at;
        }
    }

    // 이 uid가 지금 고를 수 있는지 (자기 차례 + 아직 안 고름)
    public bool CanPick(string uid) => !HasPicked(uid) && TurnOf(uid) >= 0 && TurnOf(uid) == CurrentTurn();

    public static string FormatPick(string uid, long at) => $"{uid}|{at}";

    public static bool TryParsePick(string text, out string uid, out long at)
    {
        uid = null;
        at = 0;
        if (string.IsNullOrEmpty(text))
            return false;
        int i = text.LastIndexOf('|');
        if (i <= 0 || !long.TryParse(text.Substring(i + 1), out at))
            return false;
        uid = text.Substring(0, i);
        return true;
    }
}
