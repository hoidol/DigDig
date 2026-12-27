using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 적 wave 정보(InGame 씬 GameCanvas/Panel/WaveEnemyInfoPanel) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   브레이크타임 = 다음 wave 적 방어 타입 / 적을 누르면 다시 보임 / 엘리트·보스를 누르면 그 적 + 강적 안내(StrongEnemyNote)
//   들어가는 것(지금 씬과 같은 연결): WaveEnemyInfoPanel(obj = Root, closeButton X, infoButton i → 상성표, strongEnemyNote)
//     + DefenceTypePanel(TitleText "중장갑" · DescText 공격 타입별 배율(색 글씨) · Image 방어 타입 그림)
//   DefenceTableCanvas.textStyle이 Root/TitleText를 가리킴 → 같은 경로로 둬서 적용 때 자동 연결
//   자리 = 화면 왼쪽 위, wave 타이머 아래 (가운데 위 WaveTimerPanel을 가리지 않음)
//   1_Card   : 지금 카드 정리 — 왼쪽 둥근 틀 안 그림, 오른쪽 유형·배율, X 오른쪽 위, i 오른쪽 아래, 강적 안내 = 아래 연한 빨강 글씨
//   2_Banner : 가로 띠 — 그림 · 유형(크게) · 배율 2줄 · i · X 한 줄 (낮고 넓게)
//   3_Tag    : 세로 표 — 위 리본(유형) / 가운데 큰 그림 / 아래 배율, X·i 모서리 (좁고 길게)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class WaveEnemyInfoPanelCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/WaveEnemyInfoPanel";
    public const string SCENE_PATH = "GameCanvas/Panel/WaveEnemyInfoPanel";

    static readonly (string file, string label)[] FILES =
    {
        ("WaveEnemy_1_Card", "1. 카드 정리 (그림 + 유형·배율)"),
        ("WaveEnemy_2_Banner", "2. 가로 띠 (낮고 넓게)"),
        ("WaveEnemy_3_Tag", "3. 세로 표 (리본 + 큰 그림)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 적 wave 정보 (GameCanvas/WaveEnemyInfoPanel)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color PANEL = Hex("2C2B29");
    static readonly Color DARK = Hex("1F1E1F");

    class Ctx
    {
        public RectTransform root; // WaveEnemyInfoPanel
        public RectTransform box;  // Root (obj)
        public WaveEnemyInfoPanel wave;
        public DefenceTypePanel def;
    }

    [MenuItem("Tools/UI/WaveEnemyInfoPanel/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, new Vector2(246, -380), new Vector2(460, 230), BuildCard);
            Save(scene, FILES[1].file, new Vector2(370, -340), new Vector2(700, 140), BuildBanner);
            Save(scene, FILES[2].file, new Vector2(196, -440), new Vector2(340, 340), BuildTag);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[WaveEnemyInfoPanel] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, Vector2 pos, Vector2 size, System.Action<Ctx> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "WaveEnemyInfoPanel", root =>
        {
            root.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), pos, size);
            var ctx = new Ctx
            {
                root = root,
                wave = root.gameObject.AddComponent<WaveEnemyInfoPanel>(),
                def = root.gameObject.AddComponent<DefenceTypePanel>(),
            };
            ctx.wave.defenceTypePanel = ctx.def;
            ctx.box = Node(root, "Root").Stretch();
            ctx.wave.obj = ctx.box.gameObject;
            build(ctx);
            ctx.box.gameObject.SetActive(false); // WaveEnemyInfoPanel.Start와 같게
        });
    }

    // ================= 1. 카드 정리 =================
    static void BuildCard(Ctx ctx)
    {
        RectTransform b = ctx.box;
        Frame(b, PANEL);

        // 왼쪽 둥근 틀 + 방어 타입 그림
        RectTransform ring = Part(b, "BasicFrame_Circle_H70_Border_Dark", "IconFrame");
        ring.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(136, 136));
        NoRaycast(ring.gameObject);
        Thum(ctx, b, new Vector2(0, 0.5f), new Vector2(90, 0), 104);

        Title(ctx, b, new Vector2(0, 1), new Vector2(176, -22), new Vector2(250, 64), 38, TextAlignmentOptions.Left);
        Desc(ctx, b, new Vector2(0, 1), new Vector2(176, -92), new Vector2(240, 100), 30, TextAlignmentOptions.TopLeft);

        Close(ctx, b, new Vector2(1, 1), new Vector2(-38, -38), 58);
        Info(ctx, b, new Vector2(1, 0), new Vector2(-40, 40), 60);
        Note(ctx, b, 92);
    }

    // ================= 2. 가로 띠 =================
    static void BuildBanner(Ctx ctx)
    {
        RectTransform b = ctx.box;
        Frame(b, new Color(0.12f, 0.11f, 0.11f, 0.94f));
        Image accent = Img(b, "Accent", "RoundSquareBody", Hex("C9A24A"));
        accent.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(8, 110));

        Thum(ctx, b, new Vector2(0, 0.5f), new Vector2(76, 0), 104);
        Title(ctx, b, new Vector2(0, 0.5f), new Vector2(140, 0), new Vector2(200, 80), 38, TextAlignmentOptions.Left, pivotLeft: true);
        Image div = Img(b, "Divider", null, new Color(1, 1, 1, 0.15f));
        div.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(350, 0), new Vector2(3, 96));
        Desc(ctx, b, new Vector2(0, 0.5f), new Vector2(366, 0), new Vector2(180, 110), 28, TextAlignmentOptions.MidlineLeft, pivotLeft: true);

        Info(ctx, b, new Vector2(1, 0.5f), new Vector2(-124, 0), 56);
        Close(ctx, b, new Vector2(1, 0.5f), new Vector2(-50, 0), 60);
        Note(ctx, b, 86);
    }

    // ================= 3. 세로 표 =================
    static void BuildTag(Ctx ctx)
    {
        RectTransform b = ctx.box;
        Frame(b, PANEL);

        // 위 리본 = 유형
        RectTransform ribbon = Part(b, "Label_Ribbon_02_Red", "Ribbon");
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        ribbon.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(-28, -36), new Vector2(250, 70));
        // 글씨는 리본 밖(Root 바로 아래)에 둬서 경로 Root/TitleText 유지
        Title(ctx, b, new Vector2(0.5f, 1), new Vector2(-28, -8), new Vector2(200, 56), 32, TextAlignmentOptions.Center);

        Image back = Img(b, "IconBg", "RoundSquareBody", DARK);
        back.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(136, 136));
        Thum(ctx, b, new Vector2(0.5f, 1), new Vector2(0, -148), 118);

        Desc(ctx, b, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(290, 90), 30, TextAlignmentOptions.Top, pivotBottom: true);

        Close(ctx, b, new Vector2(1, 1), new Vector2(-38, -36), 56);
        Info(ctx, b, new Vector2(0, 1), new Vector2(44, -120), 52);
        Note(ctx, b, 92);
    }

    // ================= 공용 =================
    static void Frame(RectTransform box, Color color)
    {
        Image bg = box.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = color;
        bg.raycastTarget = true; // 패널을 눌러도 뒤 게임 판이 반응하지 않게
        RectTransform border = Part(box, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        NoRaycast(border.gameObject);
    }

    static void Thum(Ctx ctx, RectTransform box, Vector2 anchor, Vector2 pos, float size)
    {
        Image img = Img(box, "Image", null);
        img.preserveAspect = true;
        img.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        ctx.def.thumImage = img;
    }

    static void Title(Ctx ctx, RectTransform box, Vector2 anchor, Vector2 pos, Vector2 size, float font, TextAlignmentOptions align, bool pivotLeft = false)
    {
        TMP_Text t = Label(box, "TitleText", "유형:중갑", font, Color.white, align, true);
        Vector2 pivot = pivotLeft ? new Vector2(0, 0.5f) : anchor.y >= 1 ? new Vector2(anchor.x, 1) : new Vector2(0.5f, 0.5f);
        if (!pivotLeft && anchor.x == 0) pivot.x = 0;
        t.rectTransform.Place(anchor, pivot, pos, size);
        t.enableAutoSizing = true;
        t.fontSizeMin = 20;
        t.fontSizeMax = font;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        ctx.def.titleText = t;
    }

    static void Desc(Ctx ctx, RectTransform box, Vector2 anchor, Vector2 pos, Vector2 size, float font, TextAlignmentOptions align, bool pivotLeft = false, bool pivotBottom = false)
    {
        TMP_Text t = Label(box, "DescText", "물리 <color=#FF0000>-50%</color>\n마법 <color=#00FF00>+100%</color>", font, Color.white, align, true);
        Vector2 pivot = pivotLeft ? new Vector2(0, 0.5f) : pivotBottom ? new Vector2(0.5f, 0) : new Vector2(0, 1);
        t.rectTransform.Place(anchor, pivot, pos, size);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = font;
        // (2026-12-26 사용자) 2줄 고정: 설명은 항상 약점·저항 2줄 → 줄바꿈 없이, 긴 줄은 자동 크기로 줄임
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.maxVisibleLines = 2;
        t.overflowMode = TextOverflowModes.Ellipsis;
        ctx.def.descText = t;
    }

    // X: 투명 버튼 판 + Layer Lab 둥근 닫기 그림 (클릭 연결은 코드 Start)
    static void Close(Ctx ctx, RectTransform box, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(box, "CloseButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 30, size + 30));
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        RectTransform art = Part(b, "Button_Close_Circle_01", "Art");
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = Vector2.zero;
        art.localScale = Vector3.one * (size / Mathf.Max(1f, art.sizeDelta.y)); // 부품 안쪽이 고정 크기 → 비율로 줄임
        NoRaycast(art.gameObject);
        RemoveButtons(art);
        ctx.wave.closeButton = btn;
    }

    // i: 상성표 열기 (클릭 연결은 코드 Start)
    static void Info(Ctx ctx, RectTransform box, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(box, "InfoButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 20, size + 20));
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        RectTransform art = Part(b, "Button_Info", "Art");
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = Vector2.zero;
        art.localScale = Vector3.one * (size / Mathf.Max(1f, art.sizeDelta.y));
        NoRaycast(art.gameObject);
        RemoveButtons(art);
        ctx.wave.infoButton = btn;
    }

    // Layer Lab 부품 안 Button은 지움 (바깥 투명 판이 받음)
    static void RemoveButtons(RectTransform art)
    {
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
    }

    // 강적 안내 (엘리트·보스를 눌렀을 때만): 판 바로 아래 글씨 (코드가 글씨 오브젝트만 켜고 끔 → 바탕 없이 테두리 글씨, 연한 빨강)
    static void Note(Ctx ctx, RectTransform box, float h)
    {
        TMP_Text t = Label(box, "StrongEnemyNote", "강적(엘리트 및 보스)은 슬로우 및 스턴 등의 효과를 절반만 받습니다.", 26, Hex("FFB4A8"), TextAlignmentOptions.Top, true);
        t.rectTransform.anchorMin = new Vector2(0, 0);
        t.rectTransform.anchorMax = new Vector2(1, 0);
        t.rectTransform.pivot = new Vector2(0.5f, 1);
        t.rectTransform.anchoredPosition = new Vector2(0, -8);
        t.rectTransform.sizeDelta = new Vector2(40, h);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = 26;
        ctx.wave.strongEnemyNote = t;
        t.gameObject.SetActive(false);
    }

    // ================= 미리보기 예시 (중장갑, 엘리트를 누른 상태) =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            // wave 타이머 자리 (가운데 위)
            Image timer = Img(screen, "SampleWaveTimer", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.45f));
            timer.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -128), new Vector2(745, 233));
            timer.transform.SetSiblingIndex(1);
            TMP_Text tt = Label(timer.transform, "Text", "Wave 5  (WaveTimerPanel)", 36, new Color(1, 1, 1, 0.5f));
            tt.rectTransform.Stretch();
        }
        var wave = go.GetComponent<WaveEnemyInfoPanel>();
        if (wave == null)
            return;
        wave.obj.SetActive(true);
        var def = wave.defenceTypePanel;
        try
        {
            def.SetDefenceType(DefenceType.Armored);
        }
        catch
        {
            def.titleText.text = "유형:중장갑";
            def.descText.text = "물리 <color=#FF0000>-50%</color>\n마법 <color=#00FF00>+100%</color>";
        }
        if (def.thumImage.sprite == null)
            def.thumImage.sprite = Sp("shield");
        if (wave.strongEnemyNote != null)
            wave.strongEnemyNote.gameObject.SetActive(true);
    }
}
