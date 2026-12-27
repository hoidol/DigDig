using UnityEngine;

// (2026-12-27 사용자) 9:16보다 넓은 화면에서 카메라가 가운데 9:16만 그리게 함 (WideScreen). 세로로 더 긴 폰은 화면 전체
//   화면 크기가 바뀌면(폴드 펼치기 등) 다시 맞춤. 카메라 밖 좌우는 WideScreenBars가 검게 덮음
[DefaultExecutionOrder(-900)]
[RequireComponent(typeof(Camera))]
public class LetterBoxer : MonoBehaviour
{
    Camera cam;
    float lastBar = -1f;

    void Awake()
    {
        cam = GetComponent<Camera>();
        Apply();
    }

    void Update() => Apply();

    void Apply()
    {
        float bar = WideScreen.Bar;
        if (bar == lastBar)
            return;
        lastBar = bar;
        cam.rect = new Rect(bar, 0f, 1f - bar * 2f, 1f);
    }
}

