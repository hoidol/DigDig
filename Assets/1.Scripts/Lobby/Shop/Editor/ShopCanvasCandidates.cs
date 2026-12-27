using System.Collections.Generic;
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

// (2026-12-10 사용자) 상점 창(ShopCanvas) 전체 모양 후보 3종 — Layer Lab 부품 조립
//   1_Awning   : 지금 상점의 줄무늬 지붕 + 탭(Tab_03). 패키지 = 가로 배너 카드(그림·이름·설명·구성품·가격), 용사·미니언 = 3열 카드
//   2_Showcase : 리본 제목 + 아이콘 탭(Tab_01). 기본 게임 팩 = 크게 강조, 나머지 = 가로 줄, 용사·미니언 = 2열 가로 카드
//   3_Gallery  : 어두운 리본 제목 + 탭(Tab_02). 기본 게임 팩 = 넓은 배너, 나머지 3개 = 세로 카드 3열, 용사·미니언 = 4열 작은 칸
// 셋 다 연결 끝: ShopCanvas · TapContainer(탭 3개·패널 3개) · 패키지 4칸(BaseGamePack/HeroPass/RemoveAd/GameSpeedUp 패널 + ProductPurchaseButton key·가격 글씨·onPurchased → Purchased)
//   · 용사 탭 HeroPass 칸(보유 중 표시) · UnitShopSection(용사/미니언, 칸 템플릿 + rowContainer Grid) · ProductContainer(패키지 줄도 열 때 갱신되게 새로 붙임)
// 아래 로비 메뉴바(높이 200, 상점보다 위)에 가리지 않게 스크롤 아래 여백 260. UI는 SafeArea(SafeAreaAdjuster) 아래, 배경만 화면 전체
// 비교·적용 = Tools/UI/UI Picker (미리보기 = 패키지 탭. PreviewTab으로 다른 탭)
public static class ShopCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/ShopCanvas";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "상점 (ShopCanvas)",
        componentType = typeof(ShopCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("Shop_Main_1_Cards", "1. 용사·미니언 = 3열 카드"),
            ("Shop_Main_2_Rows", "2. 용사·미니언 = 2열 가로 카드"),
            ("Shop_Main_3_ColorCards", "3. 용사·미니언 = 색 카드 3열"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    public static int PreviewTab; // 미리보기로 보여줄 탭 (0 패키지 · 1 용사 · 2 미니언)

    const float W = 1242f;
    const float BOTTOM_PAD = 260f; // 로비 메뉴바 200 + 여유

    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color DESC = Hex("D8D0C8");

    static readonly string[] PACKAGES = { "PremiumGamePack", "HeroFullEdition", "NoForcedAds", "GameSpeedUp" };

    class Ctx
    {
        public ShopCanvas c;
        public RectTransform safe;
        public readonly TapButton[] tabs = new TapButton[3];
        public readonly TapPanel[] panels = new TapPanel[3];
        public readonly RectTransform[] contents = new RectTransform[3];
    }

    [MenuItem("Tools/UI/ShopCanvas/Create Candidates (3)")]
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
            // (2026-12-10 사용자) 1번(차양) 틀 + 2번 아이콘 탭·기본 게임 팩 강조 카드. 후보 = 용사·미니언 탭 모양만 다름
            Save(scene, "Shop_Main_1_Cards", (c, r) => BuildMain(c, r, AwningUnit, 3, new Vector2(350, 450), 22));
            Save(scene, "Shop_Main_2_Rows", (c, r) => BuildMain(c, r, ShowcaseUnit, 2, new Vector2(550, 250), 20));
            Save(scene, "Shop_Main_3_ColorCards", (c, r) => BuildMain(c, r, ColorCardUnit, 3, new Vector2(350, 470), 22));
            // 예전 후보(Shop_1_Awning·2_Showcase·3_Gallery)는 BuildAwning·BuildShowcase·BuildGallery로 남겨 둠 (목록에서 뺌)
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ShopCanvas] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx, RectTransform> build)
    {
        var go = new GameObject("ShopCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // 로비 메뉴바(150) 아래
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var ctx = new Ctx { c = go.AddComponent<ShopCanvas>() };
        // state = LobbyState.Shop (기본값 0)
        build(ctx, (RectTransform)go.transform);

        var so = new SerializedObject(ctx.safe.GetComponent<TapContainer>());
        SetArray(so.FindProperty("tapButtons"), ctx.tabs);
        SetArray(so.FindProperty("tapPanels"), ctx.panels);
        so.FindProperty("selectedIdx").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < 3; i++)
            ctx.panels[i].gameObject.SetActive(i == 0);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    static void SetArray(SerializedProperty p, Object[] items)
    {
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // 배경(화면 전체) + SafeArea "Bg"(TapContainer) + 탭 패널 3개(스크롤)
    static void Skeleton(Ctx ctx, RectTransform root, Color bg, float headerH)
    {
        Img(root, "Background", null, bg, true).rectTransform.Stretch();
        RectTransform safe = Node(root, "Bg").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();
        safe.gameObject.AddComponent<TapContainer>();
        ctx.safe = safe;
        string[] names = { "Package_Scroll", "Hero_Scroll", "Minion_Scroll" };
        for (int i = 0; i < 3; i++)
        {
            RectTransform scroll = Node(safe, names[i]).Stretch(0, 0, 0, headerH);
            Img(scroll, "Hit", null, new Color(0, 0, 0, 0), true).rectTransform.Stretch(); // 빈 곳도 끌어서 스크롤
            scroll.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Node(scroll, "Contents");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, 1000);
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(0, 0, 30, (int)BOTTOM_PAD);
            v.spacing = 34;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = false;
            v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = scroll.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = scroll;
            sr.horizontal = false;
            sr.scrollSensitivity = 30;
            var tp = scroll.gameObject.AddComponent<TapPanel>();
            tp.idx = i;
            ctx.panels[i] = tp;
            ctx.contents[i] = content;
        }
        ctx.contents[0].gameObject.AddComponent<ProductContainer>(); // 패키지 칸도 열 때 OpenPanel/UpdatePanel (구매한 상품 숨김)
    }

    static RectTransform Sized(RectTransform rt, float w, float h)
    {
        rt.sizeDelta = new Vector2(w, h);
        var le = rt.GetComponent<LayoutElement>() ?? rt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = h;
        return rt;
    }

    static readonly string[] TAB_KEYS = { "Shop_Tab_Package", "Shop_Tab_Hero", "Shop_Tab_Minion" };
    static readonly string[] TAB_KR = { "패키지", "용사", "미니언" };

    // 탭 버튼 (TapButton + Button, 선택 = focusObject)
    static TapButton TabButton(Ctx ctx, int idx, RectTransform holder, GameObject focus)
    {
        Image hit = Hit(holder.gameObject);
        var b = holder.gameObject.AddComponent<Button>();
        b.targetGraphic = hit;
        var tb = holder.gameObject.AddComponent<TapButton>();
        tb.idx = idx;
        tb.focusObject = focus;
        if (focus != null)
            focus.SetActive(idx == 0);
        ctx.tabs[idx] = tb;
        return tb;
    }

    // ================= 1. 차양 =================
    static void BuildAwning(Ctx ctx, RectTransform root)
    {
        Skeleton(ctx, root, Hex("222222"), 400);
        RectTransform top = Node(ctx.safe, "Top").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W, 400));
        Image roof = Img(top, "Roof", "Roof_Tile_01");
        roof.type = Image.Type.Tiled;
        roof.rectTransform.anchorMin = new Vector2(0, 1);
        roof.rectTransform.anchorMax = Vector2.one;
        roof.rectTransform.pivot = new Vector2(0.5f, 1);
        roof.rectTransform.offsetMin = new Vector2(-200, -220);
        roof.rectTransform.offsetMax = new Vector2(200, 0);
        var sh = roof.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.5f);
        sh.effectDistance = new Vector2(0, -10);
        TMP_Text title = Label(top, "Text_Title", "상점", 64, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -110, 600, 90);
        title.Key("Lobby_Shop");
        RectTransform tabs = Node(top, "CategoryButtons").Top(0, -255, 1140, 112);
        for (int i = 0; i < 3; i++)
        {
            RectTransform h = Node(tabs, TAB_KEYS[i].Replace("Shop_Tab_", "") + "CategoryButton").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190 + i * 380, 0), new Vector2(370, 112));
            RectTransform tab = Part(h, "Tab_03", "Tab_03").Stretch();
            foreach (string n in new[] { "Normal_02", "Icon", "Alert_Dot_01_Red", "Text (TMP)" })
                if (tab.Find(n) != null)
                    Object.DestroyImmediate(tab.Find(n).gameObject);
            NoRaycast(tab.gameObject);
            TMP_Text t = Label(h, "Text", TAB_KR[i], 52, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(10, 8, 10, 8);
            t.Key(TAB_KEYS[i]);
            TabButton(ctx, i, h, tab.Find("Focus")?.gameObject);
        }

        // 패키지: 가로 배너
        foreach (string key in PACKAGES)
            BannerCard(ctx.contents[0], key, 1120, 370, key == "PremiumGamePack");
        // 용사: 용사 패스 + 용사 칸 3열
        BannerCard(ctx.contents[1], "HeroFullEdition", 1120, 370, false);
        UnitSection(ctx.contents[1], UnitShopPanel.UnitKind.Hero, 3, new Vector2(350, 450), 22, AwningUnit);
        UnitSection(ctx.contents[2], UnitShopPanel.UnitKind.Minion, 3, new Vector2(350, 450), 22, AwningUnit);
    }

    // 가로 배너 카드: 왼쪽 그림 · 오른쪽 이름·설명·구성품 · 오른쪽 아래 가격
    static PackageProductPanel BannerCard(Transform parent, string key, float w, float h, bool featured)
    {
        RectTransform card = Sized(Node(parent, key), w, h);
        PackageProductPanel panel = AddPanel(card.gameObject, key);
        RectTransform frame = Part(card, "ShopFrame_02", "ShopFrame_02").Stretch();
        Transform keep = frame.Find(featured ? "Frame2_Plum" : "Frame1_Dark");
        Transform drop = frame.Find(featured ? "Frame1_Dark" : "Frame2_Plum");
        if (drop != null)
            Object.DestroyImmediate(drop.gameObject);
        keep.gameObject.SetActive(true);
        NoRaycast(frame.gameObject);
        Transform mask = keep.Find("Bg(Mask)");
        Picture(mask, key, new Vector2(-w / 2 + 210, 18), 290, featured);

        TMP_Text title = Label(card, "Text_Title", ProductKr(key), 54, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(420, -30), new Vector2(w - 470, 72));
        title.enableAutoSizing = true;
        title.fontSizeMin = 34;
        title.fontSizeMax = 54;
        title.Key($"Product.{key}");
        panel.descText = Label(card, "Text_Desc", "설명", 28, DESC, TextAlignmentOptions.TopLeft);
        panel.descText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(420, -106), new Vector2(w - 470, 84));
        AutoSize(panel.descText, 20, 28);
        Chips(card, key, new Vector2(0, 1), new Vector2(0, 1), new Vector2(420, -198), 100, TextAnchor.MiddleLeft);
        PriceButton(card, panel, key, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 14), new Vector2(290, 100), 46);
        if (featured)
            BestBadge(card, new Vector2(1, 1), new Vector2(-34, -24));
        HeroPassStatus(panel, card, new Vector2(0, 1), new Vector2(118, -30));
        return panel;
    }

    static UnitShopPanel AwningUnit(RectTransform cell, UnitShopPanel.UnitKind kind)
    {
        UnitShopPanel p = cell.gameObject.AddComponent<UnitShopPanel>();
        p.kind = kind;
        RectTransform frame = Part(cell, "ShopFrame_01", "ShopFrame_01").Stretch();
        if (frame.Find("Frame2_DarkDivided") != null)
            Object.DestroyImmediate(frame.Find("Frame2_DarkDivided").gameObject);
        NoRaycast(frame.gameObject);
        p.titleText = Name(cell, 38);
        p.titleText.rectTransform.Top(0, -20, cell.sizeDelta.x - 40, 58);
        p.iconImage = Portrait(cell, new Vector2(0.5f, 1), new Vector2(0, -88 - 120), 250);
        UnitPrice(p, cell, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(cell.sizeDelta.x - 60, 88));
        return p;
    }

    // ================= 2. 쇼케이스 =================
    static void BuildShowcase(Ctx ctx, RectTransform root)
    {
        Skeleton(ctx, root, Hex("1E1D22"), 420);
        RectTransform top = Node(ctx.safe, "Top").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W, 420));
        RectTransform ribbon = Part(top, "Title_01_Deco_Yellow", "TitleRibbon").Top(0, -24, 700, 136);
        TMP_Text rt = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (rt != null)
        {
            rt.text = "상점";
            rt.fontSize = 60;
            rt.Key("Lobby_Shop");
        }
        IconTabs(ctx, top, -180);

        // 패키지: 기본 게임 팩 크게 + 나머지 가로 줄
        FeaturedCard(ctx.contents[0], "PremiumGamePack", 1120, 740);
        foreach (string key in PACKAGES.Skip(1))
            RowCard(ctx.contents[0], key, 1120, 230);
        RowCard(ctx.contents[1], "HeroFullEdition", 1120, 230);
        UnitSection(ctx.contents[1], UnitShopPanel.UnitKind.Hero, 2, new Vector2(550, 250), 20, ShowcaseUnit);
        UnitSection(ctx.contents[2], UnitShopPanel.UnitKind.Minion, 2, new Vector2(550, 250), 20, ShowcaseUnit);
    }

    // ================= 합친 틀 (2026-12-10 사용자 선택) =================
    // 1번 차양 지붕·제목 + 2번 아이콘 탭 / 패키지 = 2번 기본 게임 팩 강조 카드 + 1번 가로 배너 / 용사 = 용사 패스 배너 + 칸(후보마다 다름)
    static void BuildMain(Ctx ctx, RectTransform root, System.Func<RectTransform, UnitShopPanel.UnitKind, UnitShopPanel> unit, int cols, Vector2 cell, float spacing)
    {
        Skeleton(ctx, root, Hex("222222"), 450);
        RectTransform top = Node(ctx.safe, "Top").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W, 450));
        Roof(top);
        TMP_Text title = Label(top, "Text_Title", "상점", 64, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -96, 600, 90);
        title.Key("Lobby_Shop");
        IconTabs(ctx, top, -232);

        FeaturedCard(ctx.contents[0], "PremiumGamePack", 1120, 740);
        foreach (string key in PACKAGES.Skip(1))
            BannerCard(ctx.contents[0], key, 1120, 370, false);
        BannerCard(ctx.contents[1], "HeroFullEdition", 1120, 370, false);
        UnitSection(ctx.contents[1], UnitShopPanel.UnitKind.Hero, cols, cell, spacing, unit);
        UnitSection(ctx.contents[2], UnitShopPanel.UnitKind.Minion, cols, cell, spacing, unit);
    }

    static void Roof(RectTransform top)
    {
        Image roof = Img(top, "Roof", "Roof_Tile_01");
        roof.type = Image.Type.Tiled;
        roof.rectTransform.anchorMin = new Vector2(0, 1);
        roof.rectTransform.anchorMax = Vector2.one;
        roof.rectTransform.pivot = new Vector2(0.5f, 1);
        roof.rectTransform.offsetMin = new Vector2(-200, -220);
        roof.rectTransform.offsetMax = new Vector2(200, 0);
        var sh = roof.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.5f);
        sh.effectDistance = new Vector2(0, -10);
    }

    // 2번 아이콘 탭 (Tab_01: 그림 + 아래 글씨, 선택 = Focus)
    static void IconTabs(Ctx ctx, RectTransform top, float y)
    {
        RectTransform tabs = Node(top, "CategoryButtons").Top(0, y, 1140, 200);
        Sprite[] icons = { ShopSp("Chest_02_Gold"), HeroSp("Knight"), MinionThum("Flame") };
        for (int i = 0; i < 3; i++)
        {
            RectTransform h = Node(tabs, TAB_KEYS[i].Replace("Shop_Tab_", "") + "CategoryButton").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190 + i * 380, 0), new Vector2(360, 200));
            RectTransform tab = Part(h, "Tab_01", "Tab_01").Stretch();
            foreach (string n in new[] { "Alert_Dot_01_Red", "Alert_Ad_01", "Focus/Text (TMP)" })
                if (tab.Find(n) != null)
                    Object.DestroyImmediate(tab.Find(n).gameObject);
            foreach (string n in new[] { "Normal/Icon", "Focus/Icon_Focus" })
            {
                Image ic = tab.Find(n)?.GetComponent<Image>();
                if (ic == null)
                    continue;
                ic.sprite = icons[i];
                ic.preserveAspect = true;
                ((RectTransform)ic.transform).anchoredPosition = new Vector2(0, 18);
                ((RectTransform)ic.transform).sizeDelta = new Vector2(120, 120);
            }
            NoRaycast(tab.gameObject);
            TMP_Text t = Label(h, "Text", TAB_KR[i], 40, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(330, 56));
            t.Key(TAB_KEYS[i]);
            TabButton(ctx, i, h, tab.Find("Focus")?.gameObject);
        }
    }

    // 강조 카드: 위 큰 그림 + 반짝 · 이름 · 설명 · 구성품 · 큰 가격
    static PackageProductPanel FeaturedCard(Transform parent, string key, float w, float h)
    {
        RectTransform card = Sized(Node(parent, key), w, h);
        PackageProductPanel panel = AddPanel(card.gameObject, key);
        RectTransform frame = Part(card, "ShopFrame_02", "ShopFrame_02").Stretch();
        if (frame.Find("Frame1_Dark") != null)
            Object.DestroyImmediate(frame.Find("Frame1_Dark").gameObject);
        Transform keep = frame.Find("Frame2_Plum");
        keep.gameObject.SetActive(true);
        NoRaycast(frame.gameObject);
        Transform mask = keep.Find("Bg(Mask)");
        Picture(mask, key, new Vector2(0, h / 2 - 200), 330, true);

        TMP_Text title = Label(card, "Text_Title", ProductKr(key), 62, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -372, w - 80, 80);
        title.Key($"Product.{key}");
        panel.descText = Label(card, "Text_Desc", "설명", 30, DESC, TextAlignmentOptions.Top);
        panel.descText.rectTransform.Top(0, -452, w - 120, 50);
        AutoSize(panel.descText, 20, 30);
        Chips(card, key, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -510), 104, TextAnchor.MiddleCenter);
        PriceButton(card, panel, key, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(420, 104), 52);
        BestBadge(card, new Vector2(1, 1), new Vector2(-40, -30));
        HeroPassStatus(panel, card, new Vector2(0, 1), new Vector2(118, -30));
        return panel;
    }

    // 가로 줄: 왼쪽 그림 · 이름·설명 · 오른쪽 가격
    static PackageProductPanel RowCard(Transform parent, string key, float w, float h)
    {
        RectTransform card = Sized(Node(parent, key), w, h);
        PackageProductPanel panel = AddPanel(card.gameObject, key);
        RectTransform frame = Part(card, "ListFrame_01", "ListFrame_01").Stretch();
        foreach (string n in new[] { "Focus", "Disable" })
            if (frame.Find(n) != null)
                Object.DestroyImmediate(frame.Find(n).gameObject);
        NoRaycast(frame.gameObject);
        RectTransform pic = Node(card, "Picture").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120, 0), new Vector2(200, 200));
        pic.gameObject.AddComponent<RectMask2D>();
        Picture(pic, key, Vector2.zero, 170, false);
        TMP_Text title = Label(card, "Text_Title", ProductKr(key), 46, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -26), new Vector2(w - 560, 62));
        title.enableAutoSizing = true;
        title.fontSizeMin = 30;
        title.fontSizeMax = 46;
        title.Key($"Product.{key}");
        panel.descText = Label(card, "Text_Desc", "설명", 26, DESC, TextAlignmentOptions.TopLeft);
        panel.descText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -94), new Vector2(w - 560, 110));
        AutoSize(panel.descText, 18, 26);
        PriceButton(card, panel, key, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, 0), new Vector2(270, 100), 44);
        HeroPassStatus(panel, card, new Vector2(1, 1), new Vector2(-165, -30));
        return panel;
    }

    static UnitShopPanel ShowcaseUnit(RectTransform cell, UnitShopPanel.UnitKind kind)
    {
        UnitShopPanel p = cell.gameObject.AddComponent<UnitShopPanel>();
        p.kind = kind;
        RectTransform frame = Part(cell, "ListFrame_01", "ListFrame_01").Stretch();
        foreach (string n in new[] { "Focus", "Disable" })
            if (frame.Find(n) != null)
                Object.DestroyImmediate(frame.Find(n).gameObject);
        NoRaycast(frame.gameObject);
        p.iconImage = Portrait(cell, new Vector2(0, 0.5f), new Vector2(120, 0), 200);
        p.titleText = Name(cell, 42);
        p.titleText.alignment = TextAlignmentOptions.Left;
        p.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(236, -34), new Vector2(cell.sizeDelta.x - 260, 62));
        UnitPrice(p, cell, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-22, 24), new Vector2(270, 90));
        return p;
    }

    // 색 카드: 정보 창 카드(CardFrame_02)처럼 그림 대표색으로 카드 바탕·테두리·빛을 칠함(ThumColorBackdrop) · 아래 이름 · 가격
    static UnitShopPanel ColorCardUnit(RectTransform cell, UnitShopPanel.UnitKind kind)
    {
        UnitShopPanel p = cell.gameObject.AddComponent<UnitShopPanel>();
        p.kind = kind;
        float w = cell.sizeDelta.x, h = cell.sizeDelta.y;
        RectTransform card = Part(cell, "CardFrame_02_Gray", "Card").Stretch();
        Transform old = card.Find("Bg(Mask)/Image");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(card.gameObject);
        Transform mask = card.Find("Bg(Mask)");
        Image glow = Img(mask, "Glow", "FxCoreGlow", new Color(1f, 0.72f, 0.43f, 0.6f));
        glow.rectTransform.Center(0, h * 0.16f, w * 1.2f, w * 1.2f);
        Image shadow = Img(mask, "Shadow", "FxCoreGlow", new Color(0, 0, 0, 0.5f));
        shadow.rectTransform.Center(0, h * 0.16f - w * 0.36f, w * 0.55f, h * 0.06f);
        Image icon = Img(mask, "Icon", null);
        icon.preserveAspect = true;
        icon.rectTransform.Center(0, h * 0.16f, w * 0.74f, w * 0.74f);
        Image dark = Img(mask, "BottomShade", null, new Color(0, 0, 0, 0.35f)); // 이름·가격 자리 어둡게
        dark.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(w, 170));
        var backdrop = card.gameObject.AddComponent<ThumColorBackdrop>();
        backdrop.thumImage = icon;
        backdrop.backImage = mask.GetComponent<Image>();
        backdrop.glowImage = glow;
        backdrop.borderImages = card.GetComponentsInChildren<Image>(true).Where(i => i.name == "InnerBorder").ToArray();
        backdrop.highlightImages = card.GetComponentsInChildren<Image>(true).Where(i => i.name == "HightLight" || i.name == "BorderHightLight").ToArray();
        p.iconImage = icon;
        p.titleText = Name(cell, 38);
        p.titleText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 108), new Vector2(w - 30, 54));
        UnitPrice(p, cell, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(w - 50, 86));
        return p;
    }

    // ================= 3. 갤러리 =================
    static void BuildGallery(Ctx ctx, RectTransform root)
    {
        Skeleton(ctx, root, Hex("1B1A1A"), 330);
        RectTransform top = Node(ctx.safe, "Top").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W, 330));
        Img(top, "Band", null, Hex("2A2827")).rectTransform.Stretch(-300, 0, -300, -300);
        RectTransform ribbon = Part(top, "Title_Tapered_02_Plum", "TitleRibbon").Top(0, -30, 640, 110);
        TMP_Text rt = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (rt != null)
        {
            rt.text = "상점";
            rt.fontSize = 58;
            rt.enableAutoSizing = false;
            rt.Key("Lobby_Shop");
        }
        RectTransform tabs = Node(top, "CategoryButtons").Top(0, -170, 1140, 120);
        for (int i = 0; i < 3; i++)
        {
            RectTransform h = Node(tabs, TAB_KEYS[i].Replace("Shop_Tab_", "") + "CategoryButton").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190 + i * 380, 0), new Vector2(376, 120));
            RectTransform tab = Part(h, "Tab_02", "Tab_02").Stretch();
            foreach (string n in new[] { "Normal_02", "Icon", "Text (TMP)" })
                if (tab.Find(n) != null)
                    Object.DestroyImmediate(tab.Find(n).gameObject);
            NoRaycast(tab.gameObject);
            TMP_Text t = Label(h, "Text", TAB_KR[i], 50, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(10, 10, 10, 6);
            t.Key(TAB_KEYS[i]);
            TabButton(ctx, i, h, tab.Find("Focus")?.gameObject);
        }

        // 패키지: 기본 게임 팩 배너 + 나머지 3개 세로 카드
        BannerCard(ctx.contents[0], "PremiumGamePack", 1140, 380, true);
        RectTransform row = Sized(Node(ctx.contents[0], "Packages_Row"), 1140, 600);
        var g = row.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(366, 600);
        g.spacing = new Vector2(21, 21);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        g.childAlignment = TextAnchor.UpperCenter;
        foreach (string key in PACKAGES.Skip(1))
            TallCard(row, key, 366, 600);
        TallCard(Sized(Node(ctx.contents[1], "HeroPass_Row"), 1140, 600), "HeroFullEdition", 366, 600);
        UnitSection(ctx.contents[1], UnitShopPanel.UnitKind.Hero, 4, new Vector2(270, 360), 20, GalleryUnit);
        UnitSection(ctx.contents[2], UnitShopPanel.UnitKind.Minion, 4, new Vector2(270, 360), 20, GalleryUnit);
    }

    // 세로 카드: 위 그림 · 이름 · 설명 · 구성품 · 아래 가격
    static PackageProductPanel TallCard(Transform parent, string key, float w, float h)
    {
        RectTransform card = Node(parent, key);
        card.sizeDelta = new Vector2(w, h);
        if (parent.GetComponent<GridLayoutGroup>() == null)
            card.Top(-(1140 - w) / 2, 0, w, h); // 용사 탭: 왼쪽 첫 칸 자리
        PackageProductPanel panel = AddPanel(card.gameObject, key);
        RectTransform frame = Part(card, "ShopFrame_01", "ShopFrame_01").Stretch();
        if (frame.Find("Frame2_DarkDivided") != null)
            Object.DestroyImmediate(frame.Find("Frame2_DarkDivided").gameObject);
        NoRaycast(frame.gameObject);
        Transform mask = frame.Find("Frame1_Dark/Bg(Mask)");
        Picture(mask, key, new Vector2(0, h / 2 - 150), 200, false);
        TMP_Text title = Label(card, "Text_Title", ProductKr(key), 42, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -280, w - 30, 60);
        title.enableAutoSizing = true;
        title.fontSizeMin = 28;
        title.fontSizeMax = 42;
        title.Key($"Product.{key}");
        panel.descText = Label(card, "Text_Desc", "설명", 24, DESC, TextAlignmentOptions.Top);
        panel.descText.rectTransform.Top(0, -342, w - 40, 104);
        AutoSize(panel.descText, 16, 24);
        PriceButton(card, panel, key, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(w - 50, 92), 42);
        HeroPassStatus(panel, card, new Vector2(0.5f, 1), new Vector2(0, -30));
        return panel;
    }

    static UnitShopPanel GalleryUnit(RectTransform cell, UnitShopPanel.UnitKind kind)
    {
        UnitShopPanel p = cell.gameObject.AddComponent<UnitShopPanel>();
        p.kind = kind;
        RectTransform frame = Part(cell, "ShopFrame_01", "ShopFrame_01").Stretch();
        if (frame.Find("Frame2_DarkDivided") != null)
            Object.DestroyImmediate(frame.Find("Frame2_DarkDivided").gameObject);
        NoRaycast(frame.gameObject);
        p.iconImage = Portrait(cell, new Vector2(0.5f, 1), new Vector2(0, -18 - 100), 200);
        p.titleText = Name(cell, 32);
        p.titleText.rectTransform.Top(0, -212, cell.sizeDelta.x - 24, 48);
        UnitPrice(p, cell, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(cell.sizeDelta.x - 36, 80));
        return p;
    }

    // ================= 공용: 패키지 =================
    static PackageProductPanel AddPanel(GameObject go, string key) => key switch
    {
        "PremiumGamePack" => go.AddComponent<BaseGamePackPanel>(),
        "HeroFullEdition" => go.AddComponent<HeroPassPanel>(),
        "NoForcedAds" => go.AddComponent<RemoveAdPackagePanel>(),
        "GameSpeedUp" => go.AddComponent<GameSpeedUpPackagePanel>(),
        _ => go.AddComponent<PackageProductPanel>(),
    };

    static string ProductKr(string key) => key switch
    {
        "PremiumGamePack" => "프리미엄 게임 팩",
        "HeroFullEdition" => "용사 패스",
        "NoForcedAds" => "강제 광고 제거",
        "GameSpeedUp" => "게임 배속",
        _ => key,
    };

    // 상품 그림 + 뒤 빛 (+ 강조면 반짝)
    static void Picture(Transform parent, string key, Vector2 pos, float size, bool sparkle)
    {
        Color glowColor = key switch
        {
            "PremiumGamePack" => new Color(1f, 0.8f, 0.35f, 0.55f),
            "HeroFullEdition" => new Color(0.55f, 0.75f, 1f, 0.5f),
            "NoForcedAds" => new Color(1f, 0.45f, 0.45f, 0.45f),
            _ => new Color(1f, 0.85f, 0.3f, 0.45f),
        };
        Image glow = Img(parent, "Glow", "FxCoreGlow", glowColor);
        glow.rectTransform.Center(pos.x, pos.y, size * 1.7f, size * 1.7f);
        Sprite sp = key switch
        {
            "PremiumGamePack" => ShopSp("Chest_02_Gold"),
            "HeroFullEdition" => HeroSp("Knight"),
            "NoForcedAds" => Sp("Image_AdRemove_02"),
            _ => Sp("UI_Common_Speed_01_Yellow"),
        };
        Image img = Img(parent, "Image", null);
        img.sprite = sp;
        img.preserveAspect = true;
        img.rectTransform.Center(pos.x, pos.y, size, size);
        if (!sparkle)
            return;
        (string s, Vector2 o, float z)[] sparks = { ("SampleEffect_Sparkle_1", new Vector2(-0.55f, 0.35f), 0.3f), ("SampleEffect_Sparkle_2", new Vector2(0.5f, 0.45f), 0.22f), ("SampleEffect_Sparkle_3", new Vector2(0.55f, -0.3f), 0.32f) };
        foreach (var (s, o, z) in sparks)
            Img(parent, s, s).rectTransform.Center(pos.x + o.x * size, pos.y + o.y * size, size * z, size * z);
    }

    // 구성품 칸 (상품마다 실제 내용)
    static void Chips(Transform parent, string key, Vector2 anchor, Vector2 pivot, Vector2 pos, float size, TextAnchor align)
    {
        (Sprite icon, string labelKey, string kr)[] items = key switch
        {
            "PremiumGamePack" => new[] { (Sp("UI_Common_AD_Remove_01_Gray"), "Shop_NoAd", "광고 제거"), (Sp("UI_Common_Speed_01_Yellow"), null, "x5"), (Sp("Economy_Crown_02_Gold"), "Shop_Permanent", "영구") },
            "HeroFullEdition" => new[] { (HeroSp("Knight"), (string)null, ""), (HeroSp("Ranger"), null, ""), (HeroSp("FireMage"), null, "") },
            "NoForcedAds" => new[] { (Sp("UI_Common_AD_Remove_01_Gray"), "Shop_NoAd", "광고 제거") },
            _ => new[] { (Sp("UI_Common_Speed_01_Yellow"), (string)null, "x3"), (Sp("UI_Common_Speed_01_Yellow"), null, "x5") },
        };
        RectTransform row = Node(parent, "Group_Items").Place(anchor, pivot, pos, new Vector2(items.Length * (size + 14), size));
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 14;
        h.childAlignment = align;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        foreach (var (icon, labelKey, kr) in items)
        {
            RectTransform chip = Node(row, "Item");
            chip.sizeDelta = new Vector2(size, size);
            Part(chip, "BasicFrame_SquareSharpEdge_01_l_BorderGradient", "Frame").Stretch();
            Image ic = Img(chip, "Icon", null);
            ic.sprite = icon;
            ic.preserveAspect = true;
            bool hasLabel = !string.IsNullOrEmpty(kr);
            ic.rectTransform.Center(0, hasLabel ? size * 0.08f : 0, size * (hasLabel ? 0.62f : 0.82f), size * (hasLabel ? 0.62f : 0.82f));
            if (hasLabel)
            {
                TMP_Text t = Label(chip, "Text", kr, 24, Color.white, TextAlignmentOptions.Center, true);
                t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(size + 10, 34));
                AutoSize(t, 14, 24);
                if (labelKey != null)
                    t.Key(labelKey);
            }
            NoRaycast(chip.gameObject);
        }
    }

    // 가격 버튼: ProductPurchaseButton(key) + Button, 가격 글씨 = 인앱 가격, 구매 완료 → 패널 Purchased
    static void PriceButton(RectTransform card, PackageProductPanel panel, string key, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float fontSize)
    {
        RectTransform b = Node(card, "Button_Price").Place(anchor, pivot, pos, size);
        RectTransform look = Part(b, "Button_02_Green", "Button_02_Green").Stretch();
        TMP_Text t = look.GetComponentInChildren<TMP_Text>(true);
        t.text = "$0.00";
        t.enableAutoSizing = false;
        t.fontSize = fontSize;
        t.fontSharedMaterial = OutlineMat;
        NoRaycast(look.gameObject);
        Image hit = Hit(b.gameObject);
        var button = b.gameObject.AddComponent<Button>();
        Image bg = look.Find("Bg")?.GetComponent<Image>();
        button.targetGraphic = bg != null ? bg : hit;
        PressColors(button);
        var ppb = b.gameObject.AddComponent<ProductPurchaseButton>();
        ppb.key = key;
        ppb.inAppPurchasePriceText = t;
        UnityEventTools.AddPersistentListener(ppb.onPurchased, panel.Purchased);
    }

    static void PressColors(Button b)
    {
        ColorBlock cb = b.colors;
        cb.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        cb.disabledColor = new Color(0.45f, 0.45f, 0.45f);
        cb.fadeDuration = 0.06f;
        b.colors = cb;
    }

    // 용사 패스 칸만: 보유 중 표 (subscribedObject + statusText, 꺼 둠)
    static void HeroPassStatus(PackageProductPanel panel, RectTransform card, Vector2 anchor, Vector2 pos)
    {
        if (panel is not HeroPassPanel hp)
            return;
        RectTransform label = Part(card, "Label_Tapered_01_Green", "Subscribed").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(210, 56));
        NoRaycast(label.gameObject);
        TMP_Text t = label.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = "보유 중";
            t.fontSize = 32;
            hp.statusText = t; // 글씨는 코드가 번역해서 넣음
        }
        hp.subscribedObject = label.gameObject;
        label.gameObject.SetActive(false);
    }

    static void BestBadge(RectTransform card, Vector2 anchor, Vector2 pos)
    {
        RectTransform b = Part(card, "Badge_Crimped_01_Yellow", "Badge").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(140, 141));
        b.localEulerAngles = new Vector3(0, 0, -12);
        Transform t2 = b.Find("Text_2");
        if (t2 != null)
            Object.DestroyImmediate(t2.gameObject);
        TMP_Text t1 = b.Find("Text_1")?.GetComponent<TMP_Text>();
        if (t1 != null)
        {
            t1.text = "추천";
            t1.fontSize = 40;
            t1.enableAutoSizing = false;
            t1.rectTransform.anchoredPosition = Vector2.zero;
            t1.Key("Shop_Best");
        }
        NoRaycast(b.gameObject);
    }

    // ================= 공용: 용사·미니언 칸 =================
    // 섹션 제목 + UnitShopSection(칸 템플릿 1개 + Grid). 열 때 데이터 수만큼 복사 (UnitShopSection.Fill)
    static void UnitSection(RectTransform contents, UnitShopPanel.UnitKind kind, int cols, Vector2 cell, float spacing,
        System.Func<RectTransform, UnitShopPanel.UnitKind, UnitShopPanel> makeCell)
    {
        bool hero = kind == UnitShopPanel.UnitKind.Hero;
        RectTransform header = Sized(Node(contents, hero ? "Title_Hero" : "Title_Minion"), 1140, 70);
        SectionHeader(header, -7, 1140, hero ? "Shop_Hero" : "Shop_Minion", hero ? "용사" : "미니언", Hex("413939"));

        float gridW = cols * cell.x + (cols - 1) * spacing;
        RectTransform section = Sized(Node(contents, hero ? "HeroShop_SlotContainer" : "MinionShop_SlotContainer"), gridW, cell.y);
        var sec = section.gameObject.AddComponent<UnitShopSection>();
        sec.kind = kind;
        section.gameObject.AddComponent<ProductContainer>();
        RectTransform row = Node(section, "Contents");
        row.anchorMin = new Vector2(0, 1);
        row.anchorMax = new Vector2(1, 1);
        row.pivot = new Vector2(0.5f, 1);
        row.sizeDelta = new Vector2(0, cell.y);
        var g = row.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = new Vector2(spacing, spacing);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
        g.childAlignment = TextAnchor.UpperLeft;
        sec.rowContainer = row;
        RectTransform tmpl = Node(row, hero ? "Hero_Template" : "Minion_Template");
        tmpl.sizeDelta = cell;
        sec.template = makeCell(tmpl, kind);
    }

    static TMP_Text Name(Transform parent, float size)
    {
        TMP_Text t = Label(parent, "Text_Title", "이름", size, Color.white, TextAlignmentOptions.Center, true);
        AutoSize(t, 22, size);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static void AutoSize(TMP_Text t, float min, float max)
    {
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
    }

    // 그림 + 뒤 빛(그림 색 자동, ThumColorBackdrop) + 발밑 그림자. 반환 = 그림(UnitShopPanel.iconImage)
    static Image Portrait(RectTransform cell, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform holder = Node(cell, "Portrait").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        Image glow = Img(holder, "Glow", "FxCoreGlow", new Color(1f, 0.72f, 0.43f, 0.6f));
        glow.rectTransform.Center(0, size * 0.04f, size * 1.25f, size * 1.25f);
        Image shadow = Img(holder, "Shadow", "FxCoreGlow", new Color(0, 0, 0, 0.5f));
        shadow.rectTransform.Center(0, -size * 0.4f, size * 0.6f, size * 0.12f);
        Image icon = Img(holder, "Icon", null);
        icon.preserveAspect = true;
        icon.rectTransform.Center(0, 0, size * 0.86f, size * 0.86f);
        var backdrop = holder.gameObject.AddComponent<ThumColorBackdrop>();
        backdrop.thumImage = icon;
        backdrop.glowImage = glow;
        backdrop.borderImages = new Image[0];
        backdrop.highlightImages = new Image[0];
        return icon;
    }

    // 용사·미니언 가격 버튼: Button + CurrencyDisplayPanel(아이콘 + 값). 클릭은 UnitShopPanel이 코드로 연결
    static void UnitPrice(UnitShopPanel p, RectTransform cell, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform b = Node(cell, "Button_Price").Place(anchor, pivot, pos, size);
        RectTransform look = Part(b, "Button_02_Green", "Button_02_Green").Stretch();
        TMP_Text old = look.GetComponentInChildren<TMP_Text>(true);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(look.gameObject);
        Image hit = Hit(b.gameObject);
        var button = b.gameObject.AddComponent<Button>();
        Image bg = look.Find("Bg")?.GetComponent<Image>();
        button.targetGraphic = bg != null ? bg : hit;
        PressColors(button);
        var cdp = b.gameObject.AddComponent<CurrencyDisplayPanel>();
        RectTransform inner = Node(b, "Value").Stretch(14, 8, 14, 10);
        var h = inner.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        cdp.currencyImage = Img(inner, "CurrencyIcon", null);
        cdp.currencyImage.preserveAspect = true;
        cdp.currencyImage.rectTransform.sizeDelta = new Vector2(size.y * 0.55f, size.y * 0.55f);
        cdp.valueText = Label(inner, "Text", "0", 40, Color.white, TextAlignmentOptions.Center, true);
        cdp.valueText.rectTransform.sizeDelta = new Vector2(size.x - size.y * 0.55f - 40, size.y - 18);
        AutoSize(cdp.valueText, 22, 40);
        cdp.valueText.textWrappingMode = TextWrappingModes.NoWrap;
        p.buyButton = button;
        p.priceDisplay = cdp;
    }

    // ================= 그림 찾기 =================
    static Sprite ShopSp(string name) =>
        AssetDatabase.FindAssets($"{name} t:Sprite", new[] { "Assets/2.Sprites/Shop" }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == name)
            .Select(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>().FirstOrDefault()).FirstOrDefault() ?? Sp(name);

    static Sprite HeroSp(string key) =>
        AssetDatabase.LoadAllAssetsAtPath($"Assets/2.Sprites/Hero/{key}.png").OfType<Sprite>().FirstOrDefault();

    static Sprite MinionThum(string key) => AllMinions().FirstOrDefault(m => m.key == key)?.thum;

    static List<MinionData> AllMinions() => AssetDatabase.FindAssets("t:MinionData")
        .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
        .Where(m => m != null && m.thum != null).ToList();

    // ================= 미리보기 예시 (실행 중 매니저 없이) =================
    public static void FillSample(GameObject go)
    {
        Dictionary<string, string> kr = ReadTranslateKr();
        Dictionary<string, string> price = ReadProductPrices();
        var tc = go.GetComponentInChildren<TapContainer>(true);
        var so = new SerializedObject(tc);
        SerializedProperty panels = so.FindProperty("tapPanels");
        SerializedProperty buttons = so.FindProperty("tapButtons");
        for (int i = 0; i < panels.arraySize; i++)
        {
            ((TapPanel)panels.GetArrayElementAtIndex(i).objectReferenceValue).gameObject.SetActive(i == PreviewTab);
            var tb = (TapButton)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
            if (tb.focusObject != null)
                tb.focusObject.SetActive(i == PreviewTab);
        }
        foreach (ProductPurchaseButton b in go.GetComponentsInChildren<ProductPurchaseButton>(true))
            if (b.inAppPurchasePriceText != null)
                b.inAppPurchasePriceText.text = price.TryGetValue(b.key, out string p) ? $"${p}" : "$0.99";
        foreach (PackageProductPanel pp in go.GetComponentsInChildren<PackageProductPanel>(true))
        {
            ProductPurchaseButton b = pp.GetComponentInChildren<ProductPurchaseButton>(true);
            if (pp.descText != null && b != null && kr.TryGetValue($"Product.{b.key}.Desc", out string d))
                pp.descText.text = d.Replace("\\n", "\n");
        }
        foreach (UnitShopSection sec in go.GetComponentsInChildren<UnitShopSection>(true))
        {
            bool hero = sec.kind == UnitShopPanel.UnitKind.Hero;
            var items = new List<(string name, Sprite sp)>();
            if (hero)
                foreach (string k in new[] { "Knight", "Ranger", "FireMage", "Swordmaster", "Gunslinger", "Necromancer", "OrcGuardian", "DragonSlayer" })
                    items.Add((kr.TryGetValue($"Ability.Hero{k}", out string n) ? n : k, HeroSp(k)));
            else
                foreach (MinionData m in AllMinions().Take(9))
                    items.Add((m.Title, m.thum));
            Transform row = sec.rowContainer;
            for (int i = 1; i < items.Count; i++)
                Object.Instantiate(sec.template, row);
            UnitShopPanel[] cells = row.GetComponentsInChildren<UnitShopPanel>(true);
            for (int i = 0; i < cells.Length && i < items.Count; i++)
            {
                UnitShopPanel c = cells[i];
                c.titleText.text = items[i].name;
                c.iconImage.sprite = items[i].sp;
                bool owned = i < 2, locked = i >= 5;
                c.iconImage.color = locked ? new Color(0.25f, 0.25f, 0.3f, 1f) : Color.white;
                c.priceDisplay.currencyImage.gameObject.SetActive(!owned && !locked);
                c.priceDisplay.currencyImage.sprite = Sp(hero ? "Economy_Crown_02_Gold" : "UI_Common_AD_01_Yellow");
                c.priceDisplay.valueText.text = owned ? "보유" : locked ? $"Lv.{i * 2}" : hero ? "용사 패스" : "광고";
                c.buyButton.interactable = !owned && !locked;
            }
            // 줄 수만큼 높이 (UnitShopSection.FitHeight와 같은 계산)
            var g = row.GetComponent<GridLayoutGroup>();
            int rows = Mathf.CeilToInt(items.Count / (float)g.constraintCount);
            float h = rows * g.cellSize.y + (rows - 1) * g.spacing.y;
            ((RectTransform)row).sizeDelta = new Vector2(((RectTransform)row).sizeDelta.x, h);
            var srt = (RectTransform)sec.transform;
            srt.sizeDelta = new Vector2(srt.sizeDelta.x, h);
            LayoutElement le = sec.GetComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = h;
        }
    }

    static Dictionary<string, string> ReadTranslateKr()
    {
        var d = new Dictionary<string, string>();
        foreach (string line in File.ReadAllLines("Assets/Json/Translate.csv"))
        {
            string[] c = line.Split('\t');
            if (c.Length > 1)
                d[c[0]] = c[1];
        }
        return d;
    }

    static Dictionary<string, string> ReadProductPrices()
    {
        var d = new Dictionary<string, string>();
        foreach (string line in File.ReadAllLines("Assets/Json/ProductData.csv").Skip(1))
        {
            string[] c = line.Split('\t');
            if (c.Length > 3)
                d[c[0]] = c[3];
        }
        return d;
    }
}
