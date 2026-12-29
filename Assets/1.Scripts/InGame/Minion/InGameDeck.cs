using System.Linq;

// (2026-12-29 사용자) 이번 판 덱 = 로비 장착 미니언 5종 (멀티 = 공용 미니언과 1종 교환한 덱, MultiCommonMinionFlow)
//   인게임에서 "장착 미니언"을 읽는 곳은 모두 이것을 씀 (카드 뽑기·머지·태그·피해 집계 등). 로비 장착·프리셋 저장은 그대로
//   판마다 GameManager.Start에서 Reset → 로비 장착값
public static class InGameDeck
{
    static UserMinion[] overrideDeck;

    static UserMinion[] Equipped => UserDataManager.Instance != null && UserDataManager.Instance.userMinionManager != null
        ? UserDataManager.Instance.userMinionManager.userMinionData?.equiptedMinions
        : null;

    // 이번 판 덱 (교환이 없으면 로비 장착 그대로). 데이터가 없으면 빈 배열
    public static UserMinion[] Minions => overrideDeck ?? Equipped ?? new UserMinion[0];

    public static string[] Keys => Minions.Where(m => m != null && !string.IsNullOrEmpty(m.key)).Select(m => m.key).ToArray();

    public static bool Contains(string key) => !string.IsNullOrEmpty(key) && Minions.Any(m => m != null && m.key == key);

    public static bool IsSwapped => overrideDeck != null;

    public static void Reset() => overrideDeck = null;

    // slot 칸을 key로 바꿈 (그 판만). 보유하지 않은 미니언이면 저장 데이터에 안 넣고 임시로 만듦 (판 한정 대여)
    public static void Swap(int slot, string key)
    {
        UserMinion[] cur = Minions;
        if (slot < 0 || slot >= cur.Length || string.IsNullOrEmpty(key))
            return;
        var next = (UserMinion[])cur.Clone();
        UserMinion found = UserDataManager.Instance != null && UserDataManager.Instance.userMinionManager != null
            ? UserDataManager.Instance.userMinionManager.userMinionData?.userMinions?.FirstOrDefault(m => m != null && m.key == key)
            : null;
        next[slot] = found ?? new UserMinion { key = key };
        overrideDeck = next;
    }
}
