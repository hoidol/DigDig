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

// (2026-12-11 사용자) 인게임 하단 브레이크타임 UI(InGame 씬 BottomGameCanvas/Panel/BreaktimePanel) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   들어가는 것(지금 씬과 같은 연결): 주사위 코인(DiceCoinPanel, 튜토리얼이 이름으로 찾음) · 미니언 수(MinionCountInfoPanel)
//     · 카드 줄(MinionOfferPanel = MinionOfferSystem: CardContainer + MinionOfferCard_Template + 카드 설명 MinionOfferCardInfo)
//     · 슬라임 레벨·경험치 구매(HeroExpBuyPanel = SlimeExpBuyPanel + ExpBar, GameCanvas.expBar가 이 ExpBar를 가리킴 → 적용 때 자동으로 옮김)
//     · 다시 뽑기(RerollButton + 횟수·광고 아이콘) · START(NextWaveButton)
//   높이는 지금과 비슷(약 560)하게 → 위 게임 판을 더 가리지 않음
//   1_Tray    : 큰 트레이 하나 — 위 줄 자원 2개 + 오른쪽 다시 뽑기 / 가운데 카드 3장 / 아래 줄 경험치(레벨·바·구매) + 큰 START
//   2_Columns : 지금 배치 정리 — 위 자원, 가운데 카드 상자, 왼쪽 기둥 = 경험치, 오른쪽 기둥 = 다시 뽑기, 아래 넓은 START
//   3_Strip   : 위 경험치 띠(레벨·바·구매·미니언 수) / 큰 카드(가격표는 카드 아래) / 아래 버튼 줄(다시 뽑기 · 주사위 코인 · START)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class BreaktimePanelCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/BreaktimePanel";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/BreaktimePanel";

    static readonly (string file, string label)[] FILES =
    {
        ("Breaktime_1_Tray", "1. 트레이 (위 자원 · 아래 경험치/START)"),
        ("Breaktime_2_Columns", "2. 지금 배치 정리 (양옆 기둥)"),
        ("Breaktime_3_Strip", "3. 경험치 띠 · 큰 카드 · 버튼 줄"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 브레이크타임 (BottomGameCanvas/BreaktimePanel)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    const float H = 560;
    static readonly Color CARD_BG = Hex("2B2B2B");
    static readonly Color DIM = new Color(0, 0, 0, 0.6f);

    class Ctx
    {
        public RectTransform root;
        public MinionOfferSystem offer;
    }

    [MenuItem("Tools/UI/BreaktimePanel/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildTray);
            Save(scene, FILES[1].file, BuildColumns);
            Save(scene, FILES[2].file, BuildStrip);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[BreaktimePanel] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "BreaktimePanel", root =>
        {
            // 화면 아래 붙임 (가로 전체, 높이 H)
            root.anchorMin = Vector2.zero;
            root.anchorMax = new Vector2(1, 0);
            root.pivot = new Vector2(0.5f, 0);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0, H);
            var ctx = new Ctx { root = root };
            build(ctx);
            CardInfo(ctx); // 카드 설명은 맨 위에 그려지게 마지막
        });
    }

    // ================= 1. 트레이 =================
    static void BuildTray(Ctx ctx)
    {
        RectTransform tray = Part(ctx.root, "Popup_Box_02_DecoLine_Basic", "Tray");
        tray.anchorMin = Vector2.zero;
        tray.anchorMax = new Vector2(1, 0);
        tray.pivot = new Vector2(0.5f, 0);
        tray.anchoredPosition = new Vector2(0, 14);
        tray.sizeDelta = new Vector2(-36, H - 24);
        NoRaycast(tray.gameObject);
        Hit(tray.gameObject); // 판을 눌러도 뒤 게임 판이 반응하지 않게

        // 가운데: 카드 3장
        OfferPanel(ctx, 0, 322, 780, 240, null);
        CardTemplate(ctx, new Vector2(216, 222), false);

        // 위 줄: 주사위 코인 · 미니언 수 / 오른쪽 다시 뽑기
        DicePill(ctx.root, -420, 476, 230, 78, 40);
        MinionPill(ctx.root, -170, 476, 230, 78, 40);
        Reroll(ctx, "Button_01_Gray", 400, 476, 330, 92, false);

        // 아래 줄: 경험치 (레벨 · 바 · 구매) + START
        RectTransform exp = At(Node(ctx.root, "HeroExpBuyPanel"), -300, 100, 560, 140);
        var buy = exp.gameObject.AddComponent<SlimeExpBuyPanel>();
        buy.levelText = Label(exp, "LevelText", "Lv.1", 54, Color.white, TextAlignmentOptions.Center, true);
        buy.levelText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 22), new Vector2(140, 70));
        ExpBar bar = ExpBarNode(exp, 28);
        ((RectTransform)bar.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -36), new Vector2(320, 42));
        BuyButton(buy, exp, "Button_01_Green", new Vector2(1, 0.5f), new Vector2(-104, 0), new Vector2(208, 128));

        Next(ctx, "Button_01_Yellow", 330, 100, 440, 136, 64);
    }

    // ================= 2. 지금 배치 정리 (양옆 기둥) =================
    static void BuildColumns(Ctx ctx)
    {
        // 위: 자원 2개 (가운데)
        DicePill(ctx.root, -135, 520, 240, 80, 40);
        MinionPill(ctx.root, 135, 520, 240, 80, 40);

        // 가운데: 카드 상자
        RectTransform box = Part(ctx.root, "Popup_Box_02_DecoLine_Basic", "CardBox");
        At(box, 0, 330, 740, 270);
        NoRaycast(box.gameObject);
        OfferPanel(ctx, 0, 330, 740, 270, null);
        CardTemplate(ctx, new Vector2(212, 222), false);

        // 왼쪽 기둥: 경험치
        RectTransform col = At(Node(ctx.root, "HeroExpBuyPanel"), -495, 330, 220, 300);
        RectTransform colBg = Part(col, "BasicFrame_Rectangle_04_Border_Dark", "Bg").Stretch();
        NoRaycast(colBg.gameObject);
        var buy = col.gameObject.AddComponent<SlimeExpBuyPanel>();
        buy.levelText = Label(col, "LevelText", "Lv.1", 50, Color.white, TextAlignmentOptions.Center, true);
        buy.levelText.rectTransform.Top(0, -12, 200, 64);
        ExpBar bar = ExpBarNode(col, 26);
        ((RectTransform)bar.transform).Top(0, -82, 186, 38);
        BuyButton(buy, col, "Button_01_Green", new Vector2(0.5f, 0), new Vector2(0, 76), new Vector2(196, 130));

        // 오른쪽 기둥: 다시 뽑기
        Reroll(ctx, "Button_01_Gray", 495, 330, 220, 300, true);

        // 아래: 넓은 START
        Next(ctx, "Button_01_Yellow", 0, 100, 600, 150, 66);
    }

    // ================= 3. 경험치 띠 · 큰 카드 · 버튼 줄 =================
    static void BuildStrip(Ctx ctx)
    {
        // 위 띠: 레벨 · 경험치 바 · 구매 / 오른쪽 미니언 수
        Image strip = Img(ctx.root, "HeroExpBuyPanel", "BasicFrame_Rectangle_01~04_Bg", Hex("1F1E1F"), true);
        RectTransform srt = strip.rectTransform;
        srt.anchorMin = new Vector2(0, 0);
        srt.anchorMax = new Vector2(1, 0);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = new Vector2(0, 505);
        srt.sizeDelta = new Vector2(-40, 96);
        var buy = strip.gameObject.AddComponent<SlimeExpBuyPanel>();
        buy.levelText = Label(srt, "LevelText", "Lv.1", 50, Color.white, TextAlignmentOptions.Center, true);
        buy.levelText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(140, 80));
        ExpBar bar = ExpBarNode(srt, 28);
        RectTransform brt = (RectTransform)bar.transform;
        brt.anchorMin = new Vector2(0, 0.5f);
        brt.anchorMax = new Vector2(1, 0.5f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.offsetMin = new Vector2(166, -21);
        brt.offsetMax = new Vector2(-500, 21);
        BuyButton(buy, srt, "Button_01_Green", new Vector2(1, 0.5f), new Vector2(-370, 0), new Vector2(240, 84));
        MinionPill(srt, 0, 0, 220, 76, 38).transform.parent.GetComponent<RectTransform>()
            .Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(220, 76));

        // 가운데: 큰 카드 (가격표는 카드 아래)
        OfferPanel(ctx, 0, 330, 900, 250, null);
        CardTemplate(ctx, new Vector2(240, 236), true);

        // 아래 버튼 줄: 다시 뽑기 · 주사위 코인 · START
        Reroll(ctx, "Button_01_Gray", -410, 70, 320, 110, false);
        DicePill(ctx.root, -70, 70, 240, 92, 46);
        Next(ctx, "Button_01_Yellow", 340, 70, 420, 124, 62);
    }

    // ================= 공용 =================
    // 아래 가운데 기준 위치 (x = 가로 가운데에서, y = 패널 아래에서 칸 가운데까지)
    static RectTransform At(RectTransform rt, float x, float y, float w, float h)
        => rt.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));

    // 자원 칸: 반투명 바탕 + 왼쪽 아이콘 + 글씨. 반환 = 글씨
    static TMP_Text Pill(Transform parent, string name, string icon, float x, float y, float w, float h, float font)
    {
        Image bg = Img(parent, name, "ResourceBar_Bg", DIM);
        At(bg.rectTransform, x, y, w, h);
        Image ic = Img(bg.transform, "Image", null);
        ic.sprite = icon == "Minion_0" ? MinionIcon() : Sp(icon);
        ic.preserveAspect = true;
        ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(h * 0.55f, 0), new Vector2(h * 0.78f, h * 0.78f));
        TMP_Text t = Label(bg.transform, "CountInfoText", "5/5", font, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(h * 1.0f, 0, 10, 0);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = font;
        return t;
    }

    // 미니언 수 아이콘 = Resources/Icons/Minion.png 안의 Minion_0 (씬과 같음)
    static Sprite MinionIcon() => AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Icons/Minion.png").OfType<Sprite>()
        .OrderBy(x => x.name == "Minion_0" ? 0 : 1).FirstOrDefault();

    static TMP_Text DicePill(Transform parent, float x, float y, float w, float h, float font)
    {
        TMP_Text t = Pill(parent, "DiceCoinPanel", "DiceCoin", x, y, w, h, font); // 이름 그대로 (튜토리얼 FocusTutorialStep이 찾음)
        t.transform.parent.gameObject.AddComponent<DiceCoinPanel>().coinText = t;
        return t;
    }

    static TMP_Text MinionPill(Transform parent, float x, float y, float w, float h, float font)
    {
        TMP_Text t = Pill(parent, "MinionCountInfoPanel", "Minion_0", x, y, w, h, font);
        t.text = "4/10";
        t.transform.parent.gameObject.AddComponent<MinionCountInfoPanel>().infoText = t;
        return t;
    }

    // Layer Lab 버튼 + 글씨 하나 (기존 글씨는 지움). 클릭 연결은 코드(각 컴포넌트가 AddListener)
    static Button Btn(Transform parent, string prefab, string name, string key, string kr, float font, out TMP_Text label)
    {
        RectTransform b = Part(parent, prefab, name);
        foreach (TMP_Text old in b.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(b.gameObject);
        label = Label(b, "Text", kr, font, Color.white, TextAlignmentOptions.Center, true);
        label.rectTransform.Stretch(10, 10, 10, 14);
        label.enableAutoSizing = true;
        label.fontSizeMin = 18;
        label.fontSizeMax = font;
        if (!string.IsNullOrEmpty(key))
            label.Key(key);
        Button btn = b.GetComponent<Button>() ?? b.gameObject.AddComponent<Button>();
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        btn.targetGraphic = Hit(b.gameObject);
        return btn;
    }

    // 카드 줄 (MinionOfferSystem). 카드는 CardContainer 안 템플릿 1장을 코드가 복사
    static void OfferPanel(Ctx ctx, float x, float y, float w, float h, string bgSprite)
    {
        RectTransform panel = At(Node(ctx.root, "MinionOfferPanel"), x, y, w, h);
        ctx.offer = panel.gameObject.AddComponent<MinionOfferSystem>();
        RectTransform container = Node(panel, "CardContainer").Stretch();
        var l = container.gameObject.AddComponent<HorizontalLayoutGroup>();
        l.spacing = 28;
        l.childAlignment = TextAnchor.MiddleCenter;
        l.childControlWidth = l.childControlHeight = false;
        l.childForceExpandWidth = l.childForceExpandHeight = false;
        ctx.offer.cardContainer = container;
    }

    // 카드 한 장: 바탕(Lv.2 이상이면 코드가 금색) + 반짝 테두리 + 그림 + 가격 + 머지 레벨 배지
    static void CardTemplate(Ctx ctx, Vector2 size, bool priceBelow)
    {
        Image bg = Img(ctx.offer.cardContainer, "MinionOfferCard_Template", "Button_01_White_Bg", CARD_BG, true);
        bg.rectTransform.sizeDelta = size;
        var card = bg.gameObject.AddComponent<MinionOfferCard>();
        Image glow = Img(bg.transform, "Frame", "ItemFrame_01_White_Glow", Color.white);
        glow.rectTransform.Stretch(14, 14, 14, 14);
        card.thumImage = Img(bg.transform, "Thum", null);
        card.thumImage.preserveAspect = true;
        card.thumImage.rectTransform.Stretch(24, priceBelow ? 24 : 40, 24, 24);

        Image price = Img(bg.transform, "PricePanel", "RoundSquareBody", new Color(0, 0, 0, 0.7f));
        if (priceBelow)
            price.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(140, 54));
        else
            price.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(124, 48));
        float ph = price.rectTransform.sizeDelta.y;
        Image coin = Img(price.transform, "Image", "DiceCoin");
        coin.preserveAspect = true;
        coin.rectTransform.Center(-ph * 0.55f, 0, ph * 0.8f, ph * 0.8f);
        card.priceText = Label(price.transform, "PriceText", "2", ph * 0.7f, Color.white, TextAlignmentOptions.Center, true);
        card.priceText.rectTransform.Center(ph * 0.4f, 0, ph * 1.3f, ph);

        Image badge = Img(bg.transform, "MergeLv", "Slider_Hande_01_Handle", Hex("656565"));
        badge.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(26, -26), new Vector2(70, 70));
        card.mergeLvText = Label(badge.transform, "Text (TMP)", "1", 42, Color.white, TextAlignmentOptions.Center, true);
        card.mergeLvText.rectTransform.Center(0, 3, 100, 60);
        card.mergeLvBadge = badge.gameObject;

        ctx.offer.cardTemplate = card;
        bg.gameObject.SetActive(false); // 코드가 복사해서 씀
    }

    // 카드 설명 말풍선 (카드를 누르면 카드 위에). 부모 = 패널 전체 (가로로 화면 밖에 안 나가게)
    static void CardInfo(Ctx ctx)
    {
        RectTransform holder = Node(ctx.root, "MinionOfferCardInfo").Stretch();
        var info = holder.gameObject.AddComponent<MinionOfferCardInfo>();
        Image panel = Img(holder, "Panel", "BasicFrame_Rectangle_01~04_Bg", Hex("2C2B29"));
        panel.rectTransform.Center(0, 0, 660, 180);
        RectTransform border = Part(panel.transform, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        NoRaycast(border.gameObject);
        var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(30, 30, 22, 26);
        v.spacing = 8;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        info.nameText = Label(panel.transform, "NameText", "이름", 40, Color.white, TextAlignmentOptions.Left, true);
        info.descText = Label(panel.transform, "DescText", "설명", 30, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        info.panel = panel.rectTransform;
        panel.gameObject.SetActive(false);
        ctx.offer.cardInfo = info;
    }

    // 경험치 바 (ExpBar + Slider, 글씨 "3/5")
    static ExpBar ExpBarNode(Transform parent, float font)
    {
        RectTransform root = Node(parent, "ExpBar");
        var bar = root.gameObject.AddComponent<ExpBar>();
        RectTransform sl = Node(root, "ExpSlider").Stretch();
        Image bg = Img(sl, "Bg", "Slider_01_White_Bg", Hex("1E1D1E"));
        bg.rectTransform.Stretch();
        RectTransform area = Node(sl, "Fill Area").Stretch(4, 4, 4, 4);
        Image fill = Img(area, "Fill", "Slider_01_White_Fill", Hex("6FAB3D"));
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0.6f, 1);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        var slider = sl.gameObject.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.fillRect = fill.rectTransform;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 0.6f;
        TMP_Text t = Label(sl, "ExpText", "3/5", font, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch();
        bar.slider = slider;
        bar.expText = t;
        return bar;
    }

    // 경험치 구매 버튼: 위 "EXP +1" + 아래 가격(주사위 코인 아이콘 + 숫자, 최대 레벨이면 코드가 묶음째 숨김)
    static void BuyButton(SlimeExpBuyPanel buy, Transform parent, string prefab, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        buy.buyButton = Btn(parent, prefab, "BuyExpButton", null, "EXP +1", Mathf.Min(42, size.y * 0.36f), out TMP_Text text);
        RectTransform b = (RectTransform)buy.buyButton.transform;
        b.Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        text.name = "BuyText";
        text.rectTransform.anchorMin = new Vector2(0, 0.5f);
        text.rectTransform.anchorMax = new Vector2(1, 1);
        text.rectTransform.offsetMin = new Vector2(8, 0);
        text.rectTransform.offsetMax = new Vector2(-8, -8);
        buy.buyText = text;
        RectTransform pp = Node(b, "PricePanel");
        pp.anchorMin = new Vector2(0, 0);
        pp.anchorMax = new Vector2(1, 0.5f);
        pp.offsetMin = new Vector2(8, 10);
        pp.offsetMax = new Vector2(-8, 0);
        var l = pp.gameObject.AddComponent<HorizontalLayoutGroup>();
        l.spacing = 4;
        l.childAlignment = TextAnchor.MiddleCenter;
        l.childControlWidth = l.childControlHeight = false;
        l.childForceExpandWidth = l.childForceExpandHeight = false;
        float h = Mathf.Min(48, size.y * 0.34f);
        Image coin = Img(pp, "DiceCoinIcon", "DiceCoin");
        coin.preserveAspect = true;
        coin.rectTransform.sizeDelta = new Vector2(h, h);
        buy.priceText = Label(pp, "PriceText", "2", h * 0.82f, Color.white, TextAlignmentOptions.Center, true);
        buy.priceText.rectTransform.sizeDelta = new Vector2(h * 1.1f, h);
    }

    // 다시 뽑기: 버튼 글씨(번역) + 횟수 칸(광고 아이콘 + "2/2"). tall = 글씨 위·횟수 아래, 아니면 글씨 왼쪽·횟수 오른쪽
    static void Reroll(Ctx ctx, string prefab, float x, float y, float w, float h, bool tall)
    {
        Button b = Btn(ctx.root, prefab, "RerollButton", "HeroUpgrade_RerollButton", "다시 뽑기", tall ? 40 : 38, out TMP_Text label);
        RectTransform rt = At((RectTransform)b.transform, x, y, w, h);
        Image count = Img(rt, "PricePanel", "RoundSquareBody", new Color(0, 0, 0, 0.7f));
        if (tall)
        {
            label.rectTransform.anchorMin = new Vector2(0, 0.45f);
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(10, 0);
            label.rectTransform.offsetMax = new Vector2(-10, -12);
            count.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(Mathf.Min(170, w - 30), 48));
        }
        else
        {
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = new Vector2(0.62f, 1);
            label.rectTransform.offsetMin = new Vector2(14, 8);
            label.rectTransform.offsetMax = new Vector2(0, -12);
            count.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 3), new Vector2(w * 0.34f, 50));
        }
        Image ad = Img(count.transform, "AD", "Ad");
        ad.preserveAspect = true;
        ad.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24, 0), new Vector2(34, 34));
        ad.gameObject.SetActive(false);
        TMP_Text c = Label(count.transform, "CountText", "2/2", 30, Color.white, TextAlignmentOptions.Center, true);
        c.rectTransform.Stretch(30, 0, 8, 0);
        ctx.offer.rerollButton = b;
        ctx.offer.rerollCount = c;
        ctx.offer.rerollAdImage = ad;
    }

    static void Next(Ctx ctx, string prefab, float x, float y, float w, float h, float font)
    {
        Button b = Btn(ctx.root, prefab, "NextWaveButton", "NextWave_Start", "START", font, out _);
        At((RectTransform)b.transform, x, y, w, h);
        ctx.offer.nextButton = b;
    }

    // ================= 미리보기 예시 =================
    static string T(string key, string fallback)
    {
        try
        {
            string s = TranslateManager.GetText(key);
            return string.IsNullOrEmpty(s) || s.StartsWith("*") ? fallback : s;
        }
        catch { return fallback; }
    }

    public static void FillSample(GameObject go)
    {
        // 뒤 게임 판 대신 (패널 위쪽 영역)
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
        }
        var offer = go.GetComponentInChildren<MinionOfferSystem>(true);
        if (offer == null)
            return;
        var minions = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && GameSetting.IsUsedMinion(m.key))
            .OrderBy(m => GameSetting.GetMinionOrder(m.key)).Take(3).ToList();
        for (int i = 0; i < minions.Count; i++)
        {
            MinionOfferCard card = Object.Instantiate(offer.cardTemplate, offer.cardContainer);
            card.gameObject.SetActive(true);
            card.name = $"Card_{i}";
            card.thumImage.sprite = minions[i].thum;
            card.mergeLvText.text = i == 2 ? "2" : "1";
            card.priceText.text = (2 + i % 2).ToString();
            if (i == 2)
            {
                card.GetComponent<Image>().color = new Color(1f, 0.86f, 0.35f, 1f); // Lv.2 카드 금색 (MinionOfferCard.ApplyLevelStyle)
                card.mergeLvBadge.GetComponent<Image>().color = new Color(1f, 0.75f, 0.1f, 1f);
            }
        }
        foreach (DiceCoinPanel d in go.GetComponentsInChildren<DiceCoinPanel>(true))
            d.coinText.text = "5/5";
        foreach (MinionCountInfoPanel m in go.GetComponentsInChildren<MinionCountInfoPanel>(true))
            m.infoText.text = "4/10";
        SlimeExpBuyPanel buy = go.GetComponentInChildren<SlimeExpBuyPanel>(true);
        if (buy != null)
        {
            buy.levelText.text = "Lv.2";
            buy.buyText.text = "EXP +1";
            buy.priceText.text = "2";
        }
        if (offer.rerollCount != null)
            offer.rerollCount.text = "2/2";
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
                tt.text.text = T(tt.key, tt.text.text);

        // 카드 설명 말풍선은 미리보기에서 숨김 (배치를 가림)
    }
}
