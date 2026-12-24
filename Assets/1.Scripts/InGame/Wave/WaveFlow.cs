// (2026-12-24 사용자) wave 진행 방식 판단 한 곳
//   연속 진행(IsContinuous) = 브레이크타임·Next 버튼 없음: 일반 적을 다 잡으면 바로 다음 wave(엘리트는 안 잡아도 됨),
//   카드·주사위 코인 UI 상시, wave 시작마다 슬롯 자동 스핀(잠금 가능), 미니언 드래그 항상 가능, 레벨업·룬 창이 wave 중에도 열림
//   - 멀티 = 항상 (방 wave를 따라감, MultiGame)
//   - 싱글 = GameSetting.SINGLE_CONTINUOUS_WAVE. 단 첫 플레이 튜토리얼 동안은 예전 브레이크타임 방식 (튜토리얼이 Next·브레이크타임 위주라서)
public static class WaveFlow
{
    public static bool IsContinuous => GameSetting.USE_WAVE_MINION_OFFER
        && (MultiGame.IsActive || (GameSetting.SINGLE_CONTINUOUS_WAVE && !TutorialManager.IsFirstPlayRunning));

    // 싱글 연속 진행 (멀티 제외)
    public static bool IsSingleContinuous => IsContinuous && !MultiGame.IsActive;

    // 싱글은 레벨업·룬 창이 떠 있는 동안 게임을 멈춤 (멀티는 안 멈춤)
    public static bool PauseForWindows => !MultiGame.IsActive;
}

// (2026-12-24 사용자) 싱글 창(레벨업·룬 보상)이 떠 있는 동안 게임 멈춤. 여러 창이 겹쳐도 마지막 창이 닫힐 때 원래 배속으로
//   멈추는 순간 히트스톱 중이면 히트스톱을 끝낸 원래 배속을 기억함. 다른 곳(광고·튜토리얼)이 이미 0으로 멈췄으면 배속을 건드리지 않음
public static class GamePause
{
    static readonly System.Collections.Generic.HashSet<object> holders = new System.Collections.Generic.HashSet<object>();
    static float prevTimeScale = 1f;
    static bool paused; // 내가 0으로 만들었음

    public static bool IsPaused => holders.Count > 0;

    public static void Hold(object key)
    {
        if (key == null || !holders.Add(key) || holders.Count > 1)
            return;
        float baseScale = HitStop.CurrentBaseScale;
        HitStop.Cancel();
        if (UnityEngine.Time.timeScale <= 0f)
            return; // 이미 멈춰 있음 (광고·튜토리얼) → 그쪽이 되돌림
        prevTimeScale = baseScale > 0f ? baseScale : 1f;
        UnityEngine.Time.timeScale = 0f;
        paused = true;
    }

    public static void Release(object key)
    {
        if (key == null || !holders.Remove(key) || holders.Count > 0)
            return;
        Restore();
    }

    // 판이 끝날 때(GameManager 파괴) 남은 멈춤 정리
    public static void Clear()
    {
        holders.Clear();
        Restore();
    }

    static void Restore()
    {
        if (paused && UnityEngine.Time.timeScale <= 0f)
            UnityEngine.Time.timeScale = prevTimeScale;
        paused = false;
    }
}
