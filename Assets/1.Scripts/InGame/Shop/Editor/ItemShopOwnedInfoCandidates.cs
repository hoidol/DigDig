using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-15 사용자) 상점 보유 아이템 설명 창(ItemShopOwnedInfo) 모양 후보 3종 — ItemShopCanvas 안 부품만 교체 (UI Picker componentType)
//   공통(코드 연결): 썸네일(thumImage) · 등급(gradeText·gradeImage) · 이름(nameText) · [버리기](discardButton) · 설명(descText)
//     · 닫기(closeButton) · 바깥 누르면 닫기(dimButton). 루트 = 상점 캔버스를 꽉 채운 판
// (2026-12-15 사용자) 합성 정보 추가: 판 = 세로 레이아웃 + 높이 자동(꺼진 칸 묶음은 자리 없음)
//   순서 = 머리(썸네일·등급·이름) → [재료](recipeGroup, 레어만) → 설명 → [만들 수 있는 아이템](craftGroup, 일반·레어)
//   목록 칸 = cellTemplate(ItemInfoCell, 재료 목록 안에 꺼 둠, 두 목록이 복사해서 씀) · [뒤로](backButton, X 옆)
// (2026-12-15 사용자) 목록 칸 아래 재료 줄(MaterialRow: 작은 재료 그림 + 보유 체크) — [만들 수 있는 아이템] 목록만 보임, 그 목록 칸 높이 + MATERIAL_ROW_H
//   이미 씬에 적용한 창에 추가 = 메뉴 Tools/UI/ItemShopOwnedInfo/Add Material Row To Scene
//   1_Popup  : 가운데 팝업 — 머리 오른쪽 아래 [버리기], 목록 = 가로 5칸
//   2_Sheet  : 아래 시트(위 상점이 보임) — 머리 줄 아래 넓은 [버리기] 띠, 목록 = 가로 6칸
//   3_Card   : 세로 카드 — 큰 아이콘 → [버리기] → 목록 3칸 → [닫기]
// 비교·적용 = Tools/UI/UI Picker "상점 보유 아이템 설명" (InGame 씬, 없으면 ItemShopCanvas 맨 뒤 자식으로 추가 + ownedInfo 연결)
public static class ItemShopOwnedInfoCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/ItemShopOwnedInfo";
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";
    const string BORDER = "Popup_Box_01~03_White_Border";

    static readonly (string file, string label)[] FILES =
    {
        ("OwnedInfo_1_Popup", "1. 가운데 팝업 (머리 [버리기], 재료·만들 수 있는 것 가로 5칸)"),
        ("OwnedInfo_2_Sheet", "2. 아래 시트 (넓은 [버리기] 띠, 목록 가로 6칸)"),
        ("OwnedInfo_3_Card", "3. 세로 카드 (큰 아이콘 → [버리기] → 목록 3칸 → 닫기)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "상점 보유 아이템 설명 (ItemShopOwnedInfo)",
        componentType = typeof(ItemShopOwnedInfo),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "[씬에 적용] = InGame 씬 ItemShopCanvas 안의 설명 창을 이 후보로 교체 (없으면 ItemShopCanvas 맨 뒤 자식으로 추가 + ownedInfo 연결). 씬 저장은 직접. 미리보기 = 레어 예시(재료 3 + 설명 + 만들 수 있는 것 2)",
    };

    static readonly Color PANEL = Hex("2A2828");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color DESC_BG = new Color(0, 0, 0, 0.35f);
    static readonly Color SECTION = Hex("E8C27A");

    public enum Style { Popup, Sheet, Card }

    const float NAME_H = 70;          // 칸 이름 줄 높이
    const float MATERIAL_ROW_H = 64;  // 재료 줄 높이 (작은 그림 52 + 여백)
    const float MATERIAL_ICON = 52;

    [MenuItem("Tools/UI/ItemShopOwnedInfo/Create Candidates (3)")]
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
            for (int i = 0; i < FILES.Length; i++)
            {
                Style style = (Style)i;
                SavePart(scene, $"{FOLDER}/{FILES[i].file}.prefab", "ItemShopOwnedInfo", root => Build(root, style));
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemShopOwnedInfo] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    // ItemShopCanvas 후보 빌더도 기본 모양(1_Popup)으로 같이 넣음
    public static ItemShopOwnedInfo Build(RectTransform root, Style style)
    {
        root.Stretch();
        var info = root.gameObject.AddComponent<ItemShopOwnedInfo>();
        Image dim = Dim(root, style == Style.Sheet ? 0.45f : 0.7f);
        info.dimButton = dim.gameObject.AddComponent<Button>();
        info.dimButton.targetGraphic = dim;
        info.dimButton.transition = Selectable.Transition.None;
        switch (style)
        {
            case Style.Popup: BuildPopup(info, root); break;
            case Style.Sheet: BuildSheet(info, root); break;
            default: BuildCard(info, root); break;
        }
        return info;
    }

    // ================= 1. 가운데 팝업 =================
    static void BuildPopup(ItemShopOwnedInfo info, RectTransform root)
    {
        const float W = 960;
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic", "Panel").Center(0, 60, W, 800);
        foreach (TMP_Text old in box.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        Hit(box.gameObject);
        foreach (Transform deco in box) // 팝업 틀 프리팹의 장식 자식은 레이아웃에서 뺌 (자리 그대로)
            Ignore(deco.gameObject);
        Column(box, new RectOffset(60, 60, 50, 60), 26);
        Close(info, box, new Vector2(1, 1), new Vector2(-50, -50), 90);
        Back(info, box, new Vector2(1, 1), new Vector2(-160, -50), 90);

        // 머리: 아이콘 + 등급·이름, 오른쪽 아래 [버리기]
        RectTransform head = Row(box, "Header", 240);
        Icon(info, head, new Vector2(0, 1), new Vector2(0, -10), 220, false);
        info.gradeText = Text(head, "GradeText", "희귀", 34, Color.white, TextAlignmentOptions.Left, false);
        info.gradeText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(260, -30), new Vector2(380, 50));
        info.nameText = Text(head, "NameText", "아이템 이름", 56, Color.white, TextAlignmentOptions.Left, true);
        info.nameText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(260, -80), new Vector2(560, 64));
        AutoSize(info.nameText, 30);
        info.discardButton = Discard(head, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0, 10), new Vector2(240, 96), 42);

        Section(info, box, true, 5, 150, false);
        Desc(info, box, 36);
        Section(info, box, false, 5, 150, false);
    }

    // ================= 2. 아래 시트 =================
    static void BuildSheet(ItemShopOwnedInfo info, RectTransform root)
    {
        const float W = 1262;
        Image sheet = Img(root, "Panel", BOX, Hex("1E1D22"), true);
        sheet.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -30), new Vector2(W, 860));
        RectTransform s = sheet.rectTransform;
        Column(s, new RectOffset(0, 0, 12, 70), 24);
        Image grade = Img(s, "GradeBar", BOX, Color.white);
        grade.rectTransform.Top(0, 0, W, 12);
        Ignore(grade.gameObject);
        info.gradeImage = grade;

        Image head = Img(s, "HeaderBar", BOX, Hex("141318"));
        AddHeight(head.gameObject, 220);
        RectTransform h = head.rectTransform;
        Icon(info, h, new Vector2(0, 0.5f), new Vector2(60, 0), 180, true);
        info.gradeText = Text(h, "GradeText", "희귀", 32, Color.white, TextAlignmentOptions.Left, false);
        info.gradeText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(270, 40), new Vector2(600, 50));
        info.nameText = Text(h, "NameText", "아이템 이름", 54, Color.white, TextAlignmentOptions.Left, true);
        info.nameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(270, -22), new Vector2(640, 80));
        AutoSize(info.nameText, 30);
        Close(info, h, new Vector2(1, 0.5f), new Vector2(-90, 0), 90);
        Back(info, h, new Vector2(1, 0.5f), new Vector2(-210, 0), 90);

        // 넓은 [버리기] 띠 (양옆 70 여백)
        RectTransform discardRow = Row(s, "DiscardRow", 110);
        info.discardButton = Discard(discardRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W - 140, 110), 46);

        RectTransform body = Node(s, "Body");
        Column(body, new RectOffset(70, 70, 0, 0), 24, fit: false);
        Section(info, body, true, 6, 160, false);
        Desc(info, body, 38);
        Section(info, body, false, 6, 160, false);
    }

    // ================= 3. 세로 카드 =================
    static void BuildCard(ItemShopOwnedInfo info, RectTransform root)
    {
        const float W = 680;
        RectTransform card = Node(root, "Panel").Center(0, 40, W, 1180);
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = PANEL;
        bg.raycastTarget = true;
        Column(card, new RectOffset(40, 40, 50, 40), 24);
        Image border = Img(card, "Border", BORDER, Color.white);
        border.rectTransform.Stretch(-6, -6, -6, -6);
        Ignore(border.gameObject);
        info.gradeImage = border; // 등급 색 테두리
        Back(info, card, new Vector2(0, 1), new Vector2(70, -70), 90);

        RectTransform head = Row(card, "Header", 440);
        Icon(info, head, new Vector2(0.5f, 1), new Vector2(-140, 0), 280, true, center: true);
        info.gradeText = Text(head, "GradeText", "희귀", 34, Color.white, TextAlignmentOptions.Center, false);
        info.gradeText.rectTransform.Top(0, -300, W - 80, 46);
        info.nameText = Text(head, "NameText", "아이템 이름", 54, Color.white, TextAlignmentOptions.Center, true);
        info.nameText.rectTransform.Top(0, -350, W - 80, 76);
        AutoSize(info.nameText, 30);

        RectTransform discardRow = Row(card, "DiscardRow", 104);
        info.discardButton = Discard(discardRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W - 160, 104), 44);

        Section(info, card, true, 3, 170, true);
        Desc(info, card, 34);
        Section(info, card, false, 3, 170, true);

        // 아래 [닫기]
        RectTransform closeRow = Row(card, "CloseRow", 100);
        Button close = ArtButton(closeRow, "CloseButton", "Button_01_Gray", 300, 100, out RectTransform inner);
        ((RectTransform)close.transform).Center(0, 0, 300, 100);
        TMP_Text t = Label(inner, "Text (TMP)", "닫기", 42, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(8, 8, 8, 8);
        t.Key("Common_Close");
        info.closeButton = close;
    }

    // ================= 레이아웃 =================
    // 세로로 쌓는 판. fit = 높이를 내용에 맞춤 (판 자신), 안쪽 묶음은 부모 레이아웃이 높이를 정함
    static void Column(RectTransform rt, RectOffset pad, float spacing, bool fit = true)
    {
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = pad;
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true; // 줄마다 판 폭을 꽉 채움 (안 채우면 내용 없는 머리 줄 폭이 0)
        v.childForceExpandHeight = false;
        if (fit)
            rt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    // 고정 높이 줄 (안은 자유 배치)
    static RectTransform Row(RectTransform parent, string name, float height)
    {
        RectTransform r = Node(parent, name);
        AddHeight(r.gameObject, height);
        return r;
    }

    static void AddHeight(GameObject go, float height)
    {
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
    }

    static void Ignore(GameObject go) => go.AddComponent<LayoutElement>().ignoreLayout = true;

    // [재료] / [만들 수 있는 아이템] 묶음: 제목 + 격자 목록. 재료 목록 안에 칸 템플릿(꺼 둠)
    static void Section(ItemShopOwnedInfo info, RectTransform parent, bool recipe, int columns, float cell, bool center)
    {
        RectTransform group = Node(parent, recipe ? "RecipeGroup" : "CraftGroup");
        Column(group, new RectOffset(), 12, fit: false);

        TMP_Text title = Text(group, "Title", recipe ? "이 아이템을 만들기 위한 아이템" : "이 아이템으로 만들 수 있는 아이템",
            36, SECTION, center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, true);
        AddHeight(title.gameObject, 50);
        title.Key(recipe ? "ItemInfo_Recipe" : "ItemInfo_Craftable");

        RectTransform list = Node(group, recipe ? "RecipeList" : "CraftList");
        var grid = list.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(cell, cell + NAME_H + (recipe ? 0 : MATERIAL_ROW_H)); // 만들 수 있는 것 = 재료 줄만큼 더 높게
        grid.spacing = new Vector2(18, 18);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        grid.childAlignment = center ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;

        if (recipe)
        {
            info.recipeGroup = group.gameObject;
            info.recipeContainer = list;
            info.cellTemplate = Cell(list, cell);
            info.cellTemplate.gameObject.SetActive(false);
        }
        else
        {
            info.craftGroup = group.gameObject;
            info.craftContainer = list;
        }
    }

    // 목록 칸: 아이콘(등급 색 테두리) + 보유 체크 + 이름 → 누르면 그 아이템 정보로
    static ItemInfoCell Cell(RectTransform parent, float size)
    {
        RectTransform c = Node(parent, "CellTemplate");
        c.sizeDelta = new Vector2(size, size + NAME_H);
        var cell = c.gameObject.AddComponent<ItemInfoCell>();
        Image hit = Hit(c.gameObject);
        cell.button = c.gameObject.AddComponent<Button>();
        cell.button.targetGraphic = hit;

        Image iconBg = Img(c, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        iconBg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(size, size));
        Image grade = Img(iconBg.transform, "Grade", BORDER, Color.white);
        grade.rectTransform.Stretch(-4, -4, -4, -4);
        cell.gradeImage = grade;
        cell.thumImage = Img(iconBg.transform, "Thum", null);
        cell.thumImage.preserveAspect = true;
        cell.thumImage.rectTransform.Center(0, 0, size * 0.72f, size * 0.72f);

        Image check = Img(iconBg.transform, "OwnedMark", "Icon_Check", Hex("7CF07C"));
        check.preserveAspect = true;
        check.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-14, -14), new Vector2(54, 54));
        cell.ownedMark = check.gameObject;

        cell.nameText = Text(c, "NameText", "아이템", 28, Color.white, TextAlignmentOptions.Top, true);
        cell.nameText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -(size + 4)), new Vector2(size + 16, 66)); // 위 기준 (아래에 재료 줄)
        cell.nameText.textWrappingMode = TextWrappingModes.NoWrap; // 긴 이름은 두 줄 대신 글씨를 줄임
        AutoSize(cell.nameText, 18);
        MaterialRow(cell, size);
        return cell;
    }

    // (2026-12-15 사용자) 칸 아래 재료 줄: 가운데 정렬 가로 나열, 작은 그림 템플릿 1개(꺼 둠) — 그림 = 등급 테두리 + 썸네일 + 작은 체크
    static void MaterialRow(ItemInfoCell cell, float size)
    {
        RectTransform row = Node(cell.transform, "MaterialRow");
        row.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -(size + NAME_H)), new Vector2(size + 40, MATERIAL_ROW_H));
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 6;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        RectTransform t = Node(row, "MaterialTemplate");
        t.sizeDelta = new Vector2(MATERIAL_ICON, MATERIAL_ICON);
        var icon = t.gameObject.AddComponent<ItemMaterialIcon>();
        Image bg = Img(t, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        bg.rectTransform.Stretch();
        Image grade = Img(t, "Grade", BORDER, Color.white);
        grade.rectTransform.Stretch(-2, -2, -2, -2);
        icon.gradeImage = grade;
        icon.thumImage = Img(t, "Thum", null);
        icon.thumImage.preserveAspect = true;
        icon.thumImage.rectTransform.Center(0, 0, MATERIAL_ICON * 0.74f, MATERIAL_ICON * 0.74f);
        Image check = Img(t, "OwnedMark", "Icon_Check", Hex("7CF07C"));
        check.preserveAspect = true;
        check.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-6, -6), new Vector2(26, 26));
        icon.ownedMark = check.gameObject;
        t.gameObject.SetActive(false);

        cell.materialRow = row.gameObject;
        cell.materialContainer = row;
        cell.materialTemplate = icon;
        row.gameObject.SetActive(false);
    }

    // (2026-12-15 사용자) 이미 씬에 적용한 설명 창에 재료 줄 추가: 칸 템플릿에 MaterialRow + 이름 위 기준 + [만들 수 있는 아이템] 목록 칸 높이 늘림
    [MenuItem("Tools/UI/ItemShopOwnedInfo/Add Material Row To Scene")]
    public static void AddMaterialRowToScene()
    {
        ClearCache();
        ItemShopOwnedInfo info = Resources.FindObjectsOfTypeAll<ItemShopOwnedInfo>()
            .FirstOrDefault(x => x.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(x));
        if (info == null || info.cellTemplate == null)
        {
            Debug.LogWarning("[ItemShopOwnedInfo] 열린 씬에 설명 창(cellTemplate 연결) 없음 → InGame 씬을 열고 다시");
            return;
        }
        ItemInfoCell cell = info.cellTemplate;
        if (cell.materialRow != null)
        {
            Debug.Log("[ItemShopOwnedInfo] 재료 줄이 이미 있음");
            return;
        }
        float size = ((RectTransform)cell.transform).sizeDelta.x;
        Undo.RegisterFullObjectHierarchyUndo(info.gameObject, "Add Material Row");
        if (cell.nameText != null)
            cell.nameText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -(size + 4)), new Vector2(size + 16, 66));
        MaterialRow(cell, size);
        if (info.craftContainer != null && info.craftContainer.TryGetComponent(out GridLayoutGroup grid))
            grid.cellSize = new Vector2(grid.cellSize.x, grid.cellSize.y + MATERIAL_ROW_H);
        EditorUtility.SetDirty(cell);
        EditorSceneManager.MarkSceneDirty(info.gameObject.scene);
        Debug.Log("[ItemShopOwnedInfo] 재료 줄 추가 완료 (씬 저장 필요)");
    }

    // 배치모드용: InGame 씬 열기 → 재료 줄 추가 → 저장
    public static void AddMaterialRowToInGameSceneBatch()
    {
        var scene = EditorSceneManager.OpenScene("Assets/4.Scenes/InGame.unity", OpenSceneMode.Single);
        AddMaterialRowToScene();
        EditorSceneManager.SaveScene(scene);
    }

    // ================= 부품 =================
    static void Icon(ItemShopOwnedInfo info, RectTransform parent, Vector2 anchor, Vector2 pos, float size, bool circle, bool center = false)
    {
        Image iconBg = Img(parent, "IconBg", circle ? "Button_Circle_01_White_Bg" : ROUND, circle ? Hex("3A3430") : new Color(1, 1, 1, 0.08f));
        iconBg.rectTransform.Place(anchor, center ? new Vector2(0, 1) : new Vector2(0, anchor.y), pos, new Vector2(size, size));
        if (!circle && info.gradeImage == null)
        {
            // 팝업: 아이콘 테두리 = 등급 색
            Image g = Img(iconBg.transform, "Grade", BORDER, Color.white);
            g.rectTransform.Stretch(-5, -5, -5, -5);
            info.gradeImage = g;
        }
        info.thumImage = Img(iconBg.transform, "Thum", null);
        info.thumImage.preserveAspect = true;
        info.thumImage.rectTransform.Center(0, 0, size * 0.74f, size * 0.74f);
    }

    static Button Discard(RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float font)
    {
        Button b = ArtButton(parent, "DiscardButton", "Button_01_Red", size.x, size.y, out RectTransform inner);
        ((RectTransform)b.transform).Place(anchor, pivot, pos, size);
        var hl = inner.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 12;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        TMP_Text t = Label(inner, "Text (TMP)", "버리기", font, Color.white, TextAlignmentOptions.Center, true);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(size.x - 40, size.y - 16);
        t.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        t.Key("ItemShop_Discard");
        return b;
    }

    // 설명 칸: 글씨 길이에 맞게 높이 (최소 140)
    static void Desc(ItemShopOwnedInfo info, RectTransform parent, float font)
    {
        Image bg = Img(parent, "DescPanel", ROUND, DESC_BG);
        var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(30, 30, 24, 24);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
        info.descText = Text(bg.transform, "DescText", "아이템 설명", font, SUB, TextAlignmentOptions.TopLeft, false);
        info.descText.gameObject.AddComponent<LayoutElement>().minHeight = 92;
    }

    static TMP_Text Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, bool outline)
        => Label(parent, name, text, size, color, align, outline);

    static void AutoSize(TMP_Text t, float min)
    {
        t.fontSizeMax = t.fontSize;
        t.fontSizeMin = min;
        t.enableAutoSizing = true;
    }

    static Button ArtButton(RectTransform parent, string name, string prefab, float w, float h, out RectTransform inner)
    {
        RectTransform b = Node(parent, name);
        b.sizeDelta = new Vector2(w, h);
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        RectTransform art = Part(b, prefab, "Art").Stretch();
        foreach (TMP_Text old in art.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        foreach (Button x in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(x);
        NoRaycast(art.gameObject);
        inner = Node(b, "Inner").Stretch();
        return btn;
    }

    static void Close(ItemShopOwnedInfo info, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(parent, "CloseButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 30, size + 30));
        Ignore(b.gameObject);
        RectTransform art = Part(b, "Button_Close_Circle_01", "Art");
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = Vector2.zero;
        art.localScale = Vector3.one * (size / Mathf.Max(1f, art.sizeDelta.y));
        foreach (Button x in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(x);
        NoRaycast(art.gameObject);
        Image hit = Hit(b.gameObject);
        info.closeButton = b.gameObject.AddComponent<Button>();
        info.closeButton.targetGraphic = hit;
    }

    // [뒤로] (목록으로 넘어갔을 때만 보임, 처음엔 꺼 둠)
    static void Back(ItemShopOwnedInfo info, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(parent, "BackButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 20, size + 20));
        Ignore(b.gameObject);
        Image circle = Img(b, "Bg", "Button_Circle_01_White_Bg", Hex("3A3430"));
        circle.rectTransform.Center(0, 0, size, size);
        Image arrow = Img(b, "Arrow", "ArrowIconButton_03_Back", Color.white);
        arrow.preserveAspect = true;
        arrow.rectTransform.Center(0, 0, size * 0.6f, size * 0.6f);
        Image hit = Hit(b.gameObject);
        info.backButton = b.gameObject.AddComponent<Button>();
        info.backButton.targetGraphic = hit;
        b.gameObject.SetActive(false);
    }

    // ================= 적용 (없으면 ItemShopCanvas 맨 뒤 자식으로 추가 + 연결) =================
    static void Apply(string file)
    {
        if (UiPickerWindow.FindInScene(Target) != null)
        {
            UiPickerWindow.ApplyToScene(Target, file);
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FOLDER}/{file}.prefab");
        if (prefab == null)
        {
            Debug.LogWarning($"[ItemShopOwnedInfo] 후보 프리팹 없음: {file}");
            return;
        }
        ItemShopCanvas canvas = Resources.FindObjectsOfTypeAll<ItemShopCanvas>()
            .FirstOrDefault(x => x.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(x));
        if (canvas == null)
        {
            Debug.LogWarning("[ItemShopOwnedInfo] 열린 씬에 ItemShopCanvas 없음 → InGame 씬을 열고 다시 [씬에 적용]");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(go, $"UI Picker {file}");
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        go.name = "ItemShopOwnedInfo";
        go.SetActive(false); // 보유 칸을 누르면 열림
        var so = new SerializedObject(canvas);
        so.FindProperty(nameof(ItemShopCanvas.ownedInfo)).objectReferenceValue = go.GetComponent<ItemShopOwnedInfo>();
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[ItemShopOwnedInfo] ItemShopCanvas에 새로 추가·연결 ← {file} (씬 저장은 직접)");
    }

    // ================= 미리보기 예시 =================
    // 레시피 데이터가 아직 없어도 보이게 레어 예시를 직접 채움: 재료 3(같은 것 2개 포함, 1개 보유) + 만들 수 있는 것 2(에픽)
    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var info = go.GetComponent<ItemShopOwnedInfo>();
        if (info == null)
            return;
        ItemData rare = ItemManager.Get("Mud") ?? ItemManager.All.FirstOrDefault(d => d.grade == ItemGrade.Rare);
        var recipe = new[] { "AttackUp", "AttackUp", "AttackSpeedUp" }.Select(ItemManager.Get).Where(d => d != null).ToList();
        var craft = new[] { "DoubleSlash", "HurtCharge" }.Select(ItemManager.Get).Where(d => d != null).ToList();
        info.SetPreview(rare, recipe, craft, new Dictionary<string, int> { ["AttackUp"] = 1 });
        // 뒤 상점 화면 대신 어두운 판
        Image board = Img(go.transform, "SampleBoard", null, Hex("2E3B2A"));
        board.rectTransform.Stretch();
        board.transform.SetAsFirstSibling();
    }
}
