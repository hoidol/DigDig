using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-27 사용자) 로비 닉네임 변경 창(NicknameChangeCanvas) 모양 후보 3종 — Layer Lab 부품 조립
//   1_Ribbon  : 초록 리본 팝업 — 지금 닉네임 띠 ↓ 입력 칸 / [취소] [변경]
//   2_NameTag : 슬라임 카드 — 슬라임 아래 이름표가 입력하는 대로 바뀜(previewText) / 넓은 [변경] / 오른쪽 위 X
//   3_Compare : 지금 이름 카드 → 새 이름 카드(입력하는 대로) / 입력 칸 / [취소] [변경]
// 상자는 화면 가운데보다 위 (자판에 덜 가림). 구조 = NicknameChangePanel/Box (UiJuiceBuilder 경로와 같음)
// 비교·적용 = Tools/UI/UI Picker (Lobby 씬을 열고)
public static class NicknameChangeCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/NicknameChangeCanvas";
    const string SLIME = "Assets/2.Sprites/Title/Slime_Title.png";
    const string EMPTY_NAME = "?";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "로비 닉네임 변경 창 (NicknameChangeCanvas)",
        componentType = typeof(NicknameChangeCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("NicknameChange_1_Ribbon", "1. 초록 리본 팝업"),
            ("NicknameChange_2_NameTag", "2. 슬라임 이름표 (입력하는 대로 바뀜)"),
            ("NicknameChange_3_Compare", "3. 지금 → 새 이름 비교"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color GREEN = Hex("6BE07E");
    static readonly Color DARK = Hex("141716");
    static readonly Color SUB = Hex("B8B0A8");

    [MenuItem("Tools/UI/NicknameChangeCanvas/Create Candidates (3)")]
    public static void BuildAll()
    {
        ClearCache();
        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
        }
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            Save(scene, "NicknameChange_1_Ribbon", BuildRibbon);
            Save(scene, "NicknameChange_2_NameTag", BuildNameTag);
            Save(scene, "NicknameChange_3_Compare", BuildCompare);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[NicknameChange] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, Lobby 씬)");
    }

    [MenuItem("Tools/UI/NicknameChangeCanvas/Render Previews")]
    public static void RenderPreviews() => Debug.Log("[NicknameChange] " + string.Join("\n", UiPickerWindow.RenderPreviews(Target)));

    static void Save(Scene scene, string file, System.Action<NicknameChangeCanvas, RectTransform> build)
    {
        var go = new GameObject("NicknameChangeCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 510; // 설정 창(500) 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<NicknameChangeCanvas>();
        RectTransform panel = Node(go.transform, "NicknameChangePanel").Stretch();
        Image dim = Dim(panel, 0.8f);
        c.dimButton = OnClick(dim.gameObject, null, dim);
        c.dimButton.transition = Selectable.Transition.None;
        build(c, panel);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 초록 리본 팝업 =================
    static void BuildRibbon(NicknameChangeCanvas c, RectTransform root)
    {
        RectTransform box = Box(root, "Popup_Box_02_DecoLine_Basic_Green", 220, 980, 860);
        Ribbon(box, "Title_01_Deco_Green");

        Image band = Img(box, "CurrentBand", "BasicFrame_Rectangle_01~04_Bg", DARK);
        band.rectTransform.Top(0, -130, 840, 110);
        Image face = Slime(band.transform);
        face.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(80, 8), new Vector2(110, 130));
        c.currentText = Fit(Label(band.transform, "CurrentText", "지금 닉네임 : 슬라임", 42, Color.white, TextAlignmentOptions.Left), 24, 42);
        c.currentText.rectTransform.Stretch(160, 8, 30, 8);
        Image arrow = Img(box, "Arrow", "Icon_Arrow_Next", GREEN); // Icon_Arrow_Down은 그림 자체가 빨강이라 옆 화살표를 돌려 씀
        arrow.preserveAspect = true;
        arrow.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -290), new Vector2(56, 56));
        arrow.rectTransform.localEulerAngles = new Vector3(0, 0, -90);

        InputRow(c, box, -340, 840);
        TwoButtons(c, box, "Button_02_Gray", "Button_02_Green", 840);
    }

    // ================= 2. 슬라임 이름표 =================
    static void BuildNameTag(NicknameChangeCanvas c, RectTransform root)
    {
        RectTransform box = Box(root, "Popup_Box_01_DecoBorder", 150, 960, 810);
        Image glow = Img(box, "SlimeGlow", "FxCoreGlow", new Color(GREEN.r, GREEN.g, GREEN.b, 0.35f));
        glow.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(680, 680));
        Image slime = Slime(box);
        slime.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, -50), new Vector2(370, 450));

        Image tag = Img(box, "NameTag", "InputField_01~03_White_Bg", Hex("20352A"));
        tag.rectTransform.Top(0, -60, 620, 116);
        Img(tag.transform, "Border", "InputField_01~03_White_Border", GREEN).rectTransform.Stretch();
        c.previewText = Fit(Label(tag.transform, "PreviewText", "슬라임", 62, Color.white, TextAlignmentOptions.Center, true), 30, 62);
        c.previewText.rectTransform.Stretch(30, 8, 30, 10);

        TMP_Text title = Title(box, 46);
        title.color = SUB;
        title.rectTransform.Top(0, -210, 840, 70);
        InputRow(c, box, -300, 800);
        c.confirmButton = TextButton(box, "Button_02_Green", "ConfirmButton", "변경 $0.99", new Vector2(0, 80), new Vector2(800, 160), out TMP_Text t);
        c.confirmText = t;

        RectTransform x = Part(box, "Button_Close_Square_02", "CloseButton").Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-70, -70), new Vector2(100, 103));
        NoRaycast(x.gameObject);
        c.closeButton = OnClick(x.gameObject, null, Hit(x.gameObject));
        x.gameObject.AddComponent<UiPressScale>();
    }

    // ================= 3. 지금 → 새 이름 =================
    static void BuildCompare(NicknameChangeCanvas c, RectTransform root)
    {
        RectTransform box = Box(root, "Popup_Box_02_DecoLine_Basic_Blue", 220, 1080, 960);
        Ribbon(box, "Title_01_Deco_Blue");

        c.currentNameText = NameCard(box, "CurrentCard", -270, Hex("2A2A2C"), Hex("6A6664"), SUB, 0.45f, "슬라임");
        c.previewText = NameCard(box, "NewCard", 270, Hex("20352A"), GREEN, Color.white, 1f, EMPTY_NAME);
        c.emptyPreview = EMPTY_NAME;
        Image arrow = Img(box, "Arrow", "Icon_Arrow_Next", GREEN);
        arrow.preserveAspect = true;
        arrow.rectTransform.Top(0, -250, 64, 64);

        InputRow(c, box, -450, 940);
        TwoButtons(c, box, "Button_02_Gray", "Button_02_Green", 940);
    }

    static TMP_Text NameCard(Transform box, string name, float x, Color bg, Color border, Color text, float slimeAlpha, string sample)
    {
        Image card = Img(box, name, "InputField_01~03_White_Bg", bg);
        card.rectTransform.Top(x, -120, 400, 300);
        Img(card.transform, "Border", "InputField_01~03_White_Border", border).rectTransform.Stretch();
        Image slime = Slime(card.transform);
        slime.color = new Color(1, 1, 1, slimeAlpha);
        slime.rectTransform.Top(0, -18, 180, 180);
        TMP_Text t = Fit(Label(card.transform, "NameText", sample, 48, text, TextAlignmentOptions.Center, true), 24, 48);
        t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(360, 76));
        return t;
    }

    // ---------- 공용 ----------
    static RectTransform Box(RectTransform root, string prefab, float y, float w, float h)
    {
        RectTransform box = Part(root, prefab, "Box").Center(0, y, w, h);
        StripTexts(box);
        Hit(box.gameObject); // 상자 안 클릭이 바깥 닫기로 새지 않게
        box.gameObject.AddComponent<UiPopIn>();
        return box;
    }

    static void StripTexts(Transform root)
    {
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject);
    }

    static void Ribbon(RectTransform box, string prefab)
    {
        RectTransform ribbon = Part(box, prefab, "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(760, 130));
        StripTexts(ribbon);
        NoRaycast(ribbon.gameObject);
        Title(ribbon, 54).rectTransform.Stretch(110, 10, 110, 14);
    }

    static TMP_Text Title(Transform parent, float size)
    {
        TMP_Text t = Fit(Label(parent, "TitleText", "닉네임 변경", size, Color.white, TextAlignmentOptions.Center, true), 28, size);
        t.Key("NicknameChange_Title");
        return t;
    }

    static Image Slime(Transform parent)
    {
        Image s = Img(parent, "Slime", null, Color.white);
        s.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SLIME);
        if (s.sprite == null)
            Debug.LogWarning($"[NicknameChange] 그림 없음: {SLIME}");
        s.preserveAspect = true;
        return s;
    }

    static TMP_Text Fit(TMP_Text t, float min, float max)
    {
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // 입력 칸(연필) + 아래 줄: 왼쪽 안내·오류, 오른쪽 글자 수. y = 입력 칸 위쪽
    static void InputRow(NicknameChangeCanvas c, RectTransform box, float y, float w)
    {
        // TMP_DefaultControls는 열린 씬에 먼저 만들어 씬이 변경됨으로 표시될 수 있어 직접 조립
        RectTransform rt = Node(box, "InputField").Top(0, y, w, 140);
        GameObject go = rt.gameObject;
        var img = go.AddComponent<Image>();
        img.sprite = Sp("InputField_01~03_White_Bg");
        img.type = Image.Type.Sliced;
        img.color = DARK;
        Image line = Img(go.transform, "Border", "InputField_01~03_White_Border", GREEN);
        line.rectTransform.Stretch();
        Image pencil = Img(go.transform, "Icon", "Icon_PencleEdit", GREEN);
        pencil.preserveAspect = true;
        pencil.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(72, 0), new Vector2(64, 64));

        RectTransform area = Node(rt, "Text Area").Stretch(124, 10, 36, 10);
        area.gameObject.AddComponent<RectMask2D>().padding = new Vector4(-8, -5, -8, -5);
        TMP_Text ph = Label(area, "Placeholder", "닉네임 입력", 52, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Left);
        ph.textWrappingMode = TextWrappingModes.NoWrap;
        ph.rectTransform.Stretch();
        ph.Key("Nickname_Placeholder");
        TMP_Text text = Label(area, "Text", "", 52, Color.white, TextAlignmentOptions.Left);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.richText = false;
        text.rectTransform.Stretch();
        var input = go.AddComponent<TMP_InputField>();
        input.targetGraphic = img;
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = ph;
        input.fontAsset = UiKit.Font;
        input.pointSize = 52;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.richText = false;
        input.characterLimit = UserMyInfoManager.NICKNAME_MAX;
        c.inputField = input;

        RectTransform info = Node(box, "InfoRow").Top(0, y - 152, w, 56);
        c.hintText = Fit(Label(info, "HintText", "2~10자 · 글자·숫자", 34, SUB, TextAlignmentOptions.Left), 20, 34);
        c.hintText.rectTransform.Stretch(8, 0, 140, 0);
        c.countText = Label(info, "CountText", "0/10", 34, SUB, TextAlignmentOptions.Right);
        c.countText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(130, 56));
    }

    // [취소] 좁게 + [변경] 넓게
    static void TwoButtons(NicknameChangeCanvas c, RectTransform box, string cancel, string confirm, float w)
    {
        const float gap = 24f, h = 150f, y = 80f;
        float cw = Mathf.Round(w * 0.36f), fw = w - cw - gap;
        c.closeButton = TextButton(box, cancel, "CancelButton", "취소", new Vector2(-w / 2 + cw / 2, y), new Vector2(cw, h), out TMP_Text ct);
        if (ct != null)
            ct.Key("Common_Cancel");
        c.confirmButton = TextButton(box, confirm, "ConfirmButton", "변경 $0.99", new Vector2(w / 2 - fw / 2, y), new Vector2(fw, h), out TMP_Text ft);
        c.confirmText = ft;
    }

    // Layer Lab 버튼 그림 + 새 글씨 (누름 연결은 NicknameChangeCanvas.Awake). pos = 상자 아래 가운데 기준
    static Button TextButton(Transform parent, string prefab, string name, string kr, Vector2 pos, Vector2 size, out TMP_Text text)
    {
        RectTransform b = Part(parent, prefab, name).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), pos, size);
        StripTexts(b);
        NoRaycast(b.gameObject);
        text = Fit(Label(b, "Text", kr, 54, Color.white, TextAlignmentOptions.Center, true), 24, 54);
        text.rectTransform.Stretch(24, 8, 24, 14);
        Button btn = OnClick(b.gameObject, null, Hit(b.gameObject));
        b.gameObject.AddComponent<UiPressScale>();
        return btn;
    }

    // 미리보기 = 새 닉네임을 입력 중인 모습
    static void FillSample(GameObject go)
    {
        const string cur = "슬라임", next = "용사슬라임";
        var c = go.GetComponent<NicknameChangeCanvas>();
        if (c.currentText != null) c.currentText.text = $"지금 닉네임 : {cur}";
        if (c.currentNameText != null) c.currentNameText.text = cur;
        if (c.previewText != null) c.previewText.text = next;
        if (c.countText != null) c.countText.text = $"{next.Length}/{UserMyInfoManager.NICKNAME_MAX}";
        if (c.inputField != null)
        {
            // 미리보기 씬에선 입력 칸 마스크가 글씨를 다 가려서 뗌 (미리보기 복사본만)
            foreach (RectMask2D m in c.inputField.GetComponentsInChildren<RectMask2D>(true))
                Object.DestroyImmediate(m);
            c.inputField.text = next;
            c.inputField.placeholder.gameObject.SetActive(false);
            c.inputField.textComponent.text = next;
        }
    }
}
