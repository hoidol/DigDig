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

// (2026-12-11 사용자) 용사 관리 화면(Lobby 씬 HeroManagementCanvas = KSManagementCanvas, 로비 [용사] 탭) 모양 후보 3종 — Layer Lab 부품 조립, 배치·꾸밈 모두 다르게
//   공통: UI는 Panel/SafeArea 아래(노치), 로비 위 줄(위 10%)·아래 메뉴(아래 10%) 자리는 비움
//         위 = 고른 용사(없으면 슬라임) 그림·이름 + 능력치 6칸(KSStatStateContainer), 탭 2개(용사 / 성장, KSMMenuTapButton)
//         [용사] 탭 = HeroCollectionContainer + 칸 템플릿 1개(HeroSlotPanel, 용사 수만큼 복사) / [성장] 탭 = LevelStatContainer 6묶음 × 3칸 + 남은 포인트 + [초기화]
//   1_Classic : 지금 구성 정리 — 탭 위, 상자 안 초상화 카드 + 능력치 2열, 용사 카드 3열([자세히보기]), 성장 = 묶음 제목 + 세로 카드 3개
//   2_Stage   : 큰 초상화 무대 — 가운데 큰 카드 + 양옆 능력치 3칸씩 + 이름 리본, 탭은 무대 아래(Tab_02), 용사 = 정사각 타일(모서리 i), 성장 = 묶음 한 줄 상자(왼쪽 제목 · 칸 눌러 찍기)
//   3_List    : 목록 넓게 — 좁은 머리(작은 카드 · 이름 · 능력치 3열), 용사 = 줄 목록(오른쪽 [자세히보기]), 성장 = 줄마다 아이콘 · 이름·설명 · 1/5 · [강화]
// 비교·적용 = Tools/UI/UI Picker (대상 2개: 용사 탭 미리보기 / 성장 탭 미리보기, 같은 후보 프리팹)
public static class HeroManagementCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/HeroManagementCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("HeroManagement_1_Classic", "1. 카드 정리 (지금 구성)"),
        ("HeroManagement_2_Stage", "2. 큰 초상화 무대"),
        ("HeroManagement_3_List", "3. 줄 목록 (좁은 머리)"),
        ("HeroManagement_4_Mix", "4. 용사 = 1번 · 성장 = 3번 줄"),
        ("HeroManagement_5_Demo", "5. Layer Lab 데모 스타일 (Character_Hero_List·Collections)"),
        ("HeroManagement_6_DemoStage", "6. 데모 + 위 용사 = 틀 없이 서 있는 용사 (Character_Hero_Detail)"),
        ("HeroManagement_7_DemoSheet", "7. 데모 + 위 용사 = 넓은 캐릭터 카드 한 장 (그림 · 이름 · 능력치 목록)"),
    };

    public static readonly UiPickerWindow.Target HeroTabTarget = new()
    {
        title = "용사 관리 화면 · 용사 탭 (HeroManagementCanvas)",
        id = "KSManagementCanvas_Hero",
        componentType = typeof(KSManagementCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = go => FillSample(go, KSMenuType.Hero),
    };

    public static readonly UiPickerWindow.Target TrainingTabTarget = new()
    {
        title = "용사 관리 화면 · 성장 탭 (HeroManagementCanvas)",
        id = "KSManagementCanvas_Training",
        componentType = typeof(KSManagementCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = go => FillSample(go, KSMenuType.LevelStat),
    };

    static readonly Color PANEL = Hex("262526");
    static readonly Color PANEL2 = Hex("3A3838");
    static readonly Color LINE = Hex("413939");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD95A");

    // 능력치 6칸 순서
    static readonly StatType[] STATS =
    {
        StatType.AttackPower, StatType.AttackSpeed, StatType.AttackRange,
        StatType.CritChance, StatType.CritPower, StatType.MaxHp,
    };

    const int TIER_COUNT = 6;
    static readonly string[] TIER_NAMES = { "슬라임", "정예병", "보급품", "병과", "위기·상성", "준비" }; // 번역 Training_TierName_1~6 (SlimeLevelStatSetting 묶음 순서)
    const string DEFAULT_ICON = "Assets/2.Sprites/Bullet/Ready/Battery.png"; // 능력 칸 임시 아이콘 (씬과 같음)

    // 능력 칸 아이콘 = 열린 씬 수련 칸의 그림을 칸 순서대로 복사 (코드는 스탯 칸만 아이콘을 넣음), 없으면 DEFAULT_ICON
    static Sprite[] sceneIcons;
    static Sprite SlotIcon(int index)
    {
        Sprite s = sceneIcons != null && index < sceneIcons.Length ? sceneIcons[index] : null;
        return s != null ? s : AssetDatabase.LoadAllAssetsAtPath(DEFAULT_ICON).OfType<Sprite>().FirstOrDefault();
    }

    class Ctx
    {
        public KSManagementCanvas canvas;
        public RectTransform safe;
        public HeroCollectionContainer heroes;
        public LevelStatContainer training;
        public readonly List<LevelStatSlotPanel> slots = new();
        public readonly List<TMP_Text> tierRemains = new();
    }

    [MenuItem("Tools/UI/HeroManagementCanvas/Create Candidates (3)")]
    public static void BuildAll()
    {
        ClearCache();
        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
        }
        LevelStatContainer sceneTraining = Resources.FindObjectsOfTypeAll<LevelStatContainer>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(c));
        sceneIcons = sceneTraining != null && sceneTraining.slotPanels != null
            ? sceneTraining.slotPanels.Select(p => p != null && p.iconImage != null ? p.iconImage.sprite : null).ToArray() : null;
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            Save(scene, FILES[0].file, BuildClassic);
            Save(scene, FILES[1].file, BuildStage);
            Save(scene, FILES[2].file, BuildList);
            Save(scene, FILES[3].file, BuildMix);
            Save(scene, FILES[4].file, BuildDemo);
            Save(scene, FILES[5].file, c => BuildDemo(c, 1));
            Save(scene, FILES[6].file, c => BuildDemo(c, 2));
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroManagementCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx> build)
    {
        var go = new GameObject("HeroManagementCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // 로비 위 줄·아래 메뉴(LobbyCanvas 150)가 위에 그려짐
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<KSManagementCanvas>();
        c.state = LobbyState.SlimeManagement;
        c.slimeSprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Hero/Slime.png").OfType<Sprite>().FirstOrDefault();

        // 배경(화면 전체) + SafeArea(UI)
        Image panel = Img(go.transform, "Panel", null, Color.black, true);
        panel.rectTransform.Stretch();
        RectTransform safe = Node(panel.transform, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();

        var ctx = new Ctx { canvas = c, safe = safe };
        build(ctx);

        c.kSStatStateContainer = go.GetComponentInChildren<KSStatStateContainer>(true);
        c.kSStatStateContainer.currentKSAbilityInfoPanels = go.GetComponentsInChildren<CurrentKSAbilityInfoPanel>(true);
        c.heroContainer = ctx.heroes;
        ctx.heroes.owner = c;
        c.levelStatContainer = ctx.training;
        ctx.training.slotPanels = ctx.slots.ToArray();
        ctx.training.tierRemainTexts = ctx.tierRemains.ToArray();
        ctx.training.gameObject.SetActive(false); // 처음 = 용사 탭
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 카드 정리 (지금 구성) =================
    static void BuildClassic(Ctx ctx) => BuildClassic(ctx, false);

    static void BuildClassic(Ctx ctx, bool rowTraining)
    {
        Tabs(ctx.safe, 0.872f, 112, "Tab_03", 50);

        // 위: 상자 안 왼쪽 초상화 카드(아래 이름 띠) + 오른쪽 능력치 2열
        RectTransform state = Region(ctx.safe, "HeroState", 0.63f, 0.84f, 50);
        state.gameObject.AddComponent<KSStatStateContainer>();
        Part(state, "Popup_Box_02_DecoLine_Basic", "Frame").Stretch();
        ctx.canvas.heroThumImage = PortraitCard(state, "CardFrame_02_Gray", new Vector2(320, 390), 250, 60, out RectTransform card, out TMP_Text name);
        card.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(320, 390));
        ctx.canvas.heroNameText = name;
        TMP_Text title = Label(state, "StatTitle", "능력치", 36, GRAY, TextAlignmentOptions.Left);
        title.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-44, -34), new Vector2(684, 50));
        title.Key("KS_Stats");
        RectTransform grid = StatGrid(state, new Vector2(334, 96), 2, new Vector2(16, 14), false, 30, 40);
        grid.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-44, -30), new Vector2(684, 316));

        // 아래: 용사 카드 3열 / 성장
        RectTransform heroArea = Region(ctx.safe, "HeroContainer", 0.1f, 0.62f, 50, 10);
        FramedBox(heroArea, "Popup_Box_02_DecoLine_Basic");
        RectTransform heroContent = Scroll(heroArea, 24);
        Grid(heroContent, new Vector2(340, 450), 3, 26);
        ctx.heroes = heroArea.gameObject.AddComponent<HeroCollectionContainer>();
        ctx.heroes.content = heroContent;
        ctx.heroes.slotTemplate = HeroCardSlot(heroContent, new Vector2(340, 450));

        RectTransform trainArea = Region(ctx.safe, "TrainingContainer", 0.1f, 0.62f, 50, 10);
        ctx.training = trainArea.gameObject.AddComponent<LevelStatContainer>();
        FramedBox(trainArea, "Popup_Box_02_DecoLine_Basic");
        TrainingTopBar(ctx, trainArea, 30, 96);
        RectTransform trainContent = Scroll(trainArea, 24, 120);
        if (rowTraining)
        {
            // 4번: 성장 = 3번 줄 목록 (묶음 제목 줄 + 줄마다 아이콘·이름·설명·1/5·[강화])
            VList(trainContent, 10, new RectOffset(0, 0, 4, 20));
            for (int t = 0; t < TIER_COUNT; t++)
            {
                TierHeader(ctx, trainContent, t, 70, false);
                for (int o = 0; o < LevelStatContainer.SLOTS_PER_TIER; o++)
                    ctx.slots.Add(TrainingRow(trainContent, t, o, 150));
            }
            return;
        }
        VList(trainContent, 18, new RectOffset(0, 0, 6, 20));
        for (int t = 0; t < TIER_COUNT; t++)
        {
            TierHeader(ctx, trainContent, t, 64, false);
            RectTransform row = Sized(Node(trainContent, $"Tier_{t + 1}"), 1080, 420);
            Layout<HorizontalLayoutGroup>(row.gameObject, 20, null, TextAnchor.MiddleCenter);
            for (int o = 0; o < LevelStatContainer.SLOTS_PER_TIER; o++)
                ctx.slots.Add(TrainingCard(row, t, o, new Vector2(340, 420)));
        }
    }

    // ================= 5. Layer Lab 데모 스타일 (2026-12-24 사용자) =================
    //   차콜 바탕 · 탭 = 데모 탭 버튼(Tab_02) · 위 = 초상화 카드(아래 이름 바) + 능력치 2열 3줄(아이콘 · 이름 작게 · 값 크게, 진한 칸)
    //   · 용사 = 3열 카드(아래 이름 바, 선택 = 밝은 테두리 + 체크, 왼쪽 위 (i) = 자세히, 미보유 = 자물쇠 + Lv)
    //   · 성장 = 묶음 띠(진한 줄) + 세로 카드 3장씩(3×3, 진한 판 · 오른쪽 위 0/5 · 파랑 [강화], 4~6묶음 꺼 둠), 남은 포인트 · [초기화] 위 줄
    //   (2026-12-24 사용자 "능력치 보여주는 용사 카드도 바꾸자") stateStyle: 0 = 초상화 카드 + 이름 바 · 1 = 틀 없이 서 있는 용사(그림자 + 은은한 빛, 큰 이름) · 2 = 넓은 캐릭터 카드 한 장
    static void BuildDemo(Ctx ctx) => BuildDemo(ctx, 0);

    static void BuildDemo(Ctx ctx, int stateStyle)
    {
        ctx.safe.parent.GetComponent<Image>().color = UiDemoStyle.BG;
        Tabs(ctx.safe, 0.872f, 104, "Tab_02", 46);

        if (stateStyle == 1) DemoStateStage(ctx);
        else if (stateStyle == 2) DemoStateSheet(ctx);
        else DemoStateCard(ctx);

        // 아래: 용사 카드 3열 (판 없이)
        RectTransform heroArea = Region(ctx.safe, "HeroContainer", 0.1f, 0.615f, 40, 10);
        RectTransform heroContent = Scroll(heroArea, 0);
        Grid(heroContent, new Vector2(340, 420), 3, 30);
        ctx.heroes = heroArea.gameObject.AddComponent<HeroCollectionContainer>();
        ctx.heroes.content = heroContent;
        ctx.heroes.slotTemplate = HeroDemoSlot(heroContent, new Vector2(340, 420));

        // 성장: 위 줄(남은 포인트 · 초기화) + 묶음 띠 + 줄 목록
        RectTransform trainArea = Region(ctx.safe, "TrainingContainer", 0.1f, 0.615f, 30, 10);
        ctx.training = trainArea.gameObject.AddComponent<LevelStatContainer>();
        TrainingTopBar(ctx, trainArea, 0, 90);
        RectTransform trainContent = Scroll(trainArea, 0, 104);
        VList(trainContent, 10, new RectOffset(0, 0, 4, 20));
        for (int t = 0; t < TIER_COUNT; t++)
        {
            TierHeader(ctx, trainContent, t, 70, false);
            Transform head = trainContent.GetChild(trainContent.childCount - 1);
            Image hb = head.gameObject.AddComponent<Image>();
            hb.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
            hb.type = Image.Type.Sliced;
            hb.color = UiDemoStyle.BAND;
            hb.raycastTarget = false;
            DropChild(head, "Line");
            foreach (TMP_Text tx in head.GetComponentsInChildren<TMP_Text>(true))
            {
                var r = tx.rectTransform;
                r.offsetMin += new Vector2(24, 0);
                r.offsetMax -= new Vector2(24, 0);
            }
            // (2026-12-24 사용자) 1번처럼 묶음마다 세로 카드 3장 (3묶음 × 3 = 3×3), 모양은 5번처럼 깔끔하게
            RectTransform row = Sized(Node(trainContent, $"Tier_{t + 1}"), 1120, 340);
            Layout<HorizontalLayoutGroup>(row.gameObject, 20, null, TextAnchor.MiddleCenter);
            for (int o = 0; o < LevelStatContainer.SLOTS_PER_TIER; o++)
                ctx.slots.Add(TrainingCard(row, t, o, new Vector2(360, 340), true));
            // 지금 씬처럼 4~6묶음은 꺼 둠 (코드는 남김)
            if (t >= 3)
            {
                head.gameObject.SetActive(false);
                row.gameObject.SetActive(false);
            }
        }
    }

    static void DemoStateCard(Ctx ctx)
    {
        RectTransform state = Region(ctx.safe, "HeroState", 0.63f, 0.84f, 0);
        state.gameObject.AddComponent<KSStatStateContainer>();
        Image band = Img(state, "Band", null, UiDemoStyle.BAND);
        band.rectTransform.Stretch();
        ctx.canvas.heroThumImage = PortraitCard(state, "CardFrame_02_Gray", new Vector2(300, 330), 240, 0, out RectTransform card, out _);
        card.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(60, 30), new Vector2(300, 330));
        ctx.canvas.heroNameText = UiDemoStyle.NameBar(state, new Vector2(0, 0.5f), new Vector2(210, -170), new Vector2(280, 52), "슬라임", out _);
        TMP_Text title = UiDemoStyle.Section(state, "KS_Stats", "능력치", 34);
        title.color = UiDemoStyle.TEXT_DIM;
        title.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-60, -22), new Vector2(760, 50));
        RectTransform grid = StatGrid(state, new Vector2(372, 104), 2, new Vector2(16, 12), true, 24, 40);
        grid.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-60, -24), new Vector2(760, 336));
        foreach (Image cell in grid.GetComponentsInChildren<CurrentKSAbilityInfoPanel>(true).Select(x => x.GetComponent<Image>()))
            cell.color = Hex("2E2C2C");
    }

    // 6. 틀 없이 서 있는 용사 (Character_Hero_Detail): 왼쪽 = 은은한 빛 + 발밑 그림자 + 큰 용사 + 큰 이름, 오른쪽 = 능력치 2열
    static void DemoStateStage(Ctx ctx)
    {
        RectTransform state = Region(ctx.safe, "HeroState", 0.63f, 0.84f, 0);
        state.gameObject.AddComponent<KSStatStateContainer>();
        Image band = Img(state, "Band", null, UiDemoStyle.BAND);
        band.rectTransform.Stretch();

        RectTransform stage = Node(state, "HeroStage");
        // (2026-12-24 사용자) 넓은 화면에서도 가운데: 용사(340) + 간격 40 + 능력치(720) = 1100을 가운데 기준으로
        stage.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-380, 0), new Vector2(340, 400));
        Image glow = Img(stage, "Glow", null, new Color(1f, 0.86f, 0.55f, 0.16f));
        glow.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Effect/FxCoreGlow.png").OfType<Sprite>().FirstOrDefault();
        glow.rectTransform.Center(0, 30, 360, 360);
        Image shadow = Img(stage, "Shadow", null, new Color(1, 1, 1, 0.1f)); // 어두운 띠 위라 검은 그림자는 안 보임 → 옅은 받침
        shadow.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Enemy/Shadow.png").OfType<Sprite>().FirstOrDefault();
        shadow.rectTransform.Center(0, -78, 240, 50);
        Image thum = Img(stage, "HeroThum", null);
        thum.rectTransform.Center(0, 34, 300, 300);
        thum.preserveAspect = true;
        thum.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Hero/Slime.png").OfType<Sprite>().FirstOrDefault();
        ctx.canvas.heroThumImage = thum;
        TMP_Text name = Label(stage, "HeroName", "슬라임", 46, Color.white, TextAlignmentOptions.Center, true);
        name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(330, 64));
        name.enableAutoSizing = true;
        name.fontSizeMin = 24;
        name.fontSizeMax = 46;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        ctx.canvas.heroNameText = name;
        Image deco = Img(stage, "NameDeco", null, UiDemoStyle.TEXT_DIM);
        deco.sprite = Sp("Title_LineDeco_02_s_White");
        deco.preserveAspect = true;
        deco.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(300, 20));

        TMP_Text title = UiDemoStyle.Section(state, "KS_Stats", "능력치", 34);
        title.color = UiDemoStyle.TEXT_DIM;
        title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(190, -22), new Vector2(720, 50));
        RectTransform grid = StatGrid(state, new Vector2(352, 104), 2, new Vector2(16, 12), true, 24, 40);
        grid.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190, -24), new Vector2(720, 336));
        foreach (Image cell in grid.GetComponentsInChildren<CurrentKSAbilityInfoPanel>(true).Select(x => x.GetComponent<Image>()))
            cell.color = Hex("2E2C2C");
    }

    // 7. 넓은 캐릭터 카드 한 장: 왼쪽 = 어두운 그림 칸(빛 + 그림자 + 용사), 오른쪽 = 큰 이름 · 선 · 능력치 목록 2열 3줄(아이콘 · 이름 왼쪽 · 값 오른쪽, 칸 바탕 없음)
    static void DemoStateSheet(Ctx ctx)
    {
        RectTransform state = Region(ctx.safe, "HeroState", 0.63f, 0.84f, 0);
        state.gameObject.AddComponent<KSStatStateContainer>();

        Image outline = Img(state, "SheetOutline", "BasicFrame_Rectangle_01~04_Bg", Hex("141313"));
        if (outline.sprite != null && outline.sprite.border != Vector4.zero) outline.type = Image.Type.Sliced;
        outline.rectTransform.Stretch(35, 13, 35, 13);
        Image sheet = Img(state, "Sheet", "BasicFrame_Rectangle_01~04_Bg", Hex("2E2C2C"));
        if (sheet.sprite != null && sheet.sprite.border != Vector4.zero) sheet.type = Image.Type.Sliced;
        sheet.rectTransform.Stretch(40, 18, 40, 18);

        Image portrait = Img(sheet.transform, "Portrait", "BasicFrame_Rectangle_01~04_Bg", UiDemoStyle.BAND);
        if (portrait.sprite != null && portrait.sprite.border != Vector4.zero) portrait.type = Image.Type.Sliced;
        portrait.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(300, 320));
        Image glow = Img(portrait.transform, "Glow", null, new Color(1f, 0.86f, 0.55f, 0.14f));
        glow.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Effect/FxCoreGlow.png").OfType<Sprite>().FirstOrDefault();
        glow.rectTransform.Center(0, 10, 320, 320);
        Image shadow = Img(portrait.transform, "Shadow", null, new Color(1, 1, 1, 0.1f));
        shadow.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Enemy/Shadow.png").OfType<Sprite>().FirstOrDefault();
        shadow.rectTransform.Center(0, -104, 190, 40);
        Image thum = Img(portrait.transform, "HeroThum", null);
        thum.rectTransform.Center(0, 0, 260, 260);
        thum.preserveAspect = true;
        thum.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Hero/Slime.png").OfType<Sprite>().FirstOrDefault();
        ctx.canvas.heroThumImage = thum;

        RectTransform info = Node(sheet.transform, "Info");
        info.anchorMin = Vector2.zero; info.anchorMax = Vector2.one;
        info.offsetMin = new Vector2(346, 18); info.offsetMax = new Vector2(-28, -14);
        TMP_Text name = Label(info, "HeroName", "슬라임", 48, Color.white, TextAlignmentOptions.Left, true);
        name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(400, 66));
        name.enableAutoSizing = true;
        name.fontSizeMin = 24;
        name.fontSizeMax = 48;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        ctx.canvas.heroNameText = name;
        TMP_Text title = UiDemoStyle.Section(info, "KS_Stats", "능력치", 30);
        title.color = UiDemoStyle.TEXT_DIM;
        title.alignment = TextAlignmentOptions.Right;
        title.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -10), new Vector2(240, 50));
        Image line = Img(info, "Line", null, UiDemoStyle.LINE);
        line.rectTransform.anchorMin = new Vector2(0, 1); line.rectTransform.anchorMax = new Vector2(1, 1);
        line.rectTransform.pivot = new Vector2(0.5f, 1);
        line.rectTransform.anchoredPosition = new Vector2(0, -74);
        line.rectTransform.sizeDelta = new Vector2(0, 4);

        RectTransform grid = StatGrid(info, new Vector2(286, 66), 2, new Vector2(48, 10), false, 26, 38);
        grid.anchorMin = Vector2.zero; grid.anchorMax = new Vector2(1, 1);
        grid.offsetMin = Vector2.zero; grid.offsetMax = new Vector2(0, -86);
        foreach (Image cell in grid.GetComponentsInChildren<CurrentKSAbilityInfoPanel>(true).Select(x => x.GetComponent<Image>()))
            cell.color = new Color(1, 1, 1, 0);
    }

    // 데모 용사 칸: 카드 + 아래 이름 바, 선택 = 밝은 테두리 + 체크, (i) = 자세히, 미보유 = 자물쇠 + Lv 바
    static HeroSlotPanel HeroDemoSlot(Transform parent, Vector2 size)
    {
        HeroSlotPanel s = NewHeroSlot(parent, size);
        float cardH = size.y - 76;
        s.thumImage = HeroCard(s.transform, "Card", new Vector2(size.x, cardH), size.x * 0.74f, 0, out RectTransform card, out _);
        card.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, cardH));
        s.selectedObject = UiDemoStyle.EquippedMark(card);
        s.selectedObject.transform.SetParent(s.transform, true);
        s.nameText = UiDemoStyle.NameBar(s.transform, new Vector2(0.5f, 0f), new Vector2(0, 28), new Vector2(size.x - 30, 52), "이름", out _);
        RectTransform owned = Node(s.transform, "OwnedObject").Stretch();
        RectTransform info = Part(owned, "Button_Info", "InfoButton");
        info.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(40, -40), new Vector2(64, 64));
        NoRaycast(info.gameObject);
        var btn = info.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(info.gameObject);
        s.infoButton = btn;
        s.ownedObject = owned.gameObject;
        Unowned(s, s.transform, new Vector2(0, size.y / 2 - cardH / 2), 100, new Vector2(0.5f, 0f), new Vector2(0, 28), new Vector2(size.x - 30, 52));
        Image lvBar = Img(s.lockObject.transform, "LvBar", "Slider_02_White_Bg", Hex("424142"));
        lvBar.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(size.x - 30, 52));
        lvBar.transform.SetAsFirstSibling();
        return s;
    }

    // ================= 4. 용사 탭 = 1번, 성장 탭 = 3번 줄 목록 (2026-12-11 사용자 선택) =================
    static void BuildMix(Ctx ctx) => BuildClassic(ctx, true);

    // ================= 2. 큰 초상화 무대 =================
    static void BuildStage(Ctx ctx)
    {
        // 무대: 가운데 큰 카드 + 양옆 능력치 3칸씩 + 아래 이름 리본
        RectTransform state = Region(ctx.safe, "HeroState", 0.64f, 0.895f, 30);
        state.gameObject.AddComponent<KSStatStateContainer>();
        Image floor = Img(state, "Floor", "BasicFrame_Rectangle_01~04_Bg", PANEL);
        floor.rectTransform.Stretch(0, 40, 0, 40);
        ctx.canvas.heroThumImage = PortraitCard(state, "CardFrame_02_Yellow", new Vector2(440, 440), 380, 0, out RectTransform card, out _);
        card.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(440, 440));
        RectTransform ribbon = Part(state, "Title_01_Deco_Yellow", "NameRibbon").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -215), new Vector2(520, 100));
        NoRaycast(ribbon.gameObject);
        TMP_Text ribbonText = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (ribbonText != null)
            Object.DestroyImmediate(ribbonText.gameObject);
        TMP_Text name = Label(ribbon, "HeroName", "슬라임", 48, Color.white, TextAlignmentOptions.Center, true);
        name.rectTransform.Stretch(30, 10, 30, 14);
        name.enableAutoSizing = true;
        name.fontSizeMin = 24;
        name.fontSizeMax = 48;
        ctx.canvas.heroNameText = name;
        RectTransform left = StatColumn(state, STATS.Take(3), "Stats_Left");
        left.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 20), new Vector2(300, 400));
        RectTransform right = StatColumn(state, STATS.Skip(3), "Stats_Right");
        right.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 20), new Vector2(300, 400));

        Tabs(ctx.safe, 0.612f, 104, "Tab_02", 48);

        // 용사: 정사각 타일 3열 (모서리 i = 자세히)
        RectTransform heroArea = Region(ctx.safe, "HeroContainer", 0.1f, 0.585f, 40, 10);
        Img(heroArea, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL).rectTransform.Stretch();
        RectTransform heroContent = Scroll(heroArea, 20);
        Grid(heroContent, new Vector2(350, 420), 3, 24);
        ctx.heroes = heroArea.gameObject.AddComponent<HeroCollectionContainer>();
        ctx.heroes.content = heroContent;
        ctx.heroes.slotTemplate = HeroTileSlot(heroContent, new Vector2(350, 420));

        // 성장: 묶음마다 한 줄 상자 (왼쪽 제목·남은 포인트, 오른쪽 3칸 = 칸을 누르면 1포인트)
        RectTransform trainArea = Region(ctx.safe, "TrainingContainer", 0.1f, 0.585f, 40, 10);
        ctx.training = trainArea.gameObject.AddComponent<LevelStatContainer>();
        Img(trainArea, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL).rectTransform.Stretch();
        TrainingTopBar(ctx, trainArea, 24, 90);
        RectTransform trainContent = Scroll(trainArea, 20, 110);
        VList(trainContent, 16, new RectOffset(0, 0, 4, 20));
        for (int t = 0; t < TIER_COUNT; t++)
        {
            RectTransform box = Sized(Node(trainContent, $"Tier_{t + 1}"), 1120, 330);
            Part(box, "ListFrame_01", "Frame").Stretch();
            DropChild(box, "Frame/Focus");
            NoRaycast(box.gameObject);
            TierHeader(ctx, box, t, 0, true);
            RectTransform row = Node(box, "Slots").Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(822, 290));
            Layout<HorizontalLayoutGroup>(row.gameObject, 16, null, TextAnchor.MiddleRight);
            for (int o = 0; o < LevelStatContainer.SLOTS_PER_TIER; o++)
                ctx.slots.Add(TrainingTile(row, t, o, new Vector2(262, 290)));
        }
    }

    // ================= 3. 줄 목록 (좁은 머리) =================
    static void BuildList(Ctx ctx)
    {
        // 좁은 머리: 작은 카드 · 이름 · 능력치 3열 2줄
        RectTransform state = Region(ctx.safe, "HeroState", 0.785f, 0.895f, 40);
        state.gameObject.AddComponent<KSStatStateContainer>();
        Img(state, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL).rectTransform.Stretch();
        ctx.canvas.heroThumImage = PortraitCard(state, "CardFrame_02_Gray", new Vector2(210, 210), 180, 0, out RectTransform card, out _);
        card.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(210, 210));
        TMP_Text name = Label(state, "HeroName", "슬라임", 46, Color.white, TextAlignmentOptions.Left, true);
        name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(250, -10), new Vector2(880, 64));
        ctx.canvas.heroNameText = name;
        RectTransform grid = StatGrid(state, new Vector2(280, 66), 3, new Vector2(12, 10), false, 24, 32);
        grid.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(246, 14), new Vector2(864, 142));

        Tabs(ctx.safe, 0.752f, 96, "Tab_03", 46);

        // 용사: 줄 목록
        RectTransform heroArea = Region(ctx.safe, "HeroContainer", 0.1f, 0.725f, 40, 10);
        RectTransform heroContent = Scroll(heroArea, 0);
        VList(heroContent, 14, new RectOffset(0, 0, 6, 20));
        ctx.heroes = heroArea.gameObject.AddComponent<HeroCollectionContainer>();
        ctx.heroes.content = heroContent;
        ctx.heroes.slotTemplate = HeroRowSlot(heroContent, 200);

        // 성장: 묶음 제목 줄 + 줄마다 칸 하나
        RectTransform trainArea = Region(ctx.safe, "TrainingContainer", 0.1f, 0.725f, 40, 10);
        ctx.training = trainArea.gameObject.AddComponent<LevelStatContainer>();
        TrainingTopBar(ctx, trainArea, 0, 90);
        RectTransform trainContent = Scroll(trainArea, 0, 100);
        VList(trainContent, 10, new RectOffset(0, 0, 4, 20));
        for (int t = 0; t < TIER_COUNT; t++)
        {
            TierHeader(ctx, trainContent, t, 70, false);
            for (int o = 0; o < LevelStatContainer.SLOTS_PER_TIER; o++)
                ctx.slots.Add(TrainingRow(trainContent, t, o, 150));
        }
    }

    // ================= 공용: 영역·스크롤 =================
    // SafeArea 안 세로 구간 (anchor y) + 좌우 여백
    static RectTransform Region(Transform parent, string name, float yMin, float yMax, float side, float bottom = 0)
    {
        RectTransform rt = Node(parent, name);
        rt.anchorMin = new Vector2(0, yMin);
        rt.anchorMax = new Vector2(1, yMax);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(side, bottom);
        rt.offsetMax = new Vector2(-side, 0);
        return rt;
    }

    static RectTransform Sized(RectTransform rt, float w, float h)
    {
        rt.sizeDelta = new Vector2(w, h);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        return rt;
    }

    static void FramedBox(RectTransform area, string prefab)
    {
        RectTransform f = Part(area, prefab, "Frame").Stretch();
        NoRaycast(f.gameObject);
    }

    static void DropChild(Transform root, string path)
    {
        Transform t = root.Find(path);
        if (t != null)
            Object.DestroyImmediate(t.gameObject);
    }

    // 세로 스크롤. 반환 = content (위 기준, 높이는 ContentSizeFitter)
    static RectTransform Scroll(RectTransform area, float pad, float top = 0)
    {
        RectTransform scrollRt = Node(area, "Slots_Scroll").Stretch(pad, pad, pad, pad + top);
        RectTransform view = Node(scrollRt, "Viewport").Stretch();
        view.gameObject.AddComponent<RectMask2D>();
        Hit(view.gameObject);
        RectTransform content = Node(view, "Contents");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0, 400);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30;
        return content;
    }

    // 3열 그리드 (칸 크기는 HeroCollectionContainer가 너비에 맞게 다시 계산, 높이 비율 = 템플릿)
    static void Grid(RectTransform content, Vector2 cell, int cols, float spacing)
    {
        var g = content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = new Vector2(spacing, spacing);
        g.padding = new RectOffset(0, 0, 14, 20);
        g.childAlignment = TextAnchor.UpperCenter;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
    }

    static void VList(RectTransform content, float spacing, RectOffset pad)
    {
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = pad;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
    }

    // ================= 공용: 탭 =================
    // 탭 2개 (용사 / 성장). 모양 = Layer Lab Tab_0N, 선택된 탭만 Focus 켬 (TapButton.focusObject)
    static void Tabs(RectTransform safe, float anchorY, float h, string tabPrefab, float fontSize)
    {
        RectTransform row = Node(safe, "Category");
        row.anchorMin = new Vector2(0, anchorY);
        row.anchorMax = new Vector2(1, anchorY);
        row.pivot = new Vector2(0.5f, 0.5f);
        row.anchoredPosition = Vector2.zero;
        row.sizeDelta = new Vector2(-100, h);
        var l = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        l.spacing = 20;
        l.childControlWidth = l.childControlHeight = true;
        l.childForceExpandWidth = l.childForceExpandHeight = true;
        TabButton(row, KSMenuType.Hero, "KSM_Tab_Hero", "용사", tabPrefab, fontSize);
        TabButton(row, KSMenuType.LevelStat, "KSM_Tab_Training", "성장", tabPrefab, fontSize);
    }

    static void TabButton(Transform parent, KSMenuType type, string key, string kr, string tabPrefab, float fontSize)
    {
        RectTransform h = Node(parent, type == KSMenuType.Hero ? "HeroCategoryButton" : "TrainingCategoryButton");
        Image img = h.gameObject.AddComponent<Image>();
        img.color = Color.clear;
        img.raycastTarget = true;
        var btn = h.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        RectTransform tab = Part(h, tabPrefab, tabPrefab).Stretch();
        foreach (string n in new[] { "Normal_02", "Icon", "Alert_Dot_01_Red", "Alert_Ad_01", "Text (TMP)" })
            DropChild(tab, n);
        NoRaycast(tab.gameObject);
        TMP_Text t = Label(h, "Text", kr, fontSize, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(10, 8, 10, 8);
        t.Key(key);
        var tb = h.gameObject.AddComponent<KSMMenuTapButton>();
        tb.menuType = type;
        tb.idx = (int)type;
        tb.button = btn;
        tb.image = img;
        GameObject focus = tab.Find("Focus")?.gameObject;
        tb.focusObject = focus;
        if (focus != null)
            focus.SetActive(type == KSMenuType.Hero);
    }

    // ================= 공용: 위 용사 정보 =================
    // 초상화 카드 (Bg(Mask) 안 그림 + 뒤 빛·그림자·색 자동). barH > 0이면 아래 이름 띠 글씨 = name
    static Image PortraitCard(Transform parent, string prefab, Vector2 size, float thumSize, float barH, out RectTransform card, out TMP_Text name)
    {
        card = Part(parent, prefab, "HeroCard");
        card.sizeDelta = size;
        NoRaycast(card.gameObject);
        DropChild(card, "Focus");
        Transform mask = card.Find("Bg(Mask)");
        foreach (Transform ch in mask.Cast<Transform>().ToArray())
            Object.DestroyImmediate(ch.gameObject);
        Image thum = Img(mask, "HeroThum", null);
        thum.rectTransform.Center(0, barH * 0.5f, thumSize, thumSize);
        thum.preserveAspect = true;
        thum.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/2.Sprites/Hero/Slime.png").OfType<Sprite>().FirstOrDefault();
        ThumBackdropBuilder.Install(thum, false);

        name = null;
        Transform bar = card.Find("BottomBar");
        if (bar != null)
        {
            bar.gameObject.SetActive(barH > 0);
            if (barH > 0)
            {
                var brt = (RectTransform)bar;
                brt.sizeDelta = new Vector2(brt.sizeDelta.x, barH);
                bar.GetComponent<Image>().color = new Color(0, 0, 0, 0.75f);
            }
        }
        if (barH > 0)
        {
            name = Label(card, "HeroName", "슬라임", 40, Color.white, TextAlignmentOptions.Center, true);
            name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(size.x - 20, barH));
            name.enableAutoSizing = true;
            name.fontSizeMin = 20;
            name.fontSizeMax = 40;
            name.textWrappingMode = TextWrappingModes.NoWrap;
        }
        return thum;
    }

    static RectTransform StatGrid(Transform parent, Vector2 cell, int cols, Vector2 spacing, bool stacked, float titleSize, float valueSize)
    {
        RectTransform grid = Node(parent, "CurrentAbilityPanels");
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = spacing;
        g.childAlignment = TextAnchor.MiddleCenter;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
        foreach (StatType st in STATS)
            StatCell(grid, st, stacked, titleSize, valueSize);
        return grid;
    }

    // 무대 양옆 세로 3칸 (아이콘 · 이름 위 · 값 아래)
    static RectTransform StatColumn(Transform parent, IEnumerable<StatType> stats, string name)
    {
        RectTransform col = Node(parent, name);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 16;
        v.childAlignment = TextAnchor.MiddleCenter;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = true;
        foreach (StatType st in stats)
            StatCell(col, st, true, 26, 42);
        return col;
    }

    // 능력치 한 칸: 아이콘 + 이름 + 값 (stacked = 이름 위·값 아래, 아니면 이름 왼쪽·값 오른쪽)
    static void StatCell(Transform parent, StatType st, bool stacked, float titleSize, float valueSize)
    {
        RectTransform root = Node(parent, st.ToString());
        var bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        if (bg.sprite != null && bg.sprite.border != Vector4.zero)
            bg.type = Image.Type.Sliced;
        bg.color = PANEL2;
        bg.raycastTarget = false;
        var p = root.gameObject.AddComponent<CurrentKSAbilityInfoPanel>();
        p.statType = st;

        float icon = stacked ? 72 : Mathf.Min(64, valueSize * 1.5f);
        p.thumImage = Img(root, "Icon", null);
        p.thumImage.sprite = StatData.GetThum(st);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(icon, icon));
        float x = icon + 22;

        p.titleText = Label(root, "TitleText", st.ToString(), titleSize, GRAY, stacked ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Left);
        p.valueText = Label(root, "ValueText", "0", valueSize, Color.white, stacked ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Right, true);
        RectTransform tr = p.titleText.rectTransform, vr = p.valueText.rectTransform;
        if (stacked)
        {
            tr.anchorMin = new Vector2(0, 0.5f); tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(x, 0); tr.offsetMax = new Vector2(-10, -8);
            vr.anchorMin = Vector2.zero; vr.anchorMax = new Vector2(1, 0.5f);
            vr.offsetMin = new Vector2(x, 6); vr.offsetMax = new Vector2(-10, 0);
        }
        else
        {
            // (2026-12-16 사용자) Lobby 씬 HeroManagementCanvas의 AttackSpeed 칸 기준으로 맞춤: 제목 0~0.58 · 값 0.6~1 (이전: 제목 0.62 · 값 0.5부터라 겹침)
            tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(0.58f, 1);
            tr.offsetMin = new Vector2(x, 0); tr.offsetMax = new Vector2(1.5f, 0);
            vr.anchorMin = new Vector2(0.6f, 0); vr.anchorMax = Vector2.one;
            vr.offsetMin = new Vector2(-1.6f, 0); vr.offsetMax = new Vector2(-7.9f, 0);
        }
        foreach (TMP_Text t in new[] { p.titleText, p.valueText })
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = !stacked && t == p.valueText ? 10 : 14; // 값은 긴 숫자(분당 N발 등)도 들어가게 10까지
            t.fontSizeMax = t.fontSize;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        // 값 크기 효과(DOScale)가 글씨 가운데를 기준으로 커지게
        vr.pivot = new Vector2(0.5f, 0.5f);
    }

    // ================= 공용: 용사 칸 템플릿 =================
    static HeroSlotPanel NewHeroSlot(Transform parent, Vector2 size)
    {
        RectTransform root = Node(parent, "HeroSlot_Template");
        root.sizeDelta = size;
        Image hit = Hit(root.gameObject);
        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        var s = root.gameObject.AddComponent<HeroSlotPanel>();
        s.button = btn;
        s.bgImage = hit;
        return s;
    }

    // 카드(그림 칸, 이름 띠 선택) — 그림은 미보유면 코드가 어둡게 칠함
    static Image HeroCard(Transform parent, string name, Vector2 size, float thumSize, float barH, out RectTransform card, out TMP_Text nameText)
    {
        card = Part(parent, "CardFrame_02_Gray", name);
        card.sizeDelta = size;
        NoRaycast(card.gameObject);
        DropChild(card, "Focus");
        Transform mask = card.Find("Bg(Mask)");
        foreach (Transform ch in mask.Cast<Transform>().ToArray())
            Object.DestroyImmediate(ch.gameObject);
        Image thum = Img(mask, "Thum", null);
        thum.rectTransform.Center(0, barH * 0.5f, thumSize, thumSize);
        thum.preserveAspect = true;

        nameText = null;
        Transform bar = card.Find("BottomBar");
        if (bar != null)
        {
            bar.gameObject.SetActive(barH > 0);
            if (barH > 0)
            {
                var brt = (RectTransform)bar;
                brt.sizeDelta = new Vector2(brt.sizeDelta.x, barH);
                bar.GetComponent<Image>().color = new Color(0, 0, 0, 0.75f);
            }
        }
        if (barH > 0)
        {
            nameText = NameLabel(card, 34);
            nameText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(size.x - 16, barH));
        }
        return thum;
    }

    static TMP_Text NameLabel(Transform parent, float size, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        TMP_Text t = Label(parent, "NameText", "이름", size, Color.white, align, true);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // 선택 표시: 카드 테두리 그림을 금색으로 한 겹 더 (없으면 금색 Outline 판)
    static GameObject SelectedFrame(Transform parent, RectTransform frameSource, float grow)
    {
        Image border = frameSource != null ? frameSource.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Border") : null;
        Image sel = Img(parent, "Selected", null, GOLD);
        if (border != null && border.sprite != null)
        {
            sel.sprite = border.sprite;
            sel.type = border.type;
        }
        else
        {
            sel.color = new Color(0, 0, 0, 0);
            var o = sel.gameObject.AddComponent<Outline>();
            o.effectColor = GOLD;
            o.effectDistance = new Vector2(6, -6);
        }
        RectTransform rt = sel.rectTransform;
        rt.anchorMin = frameSource.anchorMin;
        rt.anchorMax = frameSource.anchorMax;
        rt.pivot = frameSource.pivot;
        rt.anchoredPosition = frameSource.anchoredPosition;
        rt.sizeDelta = frameSource.sizeDelta + new Vector2(grow, grow) * 2;
        sel.gameObject.SetActive(false);
        return sel.gameObject;
    }

    // 미보유 표시: 자물쇠 + "Lv.N"/"상점 구매"
    static void Unowned(HeroSlotPanel s, Transform parent, Vector2 lockPos, float lockSize, Vector2 textAnchor, Vector2 textPos, Vector2 textSize)
    {
        RectTransform un = Node(parent, "UnownObject").Stretch();
        Image lockIcon = Img(un, "Icon_Lock", "Slider_Upgrade_01_Icon_Lock");
        lockIcon.preserveAspect = true;
        lockIcon.rectTransform.Center(lockPos.x, lockPos.y, lockSize, lockSize);
        s.lockText = Label(un, "UnlockLvText", "Lv.5", 38, GRAY, TextAlignmentOptions.Center, true); // (2026-12-24 사용자) 잠금 레벨·상점 구매 = 회색
        s.lockText.rectTransform.Place(textAnchor, new Vector2(0.5f, 0.5f), textPos, textSize);
        s.lockText.enableAutoSizing = true;
        s.lockText.fontSizeMin = 18;
        s.lockText.fontSizeMax = 38;
        NoRaycast(un.gameObject);
        s.lockObject = un.gameObject;
        un.gameObject.SetActive(false);
    }

    // [자세히보기] 버튼 (HeroSlotPanel.infoButton, 클릭 연결은 코드)
    static Button InfoButton(Transform parent, string prefab, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        RectTransform b = BigButton(parent, prefab, "InfoButton", "Hero_Detail", "자세히보기", size, null);
        b.Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.fontSize = fontSize;
            t.enableAutoSizing = true;
            t.fontSizeMin = 16;
            t.fontSizeMax = fontSize;
        }
        var btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        return btn;
    }

    // 1번: 카드(이름 띠) + 아래 [자세히보기] / 미보유 = 그림 위 자물쇠 + 아래 "Lv.N"
    static HeroSlotPanel HeroCardSlot(Transform parent, Vector2 size)
    {
        HeroSlotPanel s = NewHeroSlot(parent, size);
        float cardH = size.y - 96;
        s.thumImage = HeroCard(s.transform, "Card", new Vector2(size.x, cardH), size.x * 0.72f, 52, out RectTransform card, out s.nameText);
        card.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, cardH));
        s.selectedObject = SelectedFrame(s.transform, card, 6);
        RectTransform owned = Node(s.transform, "OwnedObject").Stretch();
        s.infoButton = InfoButton(owned, "Button_02_Green", new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(size.x - 30, 80), 32);
        s.ownedObject = owned.gameObject;
        Unowned(s, s.transform, new Vector2(0, size.y / 2 - cardH / 2 + 26), 110, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(size.x - 20, 70));
        return s;
    }

    // 2번: 정사각 카드 + 아래 이름, 오른쪽 위 작은 원 버튼 "i" = 자세히
    static HeroSlotPanel HeroTileSlot(Transform parent, Vector2 size)
    {
        HeroSlotPanel s = NewHeroSlot(parent, size);
        s.thumImage = HeroCard(s.transform, "Card", new Vector2(size.x, size.x), size.x * 0.8f, 0, out RectTransform card, out _);
        card.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, size.x));
        s.selectedObject = SelectedFrame(s.transform, card, 6);
        s.nameText = NameLabel(s.transform, 36);
        s.nameText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(size.x, size.y - size.x - 4));
        RectTransform owned = Node(s.transform, "OwnedObject").Stretch();
        RectTransform info = Part(owned, "BasicFrame_Rectangle_04_Border_Dark", "InfoButton").Place(Vector2.one, new Vector2(1, 1), new Vector2(-10, -10), new Vector2(76, 76));
        NoRaycast(info.gameObject);
        TMP_Text i = Label(info, "Text", "i", 46, Color.white, TextAlignmentOptions.Center, true);
        i.rectTransform.Stretch();
        i.fontStyle = FontStyles.Bold;
        var ib = info.gameObject.AddComponent<Button>();
        ib.targetGraphic = Hit(info.gameObject);
        // 누르는 범위 넓게
        Img(info, "Hit", null, new Color(0, 0, 0, 0), true).rectTransform.Center(0, 0, 120, 120);
        s.infoButton = ib;
        s.ownedObject = owned.gameObject;
        Unowned(s, s.transform, new Vector2(0, size.y / 2 - size.x / 2 + 20), 120, new Vector2(0.5f, 1f), new Vector2(0, -size.x + 46), new Vector2(size.x - 30, 60));
        return s;
    }

    // 3번: 한 줄 = 카드 · 이름 · 오른쪽 [자세히보기] / 미보유 = 오른쪽 자물쇠 + "Lv.N"
    static HeroSlotPanel HeroRowSlot(Transform parent, float h)
    {
        HeroSlotPanel s = NewHeroSlot(parent, new Vector2(1160, h));
        var le = s.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        RectTransform frame = Part(s.transform, "ListFrame_02", "Bg").Stretch();
        DropChild(frame, "Focus");
        NoRaycast(frame.gameObject);
        s.selectedObject = SelectedFrame(s.transform, frame, 4);
        s.thumImage = HeroCard(s.transform, "Card", new Vector2(h - 28, h - 28), (h - 28) * 0.82f, 0, out RectTransform card, out _);
        card.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(h - 28, h - 28));
        s.nameText = NameLabel(s.transform, 48, TextAlignmentOptions.Left);
        s.nameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(h + 14, 0), new Vector2(520, 70));
        RectTransform owned = Node(s.transform, "OwnedObject").Stretch();
        s.infoButton = InfoButton(owned, "Button_02_Green", new Vector2(1, 0.5f), new Vector2(-170, 0), new Vector2(300, 100), 36);
        s.ownedObject = owned.gameObject;
        RectTransform un = Node(s.transform, "UnownObject").Stretch();
        Image lockIcon = Img(un, "Icon_Lock", "Slider_Upgrade_01_Icon_Lock");
        lockIcon.preserveAspect = true;
        lockIcon.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280, 0), new Vector2(70, 70));
        s.lockText = Label(un, "UnlockLvText", "Lv.5", 40, GOLD, TextAlignmentOptions.Center, true);
        s.lockText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-130, 0), new Vector2(240, 70));
        s.lockText.enableAutoSizing = true;
        s.lockText.fontSizeMin = 18;
        s.lockText.fontSizeMax = 40;
        NoRaycast(un.gameObject);
        s.lockObject = un.gameObject;
        un.gameObject.SetActive(false);
        return s;
    }

    // ================= 공용: 성장 탭 =================
    // 위 줄: "남은 포인트 N"(왼쪽) + [초기화](오른쪽, 확인 팝업 → LevelStatContainer.OnClickedReset)
    static void TrainingTopBar(Ctx ctx, RectTransform area, float pad, float h)
    {
        RectTransform bar = Node(area, "TopBar");
        bar.anchorMin = new Vector2(0, 1);
        bar.anchorMax = Vector2.one;
        bar.pivot = new Vector2(0.5f, 1);
        bar.offsetMin = new Vector2(pad + 10, -(pad + h));
        bar.offsetMax = new Vector2(-(pad + 10), -pad);
        TMP_Text remain = Label(bar, "RemainPointText", "남은 포인트 0", 42, GOLD, TextAlignmentOptions.Left, true);
        remain.rectTransform.Stretch(10, 0, 300, 0);
        ctx.training.remainPointText = remain;
        RectTransform reset = BigButton(bar, "Button_02_Gray", "TrainingResetButton", "Training_Reset", "초기화", new Vector2(240, h - 10), ctx.training.OnClickedReset);
        reset.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(240, h - 10));
        TMP_Text rt = reset.GetComponentInChildren<TMP_Text>(true);
        if (rt != null)
            rt.fontSize = 38;
    }

    // 묶음 제목 "Lv N 성장" + 남은 포인트(TierRemain, 받은 포인트가 없으면 코드가 숨김)
    //   side = true: 상자 왼쪽 세로 칸(2번), false: 목록 안 한 줄
    static void TierHeader(Ctx ctx, RectTransform parent, int tier, float h, bool side)
    {
        // (2026-12-11 사용자) 제목 = 묶음 이름 (번역 Training_TierName_{n}, 레벨은 잠금 덮개 "Lv.N"에만)
        RectTransform head = Node(parent, side ? "TierTitle" : $"LvBg_{tier + 1}");
        TMP_Text title = Label(head, "TitleText", tier < TIER_NAMES.Length ? TIER_NAMES[tier] : "", side ? 44 : 40, Color.white, side ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, true);
        title.Key($"Training_TierName_{tier + 1}");
        TMP_Text remain = Label(head, "TierRemain", "남은 포인트 0", side ? 30 : 30, GOLD, side ? TextAlignmentOptions.Center : TextAlignmentOptions.Right);
        if (side)
        {
            head.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(250, 260));
            Image bg = Img(head, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL2);
            bg.rectTransform.Stretch();
            bg.transform.SetAsFirstSibling();
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(230, 120));
            remain.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(230, 50));
        }
        else
        {
            var le = head.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            Image line = Img(head, "Line", "LineFrame_01_s_White", LINE);
            line.rectTransform.anchorMin = new Vector2(0, 0);
            line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.pivot = new Vector2(0.5f, 0);
            line.rectTransform.offsetMin = new Vector2(0, 0);
            line.rectTransform.offsetMax = new Vector2(0, 9);
            title.rectTransform.Stretch(10, 8, 400, 0);
            remain.rectTransform.Stretch(500, 8, 10, 0);
        }
        remain.enableAutoSizing = true;
        remain.fontSizeMin = 16;
        remain.fontSizeMax = 30;
        ctx.tierRemains.Add(remain);
    }

    static LevelStatSlotPanel NewTrainingSlot(Transform parent, int tier, int opt, Vector2 size)
    {
        RectTransform root = Node(parent, $"TrainingSlotPanel_T{tier + 1}_{opt + 1}");
        root.sizeDelta = size;
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;
        return root.gameObject.AddComponent<LevelStatSlotPanel>();
    }

    static int SlotIndex(int tier, int opt) => tier * LevelStatContainer.SLOTS_PER_TIER + opt;

    // 잠김 덮개 (묶음 해금 레벨 미달): 어두운 판 + 자물쇠 + "Lv.N"
    static void TrainingLock(LevelStatSlotPanel p, float lockSize, Vector2 lockPos, Vector2 textPos)
    {
        Image lockBg = Img(p.transform, "LockPanel", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.78f), true);
        lockBg.rectTransform.Stretch();
        Image icon = Img(lockBg.transform, "Icon_Lock", "Slider_Upgrade_01_Icon_Lock");
        icon.preserveAspect = true;
        icon.rectTransform.Center(lockPos.x, lockPos.y, lockSize, lockSize);
        p.lockText = Label(lockBg.transform, "LockText", "Lv.6", 40, GOLD, TextAlignmentOptions.Center, true);
        p.lockText.rectTransform.Center(textPos.x, textPos.y, 240, 60);
        p.lockPanel = lockBg.gameObject;
        lockBg.gameObject.SetActive(false);
    }

    static TMP_Text CountPill(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float fontSize)
    {
        RectTransform pill = Part(parent, "Label_Tapered_01_Yellow", "Count").Place(anchor, pivot, pos, size);
        NoRaycast(pill.gameObject);
        TMP_Text old = pill.GetComponentInChildren<TMP_Text>(true);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        TMP_Text t = Label(pill, "CountText", "0/5", fontSize, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(8, 2, 8, 4);
        return t;
    }

    static Image TrainingIcon(Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        Image bg = Img(parent, "IconBg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
        bg.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        Image icon = Img(bg.transform, "Icon", null);
        icon.preserveAspect = true;
        icon.rectTransform.Stretch(size * 0.14f, size * 0.14f, size * 0.14f, size * 0.14f);
        return icon;
    }

    // 1번: 세로 카드 = 아이콘 · 이름 · 설명 · [강화](위에 1/5)
    static LevelStatSlotPanel TrainingCard(Transform parent, int tier, int opt, Vector2 size, bool demo = false)
    {
        LevelStatSlotPanel p = NewTrainingSlot(parent, tier, opt, size);
        RectTransform frame = demo
            ? Img(p.transform, "Frame", "BasicFrame_Rectangle_01~04_Bg", Hex("2E2C2C")).rectTransform.Stretch() // 데모: 진한 판, 테두리 없음
            : Part(p.transform, "Popup_Box_02_DecoLine_Basic", "Frame").Stretch();
        NoRaycast(frame.gameObject);
        p.highlightObject = SelectedFrame(p.transform, frame, 0);
        p.highlightObject.name = "Highlight";
        if (demo)
        {
            // (2026-12-24 사용자) 데모 성장 카드 = 썸네일 없이 글씨만: 이름 크게 · 설명 아래
            p.titleText = Label(p.transform, "TitleText", "이름", 40, Color.white, TextAlignmentOptions.Center, true);
            p.titleText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -62), new Vector2(size.x - 30, 58));
            p.titleText.enableAutoSizing = true;
            p.titleText.fontSizeMin = 20;
            p.titleText.fontSizeMax = 40;
            p.descText = Label(p.transform, "DescText", "+1", 28, GRAY, TextAlignmentOptions.Top);
            p.descText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -126), new Vector2(size.x - 34, 100));
            p.descText.enableAutoSizing = true;
            p.descText.fontSizeMin = 16;
            p.descText.fontSizeMax = 28;
        }
        else
        {
        p.iconImage = TrainingIcon(p.transform, new Vector2(0.5f, 1f), new Vector2(0, -90), 120);
        p.iconImage.sprite = SlotIcon(SlotIndex(tier, opt));
        p.titleText = Label(p.transform, "TitleText", "이름", 34, Color.white, TextAlignmentOptions.Center, true);
        p.titleText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(size.x - 30, 50));
        p.titleText.enableAutoSizing = true;
        p.titleText.fontSizeMin = 18;
        p.titleText.fontSizeMax = 34;
        p.descText = Label(p.transform, "DescText", "+1", 26, GRAY, TextAlignmentOptions.Top);
        p.descText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -214), new Vector2(size.x - 34, 96));
        p.descText.enableAutoSizing = true;
        p.descText.fontSizeMin = 16;
        p.descText.fontSizeMax = 26;
        }
        RectTransform up = BigButton(p.transform, demo ? "Button_01_Blue" : "Button_02_Green", "UpgradeButton", "Common_Upgrade", "강화", new Vector2(size.x - 40, 84), null);
        up.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(size.x - 40, 84));
        up.GetComponentInChildren<TMP_Text>(true).fontSize = 38;
        p.upgradeButton = up.gameObject.AddComponent<Button>();
        p.upgradeButton.targetGraphic = Hit(up.gameObject);
        if (demo)
        {
            // 데모: 알약 대신 오른쪽 위 금색 숫자
            p.countText = Label(p.transform, "CountText", "0/5", 32, GOLD, TextAlignmentOptions.Right, true);
            p.countText.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-18, -12), new Vector2(120, 46));
        }
        else
            p.countText = CountPill(p.transform, Vector2.one, Vector2.one, new Vector2(-12, -12), new Vector2(110, 50), 30);
        TrainingLock(p, 100, new Vector2(0, 40), new Vector2(0, -50));
        return p;
    }

    // 2번: 작은 칸 = 칸 전체가 버튼 (아이콘 · 이름+설명 · 아래 1/5)
    static LevelStatSlotPanel TrainingTile(Transform parent, int tier, int opt, Vector2 size)
    {
        LevelStatSlotPanel p = NewTrainingSlot(parent, tier, opt, size);
        Image bg = Img(p.transform, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL2, true);
        bg.rectTransform.Stretch();
        p.upgradeButton = p.gameObject.AddComponent<Button>();
        p.upgradeButton.targetGraphic = bg;
        RectTransform hl = Part(p.transform, "BasicFrame_Rectangle_04_Border_Dark", "Highlight").Stretch(-4, -4, -4, -4);
        NoRaycast(hl.gameObject);
        foreach (Image i in hl.GetComponentsInChildren<Image>(true))
            i.color = i.name.Contains("Bg") ? new Color(0, 0, 0, 0) : GOLD;
        hl.gameObject.SetActive(false);
        p.highlightObject = hl.gameObject;
        p.iconImage = TrainingIcon(p.transform, new Vector2(0.5f, 1f), new Vector2(0, -64), 96);
        p.iconImage.sprite = SlotIcon(SlotIndex(tier, opt));
        // titleText 없음 → descText 첫 줄에 굵은 이름 + 설명 (LevelStatSlotPanel)
        p.descText = Label(p.transform, "DescText", "<b>이름</b>\n<size=85%>+1</size>", 26, Color.white, TextAlignmentOptions.Top);
        p.descText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -122), new Vector2(size.x - 20, 110));
        p.descText.enableAutoSizing = true;
        p.descText.fontSizeMin = 14;
        p.descText.fontSizeMax = 26;
        p.countText = CountPill(p.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(150, 48), 30);
        TrainingLock(p, 90, new Vector2(0, 30), new Vector2(0, -60));
        return p;
    }

    // 3번: 한 줄 = 아이콘 · 이름·설명 · 1/5 · [강화]
    static LevelStatSlotPanel TrainingRow(Transform parent, int tier, int opt, float h, bool demo = false)
    {
        LevelStatSlotPanel p = NewTrainingSlot(parent, tier, opt, new Vector2(1160, h));
        RectTransform frame;
        if (demo)
        {
            // 데모 Collections_List_01 줄: 진한 판 (테두리 없음)
            frame = Img(p.transform, "Bg", "BasicFrame_Rectangle_01~04_Bg", Hex("2E2C2C")).rectTransform.Stretch();
        }
        else
        {
            frame = Part(p.transform, "ListFrame_02", "Bg").Stretch();
            DropChild(frame, "Focus");
        }
        NoRaycast(frame.gameObject);
        p.highlightObject = SelectedFrame(p.transform, frame, 0);
        p.highlightObject.name = "Highlight";
        p.iconImage = TrainingIcon(p.transform, new Vector2(0, 0.5f), new Vector2(18 + (h - 36) / 2, 0), h - 36);
        p.iconImage.sprite = SlotIcon(SlotIndex(tier, opt));
        p.titleText = Label(p.transform, "TitleText", "이름", 38, Color.white, TextAlignmentOptions.BottomLeft, true);
        p.titleText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0f), new Vector2(h + 6, 0), new Vector2(560, 56));
        p.titleText.enableAutoSizing = true;
        p.titleText.fontSizeMin = 18;
        p.titleText.fontSizeMax = 38;
        p.descText = Label(p.transform, "DescText", "+1", 26, GRAY, TextAlignmentOptions.TopLeft);
        p.descText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1f), new Vector2(h + 6, -4), new Vector2(560, 60));
        p.descText.enableAutoSizing = true;
        p.descText.fontSizeMin = 14;
        p.descText.fontSizeMax = 26;
        p.countText = Label(p.transform, "CountText", "0/5", 40, GOLD, TextAlignmentOptions.Center, true);
        p.countText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, 0), new Vector2(130, 60));
        RectTransform up = BigButton(p.transform, demo ? "Button_01_Blue" : "Button_02_Green", "UpgradeButton", "Common_Upgrade", "강화", new Vector2(220, h - 44), null);
        up.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(220, h - 44));
        up.GetComponentInChildren<TMP_Text>(true).fontSize = 40;
        p.upgradeButton = up.gameObject.AddComponent<Button>();
        p.upgradeButton.targetGraphic = Hit(up.gameObject);
        TrainingLock(p, 70, new Vector2(150, 0), new Vector2(300, 0));
        return p;
    }

    // ================= 미리보기 예시 (실행 중 매니저 없이) =================
    static string T(string key, string fallback)
    {
        try
        {
            string s = TranslateManager.GetText(key);
            return string.IsNullOrEmpty(s) || s.StartsWith("*") ? fallback : s;
        }
        catch { return fallback; }
    }

    static string SampleValue(StatType st) => st switch
    {
        StatType.AttackPower => "12",
        StatType.AttackSpeed => "10",
        StatType.AttackRange => "250",
        StatType.CritChance => "5",
        StatType.CritPower => "1.5",
        StatType.MaxHp => "3",
        _ => "0",
    };

    public static void FillSample(GameObject go, KSMenuType tab)
    {
        var c = go.GetComponent<KSManagementCanvas>();
        if (c == null)
            return;
        bool heroTab = tab == KSMenuType.Hero;
        if (c.heroContainer != null) c.heroContainer.gameObject.SetActive(heroTab);
        if (c.levelStatContainer != null) c.levelStatContainer.gameObject.SetActive(!heroTab);
        foreach (KSMMenuTapButton b in go.GetComponentsInChildren<KSMMenuTapButton>(true))
            if (b.focusObject != null)
                b.focusObject.SetActive(b.menuType == tab);

        foreach (CurrentKSAbilityInfoPanel p in go.GetComponentsInChildren<CurrentKSAbilityInfoPanel>(true))
        {
            if (p.titleText != null) p.titleText.text = T($"{p.statType}_title", p.statType.ToString());
            if (p.valueText != null) p.valueText.text = SampleValue(p.statType);
        }

        // 용사 목록: 앞 3명 보유, 첫 번째 선택 → 위 정보도 그 용사
        List<HeroDataTable.HeroData> heroes = HeroDataTable.Instance != null
            ? HeroDataTable.Instance.heroDatas.Where(h => h != null && !h.hidden).ToList() : new List<HeroDataTable.HeroData>();
        HeroCollectionContainer hc = c.heroContainer;
        if (hc != null && hc.slotTemplate != null && heroes.Count > 0)
        {
            hc.slotTemplate.gameObject.SetActive(false);
            for (int i = 0; i < Mathf.Min(heroes.Count, 9); i++)
            {
                HeroSlotPanel s = Object.Instantiate(hc.slotTemplate, hc.content);
                s.gameObject.SetActive(true);
                try { s.Set(hc, heroes[i], i < 3, i == 0); }
                catch (System.Exception e) { Debug.LogWarning($"[HeroManagementCanvas] 예시 용사 칸: {e.Message}"); }
            }
            AbilityData card = HeroCollectionContainer.GetHeroCard(heroes[0].key);
            if (heroTab && card != null)
            {
                if (c.heroThumImage != null) c.heroThumImage.sprite = card.thum;
                if (c.heroNameText != null) c.heroNameText.text = card.title;
            }
        }
        if (!heroTab && c.heroNameText != null)
            c.heroNameText.text = T("DamageMeter_Slime", "슬라임");

        // 성장: 1~3묶음 열림, 포인트 예시
        LevelStatContainer lc = c.levelStatContainer;
        if (lc == null)
            return;
        SlimeLevelStatSetting.Tier[] tiers = SlimeLevelStatSetting.Tiers;
        int[,] pts = { { 3, 1, 1 }, { 2, 0, 1 }, { 0, 0, 0 }, { 0, 0, 0 }, { 0, 0, 0 }, { 0, 0, 0 } };
        int[] earned = { 5, 5, 3, 0, 0, 0 };
        for (int i = 0; i < lc.slotPanels.Length; i++)
        {
            LevelStatSlotPanel p = lc.slotPanels[i];
            int t = i / LevelStatContainer.SLOTS_PER_TIER, o = i % LevelStatContainer.SLOTS_PER_TIER;
            SlimeLevelStatSetting.Tier tier = t < tiers.Length ? tiers[t] : null;
            SlimeLevelStatSetting.StatOption opt = tier != null && o < tier.options.Length ? tier.options[o] : null;
            if (p == null || opt == null)
                continue;
            int point = t < 6 ? pts[t, o] : 0;
            string title, desc;
            try { title = opt.Title; desc = opt.GetDesc(point); }
            catch { title = opt.kind == SlimeLevelStatSetting.OptionKind.Stat ? opt.statType.ToString() : opt.ability.ToString(); desc = "+1"; }
            if (p.iconImage != null && opt.kind == SlimeLevelStatSetting.OptionKind.Stat)
            {
                Sprite icon = StatData.GetThum(opt.statType);
                if (icon != null) p.iconImage.sprite = icon;
            }
            if (p.titleText != null) p.titleText.text = title;
            if (p.descText != null) p.descText.text = p.titleText != null ? desc : $"<b>{title}</b>\n<size=85%>{desc}</size>";
            if (p.countText != null) p.countText.text = $"{point}/{opt.maxPoints}";
            if (p.highlightObject != null) p.highlightObject.SetActive(point > 0);
            if (p.lockPanel != null) p.lockPanel.SetActive(t >= 3);
            if (p.lockText != null) p.lockText.text = $"Lv.{tier.unlockLevel}";
        }
        for (int i = 0; i < lc.tierRemainTexts.Length; i++)
        {
            TMP_Text r = lc.tierRemainTexts[i];
            if (r == null) continue;
            r.gameObject.SetActive(earned[i] > 0);
            int used = pts[i, 0] + pts[i, 1] + pts[i, 2];
            int remain = Mathf.Max(0, earned[i] - used);
            r.text = string.Format(T("SlimeStat_TierRemain", "남은 포인트 {0}"), remain);
            r.color = remain > 0 ? lc.remainColor : lc.noRemainColor;
        }
        if (lc.remainPointText != null)
            lc.remainPointText.text = string.Format(T("SlimeStat_RemainPoint", "남은 포인트 {0}"), 5);
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
        {
            if (tt.text == null || string.IsNullOrEmpty(tt.key)) continue;
            string v = T(tt.key, tt.text.text);
            tt.text.text = string.IsNullOrEmpty(tt.formatArg) ? v : string.Format(v, tt.formatArg);
        }
    }
}
