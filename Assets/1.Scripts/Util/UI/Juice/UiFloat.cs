using UnityEngine;

// (2026-12-19) 아이콘·그림이 위아래로 둥실둥실(살짝 기울기도). 레이아웃 안에 있어도 위치를 덮어쓰지 않고 더하기만 함.
// 실제 시간 기준. 붙이기 = 인스펙터에서 직접 또는 메뉴 Tools/UI/Juice/Apply To Open Scene.
[DisallowMultipleComponent]
public class UiFloat : MonoBehaviour
{
    [Tooltip("위아래 움직임 크기(px)")]
    public float height = 8f;
    [Tooltip("좌우 기울기(도), 0 = 안 기울임")]
    public float tilt = 0f;
    public float period = 2.4f;
    [Tooltip("여러 개가 같이 움직이지 않게 시작 시점 어긋남(0~1)")]
    [Range(0f, 1f)] public float phase;

    Vector3 lastOffset;
    float lastTilt;

    void LateUpdate()
    {
        float t = Time.unscaledTime / Mathf.Max(0.1f, period) + phase;
        float s = Mathf.Sin(t * Mathf.PI * 2f);
        Vector3 offset = new Vector3(0f, s * height, 0f);
        transform.localPosition += offset - lastOffset;
        lastOffset = offset;
        if (tilt != 0f || lastTilt != 0f)
        {
            float rot = Mathf.Sin((t + 0.25f) * Mathf.PI * 2f) * tilt;
            transform.localRotation *= Quaternion.Euler(0f, 0f, rot - lastTilt);
            lastTilt = rot;
        }
    }

    void OnDisable()
    {
        transform.localPosition -= lastOffset;
        lastOffset = Vector3.zero;
        if (lastTilt != 0f)
            transform.localRotation *= Quaternion.Euler(0f, 0f, -lastTilt);
        lastTilt = 0f;
    }
}
