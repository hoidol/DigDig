using UnityEngine;

// (2026-12-09 사용자) 파동 스플래시용: 켜질 때(다음 LateUpdate, 위치가 정해진 뒤) 화면 일그러짐 쇼크웨이브 1번 (ShockWave.Play, 풀링·사각형 하나라 가벼움)
// 반경 = radius × 이펙트 크기, 강도 = strength (0이면 일그러짐 없음, 그림 고리만), 두께 = width, 밝기 = brightness
// 한 프리팹에 여러 개 붙이면(delay 다르게) 여러 겹 파동
public class FxShockWave : MonoBehaviour
{
    public float radius = 1f;
    [Range(0f, 0.12f)] public float strength = 0.035f;
    public float duration = 0.45f;
    public float delay;
    public Color tint = Color.white;
    [Range(0.05f, 0.6f)] public float width = 0.18f;   // 고리 두께
    [Range(0f, 1f)] public float brightness = 0.18f;   // 고리 밝기

    float wait = -1f;

    void OnEnable() => wait = delay;

    void LateUpdate()
    {
        if (wait < 0f)
            return;
        wait -= Time.unscaledDeltaTime;
        if (wait > 0f)
            return;
        wait = -1f;
        if (strength > 0f)
            ShockWave.Play(transform.position, radius * Mathf.Abs(transform.lossyScale.x), strength, duration, tint, width, brightness);
    }
}
