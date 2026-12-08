using UnityEngine;

// (2026-12-08 사용자) 속박 넝쿨 그림 (SpriteRenderer에 붙임): 켜질 때 아래에서 솟아오름(세로 0 → 1, 살짝 튀었다 멈춤) → 이후 살랑살랑 흔들림 + 가끔 조임(눌렸다 폄)
// 피봇이 그림 아래(뿌리)에 있어야 자연스럽게 자람. 값은 프리팹 인스펙터에서 수정 (토리 속박 이펙트 후보 3.Prefabs/Effect/Root)
public class VineGrow : MonoBehaviour
{
    [Tooltip("솟아오르는 시간(초)")] public float growTime = 0.22f;
    [Tooltip("솟을 때 살짝 넘쳤다 돌아오는 정도")] public float overshoot = 0.12f;
    [Tooltip("시작 지연(초) — 여러 가닥이 차례로 솟게")] public float delay;
    [Tooltip("흔들림 각도(±도)")] public float swayAngle = 4f;
    [Tooltip("흔들림 속도")] public float swaySpeed = 2.5f;
    [Tooltip("조임 간격(초, 0 = 없음) — 가로로 살짝 좁아졌다 돌아옴")] public float squeezeInterval;
    [Tooltip("조임 정도 (0.08 = 8% 좁아짐)")] public float squeezeAmount = 0.08f;
    public float phase;

    Vector3 baseScale;
    Quaternion baseRot;
    float age;
    bool ready;

    void Awake()
    {
        baseScale = transform.localScale;
        baseRot = transform.localRotation;
        ready = true;
    }

    void OnEnable()
    {
        age = 0f;
        if (ready)
            Apply();
    }

    void Update()
    {
        age += Time.deltaTime;
        Apply();
    }

    void Apply()
    {
        float t = Mathf.Clamp01((age - delay) / Mathf.Max(0.01f, growTime));
        // 빠르게 솟고 살짝 넘쳤다 제자리 (ease out back 비슷)
        float grow = t >= 1f ? 1f : 1f + (overshoot + 1f) * Mathf.Pow(t - 1f, 3) + overshoot * Mathf.Pow(t - 1f, 2);
        float sx = 1f;
        if (squeezeInterval > 0f && t >= 1f)
        {
            float u = Mathf.Repeat(age - delay - growTime, squeezeInterval) / Mathf.Min(0.25f, squeezeInterval);
            if (u < 1f)
                sx = 1f - squeezeAmount * Mathf.Sin(u * Mathf.PI);
        }
        transform.localScale = new Vector3(baseScale.x * sx, baseScale.y * Mathf.Max(0f, grow), baseScale.z);
        float sway = t >= 1f ? Mathf.Sin((age - delay) * swaySpeed + phase) * swayAngle : 0f;
        transform.localRotation = baseRot * Quaternion.Euler(0f, 0f, sway);
    }
}
