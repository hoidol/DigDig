using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Lobby;
using static UiKit;

// (2026-12-24 사용자) 로비 UI가 촌스러움 → 공통 틀(상단 바 + 하단 탭 5개)부터, 방향 = 어두운 판타지(남색 바탕 + 금색 포인트, 모닥불 로비와 어울리게)
//   대상 = Lobby 씬 LobbyCanvas/Panel 의 Top · LobbyStateButtons_Hor (UI Picker parts 교체, 이름·연결 유지)
//   들어가는 것(지금 씬과 같은 이름·컴포넌트 → 밖에서 연결된 참조는 UI Picker가 새 오브젝트로 옮김):
//     Top/MyInfoPanel (MyInfoPanel: nickText·lvText·expSlider·expText) · Top/CurrenyPanels/EnergePanel (CurrencyPanel Energe) · Top/SettingButton
//     LobbyStateButtons_Hor/ShopButton · MinionButton (1) · BattleButton (2) · HeroButton (LobbyStateButton, useStyle 켬) · MultiButton (MultiMenuButton + Locked)
//   하단 탭 선택 표시 = LobbyStateButton 선택 필드(useStyle) → 모양·색은 적용 후 씬에서 직접 수정 가능
//   하단 바 높이 200 유지 (ClearTipTicker가 바로 위 204~260에 놓임)
// 비교·적용 = Tools/UI/UI Picker (로비 탭)
public static class LobbyFrameCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/LobbyFrame";
    const string SCENE_PATH = "LobbyCanvas/Panel";
    static readonly string[] PARTS = { "Top", "LobbyStateButtons_Hor" };

    static readonly (string file, string label)[] FILES =
    {
        ("LobbyFrame_1_Plaque", "1. 명판 + 선택 탭이 솟아오름(글씨는 선택만)"),
        ("LobbyFrame_2_Underline", "2. 떠 있는 정보 + 금색 밑줄 탭"),
        ("LobbyFrame_3_Ember", "3. 상단 띠 + 가운데 배틀 강조(모닥불 주황)"),
        ("LobbyFrame_4_Demo", "4. Layer Lab 데모 스타일 (Lobby_Default: UserInfo_01 · Tab_01)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "로비 공통 틀 (상단 바 · 하단 탭)",
        scenePath = SCENE_PATH,
        parts = PARTS,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        scenes = new[] { "Lobby" },
    };

    // ---------- 색 (어두운 판타지) ----------
    static readonly Color NAVY_DEEP = Hex("0E111C");
    static readonly Color NAVY = Hex("181D2E");
    static readonly Color NAVY_LIGHT = Hex("272F48");
    static readonly Color GOLD = Hex("E8B65A");
    static readonly Color GOLD_SOFT = Hex("B8925A");
    static readonly Color TEXT = Hex("F2EADB");
    static readonly Color TEXT_DIM = Hex("8E94A8");
    static readonly Color ICON_DIM = Hex("A3A8B8");
    static readonly Color EMBER = Hex("FF8A3D");
    static readonly Color EMBER_TEXT = Hex("FFB46E");

    // ---------- 그림 ----------
    const string SP_ROUND = "Assets/2.Sprites/UI/Button_01_White_Bg.Png";
    const string SP_TAB = "Assets/2.Sprites/UI/Button/Tab_01_White_Bg.png";
    const string SP_TAB_BORDER = "Assets/2.Sprites/UI/Button/Tab_01_White_Border.png";
    const string SP_FILL = "Assets/2.Sprites/UI/Slider/Slider_01_White_Fill.png";
    const string SP_GLOW = "Assets/2.Sprites/Effect/FxSoftDisc.png";
    const string SP_CIRCLE = "Assets/2.Sprites/Circle.png";
    const string SP_ENERGY = "Assets/Resources/Icons/Currency/Energy.png";
    const string SP_MENU = "Assets/2.Sprites/UI/Icon_Menu.png";
    const string SP_THUM = "Assets/2.Sprites/Item/preparation/128/League_2_Silver.Png";
    const string SP_LOCK = "Assets/Layer Lab/GUI Pro-MinimalGame/Shared/Icons/UniqueIcon/256/UI_Common_Lock_01_Silver.png";

    // 하단 탭: 이름 · 컴포넌트 · 아이콘 · 번역 key · 예시 글씨 (지금 씬 순서)
    static readonly (string name, System.Type type, string icon, string iconName, string key, string kr)[] TABS =
    {
        ("ShopButton", typeof(ShopButton), "Assets/2.Sprites/Item/preparation/UI_Shop_01_Red.png", null, "Lobby_Shop", "상점"),
        ("MinionButton (1)", typeof(MinionManageButton), "Assets/2.Sprites/Minion/Thum/Flame.png", null, "Lobby_Minion", "미니언"),
        ("BattleButton (2)", typeof(BattleButton), "Assets/2.Sprites/UI/Demo_Icon/Icon_Battle.png", null, "Lobby_Battle", "배틀"),
        ("HeroButton", typeof(KSManagementButton), "Assets/2.Sprites/Slime_Knight.png", "Slime_Knight_0", "Lobby_My", "용사"),
        ("MultiButton", typeof(MultiMenuButton), "Assets/2.Sprites/Item/preparation/Misc_Earth_01.png", null, "Multi_MenuTitle", "멀티 플레이"),
    };
    static readonly LobbyState[] TAB_STATES = { LobbyState.Shop, LobbyState.Minion, LobbyState.Battle, LobbyState.SlimeManagement };

    class Ctx
    {
        public RectTransform root, top, tabs;
    }

    class Tab
    {
        public RectTransform rt;
        public Image bg, icon;
        public TMP_Text label;
        public LobbyStateButton state; // MultiButton = null
        public bool isBattle;
    }

    [MenuItem("Tools/UI/LobbyFrame/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, c => { TopPlaque(c); TabsRaised(c); });
            Save(scene, FILES[1].file, c => { TopFloating(c); TabsUnderline(c); });
            Save(scene, FILES[2].file, c => { TopBand(c); TabsEmber(c); });
            Save(scene, FILES[3].file, c => { TopDemo(c); TabsDemo(c); });
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[LobbyFrame] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker 로비 탭, Lobby 씬)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "LobbyFrame", root =>
        {
            root.Stretch();
            var ctx = new Ctx { root = root };
            ctx.top = Node(root, "Top");
            ctx.top.anchorMin = new Vector2(0, 1);
            ctx.top.anchorMax = new Vector2(1, 1);
            ctx.top.pivot = new Vector2(0.5f, 1);
            ctx.top.anchoredPosition = Vector2.zero;
            ctx.top.sizeDelta = new Vector2(0, 200);
            ctx.tabs = Node(root, "LobbyStateButtons_Hor");
            ctx.tabs.anchorMin = new Vector2(0, 0);
            ctx.tabs.anchorMax = new Vector2(1, 0);
            ctx.tabs.pivot = new Vector2(0.5f, 0);
            ctx.tabs.anchoredPosition = Vector2.zero;
            ctx.tabs.sizeDelta = new Vector2(0, 200);
            build(ctx);
        });
    }

    // ================= 공용 부품 =================
    static Sprite Load(string path, string name = null)
    {
        Sprite s = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(x => name == null || x.name == name);
        if (s == null)
            Debug.LogWarning($"[LobbyFrame] 그림 없음: {path} {name}");
        return s;
    }

    static Image Pic(Transform parent, string name, string path, Color color, float ppu = 1f, string spriteName = null)
    {
        Image img = Img(parent, name, null, color);
        img.sprite = Load(path, spriteName);
        if (img.sprite != null && img.sprite.border != Vector4.zero)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
        }
        else
            img.preserveAspect = true;
        return img;
    }

    static TMP_Text Text(Transform parent, string name, string sample, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        TMP_Text t = Label(parent, name, sample, size, color, align);
        t.fontSharedMaterial = UiKit.Font.material; // 외곽선 없이 깔끔하게
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static RectTransform Left(this RectTransform rt, float x, float y, float w, float h)
        => rt.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, y), new Vector2(w, h));

    static RectTransform Right(this RectTransform rt, float x, float y, float w, float h)
        => rt.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, y), new Vector2(w, h));

    static void Press(GameObject go, Graphic hit)
    {
        Button b = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.targetGraphic = hit;
        hit.raycastTarget = true;
        go.AddComponent<UiPressScale>().target = b;
    }

    // 경험치 바: 바탕 + 채움(Slider) + 글씨
    static void ExpBar(RectTransform parent, MyInfoPanel info, Vector2 pos, float w, float h, Color fill, Color bgColor, bool textInside)
    {
        RectTransform rt = Node(parent, "ExpSlider").Left(pos.x, pos.y, w, h);
        Pic(rt, "Bg", SP_ROUND, bgColor, 2.5f).rectTransform.Stretch();
        RectTransform area = Node(rt, "Fill Area").Stretch(3, 3, 3, 3);
        Image f = Pic(area, "Fill", SP_FILL, fill, 1.5f);
        f.rectTransform.Stretch();
        var slider = rt.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.interactable = false;
        slider.fillRect = f.rectTransform;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 0.62f;
        TMP_Text t = Text(rt, "ExpText", "31/50", textInside ? h * 0.72f : 24, textInside ? TEXT : TEXT_DIM,
            textInside ? TextAlignmentOptions.Center : TextAlignmentOptions.Right);
        if (textInside)
            t.rectTransform.Stretch();
        else
            t.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 4), new Vector2(160, 30));
        info.expSlider = slider;
        info.expText = t;
    }

    static MyInfoPanel InfoPanel(RectTransform top, out RectTransform rt)
    {
        rt = Node(top, "MyInfoPanel");
        return rt.gameObject.AddComponent<MyInfoPanel>();
    }

    static TMP_Text Nick(RectTransform parent, Vector2 pos, float w, float size)
    {
        TMP_Text t = Text(parent, "NickText", "슬라임용사", size, TEXT, TextAlignmentOptions.Left);
        t.rectTransform.Left(pos.x, pos.y, w, size + 10);
        t.enableAutoSizing = true;
        t.fontSizeMin = size * 0.6f;
        t.fontSizeMax = size;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    // 에너지 칩 (CurrenyPanels/EnergePanel)
    static void Energy(RectTransform top, Vector2 pos, Color bg, float w, float h, float iconSize, float textSize)
    {
        RectTransform panels = Node(top, "CurrenyPanels").Right(pos.x, pos.y, w, h);
        RectTransform p = Node(panels, "EnergePanel").Stretch();
        if (bg.a > 0)
            Pic(p, "Bg", SP_ROUND, bg, 1.6f).rectTransform.Stretch();
        Pic(p, "Icon", SP_ENERGY, Color.white).rectTransform.Left(10, 0, iconSize, iconSize);
        TMP_Text t = Text(p, "Text (TMP)", "50/50", textSize, TEXT);
        t.rectTransform.Stretch(iconSize + 4, 0, 14, 0);
        t.gameObject.AddComponent<UiTextPunch>();
        var cp = p.gameObject.AddComponent<CurrencyPanel>();
        cp.currencyType = CurrencyType.Energe;
        cp.currencyText = t;
    }

    static void Menu(RectTransform top, Vector2 pos, float size, Color bg)
    {
        RectTransform b = Node(top, "SettingButton").Right(pos.x, pos.y, size, size);
        Image hit = bg.a > 0 ? Pic(b, "Bg", SP_ROUND, bg, 1.6f) : Img(b, "Bg", null, new Color(0, 0, 0, 0));
        hit.rectTransform.Stretch();
        Pic(b, "Image", SP_MENU, TEXT).rectTransform.Center(0, 0, size * 0.52f, size * 0.52f);
        b.gameObject.AddComponent<SettingButton>();
        Press(b.gameObject, hit);
    }

    // 하단 탭 5개 뼈대 (모양은 후보별 style)
    static Tab[] BuildTabs(Ctx ctx, System.Action<Tab, int> style)
    {
        var layout = ctx.tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        layout.childAlignment = TextAnchor.LowerCenter;
        var tabs = new Tab[TABS.Length];
        for (int i = 0; i < TABS.Length; i++)
        {
            var d = TABS[i];
            RectTransform rt = Node(ctx.tabs, d.name);
            var tab = new Tab { rt = rt, isBattle = d.type == typeof(BattleButton) };
            tab.bg = rt.gameObject.AddComponent<Image>();
            tab.bg.color = new Color(0, 0, 0, 0);
            tab.bg.raycastTarget = true;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            le.minWidth = 0;
            le.preferredWidth = 0;
            tab.icon = Pic(rt, "Image", d.icon, Color.white, 1, d.iconName);
            tab.label = Text(rt, "Text (TMP)", d.kr, 32, TEXT);
            tab.label.Key(d.key);
            var comp = (ButtonUI)rt.gameObject.AddComponent(d.type);
            if (comp is LobbyStateButton lsb)
            {
                lsb.state = TAB_STATES[i];
                lsb.bgImage = tab.bg;
                lsb.useStyle = true;
                lsb.icon = tab.icon.rectTransform;
                lsb.layoutElement = le;
                tab.state = lsb;
            }
            Press(rt.gameObject, tab.bg);
            style(tab, i);
            if (comp is MultiMenuButton mm)
                LockOverlay(tab, mm);
            tabs[i] = tab;
        }
        // 미리보기 = 배틀 선택
        foreach (Tab t in tabs)
            ApplyPreview(t, t.isBattle);
        return tabs;
    }

    static void LockOverlay(Tab tab, MultiMenuButton mm)
    {
        Image dim = Img(tab.rt, "Locked", null, new Color(0.03f, 0.04f, 0.08f, 0.72f));
        dim.rectTransform.Stretch();
        Pic(dim.transform, "LockIcon", SP_LOCK, Color.white).rectTransform.Center(0, 22, 64, 64);
        TMP_Text lv = Text(dim.transform, "LevelText", "Lv.3", 34, GOLD);
        lv.rectTransform.Center(0, -36, 200, 44);
        dim.gameObject.SetActive(false);
        mm.lockedObject = dim.gameObject;
        mm.lockLevelText = lv;
    }

    // 프리팹에 저장되는 처음 모양 (실행하면 UpdateButton이 다시 칠함)
    static void ApplyPreview(Tab t, bool selected)
    {
        LobbyStateButton s = t.state;
        if (s == null)
            return;
        s.bgImage.color = selected ? s.selectedColor : s.normalColor;
        foreach (GameObject go in s.selectedObjects ?? new GameObject[0])
            go.SetActive(selected);
        foreach (GameObject go in s.normalObjects ?? new GameObject[0])
            go.SetActive(!selected);
        foreach (Graphic g in s.textTints ?? new Graphic[0])
            g.color = selected ? s.selectedTextColor : s.normalTextColor;
        foreach (Graphic g in s.iconTints ?? new Graphic[0])
            g.color = selected ? s.selectedIconColor : s.normalIconColor;
        // 아이콘 위치·크기는 그대로 (실행 중 Awake가 지금 자리를 기준으로 기억 → 선택 때만 올림)
        if (selected)
            s.layoutElement.flexibleWidth = s.selectedFlexibleWidth;
    }

    static Image BarBg(Ctx ctx, float topLineAlpha, Color lineColor)
    {
        Image bg = Img(ctx.tabs, "BarBg", null, NAVY_DEEP);
        bg.rectTransform.Stretch();
        bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        if (topLineAlpha > 0)
        {
            Image line = Img(bg.transform, "TopLine", null, new Color(lineColor.r, lineColor.g, lineColor.b, topLineAlpha));
            line.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 3));
            line.rectTransform.anchorMin = new Vector2(0, 1);
            line.rectTransform.anchorMax = new Vector2(1, 1);
        }
        return bg;
    }

    // ================= 상단 1. 명판 =================
    static void TopPlaque(Ctx ctx)
    {
        MyInfoPanel info = InfoPanel(ctx.top, out RectTransform p);
        p.Left(28, 0, 580, 132);
        Pic(p, "Bg", SP_ROUND, new Color(NAVY.r, NAVY.g, NAVY.b, 0.94f), 1.4f).rectTransform.Stretch();
        Image line = Img(p, "GoldLine", null, new Color(GOLD.r, GOLD.g, GOLD.b, 0.75f));
        line.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 8), new Vector2(540, 3));

        RectTransform thumBg = Node(p, "ThumBg").Left(14, 0, 108, 108);
        Pic(thumBg, "Frame", SP_ROUND, NAVY_LIGHT, 2f).rectTransform.Stretch();
        Pic(thumBg, "Thum", SP_THUM, Color.white).rectTransform.Center(0, 6, 82, 82);
        RectTransform badge = Node(thumBg, "LevelBadge").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(96, 36));
        Pic(badge, "Bg", SP_ROUND, GOLD, 3f).rectTransform.Stretch();
        TMP_Text lv = Text(badge, "LevelText", "LV.12", 26, NAVY_DEEP);
        lv.rectTransform.Stretch();
        info.lvText = lv;

        info.nickText = Nick(p, new Vector2(140, 26), 420, 36);
        ExpBar(p, info, new Vector2(140, -26), 420, 30, GOLD, NAVY_DEEP, true);

        Menu(ctx.top, new Vector2(-28, 0), 112, new Color(NAVY.r, NAVY.g, NAVY.b, 0.94f));
        Energy(ctx.top, new Vector2(-160, 0), new Color(NAVY.r, NAVY.g, NAVY.b, 0.94f), 250, 88, 64, 40);
    }

    // ================= 상단 2. 떠 있는 정보 (판 없이) =================
    static void TopFloating(Ctx ctx)
    {
        MyInfoPanel info = InfoPanel(ctx.top, out RectTransform p);
        p.Left(28, 0, 600, 130);
        Hit(p.gameObject).raycastTarget = false;

        RectTransform thumBg = Node(p, "ThumBg").Left(0, 0, 116, 116);
        Pic(thumBg, "Ring", SP_CIRCLE, GOLD).rectTransform.Stretch();
        Pic(thumBg, "Inner", SP_CIRCLE, NAVY).rectTransform.Stretch(5, 5, 5, 5);
        Pic(thumBg, "Thum", SP_THUM, Color.white).rectTransform.Center(0, 2, 80, 80);
        RectTransform badge = Node(thumBg, "LevelBadge").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(92, 34));
        Pic(badge, "Bg", SP_ROUND, NAVY_DEEP, 3f).rectTransform.Stretch();
        TMP_Text lv = Text(badge, "LevelText", "LV.12", 24, GOLD);
        lv.rectTransform.Stretch();
        info.lvText = lv;

        info.nickText = Nick(p, new Vector2(136, 22), 400, 38);
        ExpBar(p, info, new Vector2(136, -28), 340, 14, GOLD, new Color(1, 1, 1, 0.12f), false);

        Menu(ctx.top, new Vector2(-24, 0), 104, new Color(0, 0, 0, 0));
        Energy(ctx.top, new Vector2(-140, 0), new Color(0, 0, 0, 0.5f), 236, 76, 60, 38);
    }

    // ================= 상단 3. 꽉 찬 띠 =================
    static void TopBand(Ctx ctx)
    {
        Image band = Img(ctx.top, "Band", null, new Color(NAVY_DEEP.r, NAVY_DEEP.g, NAVY_DEEP.b, 0.92f));
        band.rectTransform.Stretch(0, 30, 0, 0);
        Image line = Img(band.transform, "BottomLine", null, new Color(GOLD_SOFT.r, GOLD_SOFT.g, GOLD_SOFT.b, 0.6f));
        line.rectTransform.anchorMin = new Vector2(0, 0);
        line.rectTransform.anchorMax = new Vector2(1, 0);
        line.rectTransform.pivot = new Vector2(0.5f, 1);
        line.rectTransform.anchoredPosition = Vector2.zero;
        line.rectTransform.sizeDelta = new Vector2(0, 3);
        Image shade = Img(band.transform, "Shade", null, new Color(0, 0, 0, 0.25f));
        shade.rectTransform.anchorMin = new Vector2(0, 0);
        shade.rectTransform.anchorMax = new Vector2(1, 0);
        shade.rectTransform.pivot = new Vector2(0.5f, 1);
        shade.rectTransform.anchoredPosition = new Vector2(0, -3);
        shade.rectTransform.sizeDelta = new Vector2(0, 10);

        MyInfoPanel info = InfoPanel(ctx.top, out RectTransform p);
        p.Left(24, 15, 600, 130);
        RectTransform thumBg = Node(p, "ThumBg").Left(0, 0, 112, 112);
        Pic(thumBg, "Frame", SP_ROUND, NAVY_LIGHT, 2f).rectTransform.Stretch();
        Pic(thumBg, "Thum", SP_THUM, Color.white).rectTransform.Center(0, 0, 84, 84);
        RectTransform badge = Node(p, "LevelBadge").Left(128, 26, 104, 40);
        Pic(badge, "Bg", SP_ROUND, EMBER, 3f).rectTransform.Stretch();
        TMP_Text lv = Text(badge, "LevelText", "LV.12", 26, NAVY_DEEP);
        lv.rectTransform.Stretch();
        info.lvText = lv;
        info.nickText = Nick(p, new Vector2(244, 26), 330, 34);
        ExpBar(p, info, new Vector2(128, -26), 446, 26, EMBER, new Color(1, 1, 1, 0.1f), true);

        Image div = Img(ctx.top, "Divider", null, new Color(1, 1, 1, 0.12f));
        div.rectTransform.Right(-136, 15, 2, 80);
        Menu(ctx.top, new Vector2(-24, 15), 100, new Color(0, 0, 0, 0));
        Energy(ctx.top, new Vector2(-150, 15), new Color(0, 0, 0, 0), 240, 84, 64, 40);
    }

    // ================= 하단 1. 솟아오르는 탭 (선택만 글씨) =================
    static void TabsRaised(Ctx ctx)
    {
        Image bar = BarBg(ctx, 0.5f, GOLD_SOFT);
        bar.rectTransform.Stretch(0, 0, 0, 24); // 탭 위쪽이 바 위로 솟게
        BuildTabs(ctx, (tab, i) =>
        {
            // 탭 판 = Tab 그림, 선택 = 밝은 남색 + 금 테두리 + 위로 솟은 덮개
            tab.bg.sprite = Load(SP_TAB);
            tab.bg.type = Image.Type.Sliced;
            Image lift = Pic(tab.rt, "Lift", SP_TAB, NAVY_LIGHT);
            lift.rectTransform.Stretch(0, 0, 0, -22);
            lift.transform.SetAsFirstSibling();
            Image border = Pic(tab.rt, "Border", SP_TAB_BORDER, new Color(GOLD.r, GOLD.g, GOLD.b, 0.85f));
            border.rectTransform.Stretch(0, 0, 0, -22);
            border.transform.SetSiblingIndex(1);
            tab.icon.rectTransform.Center(0, 0, 110, 110);
            tab.label.fontSize = 32;
            tab.label.color = GOLD;
            tab.label.rectTransform.Center(0, -70, 230, 40);
            if (tab.state != null)
            {
                LobbyStateButton s = tab.state;
                s.normalColor = NAVY;
                s.selectedColor = NAVY_LIGHT;
                s.selectedObjects = new[] { lift.gameObject, border.gameObject, tab.label.gameObject };
                s.iconTints = new Graphic[] { tab.icon };
                s.normalIconColor = ICON_DIM;
                s.selectedIconColor = Color.white;
                s.iconSelectedScale = 1.15f;
                s.iconSelectedLift = 30;
                s.selectedFlexibleWidth = 1.5f;
            }
            else
            {
                tab.bg.color = NAVY;
                tab.icon.color = ICON_DIM;
                lift.gameObject.SetActive(false);
                border.gameObject.SetActive(false);
                tab.label.gameObject.SetActive(false);
            }
            // 탭 사이 틈
            Image sep = Img(tab.rt, "Sep", null, new Color(0, 0, 0, 0.35f));
            sep.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 120));
            if (i == TABS.Length - 1)
                sep.gameObject.SetActive(false);
        });
        ctx.tabs.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 0, 24, 0);
    }

    // ================= 하단 2. 금색 밑줄(위 표시줄) + 글씨 항상 =================
    static void TabsUnderline(Ctx ctx)
    {
        Image bar = BarBg(ctx, 0.18f, Color.white);
        bar.color = new Color(NAVY_DEEP.r, NAVY_DEEP.g, NAVY_DEEP.b, 0.95f);
        BuildTabs(ctx, (tab, i) =>
        {
            Image glow = Pic(tab.rt, "Glow", SP_GLOW, new Color(GOLD.r, GOLD.g, GOLD.b, 0.22f));
            glow.preserveAspect = false;
            glow.rectTransform.Center(0, 22, 240, 200);
            glow.transform.SetAsFirstSibling();
            Image bar2 = Pic(tab.rt, "Indicator", SP_ROUND, GOLD, 4f);
            bar2.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(120, 8));
            tab.icon.rectTransform.Center(0, 24, 104, 104);
            tab.label.fontSize = 30;
            tab.label.rectTransform.Center(0, -58, 236, 40);
            if (tab.state != null)
            {
                LobbyStateButton s = tab.state;
                s.normalColor = new Color(0, 0, 0, 0);
                s.selectedColor = new Color(GOLD.r, GOLD.g, GOLD.b, 0.06f);
                s.selectedObjects = new[] { glow.gameObject, bar2.gameObject };
                s.textTints = new Graphic[] { tab.label };
                s.normalTextColor = TEXT_DIM;
                s.selectedTextColor = GOLD;
                s.iconTints = new Graphic[] { tab.icon };
                s.normalIconColor = ICON_DIM;
                s.selectedIconColor = Color.white;
                s.iconSelectedScale = 1.12f;
                s.iconSelectedLift = 8;
                s.selectedFlexibleWidth = 1f;
            }
            else
            {
                glow.gameObject.SetActive(false);
                bar2.gameObject.SetActive(false);
                tab.label.color = TEXT_DIM;
                tab.icon.color = ICON_DIM;
            }
        });
    }

    // ================= 하단 3. 가운데 배틀 = 큰 둥근 버튼(모닥불 주황) =================
    static void TabsEmber(Ctx ctx)
    {
        BarBg(ctx, 0.45f, EMBER);
        BuildTabs(ctx, (tab, i) =>
        {
            tab.label.fontSize = 30;
            tab.label.rectTransform.Center(0, -60, 236, 40);
            if (tab.isBattle)
            {
                // 바 위로 솟은 원: 바깥 빛 · 주황 고리 · 어두운 속 · 아이콘
                Image glow = Pic(tab.rt, "Glow", SP_GLOW, new Color(EMBER.r, EMBER.g, EMBER.b, 0.3f));
                glow.preserveAspect = false;
                glow.rectTransform.Center(0, 40, 280, 280);
                glow.transform.SetAsFirstSibling();
                Image ring = Pic(tab.rt, "Ring", SP_CIRCLE, EMBER);
                ring.rectTransform.Center(0, 40, 184, 184);
                ring.transform.SetSiblingIndex(1);
                Image inner = Pic(tab.rt, "Inner", SP_CIRCLE, Hex("2A1B14"));
                inner.rectTransform.Center(0, 40, 166, 166);
                inner.transform.SetSiblingIndex(2);
                tab.icon.rectTransform.Center(0, 42, 112, 112);
                tab.label.rectTransform.Center(0, -78, 236, 40);
                LobbyStateButton s = tab.state;
                s.normalColor = new Color(0, 0, 0, 0);
                s.selectedColor = new Color(0, 0, 0, 0);
                s.selectedObjects = new[] { glow.gameObject };
                s.textTints = new Graphic[] { tab.label };
                s.normalTextColor = TEXT_DIM;
                s.selectedTextColor = EMBER_TEXT;
                s.iconTints = new Graphic[] { ring };
                s.normalIconColor = Hex("7A5A44");
                s.selectedIconColor = EMBER;
                s.iconSelectedScale = 1.1f;
                s.iconSelectedLift = 4;
                return;
            }
            Image dot = Pic(tab.rt, "Dot", SP_CIRCLE, EMBER);
            dot.rectTransform.Center(0, -90, 12, 12);
            tab.icon.rectTransform.Center(0, 20, 100, 100);
            if (tab.state != null)
            {
                LobbyStateButton s = tab.state;
                s.normalColor = new Color(0, 0, 0, 0);
                s.selectedColor = new Color(EMBER.r, EMBER.g, EMBER.b, 0.07f);
                s.selectedObjects = new[] { dot.gameObject };
                s.textTints = new Graphic[] { tab.label };
                s.normalTextColor = TEXT_DIM;
                s.selectedTextColor = EMBER_TEXT;
                s.iconTints = new Graphic[] { tab.icon };
                s.normalIconColor = ICON_DIM;
                s.selectedIconColor = Color.white;
                s.iconSelectedScale = 1.12f;
                s.iconSelectedLift = 8;
            }
            else
            {
                dot.gameObject.SetActive(false);
                tab.label.color = TEXT_DIM;
                tab.icon.color = ICON_DIM;
            }
        });
    }

    // ================= 4. Layer Lab 데모 (2026-12-24 사용자: Prefabs~DemoScenes 스타일로) =================
    //   위 = 데모 UserInfo_01(초상화 · 이름 · 주황 경험치 바 · 레벨 마름모) 0.78배 + 에너지(ResourceBar_Bg) + Button_Menu
    //   아래 = Tab_01 5칸 (평소 Normal · 선택 = Focus: 솟은 밝은 판 + 아이콘 위로 + 글씨). 탭 글씨는 선택 탭만 (데모와 같음)
    static void TopDemo(Ctx ctx)
    {
        MyInfoPanel info = InfoPanel(ctx.top, out RectTransform p);
        const float SCALE = 0.78f;
        p.Left(24, 0, 915 * SCALE, 128 * SCALE);
        RectTransform ui = UiDemoStyle.DemoPart(p, "Layout/UserInfo_01", "UserInfo");
        ui.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(915, 128));
        ui.localScale = Vector3.one * SCALE;
        NoRaycast(ui.gameObject);
        foreach (string n in new[] { "Icon", "Text_GuildName" })
        {
            Transform t = ui.Find(n);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }
        // 초상화 = 레벨 메달 그림
        Transform character = ui.Find("ProfileFrame_01_l_Blue/Bg_MainColor(Mask)/Character");
        if (character != null)
        {
            Image thum = character.gameObject.GetComponent<Image>() ?? character.gameObject.AddComponent<Image>();
            thum.sprite = Load(SP_THUM);
            thum.preserveAspect = true;
            thum.raycastTarget = false;
            ((RectTransform)character).sizeDelta = new Vector2(130, 130);
        }
        // 이름: 가운데 높이로 (길드 줄을 지웠으니)
        var nick = ui.Find("Text_UserName")?.GetComponent<TMP_Text>();
        if (nick != null)
        {
            nick.text = "슬라임용사";
            nick.rectTransform.anchoredPosition += new Vector2(0, -16);
            nick.enableAutoSizing = true;
            nick.fontSizeMin = 24;
            nick.fontSizeMax = nick.fontSize;
            nick.overflowMode = TextOverflowModes.Ellipsis;
            nick.textWrappingMode = TextWrappingModes.NoWrap;
            info.nickText = nick;
        }
        Transform sliderRoot = ui.Find("Slider_Level_01");
        Slider slider = sliderRoot != null ? sliderRoot.GetComponentInChildren<Slider>(true) : null;
        if (slider != null)
        {
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.value = 0.62f;
            info.expSlider = slider;
            info.expText = slider.GetComponentInChildren<TMP_Text>(true);
            if (info.expText != null)
                info.expText.text = "31/50";
        }
        var lv = sliderRoot != null ? sliderRoot.Find("Level/Text (TMP)")?.GetComponent<TMP_Text>() : null;
        if (lv != null)
        {
            lv.text = "LV.12";
            lv.enableAutoSizing = true;
            lv.fontSizeMin = 16;
            lv.fontSizeMax = 34;
            lv.textWrappingMode = TextWrappingModes.NoWrap;
            info.lvText = lv;
        }

        // 메뉴 = 데모 Button_Menu
        RectTransform menu = Node(ctx.top, "SettingButton").Right(-24, 0, 100, 100);
        RectTransform part = Part(menu, "Button_Menu", "Button_Menu").Stretch();
        NoRaycast(part.gameObject);
        Image hit = Img(menu, "Hit", null, new Color(0, 0, 0, 0));
        hit.rectTransform.Stretch();
        menu.gameObject.AddComponent<SettingButton>();
        Press(menu.gameObject, hit);

        // 에너지 = 데모 ResourceBar (반투명 검정 + 아이콘 + 숫자)
        RectTransform panels = Node(ctx.top, "CurrenyPanels").Right(-144, 0, 250, 72);
        RectTransform e = Node(panels, "EnergePanel").Stretch();
        Img(e, "Bg", "ResourceBar_Bg", new Color(0, 0, 0, 0.6f)).rectTransform.Stretch();
        Pic(e, "Icon", SP_ENERGY, Color.white).rectTransform.Left(4, 0, 62, 62);
        TMP_Text et = Label(e, "Text (TMP)", "50/50", 40, Color.white, TextAlignmentOptions.Center, true);
        et.textWrappingMode = TextWrappingModes.NoWrap;
        et.rectTransform.Stretch(62, 0, 10, 0);
        et.gameObject.AddComponent<UiTextPunch>();
        var cp = e.gameObject.AddComponent<CurrencyPanel>();
        cp.currencyType = CurrencyType.Energe;
        cp.currencyText = et;
    }

    static void TabsDemo(Ctx ctx)
    {
        BuildTabs(ctx, (tab, i) =>
        {
            Sprite icon = tab.icon.sprite;
            string key = tab.label.GetComponent<TranslateText>()?.key;
            string kr = tab.label.text;
            Object.DestroyImmediate(tab.icon.gameObject);
            Object.DestroyImmediate(tab.label.gameObject);
            tab.icon = null;
            tab.label = null;

            RectTransform t = Part(tab.rt, "Tab_01", "Tab_01");
            t.anchorMin = new Vector2(0, 0);
            t.anchorMax = new Vector2(1, 0);
            t.pivot = new Vector2(0.5f, 0);
            t.anchoredPosition = Vector2.zero;
            t.sizeDelta = new Vector2(0, 162);
            NoRaycast(t.gameObject);
            Transform normal = t.Find("Normal"), focus = t.Find("Focus");
            foreach (string n in new[] { "Normal/Icon", "Focus/Icon_Focus" })
            {
                Image img = t.Find(n)?.GetComponent<Image>();
                if (img == null)
                    continue;
                img.sprite = icon;
                img.preserveAspect = true;
                img.rectTransform.sizeDelta = new Vector2(118, 118);
            }
            TMP_Text text = t.Find("Focus/Text (TMP)")?.GetComponent<TMP_Text>();
            if (text != null)
            {
                text.text = kr;
                text.fontSize = 34;
                text.enableAutoSizing = true;
                text.fontSizeMin = 20;
                text.fontSizeMax = 34;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                if (!string.IsNullOrEmpty(key))
                    text.Key(key);
            }
            if (tab.state != null)
            {
                LobbyStateButton s = tab.state;
                s.icon = null;
                s.normalColor = s.selectedColor = new Color(0, 0, 0, 0);
                s.selectedObjects = focus != null ? new[] { focus.gameObject } : null;
                s.normalObjects = normal != null ? new[] { normal.gameObject } : null;
                s.selectedFlexibleWidth = 1f;
            }
        });
        ctx.tabs.GetComponent<HorizontalLayoutGroup>().spacing = 0;
    }

    // ================= 미리보기 예시 =================
    static void FillSample(GameObject root)
    {
        // 뒤 화면 대신 어두운 바탕 (로비 장면 느낌)
        RectTransform bg = Node(root.transform, "PreviewBg").Stretch();
        bg.SetAsFirstSibling();
        Image img = bg.gameObject.AddComponent<Image>();
        img.color = Hex("1A1F2A");
        img.raycastTarget = false;
        Image fire = Pic(bg, "Fire", SP_GLOW, new Color(EMBER.r, EMBER.g, EMBER.b, 0.35f));
        fire.preserveAspect = false;
        fire.rectTransform.Center(0, -150, 900, 700);
    }
}
