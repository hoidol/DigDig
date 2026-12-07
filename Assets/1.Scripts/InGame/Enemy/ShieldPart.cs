using UnityEngine;

// (2026-12-07) 면역 쉴드 부품 하나 (ImmuneShieldView 하위 SpriteRenderer에 붙임): 회전·맥박·흰색 섞기. 값은 프리팹 인스펙터에서 수정
public class ShieldPart : MonoBehaviour
{
    [Range(0f, 1f)] public float whiteMix;   // 면역 색에 흰색을 얼마나 섞을지 (테두리를 밝게)
    public float spinSpeed;                  // 초당 각도 (+ 반시계)
    public float scalePulse;                 // 크기 맥박 폭 (0.05 = ±5%)
    public float alphaPulse;                 // 투명도 맥박 폭 (0~1)
    public float pulseSpeed = 4f;
    public float pulsePhase;

    Vector3 baseScale;

    public float AlphaPulse => alphaPulse <= 0f ? 1f : 1f - alphaPulse * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed + pulsePhase));

    void Awake() => baseScale = transform.localScale;

    void Update()
    {
        if (spinSpeed != 0f)
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        if (scalePulse != 0f)
            transform.localScale = baseScale * (1f + scalePulse * Mathf.Sin(Time.time * pulseSpeed + pulsePhase));
    }
}
