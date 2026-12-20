using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-14 사용자) 인게임 상점 창(CoreCanvas) 모양 후보 3종 — 캔버스째 교체 (UI Picker componentType)
//   공통(코드 연결): 골드(goldText) · 진열 카드 3장 가로(CoreCard: Content(CanvasGroup)/IconBg/Thum·NameText·DescText · PricePanel/PriceText · BuyButton · SoldOut)
//     · (2026-12-19 사용자) 보유 칸 → 아래 "내 보급품" 칸 하나 (CoreOwnedPanel, 쌓인 아이템 전부 · ×개수 · 설명), 카드 "보유 ×n"
//     · (이전) 보유 아이템 칸(CoreSlot(처음 칸 수 = ItemManager.UI_SLOT_COUNT, 2026-12-17 제한 없음 → 실행 중 복사): Thum·Empty, 누르면 설명 창 CoreOwnedInfo 기본 1_Popup → 모양은 UI Picker "상점 보유 아이템 설명") + 개수(ownedCountText) · 닫기(closeButton) · 바깥 누르면 닫기(dimButton)
//   1_Popup   : 가운데 팝업 + 리본 제목, 카드 아래 가격 → 구매 버튼, 아래 보유 칸
//   2_Sheet   : 아래 시트(위 게임 판이 보임) + 머리 줄(상점 아이콘·제목·골드·X), 카드 위 색 띠, 맨 아래 보유 칸 띠
//   3_Counter : 화면 전체 진열대 — 위 = 제목·골드·보유 칸, 가운데 = 큰 카드(가격이 구매 버튼 안에)
//   (2026-12-16 사용자) 인게임엔 상점 개념 없음 → 제목 = "보급품"(번역 Supply_Title), 하단 상점 버튼·추가 메뉴 삭제
//   (2026-12-16 사용자) 가로 형태 후보 3종으로 교체 (이전 1~3 = 세로 카드 3장 나란히, 프리팹은 폴더에 남아 있음)
//     카드 = 가로로 긴 줄: 왼쪽 아이콘 · 가운데 등급·이름·설명 · 오른쪽 [선택]. 카드 3장을 위아래로 쌓음
//   4_Rows   : 가운데 팝업 + 리본 제목, 가로 카드 3줄, 아래 보유 칸
//   5_Sheet  : 아래 시트(위 게임 판 보임) + 머리 줄(제목·코인·X), 가로 카드 3줄, 맨 아래 보유 띠
//   6_Banner : 화면 전체 어둡게 + 큰 제목, 카드 왼쪽 등급 색 띠, 보유 칸은 아래
// 비교·적용 = Tools/UI/UI Picker "보급품 선택 창" (InGame 씬, 씬에 없으면 새로 추가)
public static class CoreCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/CoreCanvas";
    const string GOLD_ICON = "Assets/Resources/Icons/Currency/DiceCoin.png"; // (2026-12-16) 보급 = 다이스 코인 (이름은 그대로)
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";
    const string BORDER = "Popup_Box_01~03_White_Border";
    const int SORTING_ORDER = 120; // 레벨업(100) 위, 진화(140)·팝업(5000) 아래

    static readonly (string file, string label)[] FILES =
    {
        ("CoreCanvas_4_Rows", "1. 가운데 팝업 + 가로 카드 3줄"),
        ("CoreCanvas_5_Sheet", "2. 아래 시트 + 가로 카드 3줄 (위 게임 판 보임)"),
        ("CoreCanvas_6_Banner", "3. 화면 전체 + 큰 제목, 카드 왼쪽 등급 띠"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "보급품 선택 창 (CoreCanvas)",
        componentType = typeof(CoreCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "[씬에 적용] = InGame 씬의 CoreCanvas를 이 후보로 교체 (씬에 없으면 새로 추가, 꺼진 상태). 씬 저장은 직접.",
    };

    static readonly Color CARD = Hex("2A2828");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GRAY = Hex("B8B0A8");

    enum Style { Popup, Sheet, Counter }

    [MenuItem("Tools/UI/CoreCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildRows);
            Save(scene, FILES[1].file, BuildRowSheet);
            Save(scene, FILES[2].file, BuildBanner);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[CoreCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<CoreCanvas, RectTransform> build)
    {
        var go = new GameObject("CoreCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SORTING_ORDER;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<CoreCanvas>();
        build(c, (RectTransform)go.transform);
        // (2026-12-15) 보유 아이템 설명 창 (맨 뒤, 꺼 둠)
        RectTransform infoRoot = Node(go.transform, "CoreOwnedInfo");
        c.ownedInfo = CoreOwnedInfoCandidates.Build(infoRoot, CoreOwnedInfoCandidates.Style.Popup);
        infoRoot.gameObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= (가로) 1. 가운데 팝업 + 가로 카드 3줄 =================
    static void BuildRows(CoreCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.75f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic", "Panel").Center(0, 30, 1160, 1560);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Orange", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(600, 124));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        TMP_Text title = Label(ribbon, "TitleText", "보급품", 60, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(40, 10, 40, 14);
        title.Key("Supply_Title");
        c.titleText = title; // (2026-12-20 사용자) 단계별 제목 (코어 개방·연마·개화·초월)
        Close(c, box, new Vector2(1, 1), new Vector2(-50, -50), 96);
        // (2026-12-19 사용자) 다이스 코인 표시 없음 (다시 뽑기 = 광고만)

        RectTransform cards = Column(box, "Cards", -180, 1080, 3 * 250 + 2 * 22, 22);
        for (int i = 0; i < 3; i++)
            RowCard(cards, i, 1080, 250, false);
        c.cards = cards.GetComponentsInChildren<CoreCard>(true);
        RefreshRow(c, box, -990, 1040, "Button_01_Blue");
        OwnedPanel(c, box, -1110, 1040, CoreOwnedPanelCandidates.HEIGHT); // (2026-12-19 사용자) 보유 칸 → 내 보급품 칸 하나
        box.sizeDelta = new Vector2(box.sizeDelta.x, 1110 + CoreOwnedPanelCandidates.HEIGHT + 60);
    }

    // ================= (가로) 2. 아래 시트 + 가로 카드 3줄 =================
    static void BuildRowSheet(CoreCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.5f);
        Image sheet = Img(root, "Panel", BOX, Hex("1E1D22"), true);
        sheet.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -30), new Vector2(1262, 1500));
        RectTransform s = sheet.rectTransform;
        Image head = Img(s, "HeaderBar", BOX, Hex("141318"));
        head.rectTransform.Top(0, 0, 1262, 150);
        Image icon = Img(head.transform, "Icon", "Item_Chest_01_Red");
        icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Event/Item_Chest_01_Red.png") ?? icon.sprite;
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50, 0), new Vector2(96, 96));
        TMP_Text title = Label(head.transform, "TitleText", "보급품", 56, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(160, 0), new Vector2(400, 90));
        title.Key("Supply_Title");
        c.titleText = title; // (2026-12-20 사용자) 단계별 제목 (코어 개방·연마·개화·초월)
        Close(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-80, 0), 90);

        RectTransform cards = Column(s, "Cards", -180, 1170, 3 * 220 + 2 * 18, 18);
        for (int i = 0; i < 3; i++)
            RowCard(cards, i, 1170, 220, false);
        c.cards = cards.GetComponentsInChildren<CoreCard>(true);
        RefreshRow(c, s, -895, 1130, "Button_01_Blue");

        OwnedPanel(c, s, -1015, 1170, CoreOwnedPanelCandidates.HEIGHT); // (2026-12-19 사용자) 내 보급품 칸 하나
        s.sizeDelta = new Vector2(s.sizeDelta.x, 1015 + CoreOwnedPanelCandidates.HEIGHT + 60);
    }

    // ================= (가로) 3. 화면 전체 + 큰 제목, 카드 왼쪽 등급 띠 =================
    static void BuildBanner(CoreCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.88f);
        RectTransform panel = Node(root, "Panel").Stretch(0, 0, 0, 0);
        RectTransform ribbon = Part(panel, "Title_01_Deco_Orange", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(760, 150));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        TMP_Text title = Label(ribbon, "TitleText", "보급품", 76, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(40, 10, 40, 16);
        title.Key("Supply_Title");
        c.titleText = title; // (2026-12-20 사용자) 단계별 제목 (코어 개방·연마·개화·초월)
        Close(c, panel, new Vector2(1, 1), new Vector2(-90, -200), 100);

        // (2026-12-19 사용자) 카드 키우고(270 → BANNER_CARD_H) 설명 칸 넓힘, [선택] 버튼 없이 카드를 누르면 바로 선택 → 창 닫힘
        RectTransform cards = Column(panel, "Cards", BANNER_CARDS_Y, 1140, 3 * BANNER_CARD_H + 2 * BANNER_CARD_GAP, BANNER_CARD_GAP);
        for (int i = 0; i < 3; i++)
            RowCard(cards, i, 1140, BANNER_CARD_H, true, true);
        c.cards = cards.GetComponentsInChildren<CoreCard>(true);
        RefreshRow(c, panel, BANNER_REFRESH_Y, 1100, "Button_01_Plum");

        // (2026-12-19 사용자) 내 보급품 = 각인 아이콘 4칸만, 누르면 상세 정보 (HeroCoreSlotsPanelCandidates 4_Icons)
        RectTransform er = Node(panel, "EngraveSlotsPanel").Top(0, BANNER_ENGRAVE_Y, 1100, HeroCoreSlotsPanelCandidates.ICONS_HEIGHT);
        c.engravePanel = HeroCoreSlotsPanelCandidates.Build(er, HeroCoreSlotsPanelCandidates.Style.Icons);
        c.ownedPanel = null;
        c.slots = new CoreSlot[0];
    }

    // (2026-12-19 사용자) 3_Banner 카드 배치 (씬 맞춤 메뉴 CoreTapCardsBuilder도 씀)
    public const float BANNER_CARD_H = 350, BANNER_CARD_GAP = 26, BANNER_CARDS_Y = -400;
    public const float BANNER_REFRESH_Y = BANNER_CARDS_Y - (3 * BANNER_CARD_H + 2 * BANNER_CARD_GAP) - 30;
    public const float BANNER_ENGRAVE_Y = BANNER_REFRESH_Y - 130;
    public const float TAP_ICON = 230, TAP_LEFT = 42, TAP_RIGHT = 40;

    // 가로 카드: 왼쪽 아이콘 · 가운데 등급·이름·설명 · 오른쪽 [선택]. stripe = 등급 색을 왼쪽 띠로 (아니면 테두리)
    //   tapToPick = [선택] 버튼 없이 카드를 누르면 선택 (설명 칸이 오른쪽 끝까지)
    static void RowCard(RectTransform column, int i, float w, float h, bool stripe, bool tapToPick = false)
    {
        RectTransform card = Node(column, i == 0 ? "CoreCard" : $"CoreCard ({i})");
        card.sizeDelta = new Vector2(w, h);
        var p = card.gameObject.AddComponent<CoreCard>();
        Image bg = card.gameObject.AddComponent<Image>(); // 카드 누름 = 설명 창 (Raycast Target)
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = CARD;
        if (stripe)
        {
            Image band = Img(card, "GradeStripe", BOX, Color.white);
            band.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(18, h));
            p.gradeImage = band;
            Image border = Img(card, "Border", BORDER, new Color(1, 1, 1, 0.14f));
            border.rectTransform.Stretch(-5, -5, -5, -5);
        }
        else
        {
            Image border = Img(card, "Border", BORDER, Color.white);
            border.rectTransform.Stretch(-5, -5, -5, -5);
            p.gradeImage = border;
        }

        RectTransform content = Node(card, "Content").Stretch();
        p.contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        if (tapToPick)
        {
            p.tapToPick = true;
            var press = card.gameObject.AddComponent<Button>(); // 누를 때 색만 (선택은 CoreCard.OnPointerClick)
            press.targetGraphic = bg;
            LayoutTapCard(p, w, h);
            return;
        }
        float icon = h - 50;
        float left = stripe ? 42 : 26;
        Image iconBg = Img(content, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        iconBg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(left, 0), new Vector2(icon, icon));
        p.thumImage = Img(iconBg.transform, "Thum", null);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Center(0, 0, icon * 0.76f, icon * 0.76f);

        const float BTN_W = 230, BTN_H = 110;
        float textX = left + icon + 26;
        float textW = w - textX - BTN_W - 46;
        p.gradeText = TextAt(content, "GradeText", "희귀", 28, GOLD, textX, -20, textW, 36, false, 18);
        p.nameText = TextAt(content, "NameText", "아이템 이름", 44, Color.white, textX, -56, textW, 58, true, 26);
        p.descText = TextAt(content, "DescText", "아이템 설명", 28, SUB, textX, -118, textW, h - 132, false, 18);
        p.descText.alignment = TextAlignmentOptions.TopLeft;

        Button buy = ArtButton(card, "BuyButton", "Button_01_Green", BTN_W, BTN_H, out RectTransform inner);
        buy.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(BTN_W, BTN_H));
        TMP_Text t = Label(inner, "Text (TMP)", "선택", 44, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(8, 8, 8, 8);
        t.Key("Supply_Buy");
        p.buyButton = buy;
    }

    // (2026-12-19 사용자) 누르면 선택하는 가로 카드 안 배치: 왼쪽 아이콘 · 오른쪽 끝까지 등급·이름·설명 (없으면 만들고, 있으면 자리만)
    public static void LayoutTapCard(CoreCard p, float w, float h)
    {
        RectTransform content = (RectTransform)p.contentGroup.transform;
        Image iconBg = content.Find("IconBg")?.GetComponent<Image>();
        if (iconBg == null)
        {
            iconBg = Img(content, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
            p.thumImage = Img(iconBg.transform, "Thum", null);
            p.thumImage.preserveAspect = true;
        }
        iconBg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(TAP_LEFT, 0), new Vector2(TAP_ICON, TAP_ICON));
        p.thumImage.rectTransform.Center(0, 0, TAP_ICON * 0.76f, TAP_ICON * 0.76f);

        float textX = TAP_LEFT + TAP_ICON + 30;
        float textW = w - textX - TAP_RIGHT;
        p.gradeText = PlaceText(content, p.gradeText, "GradeText", "희귀", 30, GOLD, textX, -26, textW, 38, false, 20);
        p.nameText = PlaceText(content, p.nameText, "NameText", "아이템 이름", 48, Color.white, textX, -66, textW, 62, true, 28);
        p.descText = PlaceText(content, p.descText, "DescText", "아이템 설명", 34, SUB, textX, -136, textW, h - 136 - 24, false, 20);
        p.descText.alignment = TextAlignmentOptions.TopLeft;
    }

    static TMP_Text PlaceText(RectTransform parent, TMP_Text t, string name, string text, float size, Color color, float x, float y, float w, float h, bool outline, float minSize)
    {
        if (t == null)
            return TextAt(parent, name, text, size, color, x, y, w, h, outline, minSize);
        t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = size;
        return t;
    }

    // 왼쪽 위 기준 글씨 (가로 카드용)
    static TMP_Text TextAt(RectTransform parent, string name, string text, float size, Color color, float x, float y, float w, float h, bool outline, float minSize)
    {
        TMP_Text t = Label(parent, name, text, size, color, TextAlignmentOptions.Left, outline);
        t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = size;
        return t;
    }

    static RectTransform Column(RectTransform parent, string name, float y, float w, float h, float spacing)
    {
        RectTransform col = Node(parent, name).Top(0, y, w, h);
        var l = col.gameObject.AddComponent<VerticalLayoutGroup>();
        l.spacing = spacing;
        l.childAlignment = TextAnchor.UpperCenter;
        l.childControlWidth = l.childControlHeight = false;
        l.childForceExpandWidth = l.childForceExpandHeight = false;
        return col;
    }

    // ================= (이전) 1. 가운데 팝업 =================
    static void BuildPopup(CoreCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.75f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic", "Panel").Center(0, 40, 1160, 1460);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Orange", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(600, 124));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        TMP_Text title = Label(ribbon, "TitleText", "상점", 60, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(40, 10, 40, 14);
        title.Key("Supply_Title");
        c.titleText = title; // (2026-12-20 사용자) 단계별 제목 (코어 개방·연마·개화·초월)
        Close(c, box, new Vector2(1, 1), new Vector2(-50, -50), 96);
        GoldPill(c, box, new Vector2(0, 1), new Vector2(60, -120), new Vector2(240, 76));

        RectTransform cards = Row(box, "Cards", -200, 1080, 680, 30);
        for (int i = 0; i < 3; i++)
            Card(cards, i, Style.Popup);
        c.cards = cards.GetComponentsInChildren<CoreCard>(true);
        RefreshRow(c, box, -900, 1040, "Button_01_Blue");

        Image line = Img(box, "Line", "LineFrame_01_s_White", new Color(1, 1, 1, 0.2f));
        line.rectTransform.Top(0, -1020, 1000, 6);
        OwnedHeader(c, box, -1045, 1040, false);
        RectTransform slots = Row(box, "Slots", -1110, 1040, 210, 24);
        for (int i = 0; i < ItemManager.UI_SLOT_COUNT; i++)
            Slot(slots, i, 150, false);
        c.slots = slots.GetComponentsInChildren<CoreSlot>(true);
        Hint(box, -1340, 1040);
    }

    // ================= 2. 아래 시트 =================
    static void BuildSheet(CoreCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.5f);
        Image sheet = Img(root, "Panel", BOX, Hex("1E1D22"), true);
        sheet.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -30), new Vector2(1262, 1600));
        RectTransform s = sheet.rectTransform;
        Image head = Img(s, "HeaderBar", BOX, Hex("141318"));
        head.rectTransform.Top(0, 0, 1262, 150);
        Image icon = Img(head.transform, "Icon", "UI_Shop_01_Blue");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50, 0), new Vector2(96, 96));
        TMP_Text title = Label(head.transform, "TitleText", "상점", 56, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(160, 0), new Vector2(400, 90));
        title.Key("Supply_Title");
        c.titleText = title; // (2026-12-20 사용자) 단계별 제목 (코어 개방·연마·개화·초월)
        GoldPill(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-460, 0), new Vector2(260, 80));
        Close(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-80, 0), 90);

        RectTransform cards = Row(s, "Cards", -190, 1140, 680, 30);
        for (int i = 0; i < 3; i++)
            Card(cards, i, Style.Sheet);
        c.cards = cards.GetComponentsInChildren<CoreCard>(true);
        RefreshRow(c, s, -895, 1100, "Button_01_Blue");

        Image strip = Img(s, "OwnedStrip", BOX, Hex("141318"));
        strip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1262, 540));
        OwnedHeader(c, strip.rectTransform, -30, 1100, true);
        RectTransform slots = Row(strip.rectTransform, "Slots", -100, 1100, 230, 28);
        for (int i = 0; i < ItemManager.UI_SLOT_COUNT; i++)
            Slot(slots, i, 160, true);
        c.slots = slots.GetComponentsInChildren<CoreSlot>(true);
        Hint(strip.rectTransform, -350, 1100);
    }

    // ================= 3. 화면 전체 진열대 =================
    static void BuildCounter(CoreCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.88f);
        RectTransform panel = Node(root, "Panel").Stretch(0, 0, 0, 0);
        TMP_Text title = Label(panel, "TitleText", "상점", 72, GOLD, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -150, 700, 100);
        title.Key("Supply_Title");
        c.titleText = title; // (2026-12-20 사용자) 단계별 제목 (코어 개방·연마·개화·초월)
        Close(c, panel, new Vector2(1, 1), new Vector2(-90, -200), 100);
        GoldPill(c, panel, new Vector2(0.5f, 1), new Vector2(-140, -310), new Vector2(280, 84));

        // 위 보유 칸 띠
        Image bar = Img(panel, "OwnedBar", BOX, new Color(1, 1, 1, 0.06f));
        bar.rectTransform.Top(0, -400, 1100, 330);
        OwnedHeader(c, bar.rectTransform, -20, 1020, true);
        RectTransform slots = Row(bar.rectTransform, "Slots", -84, 1020, 190, 24);
        for (int i = 0; i < ItemManager.UI_SLOT_COUNT; i++)
            Slot(slots, i, 150, false, true);
        c.slots = slots.GetComponentsInChildren<CoreSlot>(true);
        Hint(bar.rectTransform, -280, 1020);

        RectTransform cards = Row(panel, "Cards", -790, 1140, 720, 30);
        for (int i = 0; i < 3; i++)
            Card(cards, i, Style.Counter);
        c.cards = cards.GetComponentsInChildren<CoreCard>(true);
        RefreshRow(c, panel, -1550, 1100, "Button_01_Plum");
    }

    // ================= 카드 =================
    static void Card(RectTransform row, int i, Style style)
    {
        bool counter = style == Style.Counter;
        float w = 340, h = counter ? 720 : 680;
        RectTransform card = Node(row, i == 0 ? "CoreCard" : $"CoreCard ({i})");
        card.sizeDelta = new Vector2(w, h);
        var p = card.gameObject.AddComponent<CoreCard>();
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = CARD;
        Image border = Img(card, "Border", BORDER, style == Style.Popup ? Hex("6B5A3A") : new Color(1, 1, 1, 0.18f));
        border.rectTransform.Stretch(-5, -5, -5, -5);
        p.gradeImage = border; // 등급 색 테두리

        RectTransform content = Node(card, "Content").Stretch();
        p.contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        float top = 0;
        if (style == Style.Sheet)
        {
            // 위 색 띠 = 가격 (띠는 흐려지지 않게 Content 밖)
            Image band = Img(card, "PricePanel", BOX, Hex("8A5A2B"));
            band.rectTransform.Top(0, 0, w, 70);
            PriceRow(band.rectTransform, p, 40, Vector2.zero);
            band.transform.Find("PriceRow")?.gameObject.SetActive(false); // (2026-12-16) 보급 = 무료 → 가격 숨김 (띠는 남김)
            top = -50;
        }
        float iconSize = counter ? 250 : 220;
        Image iconBg = Img(content, "IconBg", counter ? "Button_Circle_01_White_Bg" : ROUND, counter ? Hex("3A3430") : new Color(1, 1, 1, 0.08f));
        iconBg.rectTransform.Top(0, top - (counter ? 40 : 36), iconSize, iconSize);
        p.thumImage = Img(iconBg.transform, "Thum", null);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Center(0, 0, iconSize * 0.74f, iconSize * 0.74f);
        float y = top - (counter ? 40 : 36) - iconSize - 10;
        p.gradeText = Text(content, "GradeText", "희귀", 28, GOLD, TextAlignmentOptions.Center, y, w - 30, 36, false, 18);
        y -= 38;
        p.nameText = Text(content, "NameText", "아이템 이름", counter ? 44 : 40, Color.white, TextAlignmentOptions.Center, y, w - 30, 60, true, 24);
        y -= 66;
        Image line = Img(content, "Line", "LineFrame_01_s_White", new Color(1, 1, 1, 0.2f));
        line.rectTransform.Top(0, y, w - 80, 5);
        y -= 18;
        p.descText = Text(content, "DescText", "아이템 설명", style == Style.Popup ? 28 : 30, SUB, TextAlignmentOptions.Top, y, w - 36, counter ? 150 : style == Style.Popup ? 96 : 110, false, 18);

        // 구매 버튼 (+ 가격)
        if (counter)
        {
            // (2026-12-16) 보급 = 무료 → 버튼 안 가격 대신 [선택]
            Button buy = ArtButton(card, "BuyButton", "Button_01_Yellow", 280, 120, out RectTransform inner);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(280, 120));
            TMP_Text t = Label(inner, "Text (TMP)", "선택", 48, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(8, 8, 8, 8);
            t.Key("Supply_Buy");
            p.buyButton = buy;
        }
        else if (style == Style.Sheet)
        {
            Button buy = ArtButton(card, "BuyButton", "Button_01_Green", 260, 110, out RectTransform inner);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(260, 110));
            TMP_Text t = Label(inner, "Text (TMP)", "구매", 44, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(8, 8, 8, 8);
            t.Key("Supply_Buy");
            p.buyButton = buy;
        }
        else
        {
            Image priceBg = Img(card, "PricePanel", ROUND, new Color(0, 0, 0, 0.5f));
            priceBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 138), new Vector2(200, 56));
            PriceRow(priceBg.rectTransform, p, 38, Vector2.zero);
            priceBg.gameObject.SetActive(false); // (2026-12-16) 보급 = 무료 → 가격 칸 끔
            Button buy = ArtButton(card, "BuyButton", "Button_01_Green", 260, 110, out RectTransform inner);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(260, 110));
            TMP_Text t = Label(inner, "Text (TMP)", "구매", 44, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(8, 8, 8, 8);
            t.Key("Supply_Buy");
            p.buyButton = buy;
        }

        // 판매 완료 (꺼 둠)
        RectTransform sold = Node(card, "SoldOut").Center(0, -40, w + 10, 110);
        Image soldBg = sold.gameObject.AddComponent<Image>();
        soldBg.sprite = Sp(BOX);
        soldBg.type = Image.Type.Sliced;
        soldBg.color = new Color(0.55f, 0.12f, 0.12f, 0.92f);
        soldBg.raycastTarget = false;
        sold.localRotation = Quaternion.Euler(0, 0, 12);
        TMP_Text st = Label(sold, "Text", "판매 완료", 50, Color.white, TextAlignmentOptions.Center, true);
        st.rectTransform.Stretch();
        st.Key("Supply_SoldOut");
        sold.gameObject.SetActive(false);
        p.soldOutObj = sold.gameObject;
    }

    static void PriceRow(RectTransform parent, CoreCard p, float font, Vector2 pos)
    {
        RectTransform row = Node(parent, "PriceRow").Stretch();
        row.anchoredPosition = pos;
        var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 8;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        Image gold = Img(row, "GoldIcon", null);
        gold.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GOLD_ICON);
        gold.preserveAspect = true;
        gold.rectTransform.sizeDelta = new Vector2(font * 1.05f, font * 1.05f);
        p.priceText = Label(row, "PriceText", "20", font, Color.white, TextAlignmentOptions.Left, true);
        p.priceText.textWrappingMode = TextWrappingModes.NoWrap;
        p.priceText.rectTransform.sizeDelta = new Vector2(font * 2.2f, font * 1.3f);
        var fit = p.priceText.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    // ================= 보유 칸 =================
    static void Slot(RectTransform row, int i, float size, bool square, bool circle = false)
    {
        RectTransform slot = Node(row, i == 0 ? "CoreSlot" : $"CoreSlot ({i})");
        slot.sizeDelta = new Vector2(size, size);
        var s = slot.gameObject.AddComponent<CoreSlot>();
        Image bg = slot.gameObject.AddComponent<Image>();
        bg.sprite = Sp(circle ? "Button_Circle_01_White_Bg" : square ? BOX : ROUND);
        bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = Hex("2E2B2A");
        Image border = Img(slot, "Border", circle ? null : BORDER, new Color(1, 1, 1, 0.22f));
        if (circle)
            border.gameObject.SetActive(false);
        border.rectTransform.Stretch(-4, -4, -4, -4);
        s.thumImage = Img(slot, "Thum", null);
        s.thumImage.preserveAspect = true;
        s.thumImage.rectTransform.Center(0, 0, size * 0.74f, size * 0.74f);
        // 등급 색 (아이템이 있을 때만): 원형 = 아래 막대, 그 외 = 테두리
        Image grade = Img(slot, "Grade", circle ? ROUND : BORDER, Color.white);
        if (circle)
            grade.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(size * 0.5f, 12));
        else
            grade.rectTransform.Stretch(-4, -4, -4, -4);
        s.gradeImage = grade;
        TMP_Text empty = Label(slot, "Empty", "+", size * 0.4f, new Color(1, 1, 1, 0.18f), TextAlignmentOptions.Center, false);
        empty.rectTransform.Stretch();
        s.emptyObj = empty.gameObject;
        // 잠긴 칸: 어둡게 + 자물쇠 + "용사 Lv.7"
        Image lockBg = Img(slot, "Lock", circle ? "Button_Circle_01_White_Bg" : square ? BOX : ROUND, new Color(0, 0, 0, 0.55f));
        lockBg.type = lockBg.sprite != null && lockBg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        lockBg.rectTransform.Stretch();
        Image lockIcon = Img(lockBg.transform, "Icon", "UI_Common_Lock_01_Silver");
        lockIcon.preserveAspect = true;
        lockIcon.rectTransform.Center(0, size * 0.1f, size * 0.38f, size * 0.38f);
        s.lockText = Label(lockBg.transform, "LockText", "용사 Lv.7", Mathf.Max(22, size * 0.13f), Color.white, TextAlignmentOptions.Center, true);
        s.lockText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, size * 0.08f), new Vector2(size, size * 0.24f));
        s.lockText.textWrappingMode = TextWrappingModes.NoWrap;
        s.lockObj = lockBg.gameObject;
        lockBg.gameObject.SetActive(false);
        var b = slot.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        s.button = b;
    }

    // (2026-12-19 사용자) 보급품 창 아래 "내 보급품" 칸 하나 (CoreOwnedPanel, 모양 = CoreOwnedPanelCandidates 1_List) + 카드마다 "보유 ×n"
    static void OwnedPanel(CoreCanvas c, RectTransform parent, float y, float w, float h)
    {
        RectTransform rt = Node(parent, "CoreOwnedPanel").Top(0, y, w, h);
        c.ownedPanel = CoreOwnedPanelCandidates.Build(rt, CoreOwnedPanelCandidates.Style.List);
        foreach (CoreCard card in c.cards ?? new CoreCard[0])
            if (card != null)
                CoreOwnedPanelCandidates.AddStackText(card);
        c.slots = new CoreSlot[0];
    }

    static void OwnedHeader(CoreCanvas c, RectTransform parent, float y, float width, bool leftAligned)
    {
        RectTransform h = Node(parent, "OwnedHeader").Top(0, y, width, 60);
        TMP_Text t = Label(h, "Title", "보유 아이템", 38, Color.white, leftAligned ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, true);
        t.Key("Supply_Owned");
        c.ownedCountText = Label(h, "OwnedCountText", "3/4", 38, GOLD, leftAligned ? TextAlignmentOptions.Right : TextAlignmentOptions.Left, true);
        if (leftAligned)
        {
            t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(500, 60));
            c.ownedCountText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(200, 60));
        }
        else
        {
            t.rectTransform.Center(-50, 0, 300, 60);
            c.ownedCountText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(160, 60));
        }
    }

    static void Hint(RectTransform parent, float y, float width)
    {
        TMP_Text t = Label(parent, "HintText", "보유 아이템을 누르면 설명을 볼 수 있습니다.", 28, GRAY, TextAlignmentOptions.Center);
        t.rectTransform.Top(0, y, width, 44);
        t.Key("Supply_OwnedHint");
    }

    // ================= 갱신 버튼 + 등급 확률 =================
    // [갱신 (골드) 5] 버튼 왼쪽 · 등급 확률 글씨 오른쪽
    static void RefreshRow(CoreCanvas c, RectTransform parent, float y, float width, string buttonPrefab)
    {
        RectTransform row = Node(parent, "RefreshRow").Top(0, y, width, 100);
        Button btn = ArtButton(row, "RefreshButton", buttonPrefab, 300, 96, out RectTransform inner);
        ((RectTransform)btn.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(300, 96));
        var hl = inner.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 10;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        TMP_Text label = Label(inner, "Text (TMP)", "갱신", 40, Color.white, TextAlignmentOptions.Center, true);
        label.rectTransform.sizeDelta = new Vector2(100, 60);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        label.Key("Supply_Refresh");
        // (2026-12-19 사용자) 다시 뽑기 = 보상형 광고만 → [광고 아이콘 + 다시 뽑기] (다이스 코인 그림·가격 없음)
        Image ad = Img(inner, "AdIcon", "Ad");
        ad.preserveAspect = true;
        ad.rectTransform.sizeDelta = new Vector2(60, 60);
        ad.transform.SetAsFirstSibling();
        c.refreshAdGroup = ad.gameObject;
        c.refreshDiceGroup = null;
        c.refreshPriceText = null;
        c.refreshButton = btn;
    }

    // ================= 공용 =================
    static RectTransform Row(RectTransform parent, string name, float y, float w, float h, float spacing)
    {
        RectTransform row = Node(parent, name).Top(0, y, w, h);
        var l = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        l.spacing = spacing;
        l.childAlignment = TextAnchor.MiddleCenter;
        l.childControlWidth = l.childControlHeight = false;
        l.childForceExpandWidth = l.childForceExpandHeight = false;
        return row;
    }

    static TMP_Text Text(RectTransform parent, string name, string text, float size, Color color, TextAlignmentOptions align,
        float y, float w, float h, bool outline, float minSize)
    {
        TMP_Text t = Label(parent, name, text, size, color, align, outline);
        t.rectTransform.Top(0, y, w, h);
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = size;
        return t;
    }

    static void GoldPill(CoreCanvas c, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        Image bg = Img(parent, "GoldPanel", ROUND, new Color(0, 0, 0, 0.55f));
        bg.rectTransform.Place(anchor, new Vector2(0, 0.5f), pos, size);
        Image icon = Img(bg.transform, "Icon", null);
        icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GOLD_ICON);
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.55f, 0), new Vector2(size.y * 0.85f, size.y * 0.85f));
        c.goldText = Label(bg.transform, "GoldText", "0", size.y * 0.55f, GOLD, TextAlignmentOptions.Center, true);
        c.goldText.rectTransform.Stretch(size.y * 1.05f, 0, 14, 0);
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

    static void DimClose(CoreCanvas c, RectTransform root, float alpha)
    {
        Image dim = Dim(root, alpha);
        c.dimButton = dim.gameObject.AddComponent<Button>();
        c.dimButton.targetGraphic = dim;
        c.dimButton.transition = Selectable.Transition.None;
    }

    static void Close(CoreCanvas c, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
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

    // ================= 적용 (씬에 없으면 새로 추가) =================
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
            Debug.LogWarning($"[CoreCanvas] 후보 프리팹 없음: {file}");
            return;
        }
        Scene scene = SceneManager.GetSceneByName("InGame");
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogWarning("[CoreCanvas] InGame 씬을 열고 다시 [씬에 적용]");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(go, $"UI Picker {file}");
        go.name = "CoreCanvas";
        go.SetActive(false); // 상점 버튼으로 열림
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Debug.Log($"[CoreCanvas] InGame 씬에 새로 추가 ← {file} (씬 저장은 직접)");
    }

    // ================= 미리보기 예시 =================
    // 실제 ItemData(일반·희귀·영웅 1개씩, 영웅은 판매 완료) + 골드 23 + 용사 Lv.5(2칸 열림: 1칸 보유, 2칸 잠김)
    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var c = go.GetComponent<CoreCanvas>();
        if (c == null)
            return;
        if (c.goldText != null) c.goldText.text = "5";
        if (c.ownedCountText != null) c.ownedCountText.text = "1";
        if (c.refreshAdGroup != null) c.refreshAdGroup.SetActive(true);
        // (2026-12-19 사용자) 보급품 = 각인 (wave 30 영웅 카드 예시)
        ItemData[] samples = { HeroCoreManager.Get("E30:B30_ChainBolt"), HeroCoreManager.Get("E30:B30_Aftershock"), HeroCoreManager.Get("E30:B30_FinishWave") };
        for (int i = 0; i < c.cards.Length && i < samples.Length; i++)
            if (samples[i] != null)
                c.cards[i].Set(new ItemSupply.Offer { item = samples[i] });
        for (int i = 0; i < (c.slots?.Length ?? 0); i++)
            c.slots[i].Set(null);
        if (c.ownedPanel != null)
            CoreOwnedPanelCandidates.FillSample(c.ownedPanel.gameObject);
        if (c.engravePanel != null)
            HeroCoreSlotsPanelCandidates.FillSample(c.engravePanel.gameObject);
        Image board = Img(go.transform, "SampleBoard", null, Hex("2E3B2A"));
        board.rectTransform.Stretch();
        board.transform.SetAsFirstSibling();
    }
}
