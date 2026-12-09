using UnityEngine;

// (2026-12-09) 그림 하나가 타원 궤도를 돎 (스턴 별처럼 머리 위를 빙빙). 앞(아래쪽)에 올수록 크고 진하게
// 공용 스턴 이펙트 후보(CommonFxBuilder)가 씀. 값은 프리팹 인스펙터에서 수정
public class FxOrbit : MonoBehaviour
{
    public float radiusX = 0.35f;
    public float radiusY = 0.12f;
    public float speed = 220f;              // 초당 각도
    public float phase;                     // 시작 각도
    [Range(0f, 1f)] public float depth = 0.35f; // 뒤로 갈 때 작아지는 정도
    public float selfSpin;                  // 그림 자체 회전 (초당 각도)

    SpriteRenderer sr;
    Vector3 baseScale;
    float baseAlpha;
    int baseOrder;
    float age;
    FxEffect owner;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale;
        if (sr != null)
        {
            baseAlpha = sr.color.a;
            baseOrder = sr.sortingOrder;
        }
        owner = GetComponentInParent<FxEffect>(true);
    }

    void OnEnable() => age = 0f;

    void Update()
    {
        age += Time.deltaTime;
        float ang = (phase + age * speed) * Mathf.Deg2Rad;
        float s = Mathf.Sin(ang);
        transform.localPosition = new Vector3(Mathf.Cos(ang) * radiusX, s * radiusY, 0f);
        float front = 0.5f - 0.5f * s; // 아래쪽(앞) = 1
        transform.localScale = baseScale * (1f - depth + depth * front);
        if (selfSpin != 0f)
            transform.Rotate(0f, 0f, selfSpin * Time.deltaTime);
        if (sr != null)
        {
            Color c = sr.color;
            c.a = baseAlpha * (0.5f + 0.5f * front) * (owner != null ? owner.Alpha : 1f);
            sr.color = c;
            sr.sortingOrder = baseOrder + (front > 0.5f ? 2 : 0);
        }
    }
}
