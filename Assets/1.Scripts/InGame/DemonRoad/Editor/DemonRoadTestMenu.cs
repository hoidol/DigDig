using UnityEditor;
using UnityEngine;

// (2026-12-28) [마계로 가는 길] 플레이 중 테스트 메뉴 (해금 조건 무시)
public static class DemonRoadTestMenu
{
    [MenuItem("Tools/DemonRoad/Test/Wave 10 Break (Key 1 Card)")]
    static void KeyOne() => GoTo(0, DemonRoad.KEY_WAVES[0], true);

    [MenuItem("Tools/DemonRoad/Test/Wave 25 Break (Key 2 Card)")]
    static void KeyTwo() => GoTo(1, DemonRoad.KEY_WAVES[1], true);

    [MenuItem("Tools/DemonRoad/Test/Wave 31 Break With 2 Keys (Gate)")]
    static void Gate() => GoTo(DemonRoad.KEY_COUNT, DemonRoad.ENTER_WAVE - 1, false);

    [MenuItem("Tools/DemonRoad/Test/Reset Story Seen")]
    static void ResetStory()
    {
        DemonRoad.StorySeen = false;
        Debug.Log("[DemonRoadTest] 이야기 다시 보기 (처음 진입처럼)");
    }

    static void GoTo(int keys, int nextWaveIdx, bool runeReward)
    {
        GameManager gm = GameManager.Instance;
        if (!Application.isPlaying || gm == null || !gm.isPlaying)
        {
            Debug.LogWarning("[DemonRoadTest] 인게임 플레이 중에만");
            return;
        }
        DemonRoad.forceAvailableForTest = true;
        DemonRoad.SetKeysForTest(keys);
        gm.GoToBreakTimeForTest(nextWaveIdx);
        if (runeReward)
            RuneRewardSystem.AddWaveReward();
        Debug.Log($"[DemonRoadTest] 열쇠 {keys}개 · wave {nextWaveIdx + 1} 브레이크타임");
    }

    [MenuItem("Tools/DemonRoad/Test/Wave 10 Break (Key 1 Card)", true)]
    [MenuItem("Tools/DemonRoad/Test/Wave 25 Break (Key 2 Card)", true)]
    [MenuItem("Tools/DemonRoad/Test/Wave 31 Break With 2 Keys (Gate)", true)]
    static bool Valid() => Application.isPlaying;
}
