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

// (2026-12-14 사용자) 인게임 상점 창(ItemShopCanvas) 모양 후보 3종 — 캔버스째 교체 (UI Picker componentType)
//   공통(코드 연결): 골드(goldText) · 진열 카드 3장 가로(ItemShopCard: Content(CanvasGroup)/IconBg/Thum·NameText·DescText · PricePanel/PriceText · BuyButton · SoldOut)
//     · 보유 아이템 6칸(ItemShopSlot(칸 수 = ItemManager.MAX_SLOT_COUNT): Thum·Empty, 누르면 설명 창 ItemShopOwnedInfo 기본 1_Popup → 모양은 UI Picker "상점 보유 아이템 설명") + 개수(ownedCountText) · 닫기(closeButton) · 바깥 누르면 닫기(dimButton)
//   1_Popup   : 가운데 팝업 + 리본 제목, 카드 아래 가격 → 구매 버튼, 아래 보유 칸
//   2_Sheet   : 아래 시트(위 게임 판이 보임) + 머리 줄(상점 아이콘·제목·골드·X), 카드 위 색 띠, 맨 아래 보유 칸 띠
//   3_Counter : 화면 전체 진열대 — 위 = 제목·골드·보유 칸, 가운데 = 큰 카드(가격이 구매 버튼 안에)
// 비교·적용 = Tools/UI/UI Picker "인게임 상점" (InGame 씬, 씬에 없으면 새로 추가)
// 하단 상점 버튼 = Tools/InGame/Add Item Shop Button To SingleGameUI / MultiGameUI
public static class ItemShopCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/ItemShopCanvas";
    const string GOLD_ICON = "Assets/Resources/Icons/Gold.png";
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";
    const string BORDER = "Popup_Box_01~03_White_Border";
    const int SORTING_ORDER = 120; // 레벨업(100) 위, 진화(140)·팝업(5000) 아래

    static readonly (string file, string label)[] FILES =
    {
        ("ItemShop_1_Popup", "1. 가운데 팝업 (가격 → 구매 버튼, 아래 보유 칸)"),
        ("ItemShop_2_Sheet", "2. 아래 시트 (위 게임 판 보임, 맨 아래 보유 띠)"),
        ("ItemShop_3_Counter", "3. 화면 전체 진열대 (위 보유 칸, 가격이 버튼 안에)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 상점 (ItemShopCanvas)",
        componentType = typeof(ItemShopCanvas),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "[씬에 적용] = InGame 씬의 ItemShopCanvas를 이 후보로 교체 (씬에 없으면 새로 추가, 꺼진 상태). 씬 저장은 직접.",
    };

    static readonly Color CARD = Hex("2A2828");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GRAY = Hex("B8B0A8");

    enum Style { Popup, Sheet, Counter }

    [MenuItem("Tools/UI/ItemShopCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[2].file, BuildCounter);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemShopCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<ItemShopCanvas, RectTransform> build)
    {
        var go = new GameObject("ItemShopCanvas", typeof(RectTransform));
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
        var c = go.AddComponent<ItemShopCanvas>();
        build(c, (RectTransform)go.transform);
        // (2026-12-15) 보유 아이템 설명 창 (맨 뒤, 꺼 둠)
        RectTransform infoRoot = Node(go.transform, "ItemShopOwnedInfo");
        c.ownedInfo = ItemShopOwnedInfoCandidates.Build(infoRoot, ItemShopOwnedInfoCandidates.Style.Popup);
        infoRoot.gameObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 가운데 팝업 =================
    static void BuildPopup(ItemShopCanvas c, RectTransform root)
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
        title.Key("ItemShop_Title");
        Close(c, box, new Vector2(1, 1), new Vector2(-50, -50), 96);
        GoldPill(c, box, new Vector2(0, 1), new Vector2(60, -120), new Vector2(240, 76));

        RectTransform cards = Row(box, "Cards", -200, 1080, 680, 30);
        for (int i = 0; i < 3; i++)
            Card(cards, i, Style.Popup);
        c.cards = cards.GetComponentsInChildren<ItemShopCard>(true);
        RefreshRow(c, box, -900, 1040, "Button_01_Blue");

        Image line = Img(box, "Line", "LineFrame_01_s_White", new Color(1, 1, 1, 0.2f));
        line.rectTransform.Top(0, -1020, 1000, 6);
        OwnedHeader(c, box, -1045, 1040, false);
        RectTransform slots = Row(box, "Slots", -1110, 1040, 210, 24);
        for (int i = 0; i < ItemManager.MAX_SLOT_COUNT; i++)
            Slot(slots, i, 150, false);
        c.slots = slots.GetComponentsInChildren<ItemShopSlot>(true);
        Hint(box, -1340, 1040);
    }

    // ================= 2. 아래 시트 =================
    static void BuildSheet(ItemShopCanvas c, RectTransform root)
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
        title.Key("ItemShop_Title");
        GoldPill(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-460, 0), new Vector2(260, 80));
        Close(c, head.rectTransform, new Vector2(1, 0.5f), new Vector2(-80, 0), 90);

        RectTransform cards = Row(s, "Cards", -190, 1140, 680, 30);
        for (int i = 0; i < 3; i++)
            Card(cards, i, Style.Sheet);
        c.cards = cards.GetComponentsInChildren<ItemShopCard>(true);
        RefreshRow(c, s, -895, 1100, "Button_01_Blue");

        Image strip = Img(s, "OwnedStrip", BOX, Hex("141318"));
        strip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1262, 540));
        OwnedHeader(c, strip.rectTransform, -30, 1100, true);
        RectTransform slots = Row(strip.rectTransform, "Slots", -100, 1100, 230, 28);
        for (int i = 0; i < ItemManager.MAX_SLOT_COUNT; i++)
            Slot(slots, i, 160, true);
        c.slots = slots.GetComponentsInChildren<ItemShopSlot>(true);
        Hint(strip.rectTransform, -350, 1100);
    }

    // ================= 3. 화면 전체 진열대 =================
    static void BuildCounter(ItemShopCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.88f);
        RectTransform panel = Node(root, "Panel").Stretch(0, 0, 0, 0);
        TMP_Text title = Label(panel, "TitleText", "상점", 72, GOLD, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -150, 700, 100);
        title.Key("ItemShop_Title");
        Close(c, panel, new Vector2(1, 1), new Vector2(-90, -200), 100);
        GoldPill(c, panel, new Vector2(0.5f, 1), new Vector2(-140, -310), new Vector2(280, 84));

        // 위 보유 칸 띠
        Image bar = Img(panel, "OwnedBar", BOX, new Color(1, 1, 1, 0.06f));
        bar.rectTransform.Top(0, -400, 1100, 330);
        OwnedHeader(c, bar.rectTransform, -20, 1020, true);
        RectTransform slots = Row(bar.rectTransform, "Slots", -84, 1020, 190, 24);
        for (int i = 0; i < ItemManager.MAX_SLOT_COUNT; i++)
            Slot(slots, i, 150, false, true);
        c.slots = slots.GetComponentsInChildren<ItemShopSlot>(true);
        Hint(bar.rectTransform, -280, 1020);

        RectTransform cards = Row(panel, "Cards", -790, 1140, 720, 30);
        for (int i = 0; i < 3; i++)
            Card(cards, i, Style.Counter);
        c.cards = cards.GetComponentsInChildren<ItemShopCard>(true);
        RefreshRow(c, panel, -1550, 1100, "Button_01_Plum");
    }

    // ================= 카드 =================
    static void Card(RectTransform row, int i, Style style)
    {
        bool counter = style == Style.Counter;
        float w = 340, h = counter ? 720 : 680;
        RectTransform card = Node(row, i == 0 ? "ItemShopCard" : $"ItemShopCard ({i})");
        card.sizeDelta = new Vector2(w, h);
        var p = card.gameObject.AddComponent<ItemShopCard>();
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
            // 가격이 버튼 안: [골드 아이콘 + 가격]
            Button buy = ArtButton(card, "BuyButton", "Button_01_Yellow", 280, 120, out RectTransform inner);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(280, 120));
            PriceRow(inner, p, 48, new Vector2(0, 0));
            p.priceNotEnoughColor = Hex("B3261E");
            p.buyButton = buy;
        }
        else if (style == Style.Sheet)
        {
            Button buy = ArtButton(card, "BuyButton", "Button_01_Green", 260, 110, out RectTransform inner);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(260, 110));
            TMP_Text t = Label(inner, "Text (TMP)", "구매", 44, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(8, 8, 8, 8);
            t.Key("ItemShop_Buy");
            p.buyButton = buy;
        }
        else
        {
            Image priceBg = Img(card, "PricePanel", ROUND, new Color(0, 0, 0, 0.5f));
            priceBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 138), new Vector2(200, 56));
            PriceRow(priceBg.rectTransform, p, 38, Vector2.zero);
            Button buy = ArtButton(card, "BuyButton", "Button_01_Green", 260, 110, out RectTransform inner);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(260, 110));
            TMP_Text t = Label(inner, "Text (TMP)", "구매", 44, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(8, 8, 8, 8);
            t.Key("ItemShop_Buy");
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
        st.Key("ItemShop_SoldOut");
        sold.gameObject.SetActive(false);
        p.soldOutObj = sold.gameObject;
    }

    static void PriceRow(RectTransform parent, ItemShopCard p, float font, Vector2 pos)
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
        RectTransform slot = Node(row, i == 0 ? "ItemShopSlot" : $"ItemShopSlot ({i})");
        slot.sizeDelta = new Vector2(size, size);
        var s = slot.gameObject.AddComponent<ItemShopSlot>();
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

    static void OwnedHeader(ItemShopCanvas c, RectTransform parent, float y, float width, bool leftAligned)
    {
        RectTransform h = Node(parent, "OwnedHeader").Top(0, y, width, 60);
        TMP_Text t = Label(h, "Title", "보유 아이템", 38, Color.white, leftAligned ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, true);
        t.Key("ItemShop_Owned");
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
        t.Key("ItemShop_OwnedHint");
    }

    // ================= 갱신 버튼 + 등급 확률 =================
    // [갱신 (골드) 5] 버튼 왼쪽 · 등급 확률 글씨 오른쪽
    static void RefreshRow(ItemShopCanvas c, RectTransform parent, float y, float width, string buttonPrefab)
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
        label.Key("ItemShop_Refresh");
        Image gold = Img(inner, "GoldIcon", null);
        gold.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GOLD_ICON);
        gold.preserveAspect = true;
        gold.rectTransform.sizeDelta = new Vector2(40, 40);
        c.refreshPriceText = Label(inner, "RefreshPriceText", "30", 40, Color.white, TextAlignmentOptions.Left, true);
        c.refreshPriceText.rectTransform.sizeDelta = new Vector2(70, 60);
        c.refreshPriceText.textWrappingMode = TextWrappingModes.NoWrap;
        c.refreshPriceText.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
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

    static void GoldPill(ItemShopCanvas c, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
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

    static void DimClose(ItemShopCanvas c, RectTransform root, float alpha)
    {
        Image dim = Dim(root, alpha);
        c.dimButton = dim.gameObject.AddComponent<Button>();
        c.dimButton.targetGraphic = dim;
        c.dimButton.transition = Selectable.Transition.None;
    }

    static void Close(ItemShopCanvas c, RectTransform parent, Vector2 anchor, Vector2 pos, float size)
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
            Debug.LogWarning($"[ItemShopCanvas] 후보 프리팹 없음: {file}");
            return;
        }
        Scene scene = SceneManager.GetSceneByName("InGame");
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogWarning("[ItemShopCanvas] InGame 씬을 열고 다시 [씬에 적용]");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(go, $"UI Picker {file}");
        go.name = "ItemShopCanvas";
        go.SetActive(false); // 상점 버튼으로 열림
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Debug.Log($"[ItemShopCanvas] InGame 씬에 새로 추가 ← {file} (씬 저장은 직접)");
    }

    // ================= 하단 상점 버튼 (SingleGameUI / MultiGameUI) =================
    const string SINGLE_UI_SCENE = "Assets/4.Scenes/SingleGameUI.unity";
    const string MULTI_UI_SCENE = "Assets/4.Scenes/MultiGameUI.unity";

    [MenuItem("Tools/InGame/Add Item Shop Button To SingleGameUI")]
    public static void AddShopButton() => AddShopButton(SINGLE_UI_SCENE);

    // (2026-12-14 사용자) 상점은 싱글·멀티 둘 다
    [MenuItem("Tools/InGame/Add Item Shop Button To MultiGameUI")]
    public static void AddShopButtonMulti() => AddShopButton(MULTI_UI_SCENE);

    static void AddShopButton(string scenePath)
    {
        ClearCache();
        string sceneName = Path.GetFileNameWithoutExtension(scenePath);
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool opened = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            opened = true;
        }
        else if (scene.isDirty)
        {
            Debug.LogWarning($"[ItemShopCanvas] {sceneName} 씬에 저장 안 한 변경이 있음 → 저장하거나 되돌린 뒤 다시 실행");
            return;
        }
        Transform panel = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "BreaktimePanel");
        if (panel == null)
        {
            Debug.LogWarning($"[ItemShopCanvas] {sceneName}에 BreaktimePanel 없음");
            if (opened) EditorSceneManager.CloseScene(scene, true);
            return;
        }
        Transform old = panel.Find("ItemShopButton");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        // START 버튼 왼쪽 (경험치 구매 아래)
        RectTransform b = Node(panel, "ItemShopButton").Center(-450, -140, 220, 140);
        var opener = b.gameObject.AddComponent<ItemShopOpenButton>();
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        RectTransform art = Part(b, "Button_01_Orange", "Art").Stretch();
        foreach (TMP_Text t in art.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject);
        foreach (Button x in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(x);
        NoRaycast(art.gameObject);
        Image icon = Img(b, "Icon", "UI_Shop_01_Blue");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(84, 84));
        TMP_Text label = Label(b, "Text", "상점", 42, Color.white, TextAlignmentOptions.Center, true);
        label.rectTransform.Stretch(8, 10, 8, 52);
        label.Key("ItemShop_Title");
        UnityEventTools.AddPersistentListener(btn.onClick, opener.Open);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log($"[ItemShopCanvas] {sceneName} BreaktimePanel/ItemShopButton 추가·저장 (위치는 씬에서 수정)");
    }

    // ================= 미리보기 예시 =================
    // 실제 ItemData(일반·희귀·영웅 1개씩, 영웅은 판매 완료) + 골드 23 + 용사 Lv.5(2칸 열림: 1칸 보유, 2칸 잠김)
    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var c = go.GetComponent<ItemShopCanvas>();
        if (c == null)
            return;
        const int gold = 23;
        if (c.goldText != null) c.goldText.text = gold.ToString();
        if (c.ownedCountText != null) c.ownedCountText.text = "1/2";
        if (c.refreshPriceText != null) c.refreshPriceText.text = ItemManager.GetRefreshCost(0).ToString();
        ItemData[] samples = { ItemManager.Get("AttackUp"), ItemManager.Get("Mud"), ItemManager.Get("DoubleSlash") };
        for (int i = 0; i < c.cards.Length && i < samples.Length; i++)
            if (samples[i] != null)
                c.cards[i].Set(new ItemShop.Offer { item = samples[i], sold = i == 2 }, gold >= samples[i].price);
        ItemData ownedItem = ItemManager.Get("Rock");
        for (int i = 0; i < c.slots.Length; i++)
            c.slots[i].Set(i == 0 ? ownedItem : null, i >= 2, ItemManager.GetSlotUnlockLevel(i));
        Image board = Img(go.transform, "SampleBoard", null, Hex("2E3B2A"));
        board.rectTransform.Stretch();
        board.transform.SetAsFirstSibling();
    }
}
