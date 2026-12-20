using UnityEngine;

// (2026-12-08) 그림 이펙트 부품 하나 (SpriteRenderer에 붙임): 반복(회전·맥박) 또는 한 번 터짐(커지며 사라짐). 값은 프리팹 인스펙터에서 수정
// 레인저 매의 눈 이펙트 후보(3.Prefabs/Effect/RangerEye, RangerEyeEffectBuilder)가 씀
public class FxPart : MonoBehaviour
{
    [Header("반복")]
    public float spinSpeed;                  // 초당 각도 (+ 반시계)
    public float scalePulse;                 // 크기 맥박 폭 (0.05 = ±5%)
    [Range(0f, 1f)] public float alphaPulse; // 투명도 맥박 폭
    public float pulseSpeed = 4f;
    public float pulsePhase;

    [Header("한 번 터짐 (burstTime > 0)")]
    public float burstTime;                  // 커지며 사라지는 시간(초)
    public float delay;
    public float startScale = 0.2f;
    public float endScale = 1f;
    [Range(0f, 1f)] public float fadeFrom = 0.3f; // 이 비율부터 흐려짐
    [Tooltip("(2026-12-20) 터질 때 이 만큼 떨어진 자리에서 제자리로 날아옴 (점점 빨라짐, 예: (0, 1.4) = 위에서 떨어짐). moveTime 0 = 안 움직임")]
    public Vector3 moveFrom;
    public float moveTime;

    SpriteRenderer sr;
    FxEffect owner; // (2026-12-09) 위 FxEffect가 있으면 그 투명도(나타남·사라짐)를 곱함
    Vector3 baseScale, basePos;
    float baseAlpha, age;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale;
        basePos = transform.localPosition;
        baseAlpha = sr != null ? sr.color.a : 1f;
        owner = GetComponentInParent<FxEffect>(true);
    }

    void OnEnable()
    {
        age = 0f;
        if (burstTime > 0f)
            Apply(0f, 0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (spinSpeed != 0f)
            transform.Rotate(0f, 0f, spinSpeed * dt);
        if (burstTime > 0f)
        {
            float t = Mathf.Clamp01((age - delay) / burstTime);
            if (age < delay)
            {
                Apply(0f, 0f);
                return;
            }
            if (moveTime > 0f)
            {
                float m = Mathf.Clamp01((age - delay) / moveTime);
                transform.localPosition = basePos + moveFrom * (1f - m * m); // 점점 빨라지며 제자리로
            }
            float e = 1f - (1f - t) * (1f - t); // 빠르게 커졌다 느려짐
            float a = t < fadeFrom ? 1f : 1f - (t - fadeFrom) / Mathf.Max(0.001f, 1f - fadeFrom);
            Apply(Mathf.Lerp(startScale, endScale, e), a);
            return;
        }
        float wave = Mathf.Sin(Time.time * pulseSpeed + pulsePhase);
        if (scalePulse != 0f)
            transform.localScale = baseScale * (1f + scalePulse * wave);
        if (sr != null && (alphaPulse > 0f || owner != null))
            SetAlpha(baseAlpha * (1f - alphaPulse * (0.5f + 0.5f * wave)));
    }

    void Apply(float scale, float alpha)
    {
        transform.localScale = baseScale * scale;
        SetAlpha(baseAlpha * alpha);
    }

    void SetAlpha(float a)
    {
        if (sr == null)
            return;
        Color c = sr.color;
        c.a = owner != null ? a * owner.Alpha : a;
        sr.color = c;
    }
}
