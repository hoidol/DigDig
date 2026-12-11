using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 방어·공격 상성표(DefenceTableCanvas, 적 정보 i 버튼) 모양 후보 3종 — 캔버스째 교체 (UI Picker componentType)
//   들어가는 것(지금 씬과 같은 연결): 제목(DefenceTable_Title) · 표 자리(gridRoot, 5×5: 모서리 + 공격 4 / 방어 4 × 배율) · 칸 템플릿(cellTemplate, 꺼 둠)
//     · 설명(DefenceTable_Legend: 초록 = 약점, 빨강 = 내성) · 닫기(closeButton) · 바깥 누르면 닫기(dimButton) · 글씨 기준(textStyle)
//   칸 = 코드가 템플릿을 복사해 색(headerColor·cellColor·강조)·아이콘·글씨를 채움 (지금 보고 있던 wave의 방어 행 강조)
//   1_Popup : 리본 제목 팝업 + 둥근 칸(아이콘 왼쪽)
//   2_Sheet : 아래 시트(화면 아래 절반) + 큰 칸(아이콘 위 / 글씨 아래)
//   3_Table : 파란 팝업 + 줄로 나뉜 표 모양(각진 칸, 머리 줄 진한 남색)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬)
public static class DefenceTableCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/DefenceTableCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("DefenceTable_1_Popup", "1. 리본 팝업 + 둥근 칸"),
        ("DefenceTable_2_Sheet", "2. 아래 시트 + 큰 칸 (아이콘 위)"),
        ("DefenceTable_3_Table", "3. 파란 팝업 + 줄 나뉜 표"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "상성표 (DefenceTableCanvas)",
        componentType = typeof(DefenceTableCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color GRAY = Hex("B8B0A8");

    [MenuItem("Tools/UI/DefenceTableCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[1].file, BuildSheet);
            Save(scene, FILES[2].file, BuildTable);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[DefenceTableCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<DefenceTableCanvas, RectTransform> build)
    {
        var go = new GameObject("DefenceTableCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150; // 지금 씬과 같음
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<DefenceTableCanvas>();
        build(c, (RectTransform)go.transform);
        if (c.cellTemplate != null) c.cellTemplate.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 리본 팝업 + 둥근 칸 =================
    static void BuildPopup(DefenceTableCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.75f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic", "Panel").Center(0, 0, 1120, 880);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Sky", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(640, 124));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        TMP_Text title = Label(ribbon, "TitleText", "상성표", 56, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(40, 10, 40, 14);
        title.Key("DefenceTable_Title");
        c.textStyle = title;
        Close(c, box, new Vector2(1, 1), new Vector2(-46, -46), 96);

        c.cellSize = new Vector2(196, 110);
        Grid(c, box, -150, 5, Hex("33333F"), Hex("24242B"));
        Cell(c, "Button_02_White_Bg", false);
        Legend(box, -770, 1000);
    }

    // ================= 2. 아래 시트 + 큰 칸 =================
    static void BuildSheet(DefenceTableCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.55f);
        Image sheet = Img(root, "Panel", "BasicFrame_Rectangle_01~04_Bg", Hex("1E1D22"), true);
        sheet.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -30), new Vector2(1262, 1130));
        RectTransform s = sheet.rectTransform;
        Image head = Img(s, "HeaderBar", "BasicFrame_Rectangle_01~04_Bg", Hex("141318"));
        head.rectTransform.Top(0, 0, 1262, 150);
        Image icon = Img(head.transform, "Icon", "UI_ETC_Target_01");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50, 0), new Vector2(84, 84));
        TMP_Text title = Label(head.transform, "TitleText", "상성표", 56, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(150, 0), new Vector2(600, 90));
        title.Key("DefenceTable_Title");
        c.textStyle = title;
        Close(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-80, 0), 90);

        c.cellSize = new Vector2(224, 132);
        Grid(c, s, -180, 5, Hex("34323C"), Hex("26252C"));
        Cell(c, "BasicFrame_Rectangle_01~04_Bg", true);
        Legend(s, -890, 1160);
    }

    // ================= 3. 파란 팝업 + 줄 나뉜 표 =================
    static void BuildTable(DefenceTableCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.75f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Blue", "Panel").Center(0, 0, 1100, 860);
        Hit(box.gameObject);
        TMP_Text title = Label(box, "TitleText", "상성표", 60, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -40, 700, 90);
        title.Key("DefenceTable_Title");
        c.textStyle = title;
        Image line = Img(box, "TitleLine", null, new Color(1, 1, 1, 0.15f));
        line.rectTransform.Top(0, -140, 980, 3);
        Close(c, box, new Vector2(1, 1), new Vector2(-46, -46), 96);

        c.cellSize = new Vector2(194, 106);
        // 표 뒤 판 = 칸 사이 6px 틈이 줄처럼 보이게
        Image back = Img(box, "TableBack", null, new Color(1, 1, 1, 0.12f));
        back.rectTransform.Top(0, -170, 194 * 5 + 6 * 4 + 12, 106 * 5 + 6 * 4 + 12);
        Grid(c, box, -176, 5, Hex("1F2C4A"), Hex("1A1B22"));
        Cell(c, null, false);
        Legend(box, -760, 980);
    }

    // ================= 공용 =================
    static void DimClose(DefenceTableCanvas c, RectTransform root, float alpha)
    {
        Image dim = Dim(root, alpha);
        c.dimButton = dim.gameObject.AddComponent<Button>();
        c.dimButton.targetGraphic = dim;
        c.dimButton.transition = Selectable.Transition.None;
    }

    static void Close(DefenceTableCanvas c, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(parent, "CloseButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 30, size + 30));
        RectTransform art = Part(b, "Button_Close_Circle_01", "Art");
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = Vector2.zero;
        art.localScale = Vector3.one * (size / Mathf.Max(1f, art.sizeDelta.y));
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
        NoRaycast(art.gameObject);
        Image hit = Hit(b.gameObject);
        c.closeButton = b.gameObject.AddComponent<Button>();
        c.closeButton.targetGraphic = hit;
    }

    static void Grid(DefenceTableCanvas c, RectTransform parent, float y, int cols, Color header, Color cell)
    {
        float w = c.cellSize.x * cols + 6 * (cols - 1);
        float h = c.cellSize.y * 5 + 6 * 4;
        RectTransform grid = Node(parent, "Grid").Top(0, y, w, h);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = c.cellSize;
        g.spacing = new Vector2(6, 6);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
        g.childAlignment = TextAnchor.MiddleCenter;
        c.gridRoot = grid;
        c.headerColor = header;
        c.cellColor = cell;
    }

    // 칸 템플릿: 바탕(흰 그림, 코드가 칠함) + Icon + Text. iconTop = 아이콘 위 / 글씨 아래
    static void Cell(DefenceTableCanvas c, string sprite, bool iconTop)
    {
        Image bg = Img(c.gridRoot, "CellTemplate", sprite, Color.white);
        Image icon = Img(bg.transform, "Icon", null);
        icon.preserveAspect = true;
        TMP_Text t = Label(bg.transform, "Text", "100%", 40, Color.white, TextAlignmentOptions.Center, true);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = 40;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (iconTop)
        {
            icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(60, 60));
            t.rectTransform.Stretch(6, 6, 6, 72);
        }
        else
        {
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36, 0), new Vector2(50, 50));
            t.rectTransform.Stretch(64, 4, 6, 4);
        }
        c.cellTemplate = bg.gameObject;
    }

    static void Legend(RectTransform parent, float y, float width)
    {
        TMP_Text t = Label(parent, "LegendText", "초록 = 약점 (더 큰 피해)   빨강 = 내성 (덜 받음)", 30, GRAY, TextAlignmentOptions.Center);
        t.rectTransform.Top(0, y, width, 60);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = 30;
        t.Key("DefenceTable_Legend");
    }

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var c = go.GetComponent<DefenceTableCanvas>();
        if (c == null)
            return;
        // 실제 표 채우기 (중갑 행 강조) — 실행 중과 같은 코드
        try
        {
            typeof(DefenceTableCanvas).GetField("highlight", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(c, (DefenceType?)DefenceType.Normal);
            typeof(DefenceTableCanvas).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(c, null);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[DefenceTableCanvas] 미리보기 표 채우기 실패: {e.InnerException?.Message ?? e.Message}");
        }
        Image board = Img(go.transform, "SampleBoard", null, Hex("2E3B2A"));
        board.rectTransform.Stretch();
        board.transform.SetAsFirstSibling();
    }
}
