using UnityEngine;

// (2026-12-04) 히트스톱: 센 타격 순간 게임 시간을 아주 잠깐 거의 멈춤 (용사 센 스킬에만, HeroImpact).
// - timeScale = 지금 배속 × STOP_SCALE 로 낮췄다가 실제 시간 duration 뒤 원래 배속으로 되돌림 (배속 x3·x5도 그대로 돌아옴)
// - 멈춘 동안 다른 곳(배속 버튼·일시정지 등)이 timeScale을 바꾸면 그 값을 존중하고 되돌리지 않음
// - 이미 멈춰 있으면 끝나는 시각만 늦춤 (겹쳐도 길게 쌓이지 않게 MAX_DURATION)
// - 일시정지(timeScale 0) 중엔 안 함
public static class HitStop
{
    public static bool enabled = true;

    public const float STOP_SCALE = 0.05f;   // 멈추는 동안 배속 비율 (0이면 완전 정지, 살짝 움직이는 쪽이 덜 끊겨 보임)
    public const float MAX_DURATION = 0.2f;  // 한 번에 최대 (실제 시간)

    static float baseScale = 1f;
    static float stopScale;
    static float endRealTime;
    static Runner runner;

    public static bool IsActive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsActive = false;
        runner = null;
    }

    // 히트스톱 중이면 멈추기 전 배속, 아니면 지금 배속 (timeScale을 저장했다 되돌리는 코드가 멈춘 값을 저장하지 않게)
    public static float CurrentBaseScale => IsActive ? baseScale : Time.timeScale;

    public static void Play(float duration)
    {
        if (!enabled || duration <= 0f || !Application.isPlaying)
            return;
        duration = Mathf.Min(duration, MAX_DURATION);
        if (IsActive)
        {
            endRealTime = Mathf.Max(endRealTime, Time.unscaledTime + duration);
            return;
        }
        if (Time.timeScale <= 0f)
            return;
        EnsureRunner();
        baseScale = Time.timeScale;
        stopScale = baseScale * STOP_SCALE;
        Time.timeScale = stopScale;
        endRealTime = Time.unscaledTime + duration;
        IsActive = true;
    }

    // 바로 끝내고 원래 배속으로
    public static void Cancel()
    {
        if (!IsActive)
            return;
        IsActive = false;
        if (Mathf.Approximately(Time.timeScale, stopScale))
            Time.timeScale = baseScale;
    }

    static void EnsureRunner()
    {
        if (runner != null)
            return;
        var go = new GameObject("HitStopRunner");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        runner = go.AddComponent<Runner>();
    }

    class Runner : MonoBehaviour
    {
        void Update()
        {
            if (!IsActive)
                return;
            // 다른 곳이 timeScale을 바꿨으면 그 값을 존중하고 히트스톱만 끝냄
            if (!Mathf.Approximately(Time.timeScale, stopScale))
            {
                IsActive = false;
                return;
            }
            if (Time.unscaledTime >= endRealTime)
                Cancel();
        }

        void OnDestroy()
        {
            Cancel();
            if (runner == this)
                runner = null;
        }
    }
}
