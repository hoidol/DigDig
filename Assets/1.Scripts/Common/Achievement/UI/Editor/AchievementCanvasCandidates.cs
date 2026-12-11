using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 로비 업적 창(AchievementCanvas) 모양 후보 3종 — Layer Lab 부품 조립
//   들어가는 것(지금 씬과 같은 연결): 탭 3개 [스테이지][용사][미니언](AchievementCategoryTapButton: focusObject·redDot)
//     · 스크롤 목록(content) + 칸 템플릿 1개(AchievementCell: 타이틀·대상·조건, 달성 전 = lockedObject, 달성 = achievedObject, 레드닷) · 닫기
//   칸 = 타이틀 업적 (보상 = 타이틀 이름, 썸네일 없음). 칸을 누르면 확인(레드닷 끔)
//   1_Popup : 리본 제목 팝업 + 탭 + 3열 카드 (달성 = 금빛 테두리·빛, 미달성 = 어둡게 + 자물쇠)
//   2_List  : 화면 전체 + 위 제목 띠·X + 탭 + 1열 줄 목록 (왼쪽 타이틀 배지 / 가운데 대상·조건 / 오른쪽 달성 체크)
//   3_Medal : 리본 팝업 + 탭 + 3열 메달 (둥근 메달 안 타이틀, 아래 대상·조건)
// 비교·적용 = Tools/UI/UI Picker (Lobby 씬)
public static class AchievementCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/AchievementCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("Achievement_1_Popup", "1. 리본 팝업 + 3열 카드"),
        ("Achievement_2_List", "2. 화면 전체 + 1열 줄 목록"),
        ("Achievement_3_Medal", "3. 리본 팝업 + 3열 메달"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "업적 창 (AchievementCanvas)",
        componentType = typeof(AchievementCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color CELL = Hex("2B2A2B");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");

    [MenuItem("Tools/UI/AchievementCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildPopup);
            Save(scene, FILES[1].file, BuildList);
            Save(scene, FILES[2].file, BuildMedal);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[AchievementCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, Lobby 씬)");
    }

    static void Save(Scene scene, string file, System.Action<AchievementCanvas, RectTransform> build)
    {
        var go = new GameObject("AchievementCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // 지금 씬과 같음
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<AchievementCanvas>();
        build(c, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 리본 팝업 + 3열 카드 =================
    static void BuildPopup(AchievementCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic", "Box").Center(0, 0, 1140, 1800);
        Hit(box.gameObject);
        Ribbon(box, "Title_01_Deco_Yellow", new Vector2(0, -6), new Vector2(760, 130));
        Close(c, box, new Vector2(1, 1), new Vector2(-50, -50), 100);

        Tabs(c, box, -150, 1020, 116);
        RectTransform list = Img(box, "AchievementList", "BasicFrame_Rectangle_01~04_Bg", DARK).rectTransform;
        list.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(1060, 1460));
        Scroll(c, list, new Vector2(320, 380), 3, 24);
        CardCell(c, new Vector2(320, 380));
    }

    // ================= 2. 화면 전체 + 1열 줄 목록 =================
    static void BuildList(AchievementCanvas c, RectTransform root)
    {
        Image bg = Img(root, "Panel", null, Hex("161517"), true);
        bg.rectTransform.Stretch();
        RectTransform safe = Node(bg.transform, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();

        Image head = Img(safe, "HeaderBar", "BasicFrame_Rectangle_01~04_Bg", DARK);
        head.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(1242, 170));
        Image trophy = Img(head.transform, "Icon", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50, 0), new Vector2(110, 110));
        TMP_Text title = Label(head.transform, "TitleText", "업적", 64, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(180, 0), new Vector2(700, 100));
        title.Key("Achievement_Title");
        Close(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-80, 0), 100);

        Tabs(c, safe, -200, 1140, 120);
        RectTransform list = Node(safe, "AchievementList");
        list.anchorMin = new Vector2(0, 0);
        list.anchorMax = new Vector2(1, 1);
        list.offsetMin = new Vector2(40, 40);
        list.offsetMax = new Vector2(-40, -350);
        Scroll(c, list, new Vector2(1140, 170), 1, 16);
        RowCell(c, new Vector2(1140, 170));
    }

    // ================= 3. 리본 팝업 + 3열 메달 =================
    static void BuildMedal(AchievementCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Blue", "Box").Center(0, 0, 1140, 1800);
        Hit(box.gameObject);
        Ribbon(box, "Title_01_Deco_Blue", new Vector2(0, -6), new Vector2(760, 130));
        Close(c, box, new Vector2(1, 1), new Vector2(-50, -50), 100);

        Tabs(c, box, -150, 1020, 116);
        RectTransform list = Node(box, "AchievementList").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(1060, 1460));
        Scroll(c, list, new Vector2(330, 420), 3, 20);
        MedalCell(c, new Vector2(330, 420));
    }

    // ================= 공용 =================
    static void DimClose(AchievementCanvas c, RectTransform root, float alpha)
    {
        Image dim = Dim(root, alpha);
        OnClick(dim.gameObject, c.CloseCanvas, dim);
    }

    static void Close(AchievementCanvas c, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(parent, "CloseButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 30, size + 30));
        RectTransform art = Part(b, "Button_Close_Circle_01", "Art");
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = Vector2.zero;
        art.localScale = Vector3.one * (size / Mathf.Max(1f, art.sizeDelta.y));
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
        NoRaycast(art.gameObject);
        OnClick(b.gameObject, c.CloseCanvas, Hit(b.gameObject));
    }

    static void Ribbon(RectTransform box, string prefab, Vector2 pos, Vector2 size)
    {
        RectTransform ribbon = Part(box, prefab, "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = "업적";
            t.fontSize = 60;
            t.Key("Achievement_Title");
        }
        NoRaycast(ribbon.gameObject);
    }

    // 탭 3개: Layer Lab Tab_03 (Focus = 선택 표시, Alert_Dot = 레드닷)
    static void Tabs(AchievementCanvas c, RectTransform parent, float y, float width, float h)
    {
        RectTransform row = Node(parent, "Category").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(width, h));
        var l = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        l.spacing = 14;
        l.childControlWidth = l.childControlHeight = true;
        l.childForceExpandWidth = l.childForceExpandHeight = true;
        (AchievementTab tab, string name, string key, string kr)[] tabs =
        {
            (AchievementTab.Stage, "StageTabButton", "Achievement_Tab_Stage", "스테이지"),
            (AchievementTab.Hero, "HeroTabButton", "Achievement_Tab_Hero", "용사"),
            (AchievementTab.Minion, "MinionTabButton", "Achievement_Tab_Minion", "미니언"),
        };
        c.tabButtons = new AchievementCategoryTapButton[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            RectTransform b = Node(row, tabs[i].name);
            Button btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = Hit(b.gameObject);
            RectTransform art = Part(b, "Tab_03", "Tab_03").Stretch();
            foreach (TMP_Text old in art.GetComponentsInChildren<TMP_Text>(true))
                Object.DestroyImmediate(old.gameObject);
            foreach (Button inner in art.GetComponentsInChildren<Button>(true))
                Object.DestroyImmediate(inner);
            NoRaycast(art.gameObject);
            TMP_Text t = Label(b, "Text (TMP)", tabs[i].kr, 46, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(10, 6, 10, 10);
            t.enableAutoSizing = true;
            t.fontSizeMin = 24;
            t.fontSizeMax = 46;
            t.Key(tabs[i].key);
            var tb = b.gameObject.AddComponent<AchievementCategoryTapButton>();
            tb.tab = tabs[i].tab;
            tb.button = btn;
            tb.focusObject = FindChild(art, "Focus");
            GameObject dot = FindChild(art, "Alert_Dot_01_Red");
            if (dot == null)
            {
                Image d = Img(b, "RedDot", "Alert_Dot_01_Red");
                d.rectTransform.Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-16, -16), new Vector2(46, 46));
                dot = d.gameObject;
            }
            dot.SetActive(false);
            tb.redDot = dot;
            if (tb.focusObject != null)
                tb.focusObject.SetActive(i == 0);
            c.tabButtons[i] = tb;
        }
    }

    static GameObject FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t.gameObject;
        return null;
    }

    // 스크롤 + Contents(GridLayoutGroup, 세로로 늘어남)
    static void Scroll(AchievementCanvas c, RectTransform area, Vector2 cell, int columns, float spacing)
    {
        RectTransform view = Node(area, "Slots_Scroll").Stretch(18, 18, 18, 18);
        Hit(view.gameObject);
        view.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Node(view, "Contents");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var g = content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = new Vector2(spacing, spacing);
        g.padding = new RectOffset(0, 0, 14, 14);
        g.childAlignment = TextAnchor.UpperCenter;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = columns;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.viewport = view;
        sr.content = content;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.scrollSensitivity = 30;
        c.content = content;
    }

    static AchievementCell NewCell(AchievementCanvas c, Vector2 size, out RectTransform rt)
    {
        Image bg = Img(c.content, "AchievementCell_Template", "BasicFrame_Rectangle_01~04_Bg", CELL, true); // 누르면 확인 → raycast 필요
        rt = bg.rectTransform;
        rt.sizeDelta = size;
        var cell = bg.gameObject.AddComponent<AchievementCell>();
        c.cellTemplate = cell;
        return cell;
    }

    static TMP_Text Text(RectTransform parent, string name, string kr, float font, Color color, float yMin, float yMax, bool outline)
    {
        TMP_Text t = Label(parent, name, kr, font, color, TextAlignmentOptions.Center, outline);
        t.rectTransform.anchorMin = new Vector2(0, yMin);
        t.rectTransform.anchorMax = new Vector2(1, yMax);
        t.rectTransform.offsetMin = new Vector2(14, 0);
        t.rectTransform.offsetMax = new Vector2(-14, 0);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = font;
        return t;
    }

    static GameObject RedDot(RectTransform parent, Vector2 pos)
    {
        Image d = Img(parent, "RedDot", "Alert_Dot_01_Red");
        d.rectTransform.Place(Vector2.one, new Vector2(0.5f, 0.5f), pos, new Vector2(52, 52));
        d.gameObject.SetActive(false);
        return d.gameObject;
    }

    // 미달성 덮개: 어둡게 + 자물쇠
    static GameObject Locked(RectTransform parent, float lockSize, Vector2 lockAnchor, Vector2 lockPos)
    {
        Image l = Img(parent, "Locked", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.55f));
        l.rectTransform.Stretch();
        Image icon = Img(l.transform, "Lock", "Icon_Lock", new Color(1, 1, 1, 0.8f));
        icon.preserveAspect = true;
        icon.rectTransform.Place(lockAnchor, new Vector2(0.5f, 0.5f), lockPos, new Vector2(lockSize, lockSize));
        return l.gameObject;
    }

    // 1번 카드: 위 타이틀(크게) · 대상 · 조건. 달성 = 금빛 테두리 + 빛
    static void CardCell(AchievementCanvas c, Vector2 size)
    {
        AchievementCell cell = NewCell(c, size, out RectTransform rt);
        RectTransform ach = Node(rt, "Achieved").Stretch();
        Image glow = Img(ach, "Glow", "FxCoreGlow", new Color(1f, 0.82f, 0.3f, 0.22f));
        glow.rectTransform.Center(0, 70, 300, 300);
        Image frame = Img(ach, "Frame", "ItemFrame_01_White_Glow", GOLD);
        frame.rectTransform.Stretch(-6, -6, -6, -6);
        cell.achievedObject = ach.gameObject;
        Image band = Img(rt, "TitleBand", "BasicFrame_Rectangle_01~04_Bg", DARK);
        band.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(size.x - 40, 150));
        cell.titleText = Text(band.rectTransform, "TitleText", "참용사", 52, GOLD, 0, 1, true);
        cell.targetText = Text(rt, "TargetText", "기사", 38, Color.white, 0.3f, 0.5f, true);
        cell.descText = Text(rt, "DescText", "Lv.12 달성", 28, GRAY, 0.06f, 0.3f, false);
        cell.lockedObject = Locked(rt, 50, new Vector2(1, 0), new Vector2(-36, 36));
        cell.redDot = RedDot(rt, new Vector2(-14, -14));
        cell.gameObject.SetActive(false);
    }

    // 2번 줄: 왼쪽 타이틀 배지 / 가운데 대상(크게)·조건 / 오른쪽 달성 체크
    static void RowCell(AchievementCanvas c, Vector2 size)
    {
        AchievementCell cell = NewCell(c, size, out RectTransform rt);
        RectTransform ach = Node(rt, "Achieved").Stretch();
        Image tint = Img(ach, "Tint", "BasicFrame_Rectangle_01~04_Bg", new Color(1f, 0.82f, 0.3f, 0.12f));
        tint.rectTransform.Stretch();
        Image bar = Img(ach, "Bar", "RoundSquareBody", GOLD);
        bar.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(8, size.y - 30));
        Image check = Img(ach, "Check", "check_round", Hex("7BD957"));
        check.preserveAspect = true;
        check.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-90, 0), new Vector2(96, 96));
        cell.achievedObject = ach.gameObject;

        Image badge = Img(rt, "TitleBadge", "BasicFrame_Rectangle_01~04_Bg", DARK);
        badge.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(300, 130));
        cell.titleText = Text(badge.rectTransform, "TitleText", "참용사", 50, GOLD, 0, 1, true);
        TMP_Text target = Label(rt, "TargetText", "기사", 46, Color.white, TextAlignmentOptions.BottomLeft, true);
        target.rectTransform.anchorMin = new Vector2(0, 0.5f);
        target.rectTransform.anchorMax = new Vector2(1, 1);
        target.rectTransform.offsetMin = new Vector2(350, 8);
        target.rectTransform.offsetMax = new Vector2(-180, -14);
        target.enableAutoSizing = true;
        target.fontSizeMin = 22;
        target.fontSizeMax = 46;
        cell.targetText = target;
        TMP_Text desc = Label(rt, "DescText", "Lv.12 달성", 32, GRAY, TextAlignmentOptions.TopLeft);
        desc.rectTransform.anchorMin = new Vector2(0, 0);
        desc.rectTransform.anchorMax = new Vector2(1, 0.5f);
        desc.rectTransform.offsetMin = new Vector2(350, 12);
        desc.rectTransform.offsetMax = new Vector2(-180, -10);
        desc.enableAutoSizing = true;
        desc.fontSizeMin = 18;
        desc.fontSizeMax = 32;
        cell.descText = desc;
        cell.lockedObject = Locked(rt, 76, new Vector2(1, 0.5f), new Vector2(-90, 0));
        cell.redDot = RedDot(rt, new Vector2(-16, -16));
        cell.gameObject.SetActive(false);
    }

    // 3번 메달: 둥근 메달 안 타이틀 / 아래 대상·조건. 달성 = 금색 메달 + 빛
    static void MedalCell(AchievementCanvas c, Vector2 size)
    {
        AchievementCell cell = NewCell(c, size, out RectTransform rt);
        cell.GetComponent<Image>().color = new Color(0, 0, 0, 0); // 칸 바탕 없음 (메달만)
        Image medal = Img(rt, "Medal", "BasicFrame_Circle_H70_White_Bg", Hex("3A3838"));
        medal.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(250, 250));
        Image ring = Img(medal.transform, "Ring", "BasicFrame_Circle_H70_White_Border", Hex("6B6461"));
        ring.rectTransform.Stretch();
        RectTransform ach = Node(medal.transform, "Achieved").Stretch();
        Image glow = Img(ach, "Glow", "FxCoreGlow", new Color(1f, 0.82f, 0.3f, 0.5f));
        glow.rectTransform.Center(0, 0, 380, 380);
        glow.transform.SetAsFirstSibling();
        Image gold = Img(ach, "GoldRing", "BasicFrame_Circle_H70_White_Border", GOLD);
        gold.rectTransform.Stretch(-4, -4, -4, -4);
        Image inner = Img(ach, "GoldFill", "BasicFrame_Circle_H70_White_Bg", new Color(0.55f, 0.4f, 0.1f, 0.85f));
        inner.rectTransform.Stretch(12, 12, 12, 12);
        cell.achievedObject = ach.gameObject;
        cell.titleText = Text(medal.rectTransform, "TitleText", "참용사", 50, Color.white, 0.2f, 0.8f, true);
        cell.targetText = Text(rt, "TargetText", "기사", 38, Color.white, 0.18f, 0.36f, true);
        cell.descText = Text(rt, "DescText", "Lv.12 달성", 28, GRAY, 0f, 0.18f, false);
        Image lockDim = Img(medal.transform, "Locked", "BasicFrame_Circle_H70_White_Bg", new Color(0, 0, 0, 0.55f));
        lockDim.rectTransform.Stretch();
        Image lockIcon = Img(lockDim.transform, "Lock", "Icon_Lock", new Color(1, 1, 1, 0.8f));
        lockIcon.preserveAspect = true;
        lockIcon.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(60, 60));
        cell.lockedObject = lockDim.gameObject;
        cell.redDot = RedDot(rt, new Vector2(-50, -24));
        cell.gameObject.SetActive(false);
    }

    // ================= 미리보기 예시 (용사 탭: 달성 2 · 미달성, 새로 달성 1) =================
    public static void FillSample(GameObject go)
    {
        var c = go.GetComponent<AchievementCanvas>();
        if (c == null || c.cellTemplate == null)
            return;
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
            {
                try
                {
                    string s = TranslateManager.GetText(tt.key);
                    if (!string.IsNullOrEmpty(s) && !s.StartsWith("*")) tt.text.text = s;
                }
                catch { }
            }
        (string title, string target, string desc, bool done, bool isNew)[] rows =
        {
            ("참용사", "기사", "Lv.12 달성", true, true),
            ("참용사", "레인저", "Lv.12 달성", true, false),
            ("참용사", "화염 마법사", "Lv.12 달성", false, false),
            ("참용사", "드래곤 슬레이어", "Lv.12 달성", false, false),
            ("참용사", "네크로맨서", "Lv.12 달성", false, false),
            ("신화", "슬라임", "용사가 되지 않고 슬라임으로 클리어", false, false),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            AchievementCell cell = Object.Instantiate(c.cellTemplate, c.content);
            cell.name = $"AchievementCell_{i}";
            cell.gameObject.SetActive(true);
            cell.titleText.text = rows[i].title;
            cell.targetText.text = rows[i].target;
            cell.descText.text = rows[i].desc;
            cell.lockedObject.SetActive(!rows[i].done);
            cell.achievedObject.SetActive(rows[i].done);
            cell.redDot.SetActive(rows[i].isNew);
        }
        for (int i = 0; i < c.tabButtons.Length; i++)
        {
            if (c.tabButtons[i].focusObject != null)
                c.tabButtons[i].focusObject.SetActive(i == 1);
            if (c.tabButtons[i].redDot != null)
                c.tabButtons[i].redDot.SetActive(i == 1);
        }
    }
}
