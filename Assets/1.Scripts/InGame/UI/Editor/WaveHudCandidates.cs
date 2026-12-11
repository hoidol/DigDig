using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 wave 글씨·타이머 + 일시정지·배속 버튼 (InGame 씬 GameCanvas/Panel 의 형제 4개) 모양 후보 3종 — UI Picker parts 교체
//   들어가는 것(지금 씬과 같은 이름·연결):
//     WaveTimerPanel (WaveTimerPanel: timeText, timeRoot = 타이머 묶음) — wave 글씨 바탕도 여기 (WaveText보다 먼저 그려서 뒤에 깔림)
//     WaveText       (루트 = TMP → GameCanvas.waveText가 적용 때 자동 연결)
//     PauseButton    (지금 씬처럼 꺼 둠, 기능 코드 없음)
//     SpeedUpButton  (SpeedUpButton + Button, speedText "X1". 배속 값 = 지금 씬 {1, 2} / 상품 {1,1.5,2,3,5})
//   타이머는 카드 소환 모드(GameSetting.USE_WAVE_MINION_OFFER)에서는 안 보임 → 꺼져도 wave 글씨만으로 어색하지 않게
//   오른쪽 위 x -116 ~ 0 줄은 피해 집계·미션 버튼 자리 → 배속 버튼은 그 왼쪽
//   1_Plate  : 가운데 위 어두운 판 + 큰 WAVE, 아래 작은 시계 칩 / 배속 = 네모 버튼(속도 그림 + X1)
//   2_Ribbon : 가운데 위 리본 제목 + 리본 아래 타이머 / 배속 = 둥근 버튼(큰 X1)
//   3_Corner : 왼쪽 위 해골 아이콘 띠 "WAVE 12 | 1:23" 한 줄 / 배속 = 가로 알약 버튼(속도 그림 + X1)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class WaveHudCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/WaveHud";
    public const string PARENT_PATH = "GameCanvas/Panel";

    static readonly (string file, string label)[] FILES =
    {
        ("WaveHud_1_Plate", "1. 가운데 판 + 시계 칩 / 네모 배속"),
        ("WaveHud_2_Ribbon", "2. 리본 제목 / 둥근 배속"),
        ("WaveHud_3_Corner", "3. 왼쪽 위 한 줄 띠 / 알약 배속"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 wave 글씨·타이머·일시정지·배속 (GameCanvas/Panel)",
        scenePath = PARENT_PATH,
        parts = new[] { "WaveTimerPanel", "WaveText", "PauseButton", "SpeedUpButton" },
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.88f);
    static readonly Color CHIP = new(0, 0, 0, 0.55f);
    static readonly Color GOLD = Hex("FFD35A");

    class Ctx
    {
        public RectTransform root;
        public WaveTimerPanel timer;
        public TMP_Text waveText;
    }

    [MenuItem("Tools/UI/WaveHud/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildPlate);
            Save(scene, FILES[1].file, BuildRibbon);
            Save(scene, FILES[2].file, BuildCorner);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[WaveHud] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "WaveHud", root =>
        {
            root.Stretch();
            var ctx = new Ctx { root = root };
            RectTransform panel = Node(root, "WaveTimerPanel");
            ctx.timer = panel.gameObject.AddComponent<WaveTimerPanel>();
            ctx.waveText = Label(root, "WaveText", "WAVE 1", 56, Color.white, TextAlignmentOptions.Center, true);
            ctx.waveText.textWrappingMode = TextWrappingModes.NoWrap;
            build(ctx);
            Pause(root);
            ctx.timer.timeRoot.SetActive(false); // WaveTimerPanel.Start와 같게
        });
    }

    // ================= 1. 가운데 판 + 시계 칩 =================
    static void BuildPlate(Ctx ctx)
    {
        RectTransform panel = (RectTransform)ctx.timer.transform;
        panel.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(380, 160));
        Image plate = Img(panel, "WaveBg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
        plate.rectTransform.Top(0, 0, 380, 92);
        RectTransform border = Part(plate.transform, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        NoRaycast(border.gameObject);

        ctx.waveText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -86), new Vector2(360, 80));
        ctx.waveText.fontSize = 56;

        TimeChip(ctx, panel, new Vector2(0, -100), new Vector2(200, 54), 36);

        Speed(ctx.root, new Vector2(-190, -75), new Vector2(110, 110), "Square");
    }

    // ================= 2. 리본 제목 =================
    static void BuildRibbon(Ctx ctx)
    {
        RectTransform panel = (RectTransform)ctx.timer.transform;
        panel.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(560, 170));
        RectTransform ribbon = Part(panel, "Title_Tapered_01_Dark", "WaveBg");
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        ribbon.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(520, 98));

        ctx.waveText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -84), new Vector2(380, 80));
        ctx.waveText.fontSize = 54;
        ctx.waveText.color = Hex("FFF3D6");

        TimeChip(ctx, panel, new Vector2(0, -104), new Vector2(180, 50), 32);

        Speed(ctx.root, new Vector2(-190, -75), new Vector2(104, 104), "Circle");
    }

    // ================= 3. 왼쪽 위 한 줄 띠 =================
    static void BuildCorner(Ctx ctx)
    {
        RectTransform panel = (RectTransform)ctx.timer.transform;
        panel.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -44), new Vector2(540, 96));
        Image bar = Img(panel, "WaveBg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
        bar.rectTransform.Stretch();
        Image accent = Img(panel, "Accent", "RoundSquareBody", GOLD);
        accent.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(8, 70));
        Image skull = Img(panel, "Icon", "UI_Play_Skull_01");
        skull.preserveAspect = true;
        skull.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58, 0), new Vector2(64, 64));

        ctx.waveText.alignment = TextAlignmentOptions.Left;
        ctx.waveText.fontSize = 50;
        ctx.waveText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(118, -92), new Vector2(220, 80));

        // 타이머 = 띠 오른쪽 칸 (구분선 + 시계 + 시간). 꺼지면 띠 오른쪽이 비지만 어색하지 않게 어두운 판만 남음
        RectTransform time = Node(panel, "TimeRoot").Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(170, 80));
        Image div = Img(time, "Divider", null, new Color(1, 1, 1, 0.18f));
        div.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 60));
        Image clock = Img(time, "Icon", "Item_Clock_01_Gold");
        clock.preserveAspect = true;
        clock.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(40, 40));
        TMP_Text t = Label(time, "TimeText", "0:00", 36, Color.white, TextAlignmentOptions.Left, true);
        t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(110, 60));
        t.textWrappingMode = TextWrappingModes.NoWrap;
        ctx.timer.timeText = t;
        ctx.timer.timeRoot = time.gameObject;

        Speed(ctx.root, new Vector2(-210, -75), new Vector2(160, 84), "Pill");
    }

    // ================= 공용 =================
    // 타이머 칩 (WaveTimerPanel 안 위쪽 가운데 기준): 어두운 둥근 바탕 + 시계 + 시간
    static void TimeChip(Ctx ctx, RectTransform panel, Vector2 pos, Vector2 size, float font)
    {
        Image chip = Img(panel, "TimeRoot", "BasicFrame_Rectangle_01~04_Bg", CHIP);
        chip.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), pos, size);
        Image clock = Img(chip.transform, "Icon", "Item_Clock_01_Gold");
        clock.preserveAspect = true;
        clock.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.6f, 0), new Vector2(size.y * 0.8f, size.y * 0.8f));
        TMP_Text t = Label(chip.transform, "TimeText", "0:00", font, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(size.y, 0, 8, 0);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        ctx.timer.timeText = t;
        ctx.timer.timeRoot = chip.gameObject;
    }

    // 배속 버튼: style = Square(Layer Lab 네모 버튼 + 속도 그림 + 아래 글씨) / Circle(둥근 판 + 큰 글씨) / Pill(가로 알약 + 그림·글씨)
    static void Speed(RectTransform root, Vector2 pos, Vector2 size, string style)
    {
        RectTransform b = Node(root, "SpeedUpButton").Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), pos, size);
        Image hit = Hit(b.gameObject);
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        TMP_Text text;
        switch (style)
        {
            case "Square":
            {
                RectTransform art = Part(b, "Button_x2_02", "Art").Stretch();
                foreach (Image icon in art.GetComponentsInChildren<Image>(true))
                    if (icon.name == "Icon")
                        Object.DestroyImmediate(icon.gameObject);
                Clean(art);
                Image sp = Img(b, "Icon", "UI_Common_Speed_01_Yellow");
                sp.preserveAspect = true;
                sp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -size.y * 0.36f), new Vector2(size.x * 0.5f, size.y * 0.42f));
                text = Label(b, "Text (TMP)", "X1", 34, Color.white, TextAlignmentOptions.Center, true);
                text.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(size.x, 44));
                break;
            }
            case "Circle":
            {
                Image bg = Img(b, "Bg", "Button_Circle_01_White_Bg", Hex("3A3532"));
                bg.rectTransform.Stretch();
                Image ring = Img(b, "Ring", "Button_Circle_01_White_Bg", GOLD);
                ring.rectTransform.Stretch(-4, -4, -4, -4);
                ring.transform.SetAsFirstSibling();
                text = Label(b, "Text (TMP)", "X1", 42, GOLD, TextAlignmentOptions.Center, true);
                text.rectTransform.Stretch(0, 0, 0, 4);
                break;
            }
            default:
            {
                Image bg = Img(b, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
                bg.rectTransform.Stretch();
                Image sp = Img(b, "Icon", "UI_Common_Speed_01_Yellow");
                sp.preserveAspect = true;
                sp.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42, 0), new Vector2(50, 50));
                text = Label(b, "Text (TMP)", "X1", 40, Color.white, TextAlignmentOptions.Center, true);
                text.rectTransform.Stretch(72, 0, 6, 0);
                break;
            }
        }
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var speed = b.gameObject.AddComponent<SpeedUpButton>();
        speed.speedText = text;
        speed.speeds = new[] { 1f, 2f };                      // 지금 씬 값
        speed.speedUpSpeeds = new[] { 1f, 1.5f, 2f, 3f, 5f }; // GameSpeedUp 상품
    }

    // 일시정지 (기능 코드 없음, 지금 씬처럼 꺼 둠): 배속 버튼 왼쪽에 Layer Lab 일시정지 버튼
    static void Pause(RectTransform root)
    {
        RectTransform b = Node(root, "PauseButton").Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-61, -67), new Vector2(96, 96));
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        RectTransform art = Part(b, "Button_Pause_01", "Art").Stretch();
        Clean(art);
        b.gameObject.SetActive(false);
    }

    // Layer Lab 부품 안 Button·클릭 받기 지움 (바깥 투명 판이 받음)
    static void Clean(RectTransform art)
    {
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
        NoRaycast(art.gameObject);
    }

    // ================= 미리보기 예시 (wave 12, 남은 1:23, X2) =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            // 오른쪽 위 피해 집계·미션 버튼 자리
            for (int i = 0; i < 2; i++)
            {
                Image slot = Img(screen, $"SampleRightButton{i}", "BasicFrame_Rectangle_01~04_Bg", new Color(1, 1, 1, 0.18f));
                slot.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-61, -75 - 126 * i), new Vector2(110, 110));
            }
        }
        var timer = go.GetComponentInChildren<WaveTimerPanel>(true);
        if (timer != null)
        {
            if (timer.timeRoot != null)
                timer.timeRoot.SetActive(true);
            timer.timeText.text = "1:23";
        }
        Transform wave = go.transform.Find("WaveText");
        if (wave != null)
            wave.GetComponent<TMP_Text>().text = "WAVE 12";
        var speed = go.GetComponentInChildren<SpeedUpButton>(true);
        if (speed != null)
            speed.speedText.text = "X2";
    }
}
