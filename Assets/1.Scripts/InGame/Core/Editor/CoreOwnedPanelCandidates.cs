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

// (2026-12-19 사용자) 보급품 창 아래 "내 보급품" 칸 하나 (CoreOwnedPanel) 모양 후보 3종
//   보유 아이템 = 칸 여러 개 대신 한 칸에 쌓인 능력을 한눈에 자세히: 종류마다 한 줄(CoreOwnedRow) · 아이콘 · 등급 · 이름 · ×개수 · 설명
//   공통(코드 연결): 제목("내 보급품", 번역 Supply_Owned) · 총 개수(countText, Supply_OwnedCount) · 스크롤(scroll) · 줄 부모(content) · 줄 템플릿(rowTemplate, 꺼 둠) · 없음 안내(emptyObj, Supply_OwnedEmpty)
//   1_List    : 줄마다 큰 아이콘 + 이름·×개수 + 설명 두 줄 (가장 자세히)
//   2_Compact : 왼쪽 등급 띠 + 작은 아이콘 + 이름·×개수 | 설명 (한 화면에 많이)
//   3_Grid    : 2열 카드 (아이콘·이름·×개수 위, 설명 아래)
//   처음 넣기 = Tools/InGame/Add Supply Owned Panel To Supply Canvas (예전 보유 칸 Line·OwnedHeader·Slots·HintText를 지우고 그 자리에)
//   비교·적용 = Tools/UI/UI Picker "보급품 창 · 내 보급품" (씬에 있는 CoreOwnedPanel을 교체)
public static class CoreOwnedPanelCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/CoreOwnedPanel";
    public const float WIDTH = 1040, HEIGHT = 600;
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";
    const string BORDER = "Popup_Box_01~03_White_Border";

    public enum Style { List, Compact, Grid }

    static readonly (string file, string label)[] FILES =
    {
        ("CoreOwned_1_List", "1. 줄마다 큰 아이콘 + 설명 두 줄 (가장 자세히)"),
        ("CoreOwned_2_Compact", "2. 등급 띠 + 이름 | 설명 한 줄 (많이 보임)"),
        ("CoreOwned_3_Grid", "3. 2열 카드"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "보급품 창 · 내 보급품 (CoreOwnedPanel)",
        componentType = typeof(CoreOwnedPanel),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "[씬에 적용] = 씬의 CoreOwnedPanel을 이 후보로 교체. 씬에 없으면 먼저 Tools/InGame/Add Supply Owned Panel To Supply Canvas. 씬 저장은 직접.",
    };

    static readonly Color PANEL = Hex("141318");
    static readonly Color ROW = Hex("2A2828");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GRAY = Hex("B8B0A8");

    [MenuItem("Tools/UI/CoreOwnedPanel/Create Candidates (3)")]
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
                SavePart(scene, $"{FOLDER}/{FILES[i].file}.prefab", "CoreOwnedPanel", root =>
                {
                    root.sizeDelta = new Vector2(WIDTH, HEIGHT);
                    Build(root, style);
                });
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[CoreOwnedPanel] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    // root = 이미 크기가 정해진 빈 RectTransform → 그 안을 채우고 CoreOwnedPanel을 붙임
    public static CoreOwnedPanel Build(RectTransform root, Style style)
    {
        ClearCache();
        var p = root.gameObject.AddComponent<CoreOwnedPanel>();
        Image bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = PANEL;
        bg.raycastTarget = true; // 스크롤 드래그
        Image border = Img(root, "Border", BORDER, new Color(1, 1, 1, 0.12f));
        border.rectTransform.Stretch(-4, -4, -4, -4);

        // 머리 줄: 제목 왼쪽 · 총 개수 오른쪽
        RectTransform head = Node(root, "Header");
        head.anchorMin = new Vector2(0, 1);
        head.anchorMax = new Vector2(1, 1);
        head.pivot = new Vector2(0.5f, 1);
        head.offsetMin = new Vector2(30, -80);
        head.offsetMax = new Vector2(-30, -14);
        TMP_Text title = Label(head, "Title", "내 보급품", 40, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Stretch();
        title.Key("Supply_Owned");
        p.countText = Label(head, "CountText", "3개", 36, GOLD, TextAlignmentOptions.Right, true);
        p.countText.rectTransform.Stretch();

        // 스크롤
        RectTransform view = Node(root, "Viewport").Stretch(20, 20, 20, 92);
        view.gameObject.AddComponent<RectMask2D>();
        Image hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        RectTransform content = Node(view, "Content");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        content.sizeDelta = new Vector2(0, 0);
        var fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        float innerW = WIDTH - 40;
        if (style == Style.Grid)
        {
            var g = content.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2((innerW - 16) / 2f, 196);
            g.spacing = new Vector2(16, 14);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            g.childAlignment = TextAnchor.UpperLeft;
        }
        else
        {
            var l = content.gameObject.AddComponent<VerticalLayoutGroup>();
            l.spacing = style == Style.List ? 12 : 8;
            l.childAlignment = TextAnchor.UpperCenter;
            l.childControlWidth = true;
            l.childControlHeight = false;
            l.childForceExpandWidth = true;
            l.childForceExpandHeight = false;
        }
        var sr = root.gameObject.AddComponent<ScrollRect>();
        sr.viewport = view;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 30;
        p.scroll = sr;
        p.content = content;

        p.rowTemplate = style switch
        {
            Style.List => ListRow(content, innerW),
            Style.Compact => CompactRow(content, innerW),
            _ => GridCell(content, (innerW - 16) / 2f, 196),
        };
        p.rowTemplate.gameObject.SetActive(false);

        TMP_Text empty = Label(view, "EmptyText", "아직 받은 보급품이 없어요.\n10·20·30·40 웨이브가 끝나면 보급품을 받아요.", 30, GRAY, TextAlignmentOptions.Center);
        empty.rectTransform.Stretch(20, 20, 20, 20);
        empty.Key("Supply_OwnedEmpty");
        p.emptyObj = empty.gameObject;
        return p;
    }

    // 1. 큰 아이콘(등급 테두리) · 이름 + ×개수 · 등급 · 설명 두 줄
    static CoreOwnedRow ListRow(RectTransform parent, float w)
    {
        const float H = 150;
        RectTransform row = RowBase(parent, w, H, out CoreOwnedRow r);
        float icon = H - 28;
        Image frame = Img(row, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(icon, icon));
        Image gb = Img(frame.transform, "Grade", BORDER, Color.white);
        gb.rectTransform.Stretch(-4, -4, -4, -4);
        r.gradeImage = gb;
        r.icon = Img(frame.transform, "Icon", null);
        r.icon.preserveAspect = true;
        r.icon.rectTransform.Center(0, 0, icon * 0.76f, icon * 0.76f);
        float x = 16 + icon + 22;
        float tw = w - x - 20;
        r.nameText = TextAt(row, "NameText", "아이템 이름", 38, Color.white, x, -12, tw - 200, 50, true, 24);
        r.stackText = TextAt(row, "StackText", "×2", 40, GOLD, x + tw - 190, -10, 120, 52, true, 26);
        r.stackText.alignment = TextAlignmentOptions.Right;
        r.gradeText = TextAt(row, "GradeText", "희귀", 26, GOLD, x + tw - 70, -18, 70, 40, false, 18);
        r.gradeText.alignment = TextAlignmentOptions.Right;
        r.descText = TextAt(row, "DescText", "아이템 설명", 27, SUB, x, -64, tw, H - 72, false, 18);
        r.descText.alignment = TextAlignmentOptions.TopLeft;
        return r;
    }

    // 2. 왼쪽 등급 띠 · 작은 아이콘 · 이름 + ×개수 | 설명
    static CoreOwnedRow CompactRow(RectTransform parent, float w)
    {
        const float H = 100;
        RectTransform row = RowBase(parent, w, H, out CoreOwnedRow r);
        Image band = Img(row, "GradeStripe", BOX, Color.white);
        band.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(14, H));
        r.gradeImage = band;
        float icon = H - 22;
        r.icon = Img(row, "Icon", null);
        r.icon.preserveAspect = true;
        r.icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(icon, icon));
        float x = 28 + icon + 16;
        r.nameText = TextAt(row, "NameText", "아이템 이름", 32, Color.white, x, -8, 250, 48, true, 20);
        r.stackText = TextAt(row, "StackText", "×2", 34, GOLD, x, -52, 250, 40, true, 22);
        float dx = x + 262;
        r.descText = TextAt(row, "DescText", "아이템 설명", 25, SUB, dx, -8, w - dx - 16, H - 16, false, 16);
        r.descText.alignment = TextAlignmentOptions.MidlineLeft;
        return r;
    }

    // 3. 2열 카드: 위 = 아이콘 · 이름 · ×개수 / 아래 = 설명
    static CoreOwnedRow GridCell(RectTransform parent, float w, float h)
    {
        RectTransform row = RowBase(parent, w, h, out CoreOwnedRow r);
        const float ICON = 84;
        Image frame = Img(row, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(ICON, ICON));
        Image gb = Img(frame.transform, "Grade", BORDER, Color.white);
        gb.rectTransform.Stretch(-4, -4, -4, -4);
        r.gradeImage = gb;
        r.icon = Img(frame.transform, "Icon", null);
        r.icon.preserveAspect = true;
        r.icon.rectTransform.Center(0, 0, ICON * 0.76f, ICON * 0.76f);
        float x = 12 + ICON + 14;
        r.nameText = TextAt(row, "NameText", "아이템 이름", 32, Color.white, x, -14, w - x - 100, 44, true, 20);
        r.gradeText = TextAt(row, "GradeText", "희귀", 24, GOLD, x, -58, w - x - 100, 34, false, 16);
        r.stackText = TextAt(row, "StackText", "×2", 36, GOLD, w - 100, -18, 88, 50, true, 22);
        r.stackText.alignment = TextAlignmentOptions.Right;
        r.descText = TextAt(row, "DescText", "아이템 설명", 24, SUB, 14, -ICON - 22, w - 28, h - ICON - 30, false, 15);
        r.descText.alignment = TextAlignmentOptions.TopLeft;
        return r;
    }

    static RectTransform RowBase(RectTransform parent, float w, float h, out CoreOwnedRow r)
    {
        RectTransform row = Node(parent, "Row");
        row.sizeDelta = new Vector2(w, h);
        Image bg = row.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = ROW;
        bg.raycastTarget = false;
        r = row.gameObject.AddComponent<CoreOwnedRow>();
        return row;
    }

    static TMP_Text TextAt(RectTransform parent, string name, string text, float size, Color color, float x, float y, float w, float h, bool outline, float minSize)
    {
        TMP_Text t = Label(parent, name, text, size, color, TextAlignmentOptions.Left, outline);
        t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = size;
        return t;
    }

    // ================= 보급품 창에 넣기 =================
    // 열린(활성) 씬의 CoreCanvas/Panel: 예전 보유 칸(Line·OwnedHeader·Slots·HintText)과 이미 있던 CoreOwnedPanel을 지우고
    //   다시 뽑기 줄 아래에 "내 보급품" 칸(UI Picker에서 고른 모양, 없으면 1_List)을 넣음 + 창 높이 맞춤 + 카드마다 "보유 ×n" 글씨. 씬 저장은 직접
    static readonly string[] OLD_OWNED = { "Line", "OwnedHeader", "Slots", "HintText", "CoreOwnedPanel" };

    [MenuItem("Tools/InGame/Add Supply Owned Panel To Supply Canvas")]
    public static void AddToCoreCanvas()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        CoreCanvas lc = Object.FindObjectsByType<CoreCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        Transform box = lc != null ? lc.transform.Find("Panel") : null;
        var refresh = box != null ? box.Find("RefreshRow") as RectTransform : null;
        if (box == null || refresh == null)
        {
            Debug.LogWarning("[CoreOwnedPanel] 열린(활성) 씬에 CoreCanvas/Panel/RefreshRow가 없어요. InGame 씬을 활성으로 두고 실행하세요.");
            return;
        }
        Undo.RecordObject(lc, "Add Supply Owned Panel");
        foreach (string n in OLD_OWNED)
        {
            Transform t = box.Find(n);
            if (t != null)
                Undo.DestroyObjectImmediate(t.gameObject);
        }
        lc.slots = new CoreSlot[0];
        lc.ownedCountText = null;

        var rt = (RectTransform)box;
        float top = refresh.anchoredPosition.y - refresh.sizeDelta.y - 24f; // 다시 뽑기 줄 아래 (위 기준 자식)
        float w = Mathf.Min(rt.sizeDelta.x - 80f, WIDTH);
        RectTransform panelRt = PlaceChosen(box, top, w);
        Undo.RegisterCreatedObjectUndo(panelRt.gameObject, "Add Supply Owned Panel");
        lc.ownedPanel = panelRt.GetComponent<CoreOwnedPanel>();

        Undo.RecordObject(rt, "Add Supply Owned Panel");
        float oldH = rt.sizeDelta.y;
        float newH = -(top - panelRt.sizeDelta.y) + 60f;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, newH);
        rt.anchoredPosition += new Vector2(0, (oldH - newH) * (rt.pivot.y - 0.5f));

        int stacks = 0;
        foreach (CoreCard card in lc.cards ?? new CoreCard[0])
            if (card != null && AddStackText(card))
                stacks++;

        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = panelRt.gameObject;
        Debug.Log($"[CoreOwnedPanel] {scene.name}: 예전 보유 칸 삭제 → 내 보급품 칸 추가, 창 높이 {oldH:0} → {newH:0}, 카드 '보유 ×n' 글씨 {stacks}개 (씬 저장은 직접)");
    }

    // UI Picker에서 고른 후보 프리팹(없으면 1_List)을 펼쳐서 넣음 (없으면 바로 만듦)
    static RectTransform PlaceChosen(Transform box, float top, float w)
    {
        string chosen = EditorPrefs.GetString($"UiPicker.Chosen.{nameof(CoreOwnedPanel)}", FILES[0].file);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FOLDER}/{chosen}.prefab")
            ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{FOLDER}/{FILES[0].file}.prefab");
        RectTransform panelRt;
        if (prefab != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, box);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "CoreOwnedPanel";
            panelRt = (RectTransform)go.transform;
        }
        else
        {
            panelRt = Node(box, "CoreOwnedPanel");
            panelRt.sizeDelta = new Vector2(WIDTH, HEIGHT);
            Build(panelRt, Style.List);
        }
        panelRt.Top(0, top, w, HEIGHT);
        return panelRt;
    }

    // 카드 오른쪽 위 "보유 ×n" (이미 있으면 그대로)
    public static bool AddStackText(CoreCard card)
    {
        if (card.ownedStackText != null)
            return false;
        Undo.RecordObject(card, "Add Owned Stack Text");
        TMP_Text t = Label(card.transform, "OwnedStackText", "보유 ×1", 28, GOLD, TextAlignmentOptions.Right, true);
        t.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -14), new Vector2(200, 42));
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.gameObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(t.gameObject, "Add Owned Stack Text");
        card.ownedStackText = t;
        EditorUtility.SetDirty(card);
        return true;
    }

    static void Apply(string file)
    {
        if (UiPickerWindow.FindInScene(Target) == null)
        {
            Debug.LogWarning("[CoreOwnedPanel] 씬에 내 보급품 칸이 없어요 → 먼저 Tools/InGame/Add Supply Owned Panel To Supply Canvas");
            return;
        }
        UiPickerWindow.ApplyToScene(Target, file);
    }

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var p = go.GetComponent<CoreOwnedPanel>();
        if (p == null)
            return;
        var stacks = new List<(ItemData data, int count)>();
        foreach ((string key, int n) in new[] { ("AttackUp", 2), ("SkillSurge", 1), ("Purgatory", 1), ("Mud", 3) })
        {
            ItemData d = ItemManager.Get(key);
            if (d != null)
                stacks.Add((d, n));
        }
        p.Show(stacks);
    }
}
