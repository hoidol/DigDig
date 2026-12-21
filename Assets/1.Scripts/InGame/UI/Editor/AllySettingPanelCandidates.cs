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

// (2026-12-11 사용자) 인게임 유닛 정보(InGame 씬 BottomGameCanvas/Panel/AllySettingPanel) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   칸을 누르면 화면 아래에 뜸 (위에 칸 정보 말풍선 TileItemInfoPanel)
//   들어가는 것(지금 씬과 같은 연결): obj = Root(SlimeClassInfoPanel, AllySettingPanel.Start가 끔)
//     · 이름(NameText, 미니언) / 용사 칸(HeroBadge, 슬라임: CanvasGroup·그림·이름) · 공격 타입(AttackTypePanel)
//     · 설명 스크롤(DescBg = ScrollRect + RectMask2D, DescText = ContentSizeFitter) — 미니언 이름·설명도 같은 글씨(MinionShortcutInfoPanel.nameText/descText)
//     · 스탯 3칸 2벌(MinionShortcutInfoPanel / HeroShortcutInfoPanel, 같은 자리에 하나만 켜짐, InGame.MinionStatPanel)
//     · 설정 버튼 3개(타겟·버프 범위·회전 방향, AllyOptionButton.targetInfoText, 눌림 = OnClickedButton 고정 연결) · 제거(SellMinionButton = ButtonUI)
//   자리 = 지금과 같음(가로 전체, 아래에서 높이 630)
//   1_Classic : 위 줄 이름·공격 타입 + 오른쪽 제거 / 스탯 5칸 한 줄(공격력·공격 속도·사거리·치명타 확률·배율) / 설명 + 오른쪽 설정 버튼 기둥  ← (2026-12-11 사용자) 선택
//   2_Sidebar : 위 머리띠(공격 타입·이름) / 왼쪽 스탯 3줄 세로 · 가운데 설명 · 오른쪽 설정 버튼 + 맨 아래 제거
//   3_Bar     : 위 이름·공격 타입 / 스탯 칩 3개 가로 / 넓은 설명 / 아래 버튼 줄(설정 버튼 가로 + 오른쪽 제거)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class AllySettingPanelCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/AllySettingPanel";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/AllySettingPanel";

    static readonly (string file, string label)[] FILES =
    {
        ("AllySetting_1_Classic", "1. 지금 배치 정리 (설명 + 오른쪽 버튼 기둥, 아래 스탯)"),
        ("AllySetting_2_Sidebar", "2. 왼쪽 스탯 · 가운데 설명 · 오른쪽 버튼"),
        ("AllySetting_3_Bar", "3. 스탯 칩 · 넓은 설명 · 아래 버튼 줄"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 유닛 정보 (BottomGameCanvas/AllySettingPanel)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    const float H = 630;
    static readonly Color DARK = Hex("252425");
    static readonly Color PANEL = Hex("2C2B29");
    static readonly Color DESC = Hex("E8E2DA");
    static readonly Color GOLD = Hex("FFD35A");

    class Ctx
    {
        public RectTransform root;    // AllySettingPanel (가로 전체)
        public RectTransform panel;   // Root (obj)
        public AllySettingPanel ally;
        public SlimeClassInfoPanel info;
    }

    [MenuItem("Tools/UI/AllySettingPanel/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, "Popup_Box_02_DecoLine_Basic", BuildClassic);
            Save(scene, FILES[1].file, null, BuildSidebar);
            Save(scene, FILES[2].file, "Popup_Box_02_DecoLine_Basic", BuildBar);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[AllySettingPanel] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, string panelPrefab, System.Action<Ctx> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "AllySettingPanel", root =>
        {
            root.anchorMin = Vector2.zero;
            root.anchorMax = new Vector2(1, 0);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = new Vector2(0, H / 2);
            root.sizeDelta = new Vector2(0, H);
            var ctx = new Ctx { root = root, ally = root.gameObject.AddComponent<AllySettingPanel>() };

            // Root = 켜고 끄는 판 (obj). 바탕 클릭이 뒤 게임 판으로 새지 않게
            RectTransform panel;
            if (panelPrefab != null)
            {
                panel = Part(root, panelPrefab, "Root");
                NoRaycast(panel.gameObject);
            }
            else
            {
                Image bg = Img(root, "Root", "BasicFrame_Rectangle_01~04_Bg", PANEL);
                panel = bg.rectTransform;
                RectTransform border = Part(panel, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
                NoRaycast(border.gameObject);
            }
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.offsetMin = new Vector2(36, 20);
            panel.offsetMax = new Vector2(-36, -20);
            Hit(panel.gameObject);
            ctx.panel = panel;
            ctx.ally.obj = panel.gameObject;
            ctx.info = panel.gameObject.AddComponent<SlimeClassInfoPanel>();
            ctx.ally.slimeClassInfoPanel = ctx.info;

            build(ctx);
            panel.gameObject.SetActive(false); // AllySettingPanel.Start와 같게 꺼 둠
        });
    }

    // ================= 1. 지금 배치 정리 =================
    static void BuildClassic(Ctx ctx)
    {
        RectTransform p = ctx.panel;
        NameAndBadges(ctx, new Vector2(40, -30), new Vector2(330, 76), new Vector2(390, -30), new Vector2(250, 76));
        Sell(ctx, "Button_01_Red", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -26), new Vector2(210, 84));

        // (2026-12-11 사용자) 이름 바로 아래 스탯 5칸 한 줄: 공격력 · 공격 속도 · 사거리 · 치명타 확률 · 치명타 배율 (한눈에)
        RectTransform stats = TL(Node(p, "ShortcutInfoPanel"), 34, -122, 1102, 124);
        StatGroups(ctx, stats, false, new Vector2(204, 124), 20, false, 5, true);

        DescScroll(ctx, TL(Node(p, "DescArea"), 34, -264, 760, 298));

        RectTransform col = TL(Node(p, "Buttons"), 0, -264, 330, 298);
        col.anchorMin = col.anchorMax = new Vector2(1, 1);
        col.pivot = new Vector2(1, 1);
        col.anchoredPosition = new Vector2(-34, -264);
        Stack<VerticalLayoutGroup>(col, 12, TextAnchor.UpperCenter, true);
        Options(ctx, col, "Button_01_Gray", new Vector2(330, 88), false);
    }

    // ================= 2. 왼쪽 스탯 · 가운데 설명 · 오른쪽 버튼 =================
    static void BuildSidebar(Ctx ctx)
    {
        RectTransform p = ctx.panel;
        Image head = Img(p, "HeaderBar", "BasicFrame_Rectangle_01~04_Bg", Hex("1F1E1F"));
        head.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(1154, 96));
        head.transform.SetAsFirstSibling();
        // 머리띠: 공격 타입(왼쪽) → 이름 / 용사 칸
        AttackType(ctx, TL(Node(p, "AttackType"), 24, -18, 290, 76));
        NameOrHero(ctx, new Vector2(334, -18), new Vector2(460, 76), TextAlignmentOptions.Left);

        RectTransform stats = TL(Node(p, "ShortcutInfoPanel"), 24, -122, 340, 432);
        StatGroups(ctx, stats, true, new Vector2(340, 132), 18, true);

        DescScroll(ctx, TL(Node(p, "DescArea"), 384, -122, 484, 432));

        RectTransform col = TL(Node(p, "Buttons"), 888, -122, 254, 320);
        Stack<VerticalLayoutGroup>(col, 12, TextAnchor.UpperCenter, true);
        Options(ctx, col, "Button_01_Gray", new Vector2(254, 96), true);
        Sell(ctx, "Button_01_Red", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24), new Vector2(254, 96));
    }

    // ================= 3. 스탯 칩 · 넓은 설명 · 아래 버튼 줄 =================
    static void BuildBar(Ctx ctx)
    {
        RectTransform p = ctx.panel;
        NameAndBadges(ctx, new Vector2(40, -28), new Vector2(360, 76), new Vector2(420, -28), new Vector2(250, 76));

        RectTransform stats = TL(Node(p, "ShortcutInfoPanel"), 34, -118, 1100, 84);
        StatGroups(ctx, stats, false, new Vector2(354, 84), 19, false);

        DescScroll(ctx, TL(Node(p, "DescArea"), 34, -216, 1100, 216));

        RectTransform row = Node(p, "Buttons").Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(34, 26), new Vector2(860, 100));
        Stack<HorizontalLayoutGroup>(row, 14, TextAnchor.MiddleLeft, false);
        Options(ctx, row, "Button_01_Gray", new Vector2(272, 100), true);
        Sell(ctx, "Button_01_Red", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-34, 26), new Vector2(220, 100));
    }

    // ================= 공용 =================
    // 왼쪽 위 기준 자리 (x, y = 판 왼쪽 위에서)
    static RectTransform TL(RectTransform rt, float x, float y, float w, float h)
        => rt.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));

    static void Stack<T>(RectTransform rt, float spacing, TextAnchor align, bool vertical) where T : HorizontalOrVerticalLayoutGroup
    {
        var l = rt.gameObject.AddComponent<T>();
        l.spacing = spacing;
        l.childAlignment = align;
        l.childControlWidth = l.childControlHeight = false;
        l.childForceExpandWidth = l.childForceExpandHeight = false;
    }

    // 이름(미니언) / 용사 칸(슬라임) 같은 자리 + 옆에 특징(TraitBadge) · 공격 타입
    static void NameAndBadges(Ctx ctx, Vector2 namePos, Vector2 nameSize, Vector2 typePos, Vector2 typeSize)
    {
        NameOrHero(ctx, namePos, nameSize, TextAlignmentOptions.Left);
        Trait(ctx.ally, TL(Node(ctx.panel, "TraitBadge"), typePos.x, typePos.y, TRAIT_W, typeSize.y));
        AttackType(ctx, TL(Node(ctx.panel, "AttackType"), typePos.x + TRAIT_W + TRAIT_GAP, typePos.y, typeSize.x, typeSize.y));
    }

    // (2026-12-21 사용자) 미니언 주요 특징 칸 (냉기·화상·연쇄… = Translate.csv Minion.{Key}.Trait) — 공격 타입 왼쪽
    const float TRAIT_W = 170;
    const float TRAIT_GAP = 16;
    static readonly Color TRAIT = Hex("8FF0B4");

    static void Trait(AllySettingPanel ally, RectTransform rt)
    {
        Image bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Sp("Button_01_White_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = DARK;
        bg.raycastTarget = false;
        TMP_Text t = Label(rt, "TraitText", "특징", 36, TRAIT, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(12, 4, 12, 4);
        t.enableAutoSizing = true;
        t.fontSizeMin = 20;
        t.fontSizeMax = 36;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        ally.traitBadge = rt.gameObject;
        ally.traitText = t;
    }

    // 열린 씬의 AllySettingPanel에 특징 칸 추가: 공격 타입 자리에 넣고 공격 타입은 오른쪽으로 밀기 (이미 있으면 건너뜀)
    [MenuItem("Tools/UI/AllySettingPanel/Add Trait Badge To Open Scene")]
    public static void AddTraitBadgeToOpenScene()
    {
        ClearCache();
        var panels = Object.FindObjectsByType<AllySettingPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (panels.Length == 0)
        {
            Debug.LogWarning("[AllySettingPanel] 열린 씬에 AllySettingPanel 없음 (InGame 씬을 열고 실행)");
            return;
        }
        foreach (AllySettingPanel ally in panels)
        {
            if (ally.traitBadge != null)
            {
                Debug.Log($"[AllySettingPanel] {ally.gameObject.scene.name}: 특징 칸 이미 있음 → 건너뜀");
                continue;
            }
            if (ally.attackTypePanel == null)
            {
                Debug.LogWarning($"[AllySettingPanel] {ally.gameObject.scene.name}: attackTypePanel 연결 없음 → 건너뜀");
                continue;
            }
            var type = (RectTransform)ally.attackTypePanel.transform;
            Undo.RecordObject(type, "Add Trait Badge");
            Undo.RecordObject(ally, "Add Trait Badge");
            RectTransform rt = Node(type.parent, "TraitBadge");
            Undo.RegisterCreatedObjectUndo(rt.gameObject, "Add Trait Badge");
            rt.SetSiblingIndex(type.GetSiblingIndex());
            rt.anchorMin = type.anchorMin;
            rt.anchorMax = type.anchorMax;
            rt.pivot = new Vector2(0, type.pivot.y);
            float left = type.anchoredPosition.x - type.pivot.x * type.sizeDelta.x;
            rt.anchoredPosition = new Vector2(left, type.anchoredPosition.y);
            rt.sizeDelta = new Vector2(TRAIT_W, type.sizeDelta.y);
            type.anchoredPosition += new Vector2(TRAIT_W + TRAIT_GAP, 0);
            Trait(ally, rt);
            rt.gameObject.SetActive(false); // 미니언을 고르면 켜짐 (AllySettingPanel.SetTrait)
            EditorUtility.SetDirty(ally);
            EditorSceneManager.MarkSceneDirty(ally.gameObject.scene);
            Debug.Log($"[AllySettingPanel] {ally.gameObject.scene.name}: 특징 칸 추가 (공격 타입 왼쪽, 공격 타입 +{TRAIT_W + TRAIT_GAP} 오른쪽)");
        }
    }

    static void NameOrHero(Ctx ctx, Vector2 pos, Vector2 size, TextAlignmentOptions align)
    {
        // (2026-12-18 사용자) 이름 칸 = HeroBadge 하나 (미니언 이름 / 슬라임이면 "슬라임"), 그림 없음·글씨 왼쪽 가운데
        Image badge = Img(ctx.panel, "HeroBadge", "Button_01_White_Bg", DARK);
        TL(badge.rectTransform, pos.x, pos.y, size.x, size.y);
        ctx.info.heroBadge = badge.gameObject.AddComponent<CanvasGroup>();
        ctx.info.heroText = Label(badge.transform, "TitleText", "이름", 38, GOLD, TextAlignmentOptions.MidlineLeft, true);
        ctx.info.heroText.rectTransform.Stretch(20, 4, 12, 4);
        ctx.info.heroText.enableAutoSizing = true;
        ctx.info.heroText.fontSizeMin = 20;
        ctx.info.heroText.fontSizeMax = 38;
        ctx.info.heroText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    static void AttackType(Ctx ctx, RectTransform rt)
    {
        Image bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Sp("Button_01_White_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = DARK;
        bg.raycastTarget = false;
        var a = rt.gameObject.AddComponent<AttackTypePanel>();
        float h = rt.sizeDelta.y;
        a.thumImage = Img(rt, "Image", null);
        a.thumImage.preserveAspect = true;
        a.thumImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 2), new Vector2(h - 8, h - 8));
        a.titleText = Label(rt, "TitleText", "물리형", 38, Color.white, TextAlignmentOptions.Center, true);
        a.titleText.rectTransform.Stretch(h, 4, 12, 4);
        a.titleText.enableAutoSizing = true;
        a.titleText.fontSizeMin = 20;
        a.titleText.fontSizeMax = 38;
        ctx.ally.attackTypePanel = a;
    }

    // 설명 칸: 어두운 바탕 + 세로 스크롤 (글씨 = 미니언 설명 / 용사 설명)
    static void DescScroll(Ctx ctx, RectTransform area)
    {
        Image bg = area.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = Hex("1F1E1F");
        bg.raycastTarget = true; // 스크롤 드래그
        area.name = "DescBg";
        area.gameObject.AddComponent<RectMask2D>().padding = new Vector4(0, 10, 0, 10);
        TMP_Text t = Label(area, "DescText", "설명", 32, DESC, TextAlignmentOptions.TopLeft);
        RectTransform trt = t.rectTransform;
        trt.anchorMin = new Vector2(0, 1);
        trt.anchorMax = new Vector2(1, 1);
        trt.pivot = new Vector2(0.5f, 1);
        trt.anchoredPosition = Vector2.zero;
        trt.sizeDelta = new Vector2(-40, 60);
        t.margin = new Vector4(0, 16, 0, 16);
        t.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = area.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.viewport = area;
        sr.content = trt;
        sr.scrollSensitivity = 20;
        ctx.info.descText = t;
        ctx.info.descScroll = sr;
    }

    // 스탯 3칸 2벌 (미니언 / 용사) — 같은 자리, 하나만 켜짐
    static void StatGroups(Ctx ctx, RectTransform area, bool vertical, Vector2 cell, float spacing, bool tall, int count = 3, bool chip = false)
    {
        RectTransform m = Node(area, "MinionShortcutInfoPanel").Stretch();
        var minion = m.gameObject.AddComponent<MinionShortcutInfoPanel>();
        minion.minionStatPanels = chip ? ChipCells(m, cell, spacing, count) : StatCells(m, vertical, cell, spacing, tall);
        minion.descText = ctx.info.descText;
        ctx.ally.minionShortcutInfoPanel = minion;

        RectTransform hRt = Node(area, "HeroShortcutInfoPanel").Stretch();
        var hero = hRt.gameObject.AddComponent<HeroShortcutInfoPanel>();
        hero.statPanels = chip ? ChipCells(hRt, cell, spacing, count) : StatCells(hRt, vertical, cell, spacing, tall); // (2026-12-18) 용사도 미니언과 같은 칸 수
        ctx.ally.heroShortcutInfoPanel = hero;
        hRt.gameObject.SetActive(false);
    }

    // 좁은 스탯 칩 (5칸 한 줄용): 위 = 이름(작게, 가운데) / 아래 = 아이콘 + 값
    static InGame.MinionStatPanel[] ChipCells(RectTransform parent, Vector2 cell, float spacing, int count)
    {
        Stack<HorizontalLayoutGroup>(parent, spacing, TextAnchor.MiddleLeft, false);
        var arr = new InGame.MinionStatPanel[count];
        for (int i = 0; i < count; i++)
        {
            Image bg = Img(parent, i == 0 ? "StatPanel" : $"StatPanel ({i})", "Button_02_White_Bg", DARK);
            bg.rectTransform.sizeDelta = cell;
            var s = bg.gameObject.AddComponent<InGame.MinionStatPanel>();
            s.titleText = Label(bg.transform, "Text (TMP)", "공격력", 24, Hex("BFB6AC"), TextAlignmentOptions.Center);
            s.titleText.rectTransform.anchorMin = new Vector2(0, 0.6f);
            s.titleText.rectTransform.anchorMax = new Vector2(1, 1);
            s.titleText.rectTransform.offsetMin = new Vector2(8, 0);
            s.titleText.rectTransform.offsetMax = new Vector2(-8, -8);
            s.titleText.enableAutoSizing = true;
            s.titleText.fontSizeMin = 14;
            s.titleText.fontSizeMax = 24;
            s.titleText.textWrappingMode = TextWrappingModes.NoWrap;
            float ic = 52;
            s.thumImage = Img(bg.transform, "Image", null);
            s.thumImage.preserveAspect = true;
            s.thumImage.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 14), new Vector2(ic, ic));
            s.valueText = Label(bg.transform, "ValueText", "100", 38, Color.white, TextAlignmentOptions.Center, true);
            s.valueText.rectTransform.anchorMin = new Vector2(0, 0);
            s.valueText.rectTransform.anchorMax = new Vector2(1, 0.6f);
            s.valueText.rectTransform.offsetMin = new Vector2(ic + 14, 10);
            s.valueText.rectTransform.offsetMax = new Vector2(-8, 0);
            s.valueText.enableAutoSizing = true;
            s.valueText.fontSizeMin = 18;
            s.valueText.fontSizeMax = 38;
            s.valueText.textWrappingMode = TextWrappingModes.NoWrap;
            arr[i] = s;
        }
        return arr;
    }

    static InGame.MinionStatPanel[] StatCells(RectTransform parent, bool vertical, Vector2 cell, float spacing, bool tall)
    {
        if (vertical)
            Stack<VerticalLayoutGroup>(parent, spacing, TextAnchor.UpperCenter, true);
        else
            Stack<HorizontalLayoutGroup>(parent, spacing, TextAnchor.MiddleCenter, false);
        var arr = new InGame.MinionStatPanel[3];
        for (int i = 0; i < 3; i++)
        {
            Image bg = Img(parent, i == 0 ? "StatPanel" : $"StatPanel ({i})", "Button_02_White_Bg", DARK);
            bg.rectTransform.sizeDelta = cell;
            var s = bg.gameObject.AddComponent<InGame.MinionStatPanel>();
            float ic = Mathf.Min(cell.y - 16, tall ? 92 : 76);
            s.thumImage = Img(bg.transform, "Image", null);
            s.thumImage.preserveAspect = true;
            s.thumImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(ic, ic));
            float left = ic + 24;
            s.titleText = Label(bg.transform, "Text (TMP)", "공격력", tall ? 30 : 26, Hex("BFB6AC"), TextAlignmentOptions.Left);
            s.titleText.rectTransform.anchorMin = new Vector2(0, 0.5f);
            s.titleText.rectTransform.anchorMax = new Vector2(1, 1);
            s.titleText.rectTransform.offsetMin = new Vector2(left, 0);
            s.titleText.rectTransform.offsetMax = new Vector2(-10, -6);
            s.titleText.enableAutoSizing = true;
            s.titleText.fontSizeMin = 16;
            s.titleText.fontSizeMax = tall ? 30 : 26;
            s.titleText.textWrappingMode = TextWrappingModes.NoWrap;
            s.valueText = Label(bg.transform, "ValueText", "100", tall ? 44 : 38, Color.white, TextAlignmentOptions.Left, true);
            s.valueText.rectTransform.anchorMin = new Vector2(0, 0);
            s.valueText.rectTransform.anchorMax = new Vector2(1, 0.5f);
            s.valueText.rectTransform.offsetMin = new Vector2(left, 6);
            s.valueText.rectTransform.offsetMax = new Vector2(-10, 4);
            s.valueText.enableAutoSizing = true;
            s.valueText.fontSizeMin = 18;
            s.valueText.fontSizeMax = tall ? 44 : 38;
            s.valueText.textWrappingMode = TextWrappingModes.NoWrap;
            arr[i] = s;
        }
        return arr;
    }

    // 설정 버튼 3개: 아이콘 + 작은 이름(번역) + 지금 값(targetInfoText). 쓸 수 없는 유닛이면 코드가 숨김
    static void Options(Ctx ctx, RectTransform parent, string prefab, Vector2 size, bool stacked)
    {
        ctx.ally.setFindTargetButton = Option<SetFindTargetButton>(parent, prefab, "SetFindTargetButton", "UnitOption_Target", "타겟", "target_1", size, stacked, true);
        ctx.ally.setBuffRangeButton = Option<SetBuffRangeButton>(parent, prefab, "SetBuffRangeButton", "UnitOption_Range", "범위", "category", size, stacked, false);
        ctx.ally.setRotationDirectionButton = Option<SetRotationDirectionButton>(parent, prefab, "SetRotationDirectionButton", "UnitOption_Rotation", "회전", "Icon_Rotate", size, stacked, false);
    }

    static T Option<T>(RectTransform parent, string prefab, string name, string key, string kr, string icon, Vector2 size, bool stacked, bool on) where T : AllyOptionButton
    {
        RectTransform b = CleanButton(parent, prefab, name);
        b.sizeDelta = size;
        var opt = b.gameObject.AddComponent<T>();
        Button btn = b.GetComponent<Button>();
        UnityEventTools.AddPersistentListener(btn.onClick, opt.OnClickedButton);

        float ic = Mathf.Min(size.y - 30, 56);
        Image img = Img(b, "Icon", icon);
        img.preserveAspect = true;
        img.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 4), new Vector2(ic, ic));
        float left = ic + 26;
        TMP_Text title = Label(b, "Title", kr, 22, Hex("FFE9A8"), TextAlignmentOptions.Left, true);
        title.rectTransform.anchorMin = new Vector2(0, 0.56f);
        title.rectTransform.anchorMax = new Vector2(1, 1);
        title.rectTransform.offsetMin = new Vector2(left, 0);
        title.rectTransform.offsetMax = new Vector2(-10, -10);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.Key(key);
        TMP_Text value = Label(b, "Text (TMP)", "가까운 적", stacked ? 30 : 28, Color.white, TextAlignmentOptions.Left, true);
        value.rectTransform.anchorMin = Vector2.zero;
        value.rectTransform.anchorMax = new Vector2(1, 0.56f);
        value.rectTransform.offsetMin = new Vector2(left, 14);
        value.rectTransform.offsetMax = new Vector2(-10, -2);
        value.enableAutoSizing = true;
        value.fontSizeMin = 18;
        value.fontSizeMax = stacked ? 30 : 28;
        value.textWrappingMode = TextWrappingModes.NoWrap;
        opt.targetInfoText = value;
        b.gameObject.SetActive(on);
        return opt;
    }

    // 제거 버튼 (미니언만, 슬라임이면 코드가 숨김). ButtonUI가 Awake에서 클릭 연결
    static void Sell(Ctx ctx, string prefab, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform b = CleanButton(ctx.panel, prefab, "SellMinionButton");
        b.Place(anchor, pivot, pos, size);
        float ic = Mathf.Min(size.y - 34, 52);
        Image img = Img(b, "Icon", "bin_1");
        img.preserveAspect = true;
        img.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 4), new Vector2(ic, ic));
        TMP_Text t = Label(b, "Text (TMP)", "제거", 38, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(ic + 18, 12, 12, 14);
        t.enableAutoSizing = true;
        t.fontSizeMin = 20;
        t.fontSizeMax = 38;
        t.Key("Minion_Remove");
        var sell = b.gameObject.AddComponent<SellMinionButton>();
        sell.button = b.GetComponent<Button>();
        ctx.ally.sellMinionButton = sell;
    }

    // Layer Lab 버튼: 원래 글씨·고정 클릭 지우고 버튼 판만
    static RectTransform CleanButton(Transform parent, string prefab, string name)
    {
        RectTransform b = Part(parent, prefab, name);
        foreach (TMP_Text old in b.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(b.gameObject);
        Button btn = b.GetComponent<Button>() ?? b.gameObject.AddComponent<Button>();
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        btn.targetGraphic = Hit(b.gameObject);
        return b;
    }

    // ================= 미리보기 예시 (미니언을 고른 상태) =================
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
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
        }
        var ally = go.GetComponent<AllySettingPanel>();
        if (ally == null)
            return;
        ally.obj.SetActive(true);
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
                tt.text.text = T(tt.key, tt.text.text);

        MinionData data = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && GameSetting.IsUsedMinion(m.key))
            .OrderBy(m => GameSetting.GetMinionOrder(m.key)).FirstOrDefault();
        var info = ally.slimeClassInfoPanel;
        string name = "미니언", desc = "적에게 화살을 쏩니다.\n3번째 공격마다 관통 화살을 쏩니다.";
        if (data != null)
        {
            try { name = data.Title; } catch { }
            try
            {
                string d = data.GetDescription(1);
                if (!string.IsNullOrEmpty(d)) desc = d;
            }
            catch { }
            try
            {
                ally.attackTypePanel.titleText.text = AttackInfo.Title(data.attackType);
                ally.attackTypePanel.thumImage.sprite = AttackInfo.GetSprite(data.attackType);
            }
            catch { }
        }
        info.heroText.text = name;
        info.descText.text = desc;

        // 스탯 = MinionShortcutInfoPanel.DISPLAY_STAT_TYPES 순서 (공격력·공격 속도·사거리·치명타 확률·배율)
        StatType[] types = MinionShortcutInfoPanel.DISPLAY_STAT_TYPES;
        string[] values = { "120", "1.2", "300", "10.0%", "150.0%" };
        var panels = ally.minionShortcutInfoPanel.minionStatPanels;
        for (int i = 0; i < panels.Length; i++)
        {
            bool has = i < types.Length;
            panels[i].gameObject.SetActive(has);
            if (!has) continue;
            try
            {
                panels[i].titleText.text = StatData.GetTitle(types[i]);
                panels[i].thumImage.sprite = StatData.GetThum(types[i]);
            }
            catch { }
            panels[i].valueText.text = values[Mathf.Min(i, values.Length - 1)];
        }

        ally.setFindTargetButton.targetInfoText.text = T("FindTarget.Closest", "가까운 적");
        ally.setRotationDirectionButton.gameObject.SetActive(true);
        ally.setRotationDirectionButton.targetInfoText.text = T("Rotation.Clockwise", "시계 방향");
    }
}
