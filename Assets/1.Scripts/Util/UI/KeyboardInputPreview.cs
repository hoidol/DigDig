using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// (2026-12-11 사용자) 입력칸(TMP_InputField)을 누르면 기기 자판 바로 위에 지금 입력 중인 글씨를 띠로 보여 줌
//   입력칸이 자판보다 아래 있으면 가려져서 안 보이기 때문 (닉네임·방 코드·클리어 팁 등 모든 입력칸 공통)
//   안드로이드 GameActivity에서는 Unity 기본 "자판 위 입력창"(shouldHideMobileInput=false)이 안 나와서 직접 만듦
//   → 기기 기본 입력창은 끄고(같은 글씨가 두 번 보이지 않게) 이 띠만 씀
// (2026-12-19 사용자) 안드로이드는 키보드 툴바에 띠가 가려져서 진입점을 Activity로 바꾸고 기기 기본 입력창(자판 위)을 씀
//   → 이 띠는 iOS에서만 씀, 안드로이드는 shouldHideMobileInput=false로 둠
// 씬: 각 씬의 KeyboardInputPreview 캔버스 (메뉴 Tools/UI/Add Keyboard Input Preview To Scenes, 모양은 씬/프리팹에서 수정)
public class KeyboardInputPreview : MonoBehaviour
{
    public RectTransform bar;      // 자판 위에 붙는 띠 (아래 기준). 켜고 끔
    public TMP_Text previewText;   // 입력 중인 글씨
    public Canvas canvas;
    [Tooltip("자판 높이를 못 얻는 기기에서 쓸 높이 (화면 높이 비율)")]
    [Range(0f, 0.8f)] public float fallbackKeyboardRatio = 0.4f;
    [Tooltip("에디터에서도 보이게 (자판이 없어 띠가 fallback 높이에 뜸)")]
    public bool showInEditor;
    public Color placeholderColor = new Color(1f, 1f, 1f, 0.45f);
    public Color textColor = Color.white;

    TMP_InputField current;

    void Awake()
    {
        if (bar != null)
            bar.gameObject.SetActive(false);
        else
            Debug.LogWarning("[KeyboardInputPreview] bar 연결 없음 — 메뉴 Tools/UI/Add Keyboard Input Preview To Scenes");
    }

    void LateUpdate()
    {
        if (bar == null || previewText == null)
            return;
        TMP_InputField input = FocusedInput();
        if (Application.platform == RuntimePlatform.Android)
        {
            // 안드로이드 = 기기 기본 입력창 (진입점 Activity 필요)
            if (input != null && input.shouldHideMobileInput)
                input.shouldHideMobileInput = false;
            if (bar.gameObject.activeSelf)
                bar.gameObject.SetActive(false);
            current = null;
            return;
        }
        bool show = input != null && (Application.isMobilePlatform || (Application.isEditor && showInEditor));
        if (bar.gameObject.activeSelf != show)
            bar.gameObject.SetActive(show);
        if (!show)
        {
            current = null;
            return;
        }
        if (current != input)
        {
            current = input;
            input.shouldHideMobileInput = true; // 기기 기본 입력창은 끄고 이 띠만
        }
        UpdateText(input);
        UpdatePosition();
    }

    static TMP_InputField FocusedInput()
    {
        EventSystem es = EventSystem.current;
        GameObject selected = es != null ? es.currentSelectedGameObject : null;
        if (selected == null || !selected.TryGetComponent(out TMP_InputField input))
            return null;
        return input.isFocused && input.interactable ? input : null;
    }

    void UpdateText(TMP_InputField input)
    {
        string text = input.text;
        if (string.IsNullOrEmpty(text))
        {
            previewText.text = input.placeholder is TMP_Text ph ? ph.text : "";
            previewText.color = placeholderColor;
            return;
        }
        if (input.contentType == TMP_InputField.ContentType.Password || input.contentType == TMP_InputField.ContentType.Pin)
            text = new string(input.asteriskChar, text.Length);
        bool caret = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
        previewText.text = text + (caret ? "<alpha=#FF>|" : "<alpha=#00>|");
        previewText.color = textColor;
    }

    // 띠 아래 = 자판 위 (자판 높이: 화면 px → 캔버스 단위)
    void UpdatePosition()
    {
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float kb = TouchScreenKeyboard.visible ? TouchScreenKeyboard.area.height : 0f;
        if (kb <= 1f)
            kb = Screen.height * fallbackKeyboardRatio;
        bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, kb / Mathf.Max(0.01f, scale));
    }
}
