using System.IO;
using System.Linq;
using Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-10 사용자) 미니언 정보 창(MinionInfoCanvas) 모양 후보 3종 — Layer Lab 부품 조립 (용사 정보 창은 3번 시트로 결정)
//   1_Sheet      : 용사 정보 창(시트)과 같은 구성. 초록 카드 초상화 + 이름·머지 레벨·설명 · 능력치 5칸 띠 · 진화 형태 줄 + 설명 · [사용하기]
//   2_Popup      : 가운데 팝업. 초록 리본 제목 · 초상화 + 머지 레벨·설명 · 능력치 2열 · 진화 칸 + [사용하기]
//   3_FullScreen : 전체 화면. 위 이름 · 큰 그림 + 머지 레벨 · 왼쪽 진화 칸 · 아래 설명·능력치 · 맨 아래 뒤로 + [사용하기]
// 셋 다 MinionInfoCanvas/MinionPanel/MinionMergeInfoPanel/MinionStatPanel 필드와 버튼(닫기·사용하기·머지 ◀▶·진화 칸·진화 말풍선) 연결까지 끝
// 비교·적용 = Tools/UI/UI Picker
public static class MinionInfoCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MinionInfoCanvas";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "미니언 정보 창 (MinionInfoCanvas)",
        componentType = typeof(MinionInfoCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("MinionInfo_1_Sheet", "1. 시트 (용사 창과 같은 구성)"),
            ("MinionInfo_2_Popup", "2. 팝업 (리본 제목)"),
            ("MinionInfo_3_FullScreen", "3. 전체 화면 (큰 그림)"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    const int STAT_COUNT = 5; // 표시 스탯 3 + 치명률·치명력

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color PANEL = Hex("2B2A2B");
    static readonly Color PANEL2 = Hex("3A3838");
    static readonly Color CARD = Hex("4A4544");
    static readonly Color LINE = Hex("413939");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD95A");

    [MenuItem("Tools/UI/MinionInfoCanvas/Create Candidates (3)")]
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
            Save(scene, "MinionInfo_1_Sheet", BuildSheet);
            Save(scene, "MinionInfo_2_Popup", BuildPopup);
            Save(scene, "MinionInfo_3_FullScreen", BuildFullScreen);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionInfoCanvas] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<MinionInfoCanvas, RectTransform> build)
    {
        var go = new GameObject("MinionInfoCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<MinionInfoCanvas>();
        c.minionPanel = go.AddComponent<Lobby.MinionPanel>();
        build(c, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 시트 (용사 정보 창과 같은 구성) =================
    static void BuildSheet(MinionInfoCanvas c, RectTransform root)
    {
        Dim(root, 0.75f);
        // 자리 = 사용자가 옮긴 용사 정보 창 Sheet와 같게 (가운데 기준, 아래 피벗)
        RectTransform sheet = Node(root, "Sheet").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0, -854), new Vector2(1242, 1760));
        Hit(sheet.gameObject);
        Part(sheet, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        CloseButton(c, Part(sheet, "Button_Close_Square_02", "CloseButton")
            .Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-80, -70), new Vector2(100, 103)).gameObject);

        RectTransform content = Node(sheet, "Content").Stretch(70, 50, 70, 60);

        // 카드 초상화 (초록)
        RectTransform card = Part(content, "CardFrame_02_Yellow", "MinionCard")
            .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -30), new Vector2(360, 430));
        Tint(card, "Bg(Mask)", Hex("3E8F57"));
        Tint(card, "InnerBorder", Hex("5FC07A"));
        Tint(card, "HightLight", Hex("B8F0C4"));
        Tint(card, "BorderHightLight", Hex("B8F0C4"));
        Transform old = card.Find("Bg(Mask)/Image");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        c.minionPanel.thumImge = Thum(card.Find("Bg(Mask)") ?? card, 300, 360);
        ThumBackdropBuilder.Install(c.minionPanel.thumImge, false); // (2026-12-10) 뒤 빛·그림자·색 자동

        RectTransform right = Node(content, "Info").Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(400, -30), new Vector2(702, 430));
        Badge(right, "Label_Tapered_01_Green", "Lobby_Minion", "미니언", new Vector2(0, 1), new Vector2(95, -28), new Vector2(190, 54));
        c.minionPanel.titleText = Name(right, 62, TextAlignmentOptions.Left);
        c.minionPanel.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -62), new Vector2(702, 90));
        MinionMergeInfoPanel merge = MergeStepper(c, right, 702, true);
        merge.transform.GetChild(0).GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -160), new Vector2(702, 80));
        Image descBg = Img(right, "DescriptionBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        descBg.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -255), new Vector2(702, 175));
        c.minionPanel.descText = DescText(descBg.transform, 26, new Vector4(20, 12, 20, 12));

        // 능력치 5칸 띠
        RectTransform strip = Node(content, "Stats").Top(0, -490, 1102, 160);
        var h = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        merge.statPanels = new MinionStatPanel[STAT_COUNT];
        for (int i = 0; i < STAT_COUNT; i++)
            merge.statPanels[i] = StatChip(strip);

        // 진화 형태 줄 + 설명
        SectionHeader(content, -690, 1102, "MinionInfo_Evolution", "진화 형태", LINE, leftAligned: true);
        EvolutionRow(c, content, -760, 1102, 170);
        EvolutionTooltip(c, content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -950), 1102, 0);

        // 사용하기 / 사용중
        UseButtons(c, content, new Vector2(0.5f, 0f), new Vector2(0, 20));
    }

    // ================= 2. 팝업 =================
    static void BuildPopup(MinionInfoCanvas c, RectTransform root)
    {
        Dim(root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Deco", "Box").Center(0, 0, 1100, 1700);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Green", "TitleRibbon")
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(780, 136));
        c.minionPanel.titleText = ribbon.GetComponentInChildren<TMP_Text>(true);
        c.minionPanel.titleText.name = "NameText";
        c.minionPanel.titleText.text = "미니언 이름";
        c.minionPanel.titleText.fontSize = 58;
        CloseButton(c, Part(box, "Button_Close_02", "CloseButton")
            .Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-62, -66), new Vector2(110, 113)).gameObject);

        RectTransform body = Node(box, "Body").Stretch(50, 50, 50, 120);
        RectTransform frame = Part(body, "ItemFrame_01_Normal_Green", "Portrait").Top(-265, -10, 400, 400);
        c.minionPanel.thumImge = Thum(frame, 300, 300);
        Badge(frame, "Label_Tapered_01_Green", "Lobby_Minion", "미니언", new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(210, 58));

        MinionMergeInfoPanel merge = MergeStepper(c, body, 520, false);
        merge.transform.GetChild(0).GetComponent<RectTransform>().Top(235, -10, 520, 130);
        Image descBg = Img(body, "DescriptionBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        descBg.rectTransform.Top(235, -150, 520, 262);
        c.minionPanel.descText = DescText(descBg.transform, 28, new Vector4(24, 18, 24, 18));

        SectionHeader(body, -460, 1000, "KS_Stats", "능력치", LINE);
        merge.statPanels = StatGrid(body, -525, 1000, PANEL2);

        SectionHeader(body, -905, 1000, "MinionInfo_Evolution", "진화 형태", LINE);
        EvolutionIconSlot(c, body, 0, -970, 300, 310, 210);
        EvolutionTooltip(c, body, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0, -955), 980, 0);

        UseButtons(c, body, new Vector2(0.5f, 0f), new Vector2(0, 10));
    }

    // ================= 3. 전체 화면 =================
    static void BuildFullScreen(MinionInfoCanvas c, RectTransform root)
    {
        Img(root, "Background", null, PANEL, true).rectTransform.Stretch();
        // 노치 피하기: 배경은 화면 전체, UI는 SafeArea 아래 (로비 해상도 규칙)
        RectTransform safe = Node(root, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();

        RectTransform top = Node(safe, "Top").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1242, 330));
        Badge(top, "Label_Tapered_01_Green", "Lobby_Minion", "미니언", new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(240, 60));
        c.minionPanel.titleText = Name(top, 76, TextAlignmentOptions.Center);
        c.minionPanel.titleText.rectTransform.Top(0, -135, 900, 110);
        Img(top, "LineDeco", "Title_LineDeco_02_s_White", LINE).rectTransform.Top(0, -262, 960, 31);

        RectTransform mid = Node(safe, "Middle").Top(0, -330, 1242, 770);
        Img(mid, "Glow", "FxCoreGlow", new Color(0.45f, 1f, 0.6f, 0.22f)).rectTransform.Center(120, 60, 760, 760);
        c.minionPanel.thumImge = Thum(mid, 520, 520);
        c.minionPanel.thumImge.rectTransform.anchoredPosition = new Vector2(120, 60);
        Img(mid, "Shadow", "FxCoreGlow", new Color(0, 0, 0, 0.45f)).rectTransform.Center(120, -230, 420, 70);
        MinionMergeInfoPanel merge = MergeStepper(c, mid, 440, false);
        merge.transform.GetChild(0).GetComponent<RectTransform>().Center(120, -305, 440, 130);
        RectTransform evoCol = Node(mid, "EvolutionArea").Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(60, 0), new Vector2(250, 300));
        TMP_Text evoTitle = Label(evoCol, "EvolutionTitle", "진화 형태", 30, GRAY, TextAlignmentOptions.Center);
        evoTitle.rectTransform.Top(0, 0, 250, 40);
        evoTitle.Key("MinionInfo_Evolution");
        EvolutionIconSlot(c, evoCol, 0, -44, 250, 236, 172);

        // 아래 패널: 배경은 SafeArea 아래 끝보다 더 내려가게(홈 바 쪽도 같은 색)
        Img(safe, "LowerBg", null, PANEL2).rectTransform.Stretch(-300, -400, -300, 1100);
        RectTransform lowerUi = Node(safe, "Lower").Stretch(0, 155, 0, 1100);
        Image descCard = Img(lowerUi, "DescriptionBg", null, CARD);
        descCard.rectTransform.Top(0, -40, 1000, 300);
        TMP_Text descTitle = Label(descCard.transform, "DescTitle", "설명", 36, Color.white, TextAlignmentOptions.TopLeft, true);
        descTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -18), new Vector2(600, 50));
        descTitle.Key("Common_Desc");
        c.minionPanel.descText = DescText(descCard.transform, 28, new Vector4(30, 16, 30, 72));
        TMP_Text statTitle = Label(lowerUi, "StatTitle", "능력치", 40, Color.white, TextAlignmentOptions.Center, true);
        statTitle.rectTransform.Top(0, -372, 800, 60);
        statTitle.Key("KS_Stats");
        merge.statPanels = StatGrid(lowerUi, -445, 1000, PANEL);
        EvolutionTooltip(c, lowerUi, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -30), 1020, 320);

        // 맨 아래 바: 뒤로 + 사용하기
        RectTransform bar = Node(safe, "Bottom");
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(1, 0);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.sizeDelta = new Vector2(0, 155);
        Img(bar, "Bg", null, Hex("323030"), true).rectTransform.Stretch(-300, -400, -300, 0);
        Image line = Img(bar, "Line", null, DARK);
        line.rectTransform.anchorMin = new Vector2(0, 1);
        line.rectTransform.anchorMax = Vector2.one;
        line.rectTransform.pivot = new Vector2(0.5f, 1f);
        line.rectTransform.offsetMin = new Vector2(-300, -6);
        line.rectTransform.offsetMax = new Vector2(300, 0);
        RectTransform back = Node(bar, "BackButton").Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(170, 150));
        Part(back, "ArrowButton_03_Back", "Icon").Center(0, 0, 68, 96);
        NoRaycast(back.gameObject);
        CloseButton(c, back.gameObject);
        UseButtons(c, bar, new Vector2(1f, 0.5f), new Vector2(-230, 0), small: true);
    }

    // ================= 공용 =================
    static void CloseButton(MinionInfoCanvas c, GameObject go) => OnClick(go, c.CloseCanvas, Hit(go));

    static TMP_Text Name(Transform parent, float size, TextAlignmentOptions align)
    {
        TMP_Text t = Label(parent, "NameText", "미니언 이름", size, Color.white, align, true);
        t.enableAutoSizing = true;
        t.fontSizeMin = 36;
        t.fontSizeMax = size;
        return t;
    }

    // 미니언 그림: ThumSizeFitter가 처음 크기를 칸으로 기억 → 가운데 고정 크기로
    static Image Thum(Transform parent, float w, float h)
    {
        Image img = Img(parent, "Thum", null);
        img.rectTransform.Center(0, 0, w, h);
        img.preserveAspect = true;
        img.gameObject.AddComponent<ThumSizeFitter>().box = new Vector2(w, h);
        return img;
    }

    static TMP_Text DescText(Transform parent, float size, Vector4 pad)
    {
        TMP_Text t = Label(parent, "DescText", "미니언 설명", size, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        t.rectTransform.Stretch(pad.x, pad.y, pad.z, pad.w);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = size;
        return t;
    }

    // 머지 레벨 ◀ N ▶ (MinionMergeInfoPanel 오브젝트 아래 Stepper 하나)
    static MinionMergeInfoPanel MergeStepper(MinionInfoCanvas c, Transform parent, float width, bool titleLeft)
    {
        RectTransform holder = Node(parent, "MergeInfo").Stretch();
        var merge = holder.gameObject.AddComponent<MinionMergeInfoPanel>();
        c.minionMergeInfoPanel = merge;
        Stepper(holder, "Minion_MergeLevel", "머지 레벨", width, titleLeft, DARK,
            merge.OnClickedMergeDown, merge.OnClickedMergeUp, out TMP_Text value, out GameObject down, out GameObject up);
        merge.mergeLvText = value;
        merge.mergeDownButton = down;
        merge.mergeUpButton = up;
        return merge;
    }

    static MinionStatPanel StatChip(RectTransform parent)
    {
        RectTransform chip = Part(parent, "BasicFrame_Rectangle_04_Border_Dark", "StatPanel");
        chip.sizeDelta = new Vector2(210, 160);
        NoRaycast(chip.gameObject);
        var p = chip.gameObject.AddComponent<MinionStatPanel>();
        p.thumImage = Img(chip, "Thum", null);
        p.thumImage.sprite = StatData.GetThum(StatType.AttackPower);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Top(0, -10, 64, 64);
        p.valueText = Label(chip, "ValueText", "0", 34, Color.white, TextAlignmentOptions.Center, true);
        p.valueText.rectTransform.Top(0, -74, 200, 44);
        p.valueText.enableAutoSizing = true;
        p.valueText.fontSizeMin = 20;
        p.valueText.fontSizeMax = 34;
        p.titleText = Label(chip, "TitleText", "공격력", 22, GRAY, TextAlignmentOptions.Center);
        p.titleText.rectTransform.Top(0, -118, 200, 32);
        return p;
    }

    static MinionStatPanel[] StatGrid(RectTransform parent, float y, float width, Color rowColor)
    {
        RectTransform grid = Node(parent, "StatGrid").Top(0, y, width, 336);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2((width - 16) / 2, 104);
        g.spacing = new Vector2(16, 12);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 2;
        var panels = new MinionStatPanel[STAT_COUNT];
        for (int i = 0; i < STAT_COUNT; i++)
        {
            Image bg = Img(grid, "StatPanel", null, rowColor);
            var p = bg.gameObject.AddComponent<MinionStatPanel>();
            p.thumImage = Img(bg.transform, "Thum", null);
            p.thumImage.sprite = StatData.GetThum(StatType.AttackPower);
            p.thumImage.preserveAspect = true;
            p.thumImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(64, 0), new Vector2(80, 80));
            p.titleText = Label(bg.transform, "TitleText", "공격력", 24, GRAY, TextAlignmentOptions.BottomLeft);
            p.titleText.rectTransform.anchorMin = new Vector2(0, 0.5f);
            p.titleText.rectTransform.anchorMax = Vector2.one;
            p.titleText.rectTransform.offsetMin = new Vector2(122, 10);
            p.titleText.rectTransform.offsetMax = new Vector2(-12, -6);
            p.valueText = Label(bg.transform, "ValueText", "0", 38, Color.white, TextAlignmentOptions.TopLeft, true);
            p.valueText.rectTransform.anchorMin = Vector2.zero;
            p.valueText.rectTransform.anchorMax = new Vector2(1, 0.5f);
            p.valueText.rectTransform.offsetMin = new Vector2(122, 4);
            p.valueText.rectTransform.offsetMax = new Vector2(-12, -2);
            panels[i] = p;
        }
        return panels;
    }

    // 진화 칸: 네모 그림 + 아래 이름 (보고 있음 = 금색 테두리)
    static void EvolutionIconSlot(MinionInfoCanvas c, Transform parent, float x, float y, float w, float h, float frameSize)
    {
        RectTransform root = Node(parent, "EvolutionSlot").Top(x, y, w, h);
        RectTransform frame = Part(root, "SkillFrame_01", "SkillFrame").Top(0, -6, frameSize, frameSize);
        Transform focus = frame.Find("Focus");
        foreach (string n in new[] { "Disabled", "Empty", "Lock1", "Lock2" })
            if (frame.Find(n) != null)
                Object.DestroyImmediate(frame.Find(n).gameObject);
        Transform mask = frame.Find("Normal/Bg(Mask)");
        Object.DestroyImmediate(mask.Find("Skill").gameObject);
        mask.GetComponent<Image>().color = Hex("343434");
        c.evolutionThumImage = Thum(mask, frameSize * 0.8f, frameSize * 0.8f);
        if (focus != null)
        {
            ((RectTransform)focus).Stretch(-8, -8, -8, -8);
            focus.GetComponent<Image>().color = GOLD;
            focus.SetAsLastSibling();
            c.evolutionSelected = focus.gameObject;
            focus.gameObject.SetActive(false);
        }
        NoRaycast(frame.gameObject);
        c.evolutionNameText = Label(root, "NameText", "???", 32, Color.white, TextAlignmentOptions.Top, true);
        c.evolutionNameText.rectTransform.Top(0, -frameSize - 14, w, h - frameSize - 14);
        c.evolutionSlot = root.gameObject;
        OnClick(root.gameObject, c.OnClickedEvolution, Hit(root.gameObject));
    }

    // 진화 줄 (Layer Lab ListFrame_02): 왼쪽 그림 · 이름 · "진화 형태"
    static void EvolutionRow(MinionInfoCanvas c, Transform parent, float y, float w, float h)
    {
        RectTransform root = Node(parent, "EvolutionSlot").Top(0, y, w, h);
        RectTransform bg = Part(root, "ListFrame_02", "Bg").Stretch();
        Transform focus = bg.Find("Focus");
        if (focus != null)
        {
            Tint(focus, "Border2", GOLD);
            c.evolutionSelected = focus.gameObject;
            focus.gameObject.SetActive(false);
        }
        NoRaycast(bg.gameObject);
        RectTransform frame = Part(root, "SkillFrame_01", "SkillFrame").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(92, 0), new Vector2(140, 140));
        foreach (string n in new[] { "Disabled", "Empty", "Lock1", "Lock2", "Focus" })
            if (frame.Find(n) != null)
                Object.DestroyImmediate(frame.Find(n).gameObject);
        Transform mask = frame.Find("Normal/Bg(Mask)");
        Object.DestroyImmediate(mask.Find("Skill").gameObject);
        mask.GetComponent<Image>().color = Hex("343434");
        c.evolutionThumImage = Thum(mask, 112, 112);
        NoRaycast(frame.gameObject);
        c.evolutionNameText = Label(root, "NameText", "???", 40, Color.white, TextAlignmentOptions.BottomLeft, true);
        c.evolutionNameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0f), new Vector2(190, 2), new Vector2(680, 60));
        TMP_Text sub = Label(root, "SubText", "Lv.5가 되면 진화", 28, GRAY, TextAlignmentOptions.TopLeft);
        sub.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1f), new Vector2(190, -6), new Vector2(680, 44));
        sub.Key("MinionInfo_EvolutionHint");
        c.evolutionSlot = root.gameObject;
        OnClick(root.gameObject, c.OnClickedEvolution, Hit(root.gameObject));
    }

    static void EvolutionTooltip(MinionInfoCanvas c, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, float minHeight)
    {
        RectTransform tip = TooltipBox(parent, "EvolutionTooltip", anchor, pivot, pos, width, minHeight, c.HideEvolutionTooltip,
            out TMP_Text title, out TMP_Text desc);
        c.evolutionTooltip = tip.gameObject;
        c.evolutionTooltipTitle = title;
        c.evolutionTooltipDesc = desc;
    }

    // [사용하기] (보유 + 미사용) / [사용중] (보유 + 사용 중) — 같은 자리, 하나만 보임
    static void UseButtons(MinionInfoCanvas c, Transform parent, Vector2 anchor, Vector2 pos, bool small = false)
    {
        Vector2 size = small ? new Vector2(380, 120) : new Vector2(460, 150);
        RectTransform holder = Node(parent, "Buttons").Place(anchor, new Vector2(0.5f, anchor.y), pos, size);
        RectTransform use = BigButton(holder, "Button_02_Green", "UseButton", "Minion_Use", "사용하기", size, c.OnClickedEquipt);
        use.Stretch();
        RectTransform usingObj = BigButton(holder, "Button_03_Dark", "Using", "Minion_Using", "사용중", size, null);
        usingObj.Stretch();
        TMP_Text t = usingObj.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
            t.color = GRAY;
        usingObj.gameObject.SetActive(false);
        c.useButton = use.gameObject;
        c.usingObject = usingObj.gameObject;
    }

    // ================= 미리보기 예시 (실행 중 매니저 없이) =================
    public static void FillSample(GameObject go)
    {
        MinionInfoCanvas c = go.GetComponent<MinionInfoCanvas>();
        MinionData data = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .FirstOrDefault(m => m != null && m.key == "Flame");
        if (c == null || data == null)
            return;
        c.minionPanel.titleText.text = data.Title;
        c.minionPanel.descText.text = data.GetDescription();
        c.minionPanel.thumImge.SetThum(data.thum);

        MinionMergeInfoPanel merge = c.minionMergeInfoPanel;
        merge.mergeLvText.text = MinionGameStatePanel.GetMergeLevelText(0);
        merge.mergeDownButton.SetActive(false);
        merge.mergeUpButton.SetActive(true);
        var stats = data.GetDisplayMinionStats();
        for (int i = 0; i < merge.statPanels.Length; i++)
        {
            if (i < stats.Count)
                merge.statPanels[i].SetMinionStat(stats[i], 0, data.GetRandomRatio(stats[i].statType));
            else if (i == stats.Count)
                merge.statPanels[i].SetStat(StatType.CritChance, data.GetMinionStat(StatType.CritChance)?.GetValue<float>(0) ?? 0f);
            else if (i == stats.Count + 1)
                merge.statPanels[i].SetStat(StatType.CritPower, GameSetting.INIT_CRIT_POWER);
            else
                merge.statPanels[i].gameObject.SetActive(false);
        }

        var evo = data.GetEvolutions();
        if (evo != null && evo.Count > 0)
        {
            c.evolutionThumImage.SetThum(data.GetEvolvedSprite(evo[0].key) ?? data.thum);
            c.evolutionNameText.text = evo[0].Title;
            c.evolutionSelected?.SetActive(true);
            c.evolutionTooltip.SetActive(true);
            c.evolutionTooltipTitle.text = $"<b>{evo[0].Title}</b>";
            c.evolutionTooltipDesc.text = evo[0].Desc;
        }
        c.useButton.SetActive(true);
        c.usingObject.SetActive(false);
    }
}
