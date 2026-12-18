using System;

// (2026-12-18) 화면 위 배너 광고가 차지하는 높이 (픽셀). 배너가 없으면 0
// SafeAreaAdjuster(avoidTopBanner)가 이 높이만큼 위쪽을 더 비워 UI가 배너 아래로 내려감
public static class BannerAdSpace
{
    public static float TopPixels { get; private set; }
    public static event Action OnChanged;

    public static void SetTopPixels(float pixels)
    {
        if (pixels < 0f)
            pixels = 0f;
        if (Math.Abs(pixels - TopPixels) < 0.5f)
            return;
        TopPixels = pixels;
        OnChanged?.Invoke();
    }
}
