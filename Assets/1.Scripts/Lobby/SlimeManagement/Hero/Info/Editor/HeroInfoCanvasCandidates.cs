using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-10 사용자) 용사 정보 창(HeroInfoCanvas) 모양 후보 3종 — Layer Lab GUI Pro-MinimalGame(Theme_Dark) 부품으로 조립
//   1_Popup      : 가운데 팝업. 리본 제목(이름) · 왼쪽 초상화 + 오른쪽 레벨◀▶·설명 · 능력치 2열 · 스킬 3칸 가로
//   2_FullScreen : 전체 화면 (Layer Lab "Hero Detail" 화면 구성). 위 이름 · 가운데 큰 초상화 + 왼쪽 스킬 세로 · 아래 설명·능력치 2열 · 맨 아래 뒤로 버튼
//   3_CardSheet  : 아래에서 올라오는 시트. 카드 초상화 + 이름·레벨·설명 · 능력치 5칸 띠 · 스킬 목록(줄) + 아래 스킬 설명
// 셋 다 HeroInfoCanvas 필드(이름·그림·레벨·버튼·설명·스탯 5칸·스킬 3칸·말풍선)와 버튼(닫기·레벨·말풍선) 연결까지 끝난 상태로 저장
// 비교·적용 = Tools/UI/UI Picker (UiPickerWindow) → 고른 후보를 Lobby 씬 HeroInfoCanvas 자리에 복사본으로 교체
public static class HeroInfoCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/HeroInfoCanvas";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "용사 정보 창 (HeroInfoCanvas)",
        componentType = typeof(HeroInfoCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("HeroInfo_1_Popup", "1. 팝업 (리본 제목)"),
            ("HeroInfo_2_FullScreen", "2. 전체 화면 (큰 초상화)"),
            ("HeroInfo_3_CardSheet", "3. 아래 시트 (카드 + 스킬 목록)"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    // 색
    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color PANEL = Hex("2B2A2B");
    static readonly Color PANEL2 = Hex("3A3838");
    static readonly Color CARD = Hex("4A4544");
    static readonly Color LINE = Hex("413939");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD95A");

    [MenuItem("Tools/UI/HeroInfoCanvas/Create Candidates (3)")]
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
            Save(scene, "HeroInfo_1_Popup", BuildPopup);
            Save(scene, "HeroInfo_2_FullScreen", BuildFullScreen);
            Save(scene, "HeroInfo_3_CardSheet", BuildCardSheet);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroInfoCanvas] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<HeroInfoCanvas, RectTransform> build)
    {
        var go = new GameObject("HeroInfoCanvas", typeof(RectTransform));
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
        var c = go.AddComponent<HeroInfoCanvas>();
        build(c, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 팝업 =================
    static void BuildPopup(HeroInfoCanvas c, RectTransform root)
    {
        Dim(root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Deco", "Box").Center(0, 0, 1100, 1480);
        Block(box);

        RectTransform ribbon = Part(box, "Title_01_Deco_Yellow", "TitleRibbon")
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(780, 136));
        c.nameText = ribbon.GetComponentInChildren<TMP_Text>(true);
        c.nameText.name = "NameText";
        c.nameText.text = "용사 이름";
        c.nameText.fontSize = 58;
        c.nameText.enableAutoSizing = true;
        c.nameText.fontSizeMin = 36;
        c.nameText.fontSizeMax = 58;

        CloseButton(c, Part(box, "Button_Close_02", "CloseButton")
            .Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-62, -66), new Vector2(110, 113)).gameObject);

        RectTransform body = Node(box, "Body").Stretch(50, 50, 50, 120);

        // 위: 초상화 + 레벨·설명
        RectTransform frame = Part(body, "ItemFrame_01_Normal_Yellow", "Portrait").Top(-265, -10, 400, 400);
        c.thumImage = Img(frame, "HeroThum", null);
        c.thumImage.rectTransform.Stretch(44, 44, 44, 44);
        c.thumImage.preserveAspect = true;
        Badge(frame, new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(210, 58));

        LevelControl(c, body, 235, -10, 520);
        Image descBg = Img(body, "DescriptionBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        descBg.rectTransform.Top(235, -150, 520, 262);
        c.descText = DescText(descBg.transform, 28, new Vector4(24, 18, 24, 18));

        // 능력치 2열
        SectionHeader(body, -460, "KS_Stats", "능력치");
        StatGrid(c, body, -525, 1000, PANEL2);

        // 스킬 3칸 가로
        SectionHeader(body, -905, "Hero_SkillTitle", "스킬");
        RectTransform row = Node(body, "SkillSlots").Top(0, -970, 1000, 320);
        Layout<HorizontalLayoutGroup>(row.gameObject, 36, null, TextAnchor.UpperCenter);
        c.skillSlots = new HeroInfoSkillSlot[3];
        for (int i = 0; i < 3; i++)
            c.skillSlots[i] = SkillIconSlot(row, i, 300, 310, 210, 32);

        // 말풍선: 스킬 줄 바로 위로 펼쳐짐 (능력치 위를 덮음)
        Tooltip(c, body, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0, -955), 980);
    }

    // ================= 2. 전체 화면 =================
    static void BuildFullScreen(HeroInfoCanvas c, RectTransform root)
    {
        Image bg = Img(root, "Background", null, PANEL, true);
        bg.rectTransform.Stretch();

        // 위: 등급 표 + 이름 + 줄
        RectTransform top = Node(root, "Top").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1242, 330));
        Badge(top, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(240, 60));
        c.nameText = Label(top, "NameText", "용사 이름", 76, Color.white, TextAlignmentOptions.Center, true);
        c.nameText.rectTransform.Top(0, -135, 900, 110);
        Img(top, "LineDeco", "Title_LineDeco_02_s_White", LINE).rectTransform.Top(0, -262, 960, 31);

        // 가운데: 왼쪽 스킬 세로 · 큰 초상화 · 레벨
        RectTransform mid = Node(root, "Middle").Top(0, -330, 1242, 770);
        Image glow = Img(mid, "Glow", "FxCoreGlow", new Color(1f, 0.85f, 0.4f, 0.28f));
        glow.rectTransform.Center(120, 60, 760, 760);
        c.thumImage = Img(mid, "HeroThum", null);
        c.thumImage.rectTransform.Center(120, 60, 560, 560);
        c.thumImage.preserveAspect = true;
        Img(mid, "Shadow", "FxCoreGlow", new Color(0, 0, 0, 0.45f)).rectTransform.Center(120, -230, 420, 70);
        LevelControl(c, mid, 120, -305, 440, centerAnchor: true);

        RectTransform col = Node(mid, "SkillSlots").Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(60, 0), new Vector2(250, 740));
        Layout<VerticalLayoutGroup>(col.gameObject, 12, null, TextAnchor.MiddleCenter);
        c.skillSlots = new HeroInfoSkillSlot[3];
        for (int i = 0; i < 3; i++)
            c.skillSlots[i] = SkillIconSlot(col, i, 250, 236, 172, 28);

        // 아래: 설명 카드 + 능력치 2열
        Image lower = Img(root, "Lower", null, PANEL2);
        lower.rectTransform.Stretch(0, 155, 0, 1100);
        Image descCard = Img(lower.transform, "DescriptionBg", null, CARD);
        descCard.rectTransform.Top(0, -40, 1000, 300);
        TMP_Text descTitle = Label(descCard.transform, "DescTitle", "설명", 36, Color.white, TextAlignmentOptions.TopLeft, true);
        descTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -18), new Vector2(600, 50));
        descTitle.Key("Common_Desc");
        c.descText = DescText(descCard.transform, 28, new Vector4(30, 16, 30, 72));

        TMP_Text statTitle = Label(lower.transform, "StatTitle", "능력치", 40, Color.white, TextAlignmentOptions.Center, true);
        statTitle.rectTransform.Top(0, -372, 800, 60);
        statTitle.Key("KS_Stats");
        StatGrid(c, lower.rectTransform, -445, 1000, PANEL);

        // 말풍선: 설명 카드 자리를 덮음
        Tooltip(c, lower.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -30), 1020, 320);

        // 맨 아래 바 + 뒤로
        Image bar = Img(root, "Bottom", null, Hex("323030"), true);
        bar.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0, 155));
        bar.rectTransform.anchorMin = new Vector2(0, 0);
        bar.rectTransform.anchorMax = new Vector2(1, 0);
        bar.rectTransform.sizeDelta = new Vector2(0, 155);
        Image line = Img(bar.transform, "Line", null, DARK);
        line.rectTransform.anchorMin = new Vector2(0, 1);
        line.rectTransform.anchorMax = new Vector2(1, 1);
        line.rectTransform.pivot = new Vector2(0.5f, 1f);
        line.rectTransform.sizeDelta = new Vector2(0, 6);
        RectTransform back = Node(bar.transform, "BackButton").Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(170, 150));
        Part(back, "ArrowButton_03_Back", "Icon").Center(0, 0, 68, 96);
        NoRaycast(back.gameObject);
        CloseButton(c, back.gameObject);
    }

    // ================= 3. 아래 시트 =================
    static void BuildCardSheet(HeroInfoCanvas c, RectTransform root)
    {
        Dim(root, 0.75f);
        RectTransform sheet = Node(root, "Sheet");
        sheet.anchorMin = new Vector2(0, 0);
        sheet.anchorMax = new Vector2(1, 0);
        sheet.pivot = new Vector2(0.5f, 0f);
        sheet.anchoredPosition = Vector2.zero;
        sheet.sizeDelta = new Vector2(0, 1760);
        Part(sheet, "Popup_Box_01_DecoBorder", "Frame").Stretch(0, -60, 0, 0);
        Block(sheet);
        Img(sheet, "Grip", null, Hex("615652")).rectTransform.Top(0, -22, 160, 10);

        CloseButton(c, Part(sheet, "Button_Close_Square_02", "CloseButton")
            .Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-80, -70), new Vector2(100, 103)).gameObject);

        RectTransform content = Node(sheet, "Content").Stretch(70, 40, 70, 60);

        // 카드 초상화
        RectTransform card = Part(content, "CardFrame_02_Yellow", "HeroCard")
            .Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -30), new Vector2(360, 430));
        Transform cardImg = card.Find("Bg(Mask)/Image");
        c.thumImage = cardImg != null ? cardImg.GetComponent<Image>() : Img(card, "HeroThum", null);
        c.thumImage.name = "HeroThum";
        c.thumImage.rectTransform.Stretch(26, 26, 26, 26);
        c.thumImage.preserveAspect = true;
        c.thumImage.color = Color.white;
        ThumBackdropBuilder.Install(c.thumImage, false); // (2026-12-10) 뒤 빛·그림자·색 자동

        // 오른쪽: 표 · 이름 · 레벨 · 설명
        RectTransform right = Node(content, "Info").Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(400, -30), new Vector2(702, 430));
        Badge(right, new Vector2(0, 1), new Vector2(95, -28), new Vector2(190, 54));
        c.nameText = Label(right, "NameText", "용사 이름", 62, Color.white, TextAlignmentOptions.Left, true);
        c.nameText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -62), new Vector2(702, 90));
        c.nameText.enableAutoSizing = true;
        c.nameText.fontSizeMin = 36;
        c.nameText.fontSizeMax = 62;
        LevelControl(c, right, 0, -160, 702, leftAligned: true);
        Image descBg = Img(right, "DescriptionBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        descBg.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -255), new Vector2(702, 175));
        c.descText = DescText(descBg.transform, 26, new Vector4(20, 12, 20, 12));

        // 능력치 띠 (5칸)
        RectTransform strip = Node(content, "Stats").Top(0, -490, 1102, 160);
        Layout<HorizontalLayoutGroup>(strip.gameObject, 12, null, TextAnchor.MiddleCenter);
        c.statPanels = new HeroInfoStatPanel[5];
        for (int i = 0; i < 5; i++)
            c.statPanels[i] = StatChip(strip, HeroInfoCanvas.STATS[i]);

        // 스킬 목록
        SectionHeader(content, -690, "Hero_SkillTitle", "스킬", leftAligned: true);
        RectTransform list = Node(content, "SkillSlots").Top(0, -760, 1102, 540);
        Layout<VerticalLayoutGroup>(list.gameObject, 14, null, TextAnchor.UpperCenter);
        c.skillSlots = new HeroInfoSkillSlot[3];
        for (int i = 0; i < 3; i++)
            c.skillSlots[i] = SkillRowSlot(list, i, 1102, 170);

        // 말풍선 = 목록 아래 스킬 설명 칸
        Tooltip(c, content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -1320), 1102);
    }

    // ================= 공용 부품 =================
    static void Dim(RectTransform root, float alpha)
    {
        Image dim = Img(root, "Dim", null, new Color(0, 0, 0, alpha), true);
        dim.rectTransform.Stretch();
    }

    // 창 안을 눌러도 뒤로 안 새게
    static void Block(RectTransform rt)
    {
        Image hit = rt.gameObject.GetComponent<Image>() ?? rt.gameObject.AddComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        hit.raycastTarget = true;
    }

    static void CloseButton(HeroInfoCanvas c, GameObject go)
    {
        Graphic target = go.GetComponent<Graphic>();
        if (target == null)
        {
            Image hit = go.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            target = hit;
        }
        OnClick(go, c.CloseCanvas, target);
    }

    static void Badge(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform b = Part(parent, "Label_Tapered_01_Yellow", "HeroBadge").Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = "용사";
            t.fontSize = 32;
            t.Key("KSM_Tab_Hero");
        }
        NoRaycast(b.gameObject);
    }

    static void SectionHeader(Transform parent, float y, string key, string kr, bool leftAligned = false)
    {
        RectTransform h = Node(parent, $"Header_{kr}").Top(0, y, leftAligned ? 1102 : 1000, 56);
        TMP_Text t = Label(h, "Text", kr, 40, Color.white, leftAligned ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, true);
        t.Key(key);
        if (leftAligned)
        {
            t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(200, 56));
            Image l = Img(h, "Line", "LineFrame_01_s_White", LINE);
            l.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(150, 0), new Vector2(950, 9));
        }
        else
        {
            t.rectTransform.Center(0, 0, 300, 56);
            Img(h, "LineL", "LineFrame_01_s_White", LINE).rectTransform.Center(-320, 0, 300, 9);
            Img(h, "LineR", "LineFrame_01_s_White", LINE).rectTransform.Center(320, 0, 300, 9);
        }
    }

    // 레벨 ◀ N ▶ (위에 "레벨")
    static void LevelControl(HeroInfoCanvas c, Transform parent, float x, float y, float width, bool centerAnchor = false, bool leftAligned = false)
    {
        RectTransform lv = Node(parent, "LevelInfo");
        if (leftAligned)
            lv.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(width, 80));
        else if (centerAnchor)
            lv.Center(x, y, width, 130);
        else
            lv.Top(x, y, width, 130);

        TMP_Text title = Label(lv, "LevelTitle", "레벨", 28, GRAY, leftAligned ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
        title.Key("Hero_Level");
        Image numBg = Img(lv, "LevelBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        c.levelText = Label(numBg.transform, "LevelText", "1", 56, Color.white, TextAlignmentOptions.Center, true);
        c.levelText.rectTransform.Stretch();
        RectTransform down = Part(lv, "ArrowButton_02_Prev", "LevelDownButton");
        RectTransform up = Part(lv, "ArrowButton_02_Next", "LevelUpButton");

        if (leftAligned)
        {
            title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(130, 60));
            numBg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300, 0), new Vector2(200, 78));
            down.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(160, 0), new Vector2(46, 76));
            up.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440, 0), new Vector2(46, 76));
        }
        else
        {
            title.rectTransform.Top(0, 0, width, 40);
            numBg.rectTransform.Top(0, -46, 220, 82);
            down.Top(-185, -49, 46, 76);
            up.Top(185, -49, 46, 76);
        }
        // 누르기 쉽게 투명 판을 크게
        OnClick(BigHit(down, 120, 120), c.OnClickedLevelDown);
        OnClick(BigHit(up, 120, 120), c.OnClickedLevelUp);
        c.levelDownButton = down.gameObject;
        c.levelUpButton = up.gameObject;
    }

    static GameObject BigHit(RectTransform arrow, float w, float h)
    {
        Image hit = Img(arrow, "Hit", null, new Color(0, 0, 0, 0), true);
        hit.rectTransform.Center(0, 0, w, h);
        return arrow.gameObject;
    }

    static TMP_Text DescText(Transform parent, float size, Vector4 pad)
    {
        TMP_Text t = Label(parent, "DescText", "용사 설명\n\n<color=#FFD95A>정예 버프</color>  수치", size, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        t.rectTransform.Stretch(pad.x, pad.y, pad.z, pad.w);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = size;
        t.lineSpacing = -4;
        return t;
    }

    // 능력치 2열 (Layer Lab Hero Detail Stats 칸 모양)
    static void StatGrid(HeroInfoCanvas c, RectTransform parent, float y, float width, Color rowColor)
    {
        RectTransform grid = Node(parent, "StatGrid").Top(0, y, width, 336);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2((width - 16) / 2, 104);
        g.spacing = new Vector2(16, 12);
        g.childAlignment = TextAnchor.UpperLeft;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 2;
        c.statPanels = new HeroInfoStatPanel[5];
        for (int i = 0; i < 5; i++)
        {
            Image bg = Img(grid, "StatPanel", null, rowColor);
            var p = bg.gameObject.AddComponent<HeroInfoStatPanel>();
            p.thumImage = Img(bg.transform, "Thum", null);
            p.thumImage.sprite = StatData.GetThum(HeroInfoCanvas.STATS[i]);
            p.thumImage.preserveAspect = true;
            p.thumImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(64, 0), new Vector2(80, 80));
            p.titleText = Label(bg.transform, "TitleText", StatData.GetTitle(HeroInfoCanvas.STATS[i]), 24, GRAY, TextAlignmentOptions.BottomLeft);
            p.titleText.rectTransform.anchorMin = new Vector2(0, 0.5f);
            p.titleText.rectTransform.anchorMax = new Vector2(1, 1);
            p.titleText.rectTransform.offsetMin = new Vector2(122, 10);
            p.titleText.rectTransform.offsetMax = new Vector2(-12, -6);
            p.valueText = Label(bg.transform, "ValueText", "0", 38, Color.white, TextAlignmentOptions.TopLeft, true);
            p.valueText.rectTransform.anchorMin = new Vector2(0, 0);
            p.valueText.rectTransform.anchorMax = new Vector2(1, 0.5f);
            p.valueText.rectTransform.offsetMin = new Vector2(122, 4);
            p.valueText.rectTransform.offsetMax = new Vector2(-12, -2);
            c.statPanels[i] = p;
        }
    }

    // 능력치 작은 칸 (그림 · 값 · 이름 세로)
    static HeroInfoStatPanel StatChip(RectTransform parent, StatType st)
    {
        RectTransform chip = Part(parent, "BasicFrame_Rectangle_04_Border_Dark", "StatPanel");
        chip.sizeDelta = new Vector2(210, 160);
        NoRaycast(chip.gameObject);
        var p = chip.gameObject.AddComponent<HeroInfoStatPanel>();
        p.thumImage = Img(chip, "Thum", null);
        p.thumImage.sprite = StatData.GetThum(st);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Top(0, -10, 64, 64);
        p.valueText = Label(chip, "ValueText", "0", 34, Color.white, TextAlignmentOptions.Center, true);
        p.valueText.rectTransform.Top(0, -74, 200, 44);
        p.valueText.enableAutoSizing = true;
        p.valueText.fontSizeMin = 20;
        p.valueText.fontSizeMax = 34;
        p.titleText = Label(chip, "TitleText", StatData.GetTitle(st), 22, GRAY, TextAlignmentOptions.Center);
        p.titleText.rectTransform.Top(0, -118, 200, 32);
        return p;
    }

    // 스킬 칸: 네모 그림 + 아래 이름 (잠김 = 그림 아래 "🔒Lv.N")
    static HeroInfoSkillSlot SkillIconSlot(RectTransform parent, int idx, float w, float h, float frameSize, float nameSize)
    {
        RectTransform root = Node(parent, $"SkillSlot_{idx + 1}");
        root.sizeDelta = new Vector2(w, h);
        var slot = root.gameObject.AddComponent<HeroInfoSkillSlot>();

        RectTransform frame = Part(root, "SkillFrame_01", "SkillFrame").Top(0, -6, frameSize, frameSize);
        Sprite lockSprite = frame.Find("Lock1/Icon")?.GetComponent<Image>()?.sprite;
        Transform focus = frame.Find("Focus");
        foreach (string n in new[] { "Disabled", "Empty", "Lock1", "Lock2" })
            if (frame.Find(n) != null)
                Object.DestroyImmediate(frame.Find(n).gameObject);
        slot.thumImage = frame.Find("Normal/Bg(Mask)/Skill").GetComponent<Image>();
        slot.thumImage.name = "SkillThum";
        if (focus != null)
        {
            var frt = (RectTransform)focus;
            frt.Stretch(-8, -8, -8, -8);
            focus.GetComponent<Image>().color = GOLD;
            focus.SetAsLastSibling();
            slot.selectedObject = focus.gameObject;
            focus.gameObject.SetActive(false);
        }
        NoRaycast(frame.gameObject);

        slot.levelText = LockText(frame, lockSprite, frameSize * 0.2f);
        slot.levelText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(14, 8), new Vector2(frameSize, 44));

        slot.nameText = Label(root, "NameText", "스킬 이름", nameSize, Color.white, TextAlignmentOptions.Top, true);
        slot.nameText.rectTransform.Top(0, -frameSize - 14, w, h - frameSize - 14);
        slot.nameText.enableAutoSizing = true;
        slot.nameText.fontSizeMin = nameSize * 0.6f;
        slot.nameText.fontSizeMax = nameSize;

        slot.button = OnClick(root.gameObject, null);
        return slot;
    }

    // 스킬 줄: 왼쪽 그림 · 이름 · 단계 · 오른쪽 잠김 레벨 (Layer Lab ListFrame_02)
    static HeroInfoSkillSlot SkillRowSlot(RectTransform parent, int idx, float w, float h)
    {
        RectTransform root = Node(parent, $"SkillSlot_{idx + 1}");
        root.sizeDelta = new Vector2(w, h);
        var slot = root.gameObject.AddComponent<HeroInfoSkillSlot>();

        RectTransform bg = Part(root, "ListFrame_02", "Bg").Stretch();
        Transform focus = bg.Find("Focus");
        if (focus != null)
        {
            Tint(focus, "Border2", GOLD);
            slot.selectedObject = focus.gameObject;
            focus.gameObject.SetActive(false);
        }
        NoRaycast(bg.gameObject);

        RectTransform frame = Part(root, "SkillFrame_01", "SkillFrame").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(92, 0), new Vector2(140, 140));
        Sprite lockSprite = frame.Find("Lock1/Icon")?.GetComponent<Image>()?.sprite;
        foreach (string n in new[] { "Disabled", "Empty", "Lock1", "Lock2", "Focus" })
            if (frame.Find(n) != null)
                Object.DestroyImmediate(frame.Find(n).gameObject);
        slot.thumImage = frame.Find("Normal/Bg(Mask)/Skill").GetComponent<Image>();
        slot.thumImage.name = "SkillThum";
        NoRaycast(frame.gameObject);

        slot.nameText = Label(root, "NameText", "스킬 이름", 40, Color.white, TextAlignmentOptions.BottomLeft, true);
        slot.nameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0f), new Vector2(190, 2), new Vector2(680, 60));
        TMP_Text stage = Label(root, "StageText", idx == HeroSlimeAbility.COMMON_SKILL_INDEX ? "3단계 공용 스킬" : $"{idx + 1}단계 스킬",
            28, GRAY, TextAlignmentOptions.TopLeft);
        stage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1f), new Vector2(190, -6), new Vector2(680, 44));
        if (idx == HeroSlimeAbility.COMMON_SKILL_INDEX)
            stage.Key("Hero_SkillStageCommon");
        else
            stage.Key("Hero_SkillStage", (idx + 1).ToString());

        slot.levelText = LockText(root, lockSprite, 40);
        slot.levelText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, 0), new Vector2(130, 56));

        slot.button = OnClick(root.gameObject, null);
        return slot;
    }

    // "Lv.N" 글씨 + 왼쪽 자물쇠 (글씨와 함께 켜짐/꺼짐)
    static TMP_Text LockText(Transform parent, Sprite lockSprite, float lockSize)
    {
        TMP_Text t = Label(parent, "UnlockLvText", "Lv.4", 34, GOLD, TextAlignmentOptions.Center, true);
        Image icon = Img(t.transform, "Lock", null);
        icon.sprite = lockSprite;
        icon.color = Hex("D6D4D3");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-52, 2), new Vector2(Mathf.Max(36, lockSize), Mathf.Max(36, lockSize)));
        icon.gameObject.SetActive(lockSprite != null);
        return t;
    }

    // 스킬 정보 말풍선 (누르면 닫힘)
    static void Tooltip(HeroInfoCanvas c, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, float minHeight = 0)
    {
        RectTransform tip = Node(parent, "SkillTooltip").Place(anchor, pivot, pos, new Vector2(width, 200));
        Image hit = tip.gameObject.AddComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        RectTransform frame = Part(tip, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        NoRaycast(frame.gameObject);
        Layout<VerticalLayoutGroup>(tip.gameObject, 10, new RectOffset(56, 56, 46, 48), TextAnchor.UpperLeft, true, true);
        var fit = tip.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        if (minHeight > 0)
            tip.gameObject.AddComponent<LayoutElement>().minHeight = minHeight;

        c.skillTooltipTitle = Label(tip, "Title", "<b>스킬 이름</b>  <size=75%><color=#B8B8C8>1단계 스킬</color></size>", 42, Color.white, TextAlignmentOptions.Left, true);
        c.skillTooltipDesc = Label(tip, "Desc", "스킬 설명\n소모 에너지", 32, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        c.skillTooltip = tip.gameObject;
        OnClick(tip.gameObject, c.HideSkillTooltip, hit);
        tip.gameObject.SetActive(false);
    }

    // ================= 미리보기 예시 데이터 (실행 중 매니저 없이) =================
    public static void FillSample(GameObject go)
    {
        HeroInfoCanvas c = go.GetComponent<HeroInfoCanvas>();
        var heroes = SlimeGrowthSetting.Instance != null ? SlimeGrowthSetting.Instance.heroAbilities : null;
        AbilityData card = heroes?.FirstOrDefault(d => d != null && d.prefab is HeroSlimeAbility h && h.HeroDataKey == "Gunslinger")
                           ?? heroes?.FirstOrDefault(d => d != null && d.prefab is HeroSlimeAbility);
        if (c == null || card == null)
            return;
        var ability = (HeroSlimeAbility)card.prefab;
        HeroDataTable.HeroData hero = ability.HeroData;
        const int lv = 3;

        c.nameText.text = card.title;
        c.thumImage.sprite = card.thum;
        c.thumImage.enabled = card.thum != null;
        c.levelText.text = lv.ToString();
        c.levelUpButton.SetActive(true);
        c.levelDownButton.SetActive(true);
        if (hero != null)
        {
            string text = hero.Desc;
            if (hero.HasEliteBuff)
                text += $"\n\n<color=#FFD95A>{TranslateManager.GetText("HeroSelect_EliteBuff")}</color>  {ability.GetEliteBuffText(lv)}";
            c.descText.text = text;
        }
        for (int i = 0; i < c.statPanels.Length; i++)
        {
            float v = hero != null && hero.TryGetStat(HeroInfoCanvas.STATS[i], lv, out float s) ? s : 0f;
            c.statPanels[i].Set(HeroInfoCanvas.STATS[i], v);
        }
        for (int i = 0; i < c.skillSlots.Length; i++)
        {
            c.skillSlots[i].Bind(c, i);
            c.skillSlots[i].Refresh(ability, lv);
            c.skillSlots[i].SetSelected(i == 0);
        }
        c.skillTooltip.SetActive(true);
        c.skillTooltipTitle.text = $"<b>{ability.GetSkillName(0)}</b>  <size=75%><color=#B8B8C8>{HeroSlimeAbility.GetSkillStageName(0)}</color></size>";
        c.skillTooltipDesc.text = $"{ability.GetSkillDesc(0)}\n{ability.GetSkillCostText(0)}";
    }
}
