using UnityEngine;

// (2026-12-07 사용자) 노치·홈 바 대응: 이 RectTransform의 앵커를 화면 안전 영역(Screen.safeArea)으로 맞춤
// 부모가 화면 전체(캔버스 루트 또는 꽉 채운 Panel)여야 함. 안의 UI는 이 영역 기준으로 배치됨
// 배경 그림은 이 오브젝트에 두지 말 것(노치 쪽이 비어 보임) → 배경은 부모에, UI는 이 아래에
// 노치가 없는 화면(에디터 기본 Game 창 등)은 앵커 0~1 그대로 = 아무 변화 없음. 에디터에선 Device Simulator로 확인
[RequireComponent(typeof(RectTransform))]
public class SafeAreaAdjuster : MonoBehaviour
{
    [Tooltip("위쪽(노치) 피하기")] public bool applyTop = true;
    [Tooltip("아래쪽(홈 바) 피하기")] public bool applyBottom = true;
    [Tooltip("왼쪽 피하기 (가로 화면용)")] public bool applyLeft = true;
    [Tooltip("오른쪽 피하기 (가로 화면용)")] public bool applyRight = true;

    RectTransform rectTransform;
    Rect lastSafeArea;
    Vector2Int lastScreen;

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
        if (Screen.safeArea != lastSafeArea || Screen.width != lastScreen.x || Screen.height != lastScreen.y)
            ApplySafeArea();
    }

    void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        lastScreen = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0)
            return;

        Rect safe = Screen.safeArea;
        Vector2 min = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        Vector2 max = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        if (!applyLeft) min.x = 0f;
        if (!applyBottom) min.y = 0f;
        if (!applyRight) max.x = 1f;
        if (!applyTop) max.y = 1f;

        rectTransform.anchorMin = min;
        rectTransform.anchorMax = max;
        rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
    }
}
