using UnityEngine;

// (2026-12-27 사용자) 넓은 화면에서 Overlay 캔버스의 내용을 가운데 9:16 영역으로 모음 (WideScreen). 루트 캔버스에 붙임
//   Overlay 캔버스는 카메라 영역(LetterBoxer)을 따르지 않으므로, 캔버스 바로 아래 자식들의 가로 앵커를 9:16 영역 기준으로 옮김
//   (가운데 기준 요소는 그대로, 좌우 끝·꽉 채운 요소만 띠 안쪽으로). 넓지 않은 화면은 아무 변화 없음
//   SafeAreaAdjuster(Anchors)는 앵커를 스스로 정하므로 건너뜀 (거기서 띠를 같이 계산)
//   실행 중 캔버스 바로 아래에 새로 만든 자식은 옮기지 않음 → 좌우 끝 기준 UI는 기존 Panel 아래에 만들 것
//   붙이기 = 메뉴 Tools/UI/Apply Wide Screen 9:16
[DefaultExecutionOrder(-800)]
[RequireComponent(typeof(Canvas))]
public class WideScreenCanvas : MonoBehaviour
{
    RectTransform[] children;
    float appliedBar;

    void Awake()
    {
        children = new RectTransform[transform.childCount];
        for (int i = 0; i < children.Length; i++)
        {
            var rt = transform.GetChild(i) as RectTransform;
            if (rt != null && rt.TryGetComponent(out SafeAreaAdjuster safe) && safe.mode == SafeAreaAdjuster.Mode.Anchors)
                rt = null;
            children[i] = rt;
        }
        Apply();
    }

    void Update() => Apply();

    void Apply()
    {
        float bar = WideScreen.Bar;
        if (bar == appliedBar)
            return;
        foreach (RectTransform rt in children)
        {
            if (rt == null || rt.parent != transform)
                continue;
            Vector2 min = rt.anchorMin, max = rt.anchorMax;
            min.x = Convert(min.x, bar);
            max.x = Convert(max.x, bar);
            rt.anchorMin = min;
            rt.anchorMax = max;
        }
        appliedBar = bar;
    }

    // 이전 띠 기준 앵커 → 원래 앵커 → 새 띠 기준 앵커
    float Convert(float x, float bar) => WideScreen.ToScreenX(WideScreen.FromScreenX(x, appliedBar), bar);
}

