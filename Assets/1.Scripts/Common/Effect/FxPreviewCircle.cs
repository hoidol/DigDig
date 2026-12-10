using UnityEngine;

// (2026-12-10) EffectMaker 확인용: 켜진 자리를 중심으로 원을 그리며 움직임 (움직이는 이펙트 = 화염술사 불길이 경로를 올라가는 모습 미리보기)
// 게임에서는 안 씀 (…_Preview 프리팹에만 붙음)
public class FxPreviewCircle : MonoBehaviour
{
    public float radius = 2f;
    [Tooltip("도/초 (음수 = 시계 방향)")] public float angularSpeed = -110f;

    Vector2 center;
    float angle;

    void OnEnable()
    {
        center = transform.position;
        angle = 0f;
        transform.position = center + new Vector2(radius, 0f);
    }

    void Update()
    {
        angle += angularSpeed * Time.deltaTime;
        float a = angle * Mathf.Deg2Rad;
        transform.position = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
    }
}
