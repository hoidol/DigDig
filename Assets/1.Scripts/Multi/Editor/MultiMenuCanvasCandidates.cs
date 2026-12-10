using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-10 사용자) 로비 [멀티플레이] 창(MultiMenuCanvas) 모양 후보 3종 — Layer Lab 부품 조립
//   고민 포인트 = "모르는 사람과 바로(빠른 매칭, 에너지) vs 친구와(방 만들기·코드 입력)"
//   1_Popup : 파란 리본 팝업(Layer Lab 던전 시작 창처럼). 지구 그림 + 안내 · 전적 띠 · 큰 [참여](에너지 -5) · 작은 [방 만들기][코드 입력] · 아래 X
//   2_Sheet : 정보 창들과 같은 자리의 아래 시트. 왼쪽 그림 + 제목·안내 · 전적 띠 · 큰 [참여] · [방 만들기][코드 입력]
//   3_Modes : 두 카드 나란히 = 왼쪽 "빠른 매칭"(파랑, [참여]) / 오른쪽 "친구와 함께"(보라, [방 만들기][코드 입력]) · 아래 전적 · X
// 셋 다 MultiMenuCanvas.codeInputPanel·energeCostText, MultiGameButton(Quick·Create·Code, Quick은 labelText = "참여"/"취소"), MultiRecordText, 닫기 연결 끝
//   예전 씬 창은 [MULTI PLAY]에 싱글 시작(BattleCanvas.OnClickedBtn)이 같이 걸려 있었고 labelText가 비어 "취소" 글씨가 안 바뀌었음
// 비교·적용 = Tools/UI/UI Picker
public static class MultiMenuCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MultiMenuCanvas";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "멀티 플레이 창 (MultiMenuCanvas)",
        componentType = typeof(MultiMenuCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("MultiMenu_1_Popup", "1. 리본 팝업"),
            ("MultiMenu_2_Sheet", "2. 아래 시트 (정보 창과 같은 자리)"),
            ("MultiMenu_3_Modes", "3. 두 카드 (빠른 매칭 / 친구와 함께)"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color BLUE_GLOW = Hex("6FB7FF");

    [MenuItem("Tools/UI/MultiMenuCanvas/Create Candidates (3)")]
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
            Save(scene, "MultiMenu_1_Popup", BuildPopup);
            Save(scene, "MultiMenu_2_Sheet", BuildSheet);
            Save(scene, "MultiMenu_3_Modes", BuildModes);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MultiMenuCanvas] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<MultiMenuCanvas, RectTransform> build)
    {
        var go = new GameObject("MultiMenuCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // 예전 창과 같음
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<MultiMenuCanvas>();
        build(c, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 리본 팝업 =================
    static void BuildPopup(MultiMenuCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Blue", "Box").Center(0, 60, 980, 1080);
        Hit(box.gameObject);
        Ribbon(box, "Title_01_Deco_Blue", new Vector2(0, -4), new Vector2(720, 126));

        RectTransform body = Node(box, "Body").Stretch(50, 50, 50, 110);
        GlowIcon(body, "Misc_Earth_01", BLUE_GLOW, 230).Top(0, -20, 230, 230);
        TMP_Text info = Label(body, "InfoText", "8명의 플레이어가 동시에 게임을 진행합니다", 36, Color.white, TextAlignmentOptions.Center);
        info.rectTransform.Top(0, -270, 860, 60);
        info.Key("Multi_MenuInfo");

        RecordBand(body, -360, 880, 150);

        QuickButton(c, body, "Button_03_Blue", new Vector2(0, -560), new Vector2(680, 200));
        RectTransform row = Node(body, "FriendButtons").Top(0, -800, 880, 130);
        CreateRoomButton(row, "Button_02_Gray", new Vector2(-222, 0), new Vector2(420, 130));
        CodeButton(row, "Button_02_Gray", new Vector2(222, 0), new Vector2(420, 130));

        // 아래 X (Layer Lab 던전 시작 창처럼 상자 밖 아래)
        CloseButton(c, root, "Button_Close_Square_02", new Vector2(0.5f, 0.5f), new Vector2(0, 60 - 540 - 100), new Vector2(120, 123));
        c.codeInputPanel = CodeInput(root);
    }

    // ================= 2. 아래 시트 =================
    static void BuildSheet(MultiMenuCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.75f);
        // 용사·미니언 정보 창 Sheet와 같은 기준(가운데, 아래 피벗 y -854)
        RectTransform sheet = Node(root, "Sheet").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0, -854), new Vector2(1242, 900));
        Hit(sheet.gameObject);
        Part(sheet, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        CloseButton(c, sheet, "Button_Close_Square_02", Vector2.one, new Vector2(-80, -70), new Vector2(100, 103));

        RectTransform content = Node(sheet, "Content").Stretch(70, 60, 70, 60);
        // 머리: 그림 + 제목 + 안내
        GlowIcon(content, "Misc_Earth_01", BLUE_GLOW, 210).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -10), new Vector2(210, 210));
        TMP_Text title = Label(content, "TitleText", "멀티 플레이", 72, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -30), new Vector2(760, 96));
        title.Key("Multi_MenuTitle");
        TMP_Text info = Label(content, "InfoText", "8명의 플레이어가 동시에 게임을 진행합니다", 34, GRAY, TextAlignmentOptions.TopLeft);
        info.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -132), new Vector2(820, 90));
        info.Key("Multi_MenuInfo");

        RecordBand(content, -250, 1102, 140);

        QuickButton(c, content, "Button_03_Blue", new Vector2(0, -430), new Vector2(1102, 200));
        RectTransform row = Node(content, "FriendButtons").Top(0, -660, 1102, 140);
        CreateRoomButton(row, "Button_02_Gray", new Vector2(-279, 0), new Vector2(544, 140));
        CodeButton(row, "Button_02_Gray", new Vector2(279, 0), new Vector2(544, 140));

        c.codeInputPanel = CodeInput(root);
    }

    // ================= 3. 두 카드 =================
    static void BuildModes(MultiMenuCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.9f);
        RectTransform frame = Node(root, "Frame").Center(0, 40, 1120, 1500);
        Hit(frame.gameObject);
        Ribbon(frame, "Title_01_Deco_Blue", new Vector2(0, -70), new Vector2(720, 126));
        TMP_Text info = Label(frame, "InfoText", "8명의 플레이어가 동시에 게임을 진행합니다", 34, GRAY, TextAlignmentOptions.Center);
        info.rectTransform.Top(0, -150, 1100, 56);
        info.Key("Multi_MenuInfo");

        // 왼쪽 = 빠른 매칭
        RectTransform quick = Part(frame, "Popup_Box_02_DecoLine_Basic_Blue", "QuickCard")
            .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-283, -240), new Vector2(546, 860));
        GlowIcon(quick, "Misc_Earth_01", BLUE_GLOW, 200).Top(0, -70, 200, 200);
        CardTitle(quick, "Multi_QuickTitle", "빠른 매칭", -290);
        TMP_Text qDesc = Label(quick, "Desc", "부족한 인원은 AI봇으로 대체됩니다.", 26, Hex("D8E6FF"), TextAlignmentOptions.Top);
        qDesc.rectTransform.Top(0, -380, 500, 120);
        qDesc.Key("Multi_AiNotice");
        QuickButton(c, quick, "Button_03_Yellow", new Vector2(0, -620), new Vector2(450, 190));

        // 오른쪽 = 친구와 함께
        RectTransform friend = Part(frame, "Popup_Box_02_DecoLine_Basic_Plum", "FriendCard")
            .Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(283, -240), new Vector2(546, 860));
        GlowIcon(friend, "Economy_Key_02_Gold", Hex("FFB347"), 200).Top(0, -70, 200, 200);
        CardTitle(friend, "Multi_FriendTitle", "친구와 함께", -290);
        TMP_Text fDesc = Label(friend, "Desc", "방을 만들고 코드를 친구에게 알려주세요", 26, Hex("EEDCF5"), TextAlignmentOptions.Top);
        fDesc.rectTransform.Top(0, -380, 500, 120);
        fDesc.Key("Multi_FriendDesc");
        CreateRoomButton(friend, "Button_02_Plum", new Vector2(0, -545), new Vector2(450, 125));
        CodeButton(friend, "Button_02_Gray", new Vector2(0, -690), new Vector2(450, 125));

        RecordBand(frame, -1140, 1112, 140);
        CloseButton(c, frame, "Button_Close_Square_02", new Vector2(0.5f, 0f), new Vector2(0, 90), new Vector2(120, 123));
        c.codeInputPanel = CodeInput(root);
    }

    // ================= 공용 부품 =================
    static void DimClose(MultiMenuCanvas c, RectTransform root, float alpha)
    {
        Image dim = Dim(root, alpha);
        OnClick(dim.gameObject, c.CloseCanvas, dim);
    }

    static void CloseButton(MultiMenuCanvas c, Transform parent, string prefab, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform b = Part(parent, prefab, "CloseButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        NoRaycast(b.gameObject);
        OnClick(b.gameObject, c.CloseCanvas, Hit(b.gameObject));
    }

    static void Ribbon(Transform parent, string prefab, Vector2 pos, Vector2 size)
    {
        RectTransform ribbon = Part(parent, prefab, "TitleRibbon").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = "멀티 플레이";
            t.fontSize = 56;
            t.Key("Multi_MenuTitle");
        }
        NoRaycast(ribbon.gameObject);
    }

    static void CardTitle(Transform card, string key, string kr, float y)
    {
        TMP_Text t = Label(card, "TitleText", kr, 52, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Top(0, y, 480, 76);
        t.Key(key);
    }

    // 뒤에 빛이 깔린 큰 그림
    static RectTransform GlowIcon(Transform parent, string sprite, Color glow, float size)
    {
        RectTransform r = Node(parent, "Icon");
        Image g = Img(r, "Glow", "FxCoreGlow", new Color(glow.r, glow.g, glow.b, 0.55f));
        g.rectTransform.Center(0, 0, size * 1.5f, size * 1.5f);
        Image icon = Img(r, "Image", sprite);
        icon.preserveAspect = true;
        icon.rectTransform.Stretch(size * 0.1f, size * 0.1f, size * 0.1f, size * 0.1f);
        return r;
    }

    // 전적 띠: 트로피 + "현재 전적" + "우승 N · 클리어 N · 총 N"(MultiRecordText)
    static void RecordBand(Transform parent, float y, float width, float height)
    {
        Image bg = Img(parent, "RecordBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        bg.rectTransform.Top(0, y, width, height);
        Image trophy = Img(bg.transform, "Trophy", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(height - 30, height - 30));
        float x = height + 10;
        TMP_Text title = Label(bg.transform, "RecordTitle", "현재 전적", 30, GRAY, TextAlignmentOptions.BottomLeft);
        title.rectTransform.anchorMin = new Vector2(0, 0.5f);
        title.rectTransform.anchorMax = new Vector2(1, 1);
        title.rectTransform.offsetMin = new Vector2(x, 8);
        title.rectTransform.offsetMax = new Vector2(-30, -10);
        title.Key("Multi_RecordTitle");
        TMP_Text rec = Label(bg.transform, "RecordText", "우승 0 · 클리어 0 · 총 0", 42, GOLD, TextAlignmentOptions.TopLeft, true);
        rec.rectTransform.anchorMin = new Vector2(0, 0);
        rec.rectTransform.anchorMax = new Vector2(1, 0.5f);
        rec.rectTransform.offsetMin = new Vector2(x, 10);
        rec.rectTransform.offsetMax = new Vector2(-30, -6);
        rec.textWrappingMode = TextWrappingModes.NoWrap;
        var r = rec.gameObject.AddComponent<MultiRecordText>();
        r.titleKey = "";
        r.showTotal = true;
    }

    // 큰 [참여] (빠른 매칭) + 에너지 -5. 글씨는 MultiGameButton이 "참여"/"취소"로 바꿈 (번역 key 안 붙임)
    static void QuickButton(MultiMenuCanvas c, Transform parent, string prefab, Vector2 pos, Vector2 size)
    {
        RectTransform b = Part(parent, prefab, "PlayButton").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, size);
        TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
        label.text = "멀티 플레이 참여";
        label.fontSize = 56;
        label.fontSharedMaterial = OutlineMat;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.anchorMin = new Vector2(0, 0.42f);
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(20, 0);
        label.rectTransform.offsetMax = new Vector2(-20, -16);

        RectTransform energe = Node(b, "EnergePanel").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(200, 60));
        Img(energe, "Bg", "ResourceBar_Bg", new Color(0, 0, 0, 0.55f)).rectTransform.Stretch();
        Image icon = Img(energe, "Icon", "Energy");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(58, 58));
        TMP_Text cost = Label(energe, "CostText", "-5", 40, Color.white, TextAlignmentOptions.Center, true);
        cost.rectTransform.Stretch(70, 0, 16, 0);
        c.energeCostText = cost;

        NoRaycast(b.gameObject);
        OnClick(b.gameObject, null, Hit(b.gameObject));
        var mg = b.gameObject.AddComponent<MultiGameButton>();
        mg.mode = MultiMatchManager.JoinMode.Quick;
        mg.labelText = label;
    }

    static void CreateRoomButton(Transform parent, string prefab, Vector2 pos, Vector2 size)
    {
        RectTransform b = IconButton(parent, prefab, "CreateRoomButton", "Item_Flag_02_Blue", "Multi_CreateRoom", "방 만들기", pos, size);
        b.gameObject.AddComponent<MultiGameButton>().mode = MultiMatchManager.JoinMode.Create;
    }

    static void CodeButton(Transform parent, string prefab, Vector2 pos, Vector2 size)
    {
        RectTransform b = IconButton(parent, prefab, "EnterCodeButton", "Economy_Key_02_Gold", "Multi_EnterCode", "코드 입력", pos, size);
        b.gameObject.AddComponent<MultiGameButton>().mode = MultiMatchManager.JoinMode.Code;
        // codeInputPanel = CodeInput()에서 연결
    }

    // 아이콘 + 글씨 버튼 (Layer Lab Button_02_xxx)
    static RectTransform IconButton(Transform parent, string prefab, string name, string sprite, string key, string kr, Vector2 pos, Vector2 size)
    {
        RectTransform b = Part(parent, prefab, name);
        bool top = parent.name.EndsWith("Card");
        if (top)
            b.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, size);
        else
            b.Center(pos.x, pos.y, size.x, size.y);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        t.text = kr;
        t.fontSize = 44;
        t.fontSharedMaterial = OutlineMat;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.Stretch(size.y * 0.75f, 8, 24, 12);
        t.Key(key);
        Image icon = Img(b, "Icon", sprite);
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.5f + 6, 4), new Vector2(size.y * 0.62f, size.y * 0.62f));
        NoRaycast(b.gameObject);
        OnClick(b.gameObject, null, Hit(b.gameObject));
        return b;
    }

    // 코드 입력 창 (이 캔버스 맨 위, 꺼진 채) — MultiCodeInputPanel
    static MultiCodeInputPanel CodeInput(RectTransform root)
    {
        RectTransform panel = Node(root, "MultiCodeInputPanel").Stretch();
        Image dim = panel.gameObject.AddComponent<Image>();
        dim.color = new Color(0, 0, 0, 0.7f);
        dim.raycastTarget = true;

        RectTransform box = Part(panel, "Popup_Box_02_DecoLine_Basic_Gray", "Box").Center(0, 80, 880, 640);
        Hit(box.gameObject);
        TMP_Text title = Label(box, "TitleText", "방 코드 입력", 52, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -60, 800, 80);
        title.Key("Multi_CodeInputTitle");

        GameObject inputGo = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        inputGo.name = "InputField";
        var irt = (RectTransform)inputGo.transform;
        irt.SetParent(box, false);
        irt.Top(0, -170, 620, 130);
        Image inputBg = inputGo.GetComponent<Image>();
        inputBg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        inputBg.type = Image.Type.Sliced;
        inputBg.color = DARK;
        TMP_InputField input = inputGo.GetComponent<TMP_InputField>();
        foreach (TMP_Text t in inputGo.GetComponentsInChildren<TMP_Text>(true))
        {
            t.font = UiKit.Font;
            t.fontSize = 64;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
        }
        if (input.placeholder is TMP_Text ph)
        {
            ph.text = "0000000";
            ph.color = new Color(1, 1, 1, 0.25f);
        }

        TMP_Text error = Label(box, "ErrorText", "", 30, Hex("FF7A7A"), TextAlignmentOptions.Center);
        error.rectTransform.Top(0, -310, 800, 50);

        RectTransform close = Part(box, "Button_02_Gray", "CloseButton").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-180, 50), new Vector2(320, 130));
        TMP_Text ct = close.GetComponentInChildren<TMP_Text>(true);
        ct.text = "닫기";
        ct.fontSize = 46;
        ct.fontSharedMaterial = OutlineMat;
        ct.Key("Multi_Close");
        NoRaycast(close.gameObject);
        Button closeButton = OnClick(close.gameObject, null, Hit(close.gameObject));

        RectTransform enter = Part(box, "Button_02_Green", "EnterButton").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(180, 50), new Vector2(320, 130));
        TMP_Text et = enter.GetComponentInChildren<TMP_Text>(true);
        et.text = "입장";
        et.fontSize = 46;
        et.fontSharedMaterial = OutlineMat;
        et.Key("Multi_CodeEnter");
        NoRaycast(enter.gameObject);
        Button enterButton = OnClick(enter.gameObject, null, Hit(enter.gameObject));

        var p = panel.gameObject.AddComponent<MultiCodeInputPanel>();
        p.inputField = input;
        p.enterButton = enterButton;
        p.closeButton = closeButton;
        p.errorText = error;
        panel.gameObject.SetActive(false);

        foreach (MultiGameButton mg in root.GetComponentsInChildren<MultiGameButton>(true))
            if (mg.mode == MultiMatchManager.JoinMode.Code)
                mg.codeInputPanel = p;
        return p;
    }

    // 미리보기 예시 (실행 중 매니저 없이)
    public static void FillSample(GameObject go)
    {
        foreach (MultiRecordText r in go.GetComponentsInChildren<MultiRecordText>(true))
            r.GetComponent<TMP_Text>().text = "우승 3 · 클리어 12 · 총 20";
        var c = go.GetComponent<MultiMenuCanvas>();
        if (c != null && c.energeCostText != null)
            c.energeCostText.text = $"-{GameSetting.PLAY_COST_ENERGE}";
    }
}
