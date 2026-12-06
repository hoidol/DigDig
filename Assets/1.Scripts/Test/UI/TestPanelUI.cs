using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-06) 테스트 패널 공용 UI 부품 (InGame MobileTestPanel · 로비 LobbyTestPanel)
// 테스트 도구라 씬에 두지 않고 실행 중 코드로 UI 생성 (UI 작성 규칙 예외)
public abstract class TestPanelUI : MonoBehaviour
{
    protected TMP_FontAsset font;
    protected GameObject panel;

    protected abstract void RefreshTexts();

    protected void FindFont()
    {
        TMP_Text any = FindFirstObjectByType<TMP_Text>(FindObjectsInactive.Include);
        font = any != null ? any.font : TMP_Settings.defaultFontAsset;
    }

    protected void Title(RectTransform parent, string text)
    {
        TMP_Text t = Label(parent, text);
        t.color = new Color(1f, 0.85f, 0.3f);
        t.alignment = TextAlignmentOptions.MidlineLeft;
    }

    protected void Row(RectTransform parent, Action<RectTransform> fill, float height = 90f)
    {
        var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        var h = go.GetComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        fill(rt);
    }

    protected TMP_Text Label(RectTransform parent, string text)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = 60f;
        go.GetComponent<LayoutElement>().flexibleWidth = 3f;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = 36;
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = 36;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.richText = true;
        t.text = text;
        return t;
    }

    // 입력칸 이름 (너비 고정 → 입력칸들이 같은 줄에 맞춰짐)
    protected void FieldName(RectTransform parent, string text)
    {
        TMP_Text t = Label(parent, text);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.fontSizeMax = 30;
        var le = t.GetComponent<LayoutElement>();
        le.preferredWidth = 400f;
        le.flexibleWidth = 0f;
    }

    protected TMP_InputField Input(RectTransform parent, TMP_InputField.ContentType type)
    {
        var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(TMP_InputField), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.95f);
        go.GetComponent<LayoutElement>().flexibleWidth = 3f;
        var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        var art = (RectTransform)area.transform;
        art.SetParent(go.transform, false);
        art.anchorMin = Vector2.zero;
        art.anchorMax = Vector2.one;
        art.offsetMin = new Vector2(12f, 6f);
        art.offsetMax = new Vector2(-12f, -6f);
        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(art, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var text = textGo.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = 34;
        text.color = Color.black;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        var input = go.GetComponent<TMP_InputField>();
        input.textViewport = art;
        input.textComponent = text;
        input.contentType = type;
        input.fontAsset = font;
        input.pointSize = 34;
        return input;
    }

    protected void Arrow(RectTransform parent, string text, Action onClick)
    {
        Button b = NewButton(parent, text, new Color(0.3f, 0.3f, 0.35f, 1f), onClick, out _);
        var le = b.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 100f;
        le.flexibleWidth = 0f;
    }

    protected void Btn(RectTransform parent, string text, Action onClick, out TMP_Text label)
    {
        Button b = NewButton(parent, text, new Color(0.25f, 0.45f, 0.75f, 1f), onClick, out label);
        b.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
    }

    protected Button NewButton(RectTransform parent, string text, Color color, Action onClick, out TMP_Text label)
    {
        var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        var b = go.GetComponent<Button>();
        b.onClick.AddListener(() =>
        {
            try { onClick?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); ToastCanvas.Toast(e.Message); }
            if (panel != null && panel.activeSelf) RefreshTexts();
        });
        label = Label((RectTransform)go.transform, text);
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(6f, 4f);
        lrt.offsetMax = new Vector2(-6f, -4f);
        UnityEngine.Object.Destroy(label.GetComponent<LayoutElement>());
        return b;
    }
}
