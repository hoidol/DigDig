using UnityEngine;

// (2026-12-07 사용자) 노치·홈 바 대응
// mode Anchors(기본) = 이 RectTransform의 앵커를 화면 안전 영역(Screen.safeArea)으로 맞춤
//   부모가 화면 전체(캔버스 루트 또는 꽉 채운 Panel)여야 함. 안의 UI는 이 영역 기준으로 배치됨
//   배경 그림은 이 오브젝트에 두지 말 것(노치 쪽이 비어 보임) → 배경은 부모에, UI는 이 아래에
// mode Shift = 앵커는 그대로 두고 가려지는 만큼만 밀어냄 (아래에 붙은 줄 = 위로, 위에 붙은 줄 = 아래로, 위아래로 늘어난 것 = 줄임)
//   화면 아래·위 가장자리에 붙은 줄 하나만 피하게 할 때 (배경 그림이 있어도 됨)
// 노치가 없는 화면(에디터 기본 Game 창 등)은 아무 변화 없음. 에디터에선 Device Simulator로 확인
// (2026-12-18) avoidTopBanner(기본 켜짐) = 화면 위 배너 광고(로비만, BannerAdSpace)가 보이면 그 높이만큼 위쪽도 더 피함
// (2026-12-27) 캔버스에 WideScreenCanvas가 있으면 좌우 = 가운데 9:16 영역 기준 (넓은 화면에서 검은 띠 안쪽에 있는 노치는 이미 피한 것)
[RequireComponent(typeof(RectTransform))]
public class SafeAreaAdjuster : MonoBehaviour
{
    public enum Mode { Anchors, Shift }
    public Mode mode = Mode.Anchors;
    [Tooltip("위쪽(노치) 피하기")] public bool applyTop = true;
    [Tooltip("아래쪽(홈 바) 피하기")] public bool applyBottom = true;
    [Tooltip("왼쪽 피하기 (가로 화면용)")] public bool applyLeft = true;
    [Tooltip("오른쪽 피하기 (가로 화면용)")] public bool applyRight = true;
    [Tooltip("위쪽 배너 광고(로비)가 보이면 그 높이만큼 더 내려감 (applyTop이 켜져 있을 때)")] public bool avoidTopBanner = true;

    RectTransform rectTransform;
    Rect lastSafeArea;
    Vector2Int lastScreen;
    Vector2 lastCanvasSize;
    float lastBannerPixels;
    bool origSaved;
    Vector2 origOffsetMin, origOffsetMax;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        ApplySafeArea();
    }

    void OnEnable()
    {
        if (rectTransform != null)
            ApplySafeArea();
    }

    void Update()
    {
        if (Screen.safeArea != lastSafeArea || Screen.width != lastScreen.x || Screen.height != lastScreen.y
            || (avoidTopBanner && BannerAdSpace.TopPixels != lastBannerPixels)
            || (mode == Mode.Shift && CanvasSize() != lastCanvasSize))
            ApplySafeArea();
    }

    Vector2 CanvasSize()
    {
        Canvas c = GetComponentInParent<Canvas>();
        if (c == null)
            return Vector2.zero;
        return ((RectTransform)c.rootCanvas.transform).rect.size;
    }

    void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        lastScreen = new Vector2Int(Screen.width, Screen.height);
        lastBannerPixels = BannerAdSpace.TopPixels;
        if (Screen.width <= 0 || Screen.height <= 0)
            return;

        Rect safe = Screen.safeArea;
        // 넓은 화면: 캔버스 내용이 가운데 9:16에 모여 있으면 그 영역 기준으로
        Canvas canvas = GetComponentInParent<Canvas>(true);
        bool inWideCanvas = canvas != null && canvas.rootCanvas.GetComponent<WideScreenCanvas>() != null;
        float bar = inWideCanvas ? WideScreen.Bar : 0f;
        float view = 1f - bar * 2f;
        float left = applyLeft ? Mathf.Max(0f, safe.xMin / Screen.width - bar) / view : 0f;
        float bottom = applyBottom ? safe.yMin / Screen.height : 0f;
        float right = applyRight ? Mathf.Max(0f, 1f - safe.xMax / Screen.width - bar) / view : 0f;
        float top = applyTop ? 1f - safe.yMax / Screen.height : 0f;
        if (applyTop && avoidTopBanner)
            top = Mathf.Min(top + lastBannerPixels / Screen.height, 0.5f); // 배너는 안전 영역 바로 아래에 붙음

        if (mode == Mode.Anchors)
        {
            float minX = left, maxX = 1f - right;
            if (inWideCanvas && rectTransform.parent == canvas.rootCanvas.transform) // 부모가 화면 전체(캔버스)면 띠만큼 안으로
            {
                minX = WideScreen.ToScreenX(minX, bar);
                maxX = WideScreen.ToScreenX(maxX, bar);
            }
            rectTransform.anchorMin = new Vector2(minX, bottom);
            rectTransform.anchorMax = new Vector2(maxX, 1f - top);
            rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
            return;
        }

        // Shift: 캔버스 단위로 바꿔 원래 자리에서 밀어냄
        Vector2 size = CanvasSize();
        lastCanvasSize = size;
        size.x *= view;
        if (size.x <= 0f || size.y <= 0f)
            return;
        if (!origSaved)
        {
            origSaved = true;
            origOffsetMin = rectTransform.offsetMin;
            origOffsetMax = rectTransform.offsetMax;
        }
        Vector2 aMin = rectTransform.anchorMin, aMax = rectTransform.anchorMax;
        Vector2 dMin = Vector2.zero, dMax = Vector2.zero;
        ShiftAxis(aMin.x, aMax.x, left * size.x, right * size.x, ref dMin.x, ref dMax.x);
        ShiftAxis(aMin.y, aMax.y, bottom * size.y, top * size.y, ref dMin.y, ref dMax.y);
        rectTransform.offsetMin = origOffsetMin + dMin;
        rectTransform.offsetMax = origOffsetMax + dMax;
    }

    // 한 축: 낮은 쪽 가장자리(아래·왼쪽)에 붙었으면 +low, 높은 쪽(위·오른쪽)에 붙었으면 -high, 늘어난 것은 양 끝을 줄임, 가운데는 그대로
    static void ShiftAxis(float aMin, float aMax, float low, float high, ref float dMin, ref float dMax)
    {
        if (Mathf.Approximately(aMin, aMax))
        {
            float d = aMin < 0.5f ? low : aMin > 0.5f ? -high : 0f;
            dMin = dMax = d;
            return;
        }
        if (aMin <= 0.001f) dMin = low;
        if (aMax >= 0.999f) dMax = -high;
    }
}
