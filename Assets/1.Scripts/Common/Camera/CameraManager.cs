
using Unity.Cinemachine;
using UnityEngine;

public class CameraManager : MonoSingleton<CameraManager>
{
    [SerializeField] private CinemachineCamera cinemachineCamera;
    public Camera mainCamera;

    private CinemachineBasicMultiChannelPerlin perlin;
    private float shakeTimer;
    public const int INIT_ORTHOGRAPHIC_SIZE = 10;
    public Transform endRightTr;
    void Awake()
    {
        mainCamera= Camera.main;
    }

    #region 화면 드래그로 카메라 이동 (2026-11-24)
    // 빈 곳을 드래그하면 카메라가 움직임 (MinionFieldController). 범위 = 지금 맵(타일 + 경로) + panMargin
    // 맵이 화면 안에 다 들어오는 방향은 움직이지 않음 (처음 위치 그대로)
    public float panMargin = 0.5f;
    Vector3 homePos;
    bool homeSet;

    public Vector3 CameraPosition => cinemachineCamera != null ? cinemachineCamera.transform.position : Vector3.zero;

    // 화면 1픽셀 = 월드 거리
    public float WorldPerPixel => cinemachineCamera != null && Screen.height > 0 ? 2f * cinemachineCamera.Lens.OrthographicSize / Screen.height : 0f;

    public void PanTo(Vector3 desired)
    {
        if (cinemachineCamera == null)
            return;
        cinemachineCamera.transform.position = ClampToMap(desired);
    }

    Vector3 ClampToMap(Vector3 desired)
    {
        if (!homeSet)
            return desired;
        Stage stage = TileManager.Instance != null ? TileManager.Instance.ActiveStage : null;
        if (stage == null)
            return homePos;
        Bounds b = stage.GetWorldBounds();
        b.Expand(panMargin * 2f);
        float halfH = cinemachineCamera.Lens.OrthographicSize;
        float halfW = halfH * WideScreen.VisibleAspect; // 넓은 화면은 가운데 9:16만 보임 (LetterBoxer)
        return new Vector3(
            ClampAxis(desired.x, homePos.x, halfW, b.min.x, b.max.x),
            ClampAxis(desired.y, homePos.y, halfH, b.min.y, b.max.y),
            homePos.z);
    }

    // 한 축: 맵이 화면보다 작거나 같으면 = 처음 위치(맵이 화면 밖으로 나가 있으면 들어오게만), 크면 = 화면이 맵 밖으로 안 나가게
    public static float ClampAxis(float desired, float home, float viewHalf, float min, float max)
    {
        if (max - min <= viewHalf * 2f)
            return Mathf.Clamp(home, max - viewHalf, min + viewHalf);
        return Mathf.Clamp(desired, min + viewHalf, max - viewHalf);
    }
    #endregion

    private void Start()
    {
        perlin = cinemachineCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();
        perlin.AmplitudeGain = 0f;
        baseFrequencyGain = perlin.FrequencyGain;
        AlignRightEdge();
        homePos = cinemachineCamera.transform.position;
        homeSet = true;
        PanTo(homePos); // 넓은 맵이면 범위 안으로
    }

    // 카메라 위치는 가운데 고정, 화면 비율에 맞춰 OrthographicSize만 조절 → 카메라 오른쪽 끝을 endRightTr에 맞춤
    // (2026-12-07) 기준 화면(1242×2208)보다 넓은 화면(태블릿)은 세로 범위를 기준 화면만큼 유지(좌우가 더 보임) → 맵 위아래가 잘리지 않음
    public const float REF_ASPECT = 1242f / 2208f;
    public static float GetFitSize(float halfWidth, float aspect) => halfWidth / Mathf.Min(aspect, REF_ASPECT);

    public void AlignRightEdge()
    {
        if (endRightTr == null) return;

        float aspect = (float)Screen.width / Screen.height;
        float halfWidth = endRightTr.position.x - cinemachineCamera.transform.position.x;

        cinemachineCamera.Lens.OrthographicSize = GetFitSize(halfWidth, aspect);
    }

    // (2026-12-04) 흔들림: intensity에서 시작해 duration(실제 시간) 동안 0으로 줄어듦 (짧고 센 스킬용, HeroImpact)
    //   이미 흔들리는 중이면 남은 세기와 새 세기 중 큰 쪽. 실제 시간이라 히트스톱·배속과 무관하게 같은 길이
    public static bool shakeEnabled = true;
    float shakeIntensity, shakeDuration;
    float baseFrequencyGain = 1f;

    // frequencyGain = 흔들리는 동안 노이즈 주파수 배율 (노이즈 프로필이 4Hz라 짧은 흔들림엔 올려야 탁탁 흔들림), 끝나면 원래 값
    public void Shake(float intensity, float duration, float frequencyGain)
    {
        Shake(intensity, duration);
        if (perlin != null && shakeTimer > 0f && Mathf.Approximately(shakeIntensity, intensity))
            perlin.FrequencyGain = frequencyGain;
    }

    public void Shake(float intensity, float duration)
    {
        if (!shakeEnabled || perlin == null || duration <= 0f)
            return;
        float remain = shakeTimer > 0f && shakeDuration > 0f ? shakeIntensity * (shakeTimer / shakeDuration) : 0f;
        if (intensity < remain)
            return;
        shakeIntensity = intensity;
        shakeDuration = duration;
        shakeTimer = duration;
        perlin.AmplitudeGain = intensity;
    }

    private void Update()
    {
        // (2026-12-05) M 키 흔들림 테스트 삭제: 빌드에도 들어 있었고 에디터 테스트 키 M+N/C/L과 겹침
        if (shakeTimer > 0 && perlin != null)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float t = shakeDuration > 0f ? Mathf.Clamp01(shakeTimer / shakeDuration) : 0f;
            perlin.AmplitudeGain = shakeIntensity * t * t;
            if (shakeTimer <= 0)
            {
                perlin.AmplitudeGain = 0f;
                perlin.FrequencyGain = baseFrequencyGain;
            }
        }
    }
}
