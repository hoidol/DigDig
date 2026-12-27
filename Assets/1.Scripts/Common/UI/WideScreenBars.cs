using UnityEngine;

// (2026-12-27 사용자) 넓은 화면 좌우의 검은 띠 (WideScreen). 프리팹 Resources/Init/WideScreenBars, 게임 시작 때 하나 만들어 계속 유지(StartSetting)
//   모든 UI보다 위에 그려 9:16 밖으로 나간 UI·이펙트를 가림. 색·그림은 프리팹의 Left·Right에서 직접 수정
public class WideScreenBars : MonoBehaviour
{
    public Canvas canvas;
    public RectTransform left;
    public RectTransform right;

    float lastBar = -1f;

    void Awake() => Apply();
    void Update() => Apply();

    void Apply()
    {
        float bar = WideScreen.Bar;
        if (bar == lastBar)
            return;
        lastBar = bar;
        if (canvas == null || left == null || right == null)
        {
            Debug.LogWarning("[WideScreenBars] 연결 없음 → 메뉴 Tools/UI/Apply Wide Screen 9:16");
            return;
        }
        canvas.enabled = bar > 0f;
        left.anchorMax = new Vector2(bar, 1f);
        right.anchorMin = new Vector2(1f - bar, 0f);
    }
}

