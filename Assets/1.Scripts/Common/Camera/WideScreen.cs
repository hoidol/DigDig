using UnityEngine;

// (2026-12-27 사용자) 넓은 화면(태블릿·폴드 등 9:16보다 넓은 화면)은 가운데 9:16만 쓰고 좌우는 검은 띠
//   카메라 = LetterBoxer / Overlay 캔버스 = WideScreenCanvas / 띠 그림 = Resources/Init/WideScreenBars 프리팹
//   세로로 더 긴 폰은 그대로 화면 전체 (띠 없음)
public static class WideScreen
{
    public const float ASPECT = CameraManager.REF_ASPECT;

    // 한쪽 띠의 폭 (화면 폭 대비 0~0.5), 넓지 않은 화면 = 0
    public static float Bar => GetBar(Screen.width, Screen.height);

    // 실제로 게임이 보이는 영역의 가로 / 세로
    public static float VisibleAspect => Mathf.Min((float)Screen.width / Mathf.Max(1, Screen.height), ASPECT);

    public static float GetBar(float width, float height)
    {
        if (width <= 0f || height <= 0f)
            return 0f;
        float bar = (1f - ASPECT * height / width) * 0.5f;
        return bar > 0.0005f ? bar : 0f; // 반올림 차이로 생기는 1픽셀 미만 띠는 무시
    }

    // 9:16 영역 안의 가로 위치(0~1) → 화면 전체에서의 위치(0~1), 그 반대
    public static float ToScreenX(float x, float bar) => bar + x * (1f - bar * 2f);
    public static float FromScreenX(float x, float bar) => (x - bar) / (1f - bar * 2f);
}

