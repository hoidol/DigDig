using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 5성 진화 창(MinionEvolutionCanvas, 미니언이 5성이 되면 열림) 모양 후보 3종 — 캔버스째 교체 (UI Picker componentType)
//   들어가는 것(지금 씬과 같은 연결): panel(켜고 끄는 부분) · titleText("진화!") · subText("{이름}의 진화 방향을 선택하세요")
//     · thumImage(진화 후 그림) · options 2칸(MinionEvolutionOption: 이름·설명, 누르면 진화. 갈래가 1개면 코드가 0번 칸을 가로 가운데로)
//   닫기 없음(반드시 골라야 함)
//   1_Card      : 보라 리본 팝업 — 그림(빛) + 갈래 카드(금색 이름 / 설명)
//   2_Spotlight : 화면 전체 — 빛줄기 위 큰 진화 그림 + 큰 금색 "진화!" + 아래 넓은 갈래 판(누르면 진화)
//   3_Banner    : 가운데 가로 띠 — 왼쪽 큰 그림(빛) / 오른쪽 제목·안내 + 갈래 판
// 비교·적용 = Tools/UI/UI Picker (InGame 씬)
public static class MinionEvolutionCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MinionEvolutionCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("Evolution_1_Card", "1. 보라 리본 팝업 + 갈래 카드"),
        ("Evolution_2_Spotlight", "2. 화면 전체 + 빛 위 큰 그림"),
        ("Evolution_3_Banner", "3. 가운데 가로 띠 (그림 왼쪽)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "5성 진화 창 (MinionEvolutionCanvas)",
        componentType = typeof(MinionEvolutionCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color PURPLE = Hex("B98CFF");
    static readonly Color DESC = Hex("E8E2DA");

    [MenuItem("Tools/UI/MinionEvolutionCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildCard);
            Save(scene, FILES[1].file, BuildSpotlight);
            Save(scene, FILES[2].file, BuildBanner);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionEvolutionCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<MinionEvolutionCanvas, RectTransform> build)
    {
        var go = new GameObject("MinionEvolutionCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var c = go.AddComponent<MinionEvolutionCanvas>();
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140; // 지금 씬과 같음
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        // panel = 화면 전체 어두운 판 (뒤 터치 막음, 닫기 없음)
        Image dim = Img(go.transform, "Dim", null, new Color(0, 0, 0, 0.75f), true);
        dim.rectTransform.Stretch();
        c.panel = dim.gameObject;
        build(c, dim.rectTransform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 보라 리본 팝업 =================
    static void BuildCard(MinionEvolutionCanvas c, RectTransform dim)
    {
        RectTransform box = Part(dim, "Popup_Box_02_DecoLine_Basic_Plum", "Box").Center(0, 0, 1180, 1100);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Plum", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(620, 130));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        c.titleText = Label(ribbon, "Title", "진화!", 64, Color.white, TextAlignmentOptions.Center, true);
        c.titleText.rectTransform.Stretch(40, 10, 40, 14);

        Thum(c, box, new Vector2(0, -290), 230, PURPLE);
        c.subText = Sub(box, new Vector2(0, -470), 940, 40);
        Options(c, box, -600, new Vector2(560, 430), 590, false);
    }

    // ================= 2. 화면 전체 + 빛 =================
    static void BuildSpotlight(MinionEvolutionCanvas c, RectTransform dim)
    {
        dim.GetComponent<Image>().color = new Color(0.05f, 0.03f, 0.09f, 0.93f);
        RectTransform safe = Node(dim, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();
        Image rays = Img(safe, "Rays", "Roulette_Light", new Color(GOLD.r, GOLD.g, GOLD.b, 0.35f));
        rays.preserveAspect = true;
        rays.rectTransform.Center(0, 360, 1100, 1100);

        c.titleText = Label(safe, "Title", "진화!", 120, GOLD, TextAlignmentOptions.Center, true);
        c.titleText.rectTransform.Center(0, 830, 1000, 160);
        Thum(c, safe, new Vector2(0, 360), 420, GOLD, new Vector2(0.5f, 0.5f));
        c.subText = Sub(safe, new Vector2(0, 60), 1000, 46, new Vector2(0.5f, 0.5f));
        // 갈래: 넓은 판을 위아래로 (갈래 1개면 0번만)
        Options(c, safe, 0, new Vector2(1000, 300), 0, true);
    }

    // ================= 3. 가운데 가로 띠 =================
    static void BuildBanner(MinionEvolutionCanvas c, RectTransform dim)
    {
        Image band = Img(dim, "Band", "BasicFrame_Rectangle_01~04_Bg", Hex("221B33"), true);
        band.rectTransform.Center(0, 0, 1262, 900);
        Image top = Img(band.transform, "TopLine", null, PURPLE);
        top.rectTransform.anchorMin = new Vector2(0, 1);
        top.rectTransform.anchorMax = new Vector2(1, 1);
        top.rectTransform.pivot = new Vector2(0.5f, 1);
        top.rectTransform.offsetMin = new Vector2(0, -6);
        top.rectTransform.offsetMax = Vector2.zero;
        Image bottom = Img(band.transform, "BottomLine", null, PURPLE);
        bottom.rectTransform.anchorMin = new Vector2(0, 0);
        bottom.rectTransform.anchorMax = new Vector2(1, 0);
        bottom.rectTransform.pivot = new Vector2(0.5f, 0);
        bottom.rectTransform.offsetMin = Vector2.zero;
        bottom.rectTransform.offsetMax = new Vector2(0, 6);
        RectTransform b = band.rectTransform;

        Thum(c, b, new Vector2(-370, 0), 380, PURPLE, new Vector2(0.5f, 0.5f));
        c.titleText = Label(b, "Title", "진화!", 84, GOLD, TextAlignmentOptions.Left, true);
        c.titleText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(-130, -40), new Vector2(720, 110));
        c.subText = Sub(b, new Vector2(-130, -150), 720, 36);
        c.subText.alignment = TextAlignmentOptions.Left;
        c.subText.rectTransform.pivot = new Vector2(0, 1);
        // 오른쪽 갈래 판 (위아래). 갈래 1개면 코드가 x를 0으로 → 오른쪽 기둥 안에서 가운데 기준이 되도록 기둥 노드 아래에 둠
        RectTransform col = Node(b, "OptionColumn").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(250, -120), new Vector2(660, 600));
        Options(c, col, 0, new Vector2(660, 270), 0, true, 290f);
    }

    // ================= 공용 =================
    static void Thum(MinionEvolutionCanvas c, RectTransform parent, Vector2 pos, float size, Color glow, Vector2? anchor = null)
    {
        Vector2 a = anchor ?? new Vector2(0.5f, 1);
        Image g = Img(parent, "ThumGlow", "FxCoreGlow", new Color(glow.r, glow.g, glow.b, 0.55f));
        g.rectTransform.Place(a, new Vector2(0.5f, 0.5f), pos, new Vector2(size * 1.9f, size * 1.9f));
        c.thumImage = Img(parent, "Thum", null);
        c.thumImage.preserveAspect = true;
        c.thumImage.rectTransform.Place(a, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
    }

    static TMP_Text Sub(RectTransform parent, Vector2 pos, float width, float size, Vector2? anchor = null)
    {
        TMP_Text t = Label(parent, "Sub", "미니언의 진화 방향을 선택하세요", size, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Place(anchor ?? new Vector2(0.5f, 1), new Vector2(0.5f, 1), pos, new Vector2(width, 110));
        t.enableAutoSizing = true;
        t.fontSizeMin = 24;
        t.fontSizeMax = size;
        return t;
    }

    // 갈래 2칸: 가로(gapX = 두 칸 중심 거리) 또는 세로(vertical, gapY = 위아래 중심 거리)
    static void Options(MinionEvolutionCanvas c, RectTransform parent, float y, Vector2 size, float gapX, bool vertical, float gapY = 330f)
    {
        c.options = new MinionEvolutionOption[2];
        for (int i = 0; i < 2; i++)
        {
            RectTransform opt;
            if (vertical)
            {
                Vector2 a = parent.name == "OptionColumn" ? new Vector2(0.5f, 1) : new Vector2(0.5f, 0.5f);
                float py = parent.name == "OptionColumn" ? -size.y / 2 - i * gapY : -350 - i * gapY;
                opt = Node(parent, $"Option{i}").Place(a, new Vector2(0.5f, 0.5f), new Vector2(0, py), size);
            }
            else
                opt = Node(parent, $"Option{i}").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(i == 0 ? -gapX / 2 : gapX / 2, y), size);
            RectTransform art = Part(opt, "Button_01_Yellow", "Art").Stretch();
            foreach (TMP_Text old in art.GetComponentsInChildren<TMP_Text>(true))
                Object.DestroyImmediate(old.gameObject);
            foreach (Button inner in art.GetComponentsInChildren<Button>(true))
                Object.DestroyImmediate(inner);
            NoRaycast(art.gameObject);
            Image hit = Hit(opt.gameObject);
            var o = opt.gameObject.AddComponent<MinionEvolutionOption>();
            o.button = opt.gameObject.AddComponent<Button>();
            o.button.targetGraphic = hit;

            Image shade = Img(opt, "DescBg", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.35f));
            if (vertical)
            {
                o.nameText = Label(opt, "Name", "진화 이름", 46, Color.white, TextAlignmentOptions.Left, true);
                o.nameText.rectTransform.Stretch(36, size.y - 96, 36, 18);
                shade.rectTransform.Stretch(22, 22, 22, 100);
                o.descText = Label(opt, "Desc", "설명", 32, DESC, TextAlignmentOptions.TopLeft);
                o.descText.rectTransform.Stretch(40, 32, 40, 112);
            }
            else
            {
                o.nameText = Label(opt, "Name", "진화 이름", 46, Color.white, TextAlignmentOptions.Center, true);
                o.nameText.rectTransform.Stretch(20, size.y - 110, 20, 26);
                shade.rectTransform.Stretch(22, 26, 22, 120);
                o.descText = Label(opt, "Desc", "설명", 32, DESC, TextAlignmentOptions.TopLeft);
                o.descText.rectTransform.Stretch(40, 40, 40, 136);
            }
            o.nameText.enableAutoSizing = true;
            o.nameText.fontSizeMin = 24;
            o.nameText.fontSizeMax = 46;
            o.nameText.textWrappingMode = TextWrappingModes.NoWrap;
            o.descText.enableAutoSizing = true;
            o.descText.fontSizeMin = 18;
            o.descText.fontSizeMax = 32;
            c.options[i] = o;
        }
    }

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        var c = go.GetComponent<MinionEvolutionCanvas>();
        if (c == null)
            return;
        Image board = Img(go.transform, "SampleBoard", null, Hex("2E3B2A"));
        board.rectTransform.Stretch();
        board.transform.SetAsFirstSibling();
        MinionData data = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .FirstOrDefault(m => m != null && m.thum != null);
        if (c.panel != null) c.panel.SetActive(true);
        if (c.titleText != null) c.titleText.text = "진화!";
        if (c.subText != null) c.subText.text = "마그미의 진화 방향을 선택하세요";
        if (c.thumImage != null && data != null)
        {
            Sprite s = null;
            try { s = data.GetEvolvedSprite(null); } catch { }
            c.thumImage.sprite = s != null ? s : data.thum;
        }
        // 지금은 종마다 갈래 1개 → 0번만 보이고 가운데 (실행 중과 같게)
        if (c.options != null && c.options.Length > 0)
        {
            for (int i = 1; i < c.options.Length; i++)
                if (c.options[i] != null) c.options[i].gameObject.SetActive(false);
            var o = c.options[0];
            var rt = (RectTransform)o.transform;
            rt.anchoredPosition = new Vector2(0, rt.anchoredPosition.y);
            o.nameText.text = "헬파이어 마그미";
            o.descText.text = "공격할 때마다 불길이 번져 주변 적을 3초간 불태웁니다. 불타는 적에게 주는 피해 +30%";
        }
    }
}
