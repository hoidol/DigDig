using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-29 사용자) 멀티 판 시작 직후 공용 미니언 교환 (MultiMarket 설명)
//   방 시드로 정한 공용 미니언 1종 → 내 덱 5종 중 1종을 골라 교환 (창 = MultiCommonMinionPanel, 미니언 설명 보기)
//   방 전체가 같은 시간(판 시작 + COMMON_SWAP_SEC초)에 끝남 → 안 고르면 랜덤 교환, 이미 덱에 있으면 교환 없음 → 그다음 wave 1 (GameManager)
//   끝나면 내 덱을 서버에 올림(players/{uid}/deck) → 방장이 시장 미니언 후보로 씀
public static class MultiCommonMinionFlow
{
    public static string CommonKey { get; private set; }

    // 쓰는 미니언 (초기 지급 + 레벨 지급)
    public static List<string> UsedMinionKeys()
    {
        var keys = new List<string>();
        foreach (string k in GameSetting.INIT_MINION_KEYS)
            if (!string.IsNullOrEmpty(k) && !keys.Contains(k))
                keys.Add(k);
        foreach (var e in GameSetting.MINION_LEVEL_UNLOCKS)
            if (!string.IsNullOrEmpty(e.key) && !keys.Contains(e.key))
                keys.Add(e.key);
        if (MinionManager.Instance != null)
            keys.RemoveAll(k => MinionManager.Instance.GetMinionData(k) == null);
        return keys;
    }

    // 끝까지 기다렸으면 true (씬이 사라지면 false)
    public static async UniTask<bool> RunAsync(CancellationToken token)
    {
        MultiMatchManager mm = MultiMatchManager.Exists ? MultiMatchManager.Instance : null;
        long now = mm != null ? mm.ServerNowMs : System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        MultiRoomState room = MultiGame.Room;
        long deadline = room != null && room.fullAtMs > 0 ? room.StartAtMs + MultiMarket.COMMON_SWAP_MS : now + MultiMarket.COMMON_SWAP_MS;

        CommonKey = MultiMarket.CommonMinionKey(MultiGame.RoomId, UsedMinionKeys());
        bool already = string.IsNullOrEmpty(CommonKey) || InGameDeck.Contains(CommonKey);
        int chosen = -1;
        MultiCommonMinionPanel panel = Object.FindFirstObjectByType<MultiCommonMinionPanel>(FindObjectsInactive.Include);
        if (panel != null)
            panel.Open(CommonKey, already, slot =>
            {
                chosen = slot;
                InGameDeck.Swap(slot, CommonKey); // 바로 바꿈 (창의 덱 칸도 바뀐 모습)
            });
        else
            Debug.LogWarning("[MultiCommonMinion] 교환 창(MultiCommonMinionPanel) 없음 — 메뉴 Tools/Multi/Add Market UI · 시간이 지나면 랜덤 교환");
        Debug.Log($"[MultiCommonMinion] 공용 미니언 {CommonKey} ({(already ? "이미 덱에 있음" : "교환 고르기")}), 남은 {(deadline - now) / 1000f:0.0}초");

        while (true)
        {
            now = mm != null ? mm.ServerNowMs : System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (now >= deadline)
                break;
            if (panel != null)
                panel.SetRemain(Mathf.CeilToInt((deadline - now) / 1000f));
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return false;
        }

        if (!already && chosen < 0)
        {
            int count = InGameDeck.Minions.Length;
            if (count > 0)
            {
                chosen = Random.Range(0, count);
                string removed = InGameDeck.Minions[chosen]?.key;
                InGameDeck.Swap(chosen, CommonKey);
                MinionData d = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(removed) : null;
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("CommonMinion_AutoSwapped"), d != null ? d.Title : removed));
            }
        }
        if (panel != null)
            panel.Close();
        HeroUpgradeSystem.RefreshEquipConditions(); // 장착 조건(형태 다양성 등)을 새 덱으로
        if (mm != null && mm.Backend != null && !string.IsNullOrEmpty(MultiGame.RoomId))
            mm.Backend.UpdateDeckAsync(MultiGame.RoomId, MultiMarket.FormatDeck(InGameDeck.Keys)).Forget();
        Debug.Log($"[MultiCommonMinion] 이번 판 덱 = {string.Join(",", InGameDeck.Keys)}");
        return !token.IsCancellationRequested;
    }

    // 미니언 설명 (이름은 따로): 기본 설명 + 진화 이름·설명
    public static string Describe(MinionData d)
    {
        if (d == null)
            return "";
        string text = d.GetDescription(0);
        List<MinionEvolutionData> evolutions = d.GetEvolutions();
        MinionEvolutionData evo = evolutions != null && evolutions.Count > 0 ? evolutions[0] : null;
        if (evo != null)
            text += $"\n\n<color=#FFD36B><b>{TranslateManager.GetText("CommonMinion_Evolution")} · {evo.Title}</b></color>\n{evo.Desc}";
        return text;
    }
}
