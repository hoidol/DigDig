using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 결과 창(ResultCanvas) 모양 후보 3종 — Layer Lab 부품 조립, 캔버스째 교체 (UI Picker componentType)
//   들어가는 것(지금 씬과 같은 연결, 루트 = ResultCanvas + ResultStatsPanel + ClearTipInputPanel):
//     제목(resultTitleText, 코드가 "STAGE CLEAR!"/"GAME OVER") · 최종 웨이브(curWaveText "WAVE N") · 최고 기록 표(newRecordObj)
//     · EXP 줄(expValueText "+28" · expSlider · curLvText(레벨 손잡이) · lvUpText "Level Up!")
//     · 게임 기록 칸 템플릿(ResultStatRow, 6칸 복사) · 피해 순위 줄 템플릿(DamageMeterSystemPanel, 장착 미니언 + 슬라임)
//     · 클리어 팁 입력(클리어일 때만, 꺼 둠) · [홈](OnClickedHome) · [EXP 2배](광고, adDoubleRewardButton)
//   1_Popup : 지금 배치 정리 — 노란 리본 팝업, 웨이브 / EXP / 기록 2열 / 피해 순위 / 버튼 2개
//   2_Full  : 화면 전체 — 위 큰 제목(빛) + 아주 큰 웨이브, EXP 띠, 카드 2장(기록 3열 칸 · 피해 순위), 아래 넓은 버튼
//   3_Tiles : 파란 리본 팝업 — 위 요약 칸 2개(최종 웨이브 · 레벨/EXP), 기록 = 값이 큰 3열 칸, 피해 순위, 버튼
// 비교·적용 = Tools/UI/UI Picker (InGame 씬)
public static class ResultCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/ResultCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("Result_1_Popup", "1. 노란 리본 팝업 (지금 배치 정리)"),
        ("Result_2_Full", "2. 화면 전체 + 큰 제목 + 카드 2장"),
        ("Result_3_Tiles", "3. 파란 리본 팝업 + 요약 칸 + 큰 숫자 기록"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 결과 창 (ResultCanvas)",
        componentType = typeof(ResultCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color CELL = Hex("2B2A2B");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color EXP = Hex("6FD3FF");

    class Ctx
    {
        public ResultCanvas c;
        public ResultStatsPanel stats;
        public ClearTipInputPanel tip;
        public RectTransform root;
    }

    [MenuItem("Tools/UI/ResultCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[2].file, BuildTiles);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ResultCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx> build)
    {
        var go = new GameObject("ResultCanvas", typeof(RectTransform));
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
        var ctx = new Ctx
        {
            c = go.AddComponent<ResultCanvas>(),
            tip = go.AddComponent<ClearTipInputPanel>(),
            stats = go.AddComponent<ResultStatsPanel>(),
            root = (RectTransform)go.transform,
        };
        ctx.c.statsPanel = ctx.stats;
        ctx.c.clearTipInput = ctx.tip;
        build(ctx);
        if (ctx.c.lvUpText != null) ctx.c.lvUpText.SetActive(false);
        if (ctx.tip.rootObject != null) ctx.tip.rootObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 노란 리본 팝업 =================
    static void BuildPopup(Ctx x)
    {
        Dim(x.root, 0.85f);
        RectTransform box = Part(x.root, "Popup_Box_02_DecoLine_Basic", "Box").Center(0, 0, 1100, 1740);
        Hit(box.gameObject);
        Ribbon(x, box, "Title_01_Deco_Yellow", 780);

        WaveBlock(x, box, -150, 1000, false);
        ExpRow(x, box, -400, 900);
        SectionHeader(box, -500, 960, "Result_StatsTitle", "게임 기록", new Color(1, 1, 1, 0.3f));
        Stats(x, box, -570, new Vector2(470, 64), 2, false, 3);
        SectionHeader(box, -820, 960, "Result_DamageTitle", "피해 순위", new Color(1, 1, 1, 0.3f));
        Damage(x, box, -890, 960, 58);
        ClearTip(x, box, -1290, 960);
        Buttons(x, box, 70, 420, 150);
    }

    // ================= 2. 화면 전체 =================
    static void BuildFull(Ctx x)
    {
        Image bg = Img(x.root, "Panel", null, new Color(0.06f, 0.06f, 0.08f, 0.94f), true);
        bg.rectTransform.Stretch();
        RectTransform safe = Node(bg.transform, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();

        Image glow = Img(safe, "TitleGlow", "FxCoreGlow", new Color(GOLD.r, GOLD.g, GOLD.b, 0.35f));
        glow.rectTransform.Top(0, -40, 1100, 360);
        x.c.resultTitleText = Label(safe, "ResultTitleText", "STAGE CLEAR!", 96, GOLD, TextAlignmentOptions.Center, true);
        x.c.resultTitleText.rectTransform.Top(0, -110, 1100, 130);
        x.c.resultTitleText.enableAutoSizing = true;
        x.c.resultTitleText.fontSizeMin = 50;
        x.c.resultTitleText.fontSizeMax = 96;

        WaveBlock(x, safe, -250, 1000, true);
        Image band = Img(safe, "ExpBand", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.45f));
        band.rectTransform.Top(0, -470, 1100, 110);
        ExpRow(x, band.rectTransform, -20, 960);

        RectTransform rec = Card(safe, "RecordCard", -610, 1100, 330);
        SectionHeader(rec, -16, 1040, "Result_StatsTitle", "게임 기록", new Color(1, 1, 1, 0.3f), true);
        Stats(x, rec, -86, new Vector2(334, 110), 3, true, 2);
        RectTransform dmg = Card(safe, "DamageCard", -965, 1100, 510);
        SectionHeader(dmg, -16, 1040, "Result_DamageTitle", "피해 순위", new Color(1, 1, 1, 0.3f), true);
        Damage(x, dmg, -86, 1040, 60);
        ClearTip(x, safe, -1500, 1100);
        Buttons(x, safe, 60, 530, 160);
    }

    // ================= 3. 파란 리본 + 요약 칸 =================
    static void BuildTiles(Ctx x)
    {
        Dim(x.root, 0.85f);
        RectTransform box = Part(x.root, "Popup_Box_02_DecoLine_Basic_Blue", "Box").Center(0, 0, 1100, 1740);
        Hit(box.gameObject);
        Ribbon(x, box, "Title_01_Deco_Blue", 780);

        // 위 요약 칸 2개: 최종 웨이브 / 레벨 + EXP
        RectTransform wave = Card(box, "WaveCard", -150, 470, 250, -245);
        WaveBlock(x, wave, -20, 450, false, 74);
        RectTransform lv = Card(box, "ExpCard", -150, 470, 250, 245);
        TMP_Text expTitle = Label(lv, "ExpTitleText", "EXP", 36, GRAY);
        expTitle.rectTransform.Top(0, -22, 400, 50);
        x.c.expValueText = Label(lv, "ExpValueText", "+28", 72, EXP, TextAlignmentOptions.Center, true);
        x.c.expValueText.rectTransform.Top(0, -70, 400, 90);
        ExpSlider(x, lv, new Vector2(0, -190), 380);
        LvUp(x, lv, new Vector2(150, -25));

        SectionHeader(box, -440, 960, "Result_StatsTitle", "게임 기록", new Color(1, 1, 1, 0.3f));
        Stats(x, box, -510, new Vector2(316, 120), 3, true, 2);
        SectionHeader(box, -800, 960, "Result_DamageTitle", "피해 순위", new Color(1, 1, 1, 0.3f));
        Damage(x, box, -870, 960, 58);
        ClearTip(x, box, -1270, 960);
        Buttons(x, box, 70, 420, 150);
    }

    // ================= 공용 =================
    static void Ribbon(Ctx x, RectTransform box, string prefab, float width)
    {
        RectTransform ribbon = Part(box, prefab, "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(width, 130));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        x.c.resultTitleText = Label(ribbon, "ResultTitleText", "STAGE CLEAR!", 60, Color.white, TextAlignmentOptions.Center, true);
        x.c.resultTitleText.rectTransform.Stretch(60, 10, 60, 14);
        x.c.resultTitleText.enableAutoSizing = true;
        x.c.resultTitleText.fontSizeMin = 30;
        x.c.resultTitleText.fontSizeMax = 60;
    }

    static RectTransform Card(RectTransform parent, string name, float y, float w, float h, float xPos = 0)
    {
        Image card = Img(parent, name, "BasicFrame_Rectangle_01~04_Bg", DARK);
        card.rectTransform.Top(xPos, y, w, h);
        return card.rectTransform;
    }

    // "최종 웨이브" + 큰 "WAVE N" + 최고 기록 표
    static void WaveBlock(Ctx x, RectTransform parent, float y, float width, bool huge, float waveSize = 0)
    {
        TMP_Text label = Label(parent, "FinalWaveText", "최종 웨이브", 36, GRAY);
        label.rectTransform.Top(0, y, width, 50);
        label.Key("Result_FinalWave");
        float size = waveSize > 0 ? waveSize : huge ? 130 : 96;
        x.c.curWaveText = Label(parent, "WaveText", "WAVE 12", size, Color.white, TextAlignmentOptions.Center, true);
        x.c.curWaveText.rectTransform.Top(0, y - 50, width, size + 30);
        x.c.curWaveText.textWrappingMode = TextWrappingModes.NoWrap;
        x.c.curWaveText.enableAutoSizing = true;
        x.c.curWaveText.fontSizeMin = 40;
        x.c.curWaveText.fontSizeMax = size;

        RectTransform badge = Part(parent, "Badge_Crimped_01_Yellow", "NewRecord");
        if (waveSize > 0) // 작은 칸: 오른쪽 위 모서리
            badge.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-30, -20), new Vector2(120, 120));
        else
            badge.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(huge ? 400 : 330, y - 50 - (size + 30) / 2), new Vector2(120, 120));
        badge.localEulerAngles = new Vector3(0, 0, -12);
        foreach (TMP_Text old in badge.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        TMP_Text best = Label(badge, "Text", "BEST", 34, Hex("5A3A00"), TextAlignmentOptions.Center);
        best.rectTransform.Stretch();
        NoRaycast(badge.gameObject);
        if (waveSize > 0) badge.localScale = Vector3.one * 0.8f;
        x.c.newRecordObj = badge.gameObject;
    }

    // "EXP" "+28" + 바(왼쪽 레벨 손잡이) + "Level Up!"
    static void ExpRow(Ctx x, RectTransform parent, float y, float width)
    {
        RectTransform row = Node(parent, "ExpRow").Top(0, y, width, 70);
        TMP_Text t = Label(row, "ExpTitleText", "EXP", 40, GRAY, TextAlignmentOptions.Left, true);
        t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(100, 60));
        x.c.expValueText = Label(row, "ExpValueText", "+28", 44, EXP, TextAlignmentOptions.Left, true);
        x.c.expValueText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(100, 0), new Vector2(150, 60));
        float barW = width - 330;
        ExpSlider(x, row, new Vector2(width / 2 - 20 - barW / 2, 0), barW, new Vector2(0.5f, 0.5f));
        LvUp(x, row, new Vector2(width / 2 - 70, 46), new Vector2(0.5f, 0.5f));
    }

    static void ExpSlider(Ctx x, RectTransform parent, Vector2 pos, float width, Vector2? anchor = null)
    {
        Vector2 a = anchor ?? new Vector2(0.5f, 1);
        RectTransform sl = Node(parent, "ExpSlider").Place(a, new Vector2(0.5f, 0.5f), pos, new Vector2(width, 36));
        Image bg = Img(sl, "Bg", "Slider_01_White_Bg", Hex("1E1D1E"));
        bg.rectTransform.Stretch();
        RectTransform area = Node(sl, "Fill Area").Stretch(4, 4, 4, 4);
        Image fill = Img(area, "Fill", "Slider_01_White_Fill", EXP);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0.6f, 1);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        var slider = sl.gameObject.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.fillRect = fill.rectTransform;
        slider.value = 0.6f;
        x.c.expSlider = slider;
        // 왼쪽 레벨 손잡이 (유저 레벨)
        Image handle = Img(sl, "CurLv", "Slider_Hande_01_Handle");
        handle.preserveAspect = true;
        handle.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-6, 0), new Vector2(78, 78));
        x.c.curLvText = Label(handle.transform, "LvText", "7", 40, Color.white, TextAlignmentOptions.Center, true);
        x.c.curLvText.rectTransform.Stretch(0, 0, 0, 4);
    }

    static void LvUp(Ctx x, RectTransform parent, Vector2 pos, Vector2? anchor = null)
    {
        TMP_Text t = Label(parent, "LvUpText", "Level Up!", 30, GOLD, TextAlignmentOptions.Center, true);
        t.rectTransform.Place(anchor ?? new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), pos, new Vector2(200, 44));
        x.c.lvUpText = t.gameObject;
    }

    // 게임 기록: 칸 템플릿 1개 (ResultStatsPanel이 6칸 복사). tall = 값이 크게 위 / 이름 작게 아래
    static void Stats(Ctx x, RectTransform parent, float y, Vector2 cell, int columns, bool tall, int rows)
    {
        float spacing = 14;
        float w = cell.x * columns + spacing * (columns - 1);
        float h = cell.y * rows + spacing * (rows - 1);
        RectTransform grid = Node(parent, "ResultStats").Top(0, y, w, h);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = new Vector2(spacing, spacing);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = columns;
        g.childAlignment = TextAnchor.UpperCenter;
        x.stats.statContainer = grid;

        Image bg = Img(grid, "StatRow_Template", "Button_02_White_Bg", CELL);
        var row = bg.gameObject.AddComponent<ResultStatRow>();
        if (tall)
        {
            row.valueText = Label(bg.transform, "ValueText", "0", 46, Color.white, TextAlignmentOptions.Center, true);
            row.valueText.rectTransform.Stretch(8, cell.y * 0.36f, 8, 6);
            row.labelText = Label(bg.transform, "LabelText", "플레이 시간", 26, GRAY, TextAlignmentOptions.Center);
            row.labelText.rectTransform.Stretch(8, 6, 8, cell.y * 0.64f);
        }
        else
        {
            row.labelText = Label(bg.transform, "LabelText", "플레이 시간", 28, GRAY, TextAlignmentOptions.Left);
            row.labelText.rectTransform.Stretch(22, 0, cell.x * 0.45f, 0);
            row.valueText = Label(bg.transform, "ValueText", "0", 32, Color.white, TextAlignmentOptions.Right, true);
            row.valueText.rectTransform.Stretch(cell.x * 0.55f, 0, 22, 0);
        }
        foreach (TMP_Text t in new[] { row.labelText, row.valueText })
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 16;
            t.fontSizeMax = t.fontSize;
        }
        x.stats.statRowTemplate = row;
        bg.gameObject.SetActive(false);
    }

    // 피해 순위: 줄 템플릿 1개 (그림 · 이름(+스킬%) · 바 · 피해 · 비율)
    static void Damage(Ctx x, RectTransform parent, float y, float width, float rowH)
    {
        RectTransform list = Node(parent, "ResultDamage").Top(0, y, width, (rowH + 8) * 6);
        var v = list.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8;
        v.childControlWidth = true;
        v.childControlHeight = false;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        x.stats.damageContainer = list;

        Image bg = Img(list, "DamageRow_Template", "Button_02_White_Bg", CELL);
        bg.rectTransform.sizeDelta = new Vector2(width, rowH);
        var p = bg.gameObject.AddComponent<DamageMeterSystemPanel>();
        Transform r = bg.transform;
        p.thumImage = Img(r, "Thum", null);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38, 0), new Vector2(rowH - 8, rowH - 8));
        p.nameText = Label(r, "NameText", "이름", 28, Color.white, TextAlignmentOptions.Left, true);
        p.nameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(76, 0), new Vector2(200, rowH));
        p.nameText.textWrappingMode = TextWrappingModes.NoWrap;
        p.nameText.enableAutoSizing = true;
        p.nameText.fontSizeMin = 16;
        p.nameText.fontSizeMax = 28;

        RectTransform sl = Node(r, "Slider");
        sl.anchorMin = new Vector2(0, 0.5f);
        sl.anchorMax = new Vector2(1, 0.5f);
        sl.offsetMin = new Vector2(286, -11);
        sl.offsetMax = new Vector2(-250, 11);
        Image sbg = Img(sl, "Bg", "Slider_01_White_Bg", Hex("141314"));
        sbg.rectTransform.Stretch();
        RectTransform area = Node(sl, "Fill Area").Stretch(3, 3, 3, 3);
        Image fill = Img(area, "Fill", "Slider_01_White_Fill", Hex("F29A3A"));
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0.6f, 1);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        p.slider = sl.gameObject.AddComponent<Slider>();
        p.slider.interactable = false;
        p.slider.transition = Selectable.Transition.None;
        p.slider.navigation = new Navigation { mode = Navigation.Mode.None };
        p.slider.fillRect = fill.rectTransform;
        p.slider.value = 0.6f;
        p.detailText = Label(sl, "DetailText", "스킬 0%", 22, GOLD, TextAlignmentOptions.Left, true);
        p.detailText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(200, 30));

        p.damageText = Label(r, "DamageText", "0", 32, Color.white, TextAlignmentOptions.Right, true);
        p.damageText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-110, 0), new Vector2(130, rowH));
        p.percentText = Label(r, "PercentText", "0%", 26, GRAY, TextAlignmentOptions.Right);
        p.percentText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(86, rowH));
        x.stats.damageRowTemplate = p;
        bg.gameObject.SetActive(false);
    }

    // 클리어 팁 입력 (클리어일 때만 켜짐): 입력칸 + 등록
    static void ClearTip(Ctx x, RectTransform parent, float y, float width)
    {
        RectTransform root = Node(parent, "ClearTipInput").Top(0, y, width, 90);
        x.tip.rootObject = root.gameObject;
        GameObject inputGo = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        inputGo.name = "InputField (TMP)";
        var irt = (RectTransform)inputGo.transform;
        irt.SetParent(root, false);
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = new Vector2(0.74f, 1);
        irt.offsetMin = irt.offsetMax = Vector2.zero;
        Image ibg = inputGo.GetComponent<Image>();
        ibg.sprite = Sp("Button_02_White_Bg");
        ibg.type = Image.Type.Sliced;
        ibg.color = CELL;
        var input = inputGo.GetComponent<TMP_InputField>();
        input.characterLimit = ClearTipManager.MAX_LENGTH;
        input.lineType = TMP_InputField.LineType.SingleLine;
        foreach (TMP_Text t in inputGo.GetComponentsInChildren<TMP_Text>(true))
        {
            t.font = UiKit.Font;
            t.fontSharedMaterial = UiKit.Font.material;
            t.fontSize = 30;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.color = Color.white;
        }
        if (input.placeholder is TMP_Text ph)
        {
            ph.text = "클리어 팁 남기기 (최대 40자)";
            ph.color = new Color(0.7f, 0.68f, 0.65f, 0.8f);
            ph.fontStyle = FontStyles.Normal;
        }
        x.tip.inputField = input;
        RectTransform btn = Part(root, "Button_02_Green", "SubmitButton");
        btn.anchorMin = new Vector2(0.76f, 0);
        btn.anchorMax = new Vector2(1, 1);
        btn.offsetMin = btn.offsetMax = Vector2.zero;
        foreach (TMP_Text old in btn.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(btn.gameObject);
        x.tip.submitButton = OnClick(btn.gameObject, x.tip.OnClickedSubmit, Hit(btn.gameObject));
        x.tip.submitText = Label(btn, "Text", "등록", 34, Color.white, TextAlignmentOptions.Center, true);
        x.tip.submitText.rectTransform.Stretch();
    }

    // [홈] [EXP 2배 (광고)]
    static void Buttons(Ctx x, RectTransform parent, float bottom, float w, float h)
    {
        RectTransform row = Node(parent, "Buttons").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(w * 2 + 40, h));
        RectTransform home = IconButton(row, "Button_02_Gray", "HomeButton", "home", "Common_Home", "홈", w, h, x.c.OnClickedHome);
        home.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(w, h));
        RectTransform dbl = IconButton(row, "Button_02_Mint", "adDoubleRewardButton", "Ad", "Result_DoubleExp", "EXP 2배", w, h, x.c.OnClickedDoubleReward);
        dbl.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(w, h));
        x.c.adDoubleRewardButton = dbl.gameObject;
    }

    public static RectTransform IconButton(RectTransform parent, string prefab, string name, string icon, string key, string kr, float w, float h, UnityEngine.Events.UnityAction call)
    {
        RectTransform b = Part(parent, prefab, name);
        b.sizeDelta = new Vector2(w, h);
        foreach (TMP_Text old in b.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(b.gameObject);
        OnClick(b.gameObject, call, Hit(b.gameObject));
        Image ic = Img(b, "Icon", icon);
        ic.preserveAspect = true;
        ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(h * 0.55f, 4), new Vector2(h * 0.55f, h * 0.55f));
        TMP_Text t = Label(b, "TitleText", kr, 50, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(h * 0.95f, 8, 20, 12);
        t.enableAutoSizing = true;
        t.fontSizeMin = 26;
        t.fontSizeMax = 50;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.Key(key);
        return b;
    }

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        var c = go.GetComponent<ResultCanvas>();
        var s = go.GetComponent<ResultStatsPanel>();
        if (c == null)
            return;
        TranslateAll(go);
        if (c.resultTitleText != null) c.resultTitleText.text = "STAGE CLEAR!";
        if (c.curWaveText != null) c.curWaveText.text = "WAVE 50";
        if (c.expValueText != null) c.expValueText.text = "+50";
        if (c.curLvText != null) c.curLvText.text = "8";
        if (c.lvUpText != null) c.lvUpText.SetActive(true);
        if (s == null || s.statRowTemplate == null || s.damageRowTemplate == null)
            return;
        (string, string)[] stats =
        {
            ("플레이 시간", "18:42"), ("처치한 적", "1,284"), ("강적 처치", "12"),
            ("놓친 적", "3"), ("놓은 카드", "64"), ("합성 · 진화", "41 · 3"),
        };
        foreach (var (label, value) in stats)
        {
            ResultStatRow r = Object.Instantiate(s.statRowTemplate, s.statRowTemplate.transform.parent);
            r.gameObject.SetActive(true);
            r.Set(label, value);
        }
        var minions = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && m.thum != null).Take(5).ToList();
        string[] names = { "슬라임", "마그미", "빅예찌", "할키", "토리", "처럴" };
        float[] ratio = { 1f, 0.72f, 0.55f, 0.31f, 0.18f, 0.07f };
        string[] dmg = { "128.4K", "92.6K", "70.1K", "39.8K", "23.1K", "9.0K" };
        string[] pct = { "36%", "26%", "20%", "11%", "6%", "2%" };
        for (int i = 0; i < 6; i++)
        {
            DamageMeterSystemPanel p = Object.Instantiate(s.damageRowTemplate, s.damageRowTemplate.transform.parent);
            p.gameObject.SetActive(true);
            if (p.thumImage != null)
            {
                p.thumImage.sprite = i > 0 && i - 1 < minions.Count ? minions[i - 1].thum : null;
                p.thumImage.enabled = p.thumImage.sprite != null; // 슬라임 그림은 실행 중에만 (미리보기는 비움)
            }
            if (p.nameText != null) p.nameText.text = names[i];
            if (p.detailText != null) { p.detailText.gameObject.SetActive(i == 0); p.detailText.text = "스킬 42%"; }
            if (p.slider != null) p.slider.value = ratio[i];
            if (p.damageText != null) p.damageText.text = dmg[i];
            if (p.percentText != null) p.percentText.text = pct[i];
        }
        if (c.clearTipInput != null && c.clearTipInput.rootObject != null)
            c.clearTipInput.rootObject.SetActive(true);
        if (c.clearTipInput != null && c.clearTipInput.submitText != null)
            c.clearTipInput.submitText.text = "등록";
    }

    public static void TranslateAll(GameObject go)
    {
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
            {
                try
                {
                    string str = TranslateManager.GetText(tt.key);
                    if (!string.IsNullOrEmpty(str) && !str.StartsWith("*")) tt.text.text = str;
                }
                catch { }
            }
    }
}
