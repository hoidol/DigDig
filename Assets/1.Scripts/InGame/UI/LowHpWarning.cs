using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 위기 연출: 슬라임 체력이 threshold(30%) 이하이면 화면 가장자리가 붉게 두근거림 + 심장 소리 루프(SFXType.LowHpHeartbeat)
// 씬 오브젝트 = InGame 씬 루트 LowHpWarningCanvas (메뉴 Tools/InGame/Add LowHpWarning To Scene), 색·세기·박자는 씬 인스펙터에서 수정
// 정렬 -3 = 필드 위, 화면 번쩍임(-2)·다른 UI 아래. 터치 안 막음. 게임 중(isPlaying)이고 살아 있을 때만 (결과 화면·쓰러진 뒤엔 꺼짐)
// 체력이 낮을수록 더 진하고 빠르게 (threshold → 0 사이를 0 → 1로 보고 세기·박자를 섞음). 박자는 실제 시간 (배속과 상관없이)
// (2026-12-16 사용자) 에디터 미리보기: 인스펙터 preview 체크 → 체력과 상관없이 previewDanger 세기로 보임
//   플레이 전(에디터) = 화면만 (Game/Scene 뷰), 플레이 중 = 화면 + 심장 소리. 끄면 원래대로 (체크한 채 씬 저장해도 게임엔 영향 없음: 빌드엔 미리보기 없음)
[ExecuteAlways]
public class LowHpWarning : MonoBehaviour
{
    [Header("에디터 미리보기")]
    [Tooltip("켜면 체력과 상관없이 위기 연출을 보여줌 (에디터 전용)")]
    public bool preview;
    [Tooltip("미리보기 위험 정도: 0 = 막 30%가 됨, 1 = 체력 거의 0")]
    [Range(0f, 1f)] public float previewDanger = 0.5f;

    [Tooltip("가장자리 비네트 그림 (2.Sprites/UI/Vignette_LowHp, 흰색 → color로 칠함)")]
    public Image vignetteImage;
    [Tooltip("이 비율(현재 체력 / 최대 체력) 이하면 켜짐")]
    [Range(0f, 1f)] public float threshold = 0.3f;
    public Color color = new Color(0.85f, 0.05f, 0.05f, 1f);

    [Header("세기 (투명도) — 체력이 threshold일 때 → 거의 0일 때")]
    [Range(0f, 1f)] public float minAlphaHigh = 0.15f;
    [Range(0f, 1f)] public float maxAlphaHigh = 0.45f;
    [Range(0f, 1f)] public float minAlphaLow = 0.3f;
    [Range(0f, 1f)] public float maxAlphaLow = 0.75f;

    [Header("박자 (분당 박동 수) — 체력이 threshold일 때 → 거의 0일 때")]
    // (2026-12-15 사용자) 너무 정신없음 → 느리게 (70→120 ⇒ 45→70, 켜고 끄기 0.4 ⇒ 0.8초, 박동 모양도 넓고 부드럽게)
    public float bpmHigh = 45f;
    public float bpmLow = 70f;
    [Tooltip("켜지고 꺼질 때 서서히 나타나는/사라지는 시간(초)")]
    public float fadeTime = 0.8f;

    float weight;   // 0 = 안 보임, 1 = 완전히 켜짐 (켜고 끌 때 서서히)
    float phase;    // 박동 위치 (0~1 반복)
    bool soundOn;
    double lastTime = -1; // 실제 시간 (에디터 미리보기는 Time.unscaledDeltaTime이 불규칙)

    bool Previewing => Application.isEditor && preview;

    void Awake()
    {
        if (!Application.isPlaying)
            return;
        if (vignetteImage != null)
        {
            vignetteImage.raycastTarget = false;
            SetAlpha(0f);
        }
        else
            Debug.LogWarning("[LowHpWarning] vignetteImage 없음 → Tools/InGame/Add LowHpWarning To Scene");
    }

    void OnDisable()
    {
        if (Application.isPlaying)
            SetSound(false);
        weight = 0f;
        SetAlpha(0f);
    }

    void Update()
    {
        if (vignetteImage == null)
            return;
        if (!Application.isPlaying && !preview && weight <= 0f)
        {
            lastTime = -1;
            return; // 에디터에서 미리보기 안 할 땐 건드리지 않음
        }

        double now = Time.realtimeSinceStartupAsDouble;
        float dt = lastTime < 0 ? 0f : Mathf.Min((float)(now - lastTime), 0.1f);
        lastTime = now;

        float danger = Previewing ? previewDanger : Application.isPlaying ? GetDanger() : -1f; // -1 = 꺼짐, 0~1 = 위험 정도
        bool active = danger >= 0f;
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, fadeTime > 0f ? dt / fadeTime : 1f);
        if (Application.isPlaying)
            SetSound(active);
#if UNITY_EDITOR
        if (!Application.isPlaying) // 에디터에서도 계속 움직이게
        {
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            UnityEditor.SceneView.RepaintAll();
        }
#endif

        if (weight <= 0f)
        {
            SetAlpha(0f);
            phase = 0f;
            return;
        }

        float d = Mathf.Clamp01(danger);
        float bpm = Mathf.Lerp(bpmHigh, bpmLow, d);
        phase = (phase + dt * bpm / 60f) % 1f;
        float minA = Mathf.Lerp(minAlphaHigh, minAlphaLow, d);
        float maxA = Mathf.Lerp(maxAlphaHigh, maxAlphaLow, d);
        SetAlpha(Mathf.Lerp(minA, maxA, Beat(phase)) * weight);
    }

    // 체력 비율이 threshold 이하면 0(막 들어옴) ~ 1(거의 0), 아니면 -1
    float GetDanger()
    {
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        if (gm == null || !gm.isPlaying || slime == null || slime.health == null || slime.statMgr == null)
            return -1f;
        float max = slime.statMgr.MaxHp;
        float cur = slime.CurHp;
        if (max <= 0f || cur <= 0f)
            return -1f;
        float ratio = cur / max;
        if (ratio > threshold)
            return -1f;
        return threshold > 0f ? 1f - ratio / threshold : 1f;
    }

    // 심장 박동 모양 "쿵-쿵 ... " (두 번 뛰고 쉼), 0~1
    static float Beat(float p)
    {
        float a = Pulse(p, 0.0f, 0.22f);
        float b = Pulse(p, 0.24f, 0.26f) * 0.7f;
        return Mathf.Max(a, b);
    }

    static float Pulse(float p, float start, float width)
    {
        float t = (p - start) / width;
        if (t < 0f || t > 1f)
            return 0f;
        return Mathf.Sin(t * Mathf.PI);
    }

    void SetAlpha(float a)
    {
        if (vignetteImage == null)
            return;
        Color c = color;
        c.a = a;
        vignetteImage.color = c;
    }

    void SetSound(bool on)
    {
        if (soundOn == on)
            return;
        soundOn = on;
        SoundManager.SetLoop(SFXType.LowHpHeartbeat, this, on);
    }
}
