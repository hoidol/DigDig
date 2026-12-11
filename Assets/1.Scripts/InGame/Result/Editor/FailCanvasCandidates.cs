using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 실패 창(FailCanvas, 슬라임이 쓰러지면 열림) 모양 후보 3종 — 캔버스째 교체 (UI Picker componentType)
//   들어가는 것(지금 씬과 같은 연결): "GAME OVER" · "부활 후 이어하시겠습니까?"(Fail_ReviveAsk)
//     · [포기하기](OnClickedCancel → 결과 창) · [광고 부활](OnClickeResume, adRetryButton = 남은 횟수 0이면 숨김) + "일일 부활 N"(leftResurrectionText)
//   1_Popup : 빨간 리본 팝업 — 해골 + 질문 / [포기하기][부활] 나란히, 부활 아래 남은 횟수
//   2_Full  : 화면 전체 붉은 어둠 — 큰 "GAME OVER" + 해골 빛 + 질문 / 아주 넓은 [부활] + 남은 횟수 / 아래 작은 글씨 버튼 [포기하기]
//   3_Sheet : 아래 시트(게임 판이 위로 보임) — 왼쪽 해골 + 질문 / [포기하기][부활] + 남은 횟수 표
// 비교·적용 = Tools/UI/UI Picker (InGame 씬)
public static class FailCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/FailCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("Fail_1_Popup", "1. 빨간 리본 팝업 + 버튼 2개"),
        ("Fail_2_Full", "2. 화면 전체 + 넓은 부활 버튼"),
        ("Fail_3_Sheet", "3. 아래 시트 (게임 판이 보임)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 실패 창 (FailCanvas)",
        componentType = typeof(FailCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color RED = Hex("FF5A4E");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color DARK = Hex("1D1C1D");

    [MenuItem("Tools/UI/FailCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[1].file, BuildFull);
            Save(scene, FILES[2].file, BuildSheet);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[FailCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<FailCanvas, RectTransform> build)
    {
        var go = new GameObject("FailCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // 지금 씬과 같음
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<FailCanvas>();
        build(c, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 빨간 리본 팝업 =================
    static void BuildPopup(FailCanvas c, RectTransform root)
    {
        Dim(root, 0.8f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Red", "Box").Center(0, 0, 1000, 900);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Red", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(720, 130));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        Label(ribbon, "ResultTitleText", "GAME OVER", 60, Color.white, TextAlignmentOptions.Center, true).rectTransform.Stretch(40, 10, 40, 14);

        Skull(box, new Vector2(0, -260), 220, 0.4f);
        Ask(box, -390, 900, 52);
        Buttons(c, box, 100, 400, 150, false);
    }

    // ================= 2. 화면 전체 =================
    static void BuildFull(FailCanvas c, RectTransform root)
    {
        Image bg = Img(root, "Panel", null, new Color(0.08f, 0.02f, 0.03f, 0.92f), true);
        bg.rectTransform.Stretch();
        Image vignette = Img(bg.transform, "RedGlow", "FxCoreGlow", new Color(RED.r, RED.g, RED.b, 0.22f));
        vignette.rectTransform.Center(0, 300, 1600, 1300);
        RectTransform safe = Node(bg.transform, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();

        TMP_Text title = Label(safe, "ResultTitleText", "GAME OVER", 130, RED, TextAlignmentOptions.Center, true);
        title.rectTransform.Center(0, 560, 1100, 170);
        Skull(safe, new Vector2(0, 260), 300, 0.5f, new Vector2(0.5f, 0.5f));
        TMP_Text ask = Ask(safe, 0, 1000, 58);
        ask.rectTransform.Center(0, 20, 1000, 160);

        // 넓은 부활 버튼 + 남은 횟수
        RectTransform revive = ReviveButton(c, safe, 900, 190);
        revive.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(900, 190));
        // 아래 작은 [포기하기] (글씨 버튼)
        RectTransform give = Node(safe, "CancelButton").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -560), new Vector2(500, 110));
        TMP_Text gt = Label(give, "TitleText", "포기하기", 44, GRAY, TextAlignmentOptions.Center);
        gt.rectTransform.Stretch();
        gt.fontStyle = FontStyles.Underline;
        gt.Key("Fail_GiveUp");
        OnClick(give.gameObject, c.OnClickedCancel, Hit(give.gameObject));
    }

    // ================= 3. 아래 시트 =================
    static void BuildSheet(FailCanvas c, RectTransform root)
    {
        Image dim = Dim(root, 0.45f);
        Image sheet = Img(root, "Sheet", "BasicFrame_Rectangle_01~04_Bg", Hex("221617"), true);
        sheet.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -30), new Vector2(1262, 760));
        Image edge = Img(sheet.transform, "TopLine", null, RED);
        edge.rectTransform.anchorMin = new Vector2(0, 1);
        edge.rectTransform.anchorMax = new Vector2(1, 1);
        edge.rectTransform.pivot = new Vector2(0.5f, 1);
        edge.rectTransform.offsetMin = new Vector2(0, -6);
        edge.rectTransform.offsetMax = Vector2.zero;
        RectTransform s = sheet.rectTransform;

        Skull(s, new Vector2(-440, -170), 190, 0.35f);
        TMP_Text title = Label(s, "ResultTitleText", "GAME OVER", 72, RED, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 0.5f), new Vector2(-300, -120), new Vector2(820, 100));
        TMP_Text ask = Ask(s, 0, 820, 46);
        ask.alignment = TextAlignmentOptions.Left;
        ask.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 0.5f), new Vector2(-300, -230), new Vector2(820, 120));
        Buttons(c, s, 110, 520, 170, true);
    }

    // ================= 공용 =================
    static void Skull(RectTransform parent, Vector2 pos, float size, float glowAlpha, Vector2? anchor = null)
    {
        Vector2 a = anchor ?? new Vector2(0.5f, 1);
        Image glow = Img(parent, "SkullGlow", "FxCoreGlow", new Color(RED.r, RED.g, RED.b, glowAlpha));
        glow.rectTransform.Place(a, new Vector2(0.5f, 0.5f), pos, new Vector2(size * 1.8f, size * 1.8f));
        Image skull = Img(parent, "Skull", "UI_Play_Skull_01");
        skull.preserveAspect = true;
        skull.rectTransform.Place(a, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
    }

    static TMP_Text Ask(RectTransform parent, float y, float width, float size)
    {
        TMP_Text t = Label(parent, "TitleText", "부활 후 이어하시겠습니까?", size, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Top(0, y, width, 130);
        t.enableAutoSizing = true;
        t.fontSizeMin = 28;
        t.fontSizeMax = size;
        t.Key("Fail_ReviveAsk");
        return t;
    }

    // [광고 부활] + 아래 "일일 부활 N" (버튼째 숨겨짐)
    static RectTransform ReviveButton(FailCanvas c, RectTransform parent, float w, float h)
    {
        RectTransform b = ResultCanvasCandidates.IconButton(parent, "Button_02_Green", "AdRetryButton", "Ad", "Fail_Revive", "부활", w, h, c.OnClickeResume);
        c.adRetryButton = b.gameObject;
        c.leftResurrectionText = Label(b, "LeftResurrectionCountText", "일일 부활 5", 32, Hex("BFF5C9"), TextAlignmentOptions.Center, true);
        c.leftResurrectionText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(w, 50));
        return b;
    }

    static void Buttons(FailCanvas c, RectTransform parent, float bottom, float w, float h, bool wideRevive)
    {
        RectTransform row = Node(parent, "Buttons").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(w * 2 + 40, h));
        RectTransform give = ResultCanvasCandidates.IconButton(row, "Button_02_Gray", "CancelButton", "UI_Play_Skull_01", "Fail_GiveUp", "포기하기", w, h, c.OnClickedCancel);
        give.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(w, h));
        RectTransform revive = ReviveButton(c, row, w, h);
        revive.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(w, h));
    }

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        ResultCanvasCandidates.TranslateAll(go);
        var c = go.GetComponent<FailCanvas>();
        if (c != null && c.leftResurrectionText != null)
        {
            string fmt = "일일 부활 {0}";
            try { string s = TranslateManager.GetText("Resurrection_Daily"); if (!string.IsNullOrEmpty(s) && !s.StartsWith("*")) fmt = s; } catch { }
            c.leftResurrectionText.text = string.Format(fmt, 4);
        }
        // 뒤 게임 판 (3번 시트·반투명 확인용)
        Image board = Img(go.transform, "SampleBoard", null, Hex("2E3B2A"));
        board.rectTransform.Stretch();
        board.transform.SetAsFirstSibling();
    }
}
