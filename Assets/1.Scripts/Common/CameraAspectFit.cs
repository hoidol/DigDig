using UnityEngine;

// (2026-12-07 사용자) 직교 카메라 화면 비율 대응: 기준 화면(1242×2208 = 0.5625)에서 보이던 범위가 항상 다 보이게
// 세로로 더 긴 화면 = 가로 폭을 유지(세로 크기를 키움) / 더 넓은 화면(태블릿) = 세로 크기 유지(좌우가 더 보임)
// 기준 세로 크기 = baseSize (카메라에 붙일 때 지금 orthographicSize로 채움). Lobby 씬 Main Camera에 붙음
[RequireComponent(typeof(Camera))]
public class CameraAspectFit : MonoBehaviour
{
    [Tooltip("기준 화면에서의 직교 크기 (세로 절반)")] public float baseSize = 10f;
    [Tooltip("기준 화면 비율 (가로 / 세로)")] public float baseAspect = 1242f / 2208f;

    Camera cam;
    float lastAspect = -1f;

    void Reset()
    {
        var c = GetComponent<Camera>();
        if (c != null)
            baseSize = c.orthographicSize;
    }

    void Awake()
    {
        cam = GetComponent<Camera>();
        Apply();
    }

    void LateUpdate()
    {
        if (!Mathf.Approximately(cam.aspect, lastAspect))
            Apply();
    }

    public static float GetSize(float baseSize, float baseAspect, float aspect)
    {
        if (aspect <= 0f)
            return baseSize;
        return aspect < baseAspect ? baseSize * baseAspect / aspect : baseSize;
    }

    void Apply()
    {
        if (cam == null || !cam.orthographic)
            return;
        lastAspect = cam.aspect;
        cam.orthographicSize = GetSize(baseSize, baseAspect, cam.aspect);
    }
}
