using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 레벨업 창(InGame 씬 LevelUpCanvas)을 화면(단계)별로 후보 비교 — UI Picker 대상 4개, 부분 교체(scenePath)
//   레벨업 한 번 = ① 용사 선택(Lv.1) → ② 스탯 변화 화면 → ③ 용사 강화 카드 → ④ 미니언 강화 카드 (LevelUpCanvas.Step)
//   공용(바꾸지 않음) = Panel(어두운 바탕)·Bg·SubText. 각 부분 안 이름·경로는 지금 씬과 같게 → [씬에 적용] 때 LevelUpCanvas 필드가 자동 연결
//   ① HeroSelectContainer : HeroSelectCard / (1) / (2) (HeroSelectCard: TitleText·EliteBuffTitle·DescText(정예 버프 수치)·AttackFormTitle·AttackFormText(공격 형태)·IconBg/Thum·Border·ShapeGrid 9칸)
//   ② StatChangeScreen    : HeaderText(+ LevelUpRewardPanel/RewardRow/ValueText) · Contents(Title·NewSkill·Title (1)·StatChangeText·LevelStep(BasicFrame_Chevron_01, Group/PreLvText·CurLvText)·
//                            Stats(PreLvStat·CurLvStat 열, 첫 글씨 = 줄 템플릿)·EliteBuffDesc) · StatChangeConfirmButton
//   ③④ LevelUpContainer   : LevelUpCard / (1) / (2) (LevelUpStatPanel) + MinionEnhanceRerollButton(Text (TMP)·PricePanel/AD·CountText)
//      → 용사 강화·미니언 강화 카드는 씬에서 같은 카드 줄이라 후보를 같이 씀 (UI Picker에는 미리보기만 따로 2개, ★ 공용)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class LevelUpCanvasCandidates
{
    const string ROOT = "Assets/3.Prefabs/UI/Candidates/";
    const string BG_PATH = "LevelUpCanvas/Panel/Bg/";

    // ---------------- 대상 ----------------
    static readonly (string file, string label)[] HERO_FILES =
    {
        ("LevelUpHero_1_Row", "1. 가로 카드 (초상화 · 이름 · 정예 버프 · 칸)"),
        ("LevelUpHero_2_Tall", "2. 세로 카드 3장 나란히"),
        ("LevelUpHero_3_Banner", "3. 왼쪽 색 띠 + 큰 초상화"),
    };
    static readonly (string file, string label)[] STAT_FILES =
    {
        ("LevelUpStat_A_Medal", "A. 메달 (빛줄기 + 원형 Lv, 판 없음)"),
        ("LevelUpStat_B_Sheet", "B. 아래 시트 (왼쪽 큰 레벨 · 오른쪽 스탯)"),
        ("LevelUpStat_C_Compare", "C. 이전 ▶ 지금 카드 비교"),
        ("LevelUpStat_D_Band", "D. (처음 모양) 위 금색 레벨 띠"),
        ("LevelUpStat_E_Table", "E. (처음 모양) 레벨 머리 줄 + 표"),
        ("LevelUpStat_F_Skill", "F. 새 스킬 크게 위 + 스탯 한 줄 큰 글씨 \"공격력 10 > 12\""),
        ("LevelUpStat_G_SkillBox", "G. F + 스탯을 어두운 판 안 왼쪽 정렬 한 줄"),
    };
    static readonly (string file, string label)[] CARD_FILES =
    {
        ("LevelUpCard_1_Row", "1. 가로 카드 (아이콘 · 분류 · 이름 · 설명)"),
        ("LevelUpCard_2_Tall", "2. 세로 카드 3장 나란히"),
        ("LevelUpCard_3_Compact", "3. 낮은 줄 (왼쪽 색 줄 + 오른쪽 Lv)"),
    };

    public static readonly UiPickerWindow.Target HeroSelectTarget = new()
    {
        title = "레벨업 ① 용사 선택 (LevelUpCanvas/HeroSelectContainer)",
        scenePath = BG_PATH + "HeroSelectContainer",
        folder = ROOT + "LevelUpHeroSelect",
        candidates = HERO_FILES,
        build = BuildHeroAll,
        fillSample = FillHeroSample,
    };

    public static readonly UiPickerWindow.Target StatChangeTarget = new()
    {
        title = "레벨업 ② 스탯 변화 화면 (LevelUpCanvas/StatChangeScreen)",
        scenePath = BG_PATH + "StatChangeScreen",
        folder = ROOT + "LevelUpStatChange",
        candidates = STAT_FILES,
        build = BuildStatAll,
        fillSample = FillStatSample,
    };

    public static readonly UiPickerWindow.Target HeroBoostTarget = new()
    {
        title = "레벨업 ③ 용사 강화 카드 (LevelUpCanvas/LevelUpContainer, ④와 같은 카드)",
        id = "LevelUpContainer_HeroBoost",
        scenePath = BG_PATH + "LevelUpContainer",
        folder = ROOT + "LevelUpCards",
        candidates = CARD_FILES,
        build = BuildCardAll,
        fillSample = go => FillCardSample(go, false),
    };

    public static readonly UiPickerWindow.Target MinionEnhanceTarget = new()
    {
        title = "레벨업 ④ 미니언 강화 카드 (LevelUpCanvas/LevelUpContainer, ③과 같은 카드)",
        id = "LevelUpContainer_MinionEnhance",
        scenePath = BG_PATH + "LevelUpContainer",
        folder = ROOT + "LevelUpCards",
        candidates = CARD_FILES,
        build = BuildCardAll,
        fillSample = go => FillCardSample(go, true),
    };

    static readonly Color CARD = Hex("2A2828");
    static readonly Color CARD2 = Hex("1F1E1E");
    static readonly Color PANEL = Hex("242323");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GREEN = Hex("7CFF6B");
    const string BORDER = "Popup_Box_01~03_White_Border";
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }

    static void BuildSet(string folder, (string file, string label)[] files, string rootName, System.Action<RectTransform>[] builders, string log)
    {
        ClearCache();
        EnsureFolder(folder);
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            for (int i = 0; i < files.Length; i++)
            {
                var build = builders[i];
                SavePart(scene, $"{folder}/{files[i].file}.prefab", rootName, build);
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[LevelUpCanvas] {log} 후보 {files.Length}개 → {folder} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    // ================================================================
    // 공용 부품
    // ================================================================
    // 카드 바탕(루트 Image, 눌림 받음) + 색 테두리(Border → borderImage)
    static Image CardBase(RectTransform card, Color bg, out Image border, float borderOut = 6)
    {
        Image img = card.gameObject.AddComponent<Image>();
        img.sprite = Sp(BOX);
        img.type = Image.Type.Sliced;
        img.color = bg;
        img.raycastTarget = true; // 카드 어디를 눌러도 선택 (OnPointerClick)
        border = Img(card, "Border", BORDER, Color.white);
        border.rectTransform.Stretch(-borderOut, -borderOut, -borderOut, -borderOut);
        return img;
    }

    // 정예 칸 3x3 (가운데 = 슬라임 그림). 반환 = 9칸 (index 4 = 슬라임)
    static Image[] ShapeGrid(Transform parent, Vector2 anchor, Vector2 pos, float cell, float gap, out GameObject grid)
    {
        float size = cell * 3 + gap * 2;
        RectTransform g = Node(parent, "ShapeGrid").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        var layout = g.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(cell, cell);
        layout.spacing = new Vector2(gap, gap);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 3;
        var cells = new Image[9];
        for (int i = 0; i < 9; i++)
        {
            if (i == 4)
            {
                Image slime = Img(g, "Slime", null);
                slime.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Icons/Slime.png");
                slime.preserveAspect = true;
                cells[i] = slime;
                continue;
            }
            cells[i] = Img(g, $"Cell{i}", ROUND, new Color(1, 1, 1, 0.15f));
        }
        grid = g.gameObject;
        return cells;
    }

    // 아이콘 칸(IconBg → iconBgImage, 색 바탕) + Thum
    static Image IconBox(Transform parent, Vector2 anchor, Vector2 pos, float size, string sprite, out Image thum, float thumRatio = 0.82f)
    {
        Image bg = Img(parent, "IconBg", sprite, Color.white);
        bg.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        thum = Img(bg.transform, "Thum", null);
        thum.preserveAspect = true;
        thum.rectTransform.Center(0, 0, size * thumRatio, size * thumRatio);
        return bg;
    }

    static TMP_Text Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align,
        Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, bool outline = true, bool wrap = true, float minSize = 0)
    {
        TMP_Text t = Label(parent, name, text, size, color, align, outline);
        t.rectTransform.Place(anchor, pivot, pos, box);
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        if (minSize > 0)
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = minSize;
            t.fontSizeMax = size;
        }
        return t;
    }

    static void Clean(RectTransform art)
    {
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
        NoRaycast(art.gameObject);
    }

    // Layer Lab 큰 버튼 + 글씨 key (부품 안 글씨는 지우고 "Text (TMP)" 새로)
    static Button ArtButton(Transform parent, string name, string prefab, string key, string kr, float font, out TMP_Text label)
    {
        RectTransform b = Node(parent, name);
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        RectTransform art = Part(b, prefab, "Art").Stretch();
        foreach (TMP_Text old in art.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        Clean(art);
        label = Label(b, "Text (TMP)", kr, font, Color.white, TextAlignmentOptions.Center, true);
        label.rectTransform.Stretch(10, 8, 10, 8);
        if (!string.IsNullOrEmpty(key))
            label.Key(key);
        return btn;
    }

    static void Layout(RectTransform root, bool horizontal, float spacing)
    {
        HorizontalOrVerticalLayoutGroup l = horizontal ? root.gameObject.AddComponent<HorizontalLayoutGroup>() : root.gameObject.AddComponent<VerticalLayoutGroup>();
        l.spacing = spacing;
        l.childAlignment = TextAnchor.MiddleCenter;
        l.childControlWidth = l.childControlHeight = false;
        l.childForceExpandWidth = l.childForceExpandHeight = false;
    }

    // 부분 루트 = 지금 씬과 같은 자리 (Bg 가운데 기준, 1200x820)
    static void ContainerRect(RectTransform root) =>
        root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 72), new Vector2(1200, 820));

    // ================================================================
    // ① 용사 선택 카드 (HeroSelectContainer)
    // ================================================================
    [MenuItem("Tools/UI/LevelUpCanvas/Create Hero Select Candidates (3)")]
    public static void BuildHeroAll() => BuildSet(HeroSelectTarget.folder, HERO_FILES, "HeroSelectContainer",
        new System.Action<RectTransform>[] { r => BuildHero(r, 0), r => BuildHero(r, 1), r => BuildHero(r, 2) }, "용사 선택");

    static void BuildHero(RectTransform root, int style)
    {
        ContainerRect(root);
        Layout(root, style == 1, style == 1 ? 24 : 30);
        for (int i = 0; i < 3; i++)
        {
            RectTransform card = Node(root, i == 0 ? "HeroSelectCard" : $"HeroSelectCard ({i})");
            var c = card.gameObject.AddComponent<HeroSelectCard>();
            switch (style)
            {
                case 0: HeroRow(card, c); break;
                case 1: HeroTall(card, c); break;
                default: HeroBanner(card, c); break;
            }
        }
    }

    // 정보 한 줄: 왼쪽 작은 금색 제목(번역 key) + 오른쪽 값. pill = 제목을 어두운 알약 안에
    //   정예 버프 = EliteBuffTitle / DescText(eliteBuffText), (2026-12-11 사용자) 공격 형태 = AttackFormTitle / AttackFormText(attackFormText)
    static TMP_Text InfoRow(RectTransform card, string titleName, string key, string kr, string valueName, string sample,
        Vector2 pos, float labelW, float valueW, float h, bool pill)
    {
        if (pill)
        {
            Image bg = Img(card, titleName + "Pill", ROUND, new Color(0, 0, 0, 0.55f));
            bg.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(labelW, 44));
            Text(bg.transform, titleName, kr, 28, GOLD, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(labelW, 44), false, false, 18).Key(key);
        }
        else
            Text(card, titleName, kr, 30, GOLD, TextAlignmentOptions.Left,
                new Vector2(0, 1), new Vector2(0, 1), pos + new Vector2(0, -4), new Vector2(labelW, 40), false, false, 18).Key(key);
        return Text(card, valueName, sample, 31, SUB, TextAlignmentOptions.TopLeft,
            new Vector2(0, 1), new Vector2(0, 1), pos + new Vector2(labelW + 16, 0), new Vector2(valueW, h), false, true, 20);
    }

    // 1. 가로 카드 1060x260: 왼쪽 초상화(색 바탕) · 이름 · [정예 버프] 수치 · [공격 형태] 설명 · 오른쪽 칸 그림
    static void HeroRow(RectTransform card, HeroSelectCard c)
    {
        card.sizeDelta = new Vector2(1060, 260);
        CardBase(card, CARD, out c.borderImage);
        c.iconBgImage = IconBox(card, new Vector2(0, 0.5f), new Vector2(140, 0), 200, ROUND, out c.thumImage);
        c.titleText = Text(card, "TitleText", "기사", 50, Color.white, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(270, -24), new Vector2(520, 66), true, false, 30);
        c.eliteBuffText = InfoRow(card, "EliteBuffTitle", "HeroSelect_EliteBuff", "정예 버프", "DescText", "공격력 +10%",
            new Vector2(272, -180), 150, 440, 70, false);
        // ↑ 정예 버프 = 아래 줄 (사용자: 공격 형태 위)
        c.attackFormText = InfoRow(card, "AttackFormTitle", "HeroSelect_AttackForm", "공격 형태", "AttackFormText", "물리 · 2명의 적을 동시 공격",
            new Vector2(272, -104), 150, 440, 70, false);
        c.shapeCells = ShapeGrid(card, new Vector2(1, 0.5f), new Vector2(-96, 0), 44, 5, out _);
    }

    // 2. 세로 카드 360x800 3장: 위 큰 초상화 · 이름 · 구분선 · 공격 형태 · 정예 버프 · 아래 칸 그림 (2026-12-11 사용자 선택)
    static void HeroTall(RectTransform card, HeroSelectCard c)
    {
        card.sizeDelta = new Vector2(360, 800);
        CardBase(card, CARD, out c.borderImage);
        c.iconBgImage = IconBox(card, new Vector2(0.5f, 1), new Vector2(0, -164), 268, ROUND, out c.thumImage);
        c.titleText = Text(card, "TitleText", "기사", 46, Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -316), new Vector2(330, 62), true, false, 26);
        Image line = Img(card, "Line", "LineFrame_01_s_White", new Color(1, 1, 1, 0.25f));
        line.rectTransform.Top(0, -384, 280, 6);
        // (2026-12-11 사용자) 공격 형태 위 · 정예 버프 아래
        Text(card, "AttackFormTitle", "공격 형태", 30, GOLD, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -398), new Vector2(320, 40), false, false).Key("HeroSelect_AttackForm");
        c.attackFormText = Text(card, "AttackFormText", "물리 · 2명의 적을 동시 공격", 30, SUB, TextAlignmentOptions.Top,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -440), new Vector2(320, 76), false, true, 20);
        Text(card, "EliteBuffTitle", "정예 버프", 30, GOLD, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -524), new Vector2(320, 40), false, false).Key("HeroSelect_EliteBuff");
        c.eliteBuffText = Text(card, "DescText", "공격력 +10%", 30, SUB, TextAlignmentOptions.Top,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -566), new Vector2(320, 76), false, true, 20);
        c.shapeCells = ShapeGrid(card, new Vector2(0.5f, 0), new Vector2(0, 80), 40, 5, out _);
    }

    // 3. 왼쪽 색 띠(IconBg = 용사 색, 카드 높이 전부) + 큰 초상화 / 오른쪽 이름 · [정예 버프] 알약 · [공격 형태] 알약 · 칸 그림
    static void HeroBanner(RectTransform card, HeroSelectCard c)
    {
        card.sizeDelta = new Vector2(1100, 260);
        CardBase(card, CARD2, out c.borderImage, 4);
        Image band = Img(card, "IconBg", BOX, Color.white);
        band.rectTransform.anchorMin = new Vector2(0, 0);
        band.rectTransform.anchorMax = new Vector2(0, 1);
        band.rectTransform.pivot = new Vector2(0, 0.5f);
        band.rectTransform.offsetMin = new Vector2(0, 0);
        band.rectTransform.offsetMax = new Vector2(280, 0);
        c.iconBgImage = band;
        c.thumImage = Img(band.transform, "Thum", null);
        c.thumImage.preserveAspect = true;
        c.thumImage.rectTransform.Center(0, 0, 220, 220);
        Image shade = Img(card, "Shade", BOX, new Color(0, 0, 0, 0.25f));
        shade.rectTransform.Stretch(280, 0, 0, 0);

        c.titleText = Text(card, "TitleText", "기사", 52, Color.white, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(316, -22), new Vector2(500, 70), true, false, 30);
        c.eliteBuffText = InfoRow(card, "EliteBuffTitle", "HeroSelect_EliteBuff", "정예 버프", "DescText", "공격력 +10%",
            new Vector2(316, -178), 160, 400, 66, true);
        // ↑ 정예 버프 = 아래 줄 (사용자: 공격 형태 위)
        c.attackFormText = InfoRow(card, "AttackFormTitle", "HeroSelect_AttackForm", "공격 형태", "AttackFormText", "물리 · 2명의 적을 동시 공격",
            new Vector2(316, -104), 160, 400, 66, true);
        c.shapeCells = ShapeGrid(card, new Vector2(1, 0.5f), new Vector2(-112, 0), 48, 6, out _);
    }

    // ================================================================
    // ③④ 용사 강화 · 미니언 강화 카드 (LevelUpContainer)
    // ================================================================
    [MenuItem("Tools/UI/LevelUpCanvas/Create Card Candidates (3)")]
    public static void BuildCardAll() => BuildSet(HeroBoostTarget.folder, CARD_FILES, "LevelUpContainer",
        new System.Action<RectTransform>[] { r => BuildCards(r, 0), r => BuildCards(r, 1), r => BuildCards(r, 2) }, "카드");

    static void BuildCards(RectTransform root, int style)
    {
        ContainerRect(root);
        Layout(root, style == 1, style == 1 ? 24 : style == 2 ? 20 : 26);
        for (int i = 0; i < 3; i++)
        {
            RectTransform card = Node(root, i == 0 ? "LevelUpCard" : $"LevelUpCard ({i})");
            var p = card.gameObject.AddComponent<LevelUpStatPanel>();
            switch (style)
            {
                case 0: CardRow(card, p); break;
                case 1: CardTall(card, p); break;
                default: CardCompact(card, p); break;
            }
        }
        Reroll(root, style == 1);
    }

    // 레벨 배지 (아이콘 아래 어두운 알약 + Lv 글씨)
    static TMP_Text LevelBadge(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float font)
    {
        Image badge = Img(parent, "LevelBadge", ROUND, new Color(0, 0, 0, 0.8f));
        badge.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        return Text(badge.transform, "LevelText", "Lv.2", font, Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, true, false);
    }

    // 1. 가로 카드 1060x230: 왼쪽 아이콘(+ Lv 배지) · 분류(카드 색) · 이름 · 설명 · 오른쪽 칸 그림(용사·정예 칸 카드만)
    static void CardRow(RectTransform card, LevelUpStatPanel p)
    {
        card.sizeDelta = new Vector2(1060, 230);
        CardBase(card, CARD, out p.borderImage);
        p.iconBgImage = IconBox(card, new Vector2(0, 0.5f), new Vector2(136, 0), 184, ROUND, out p.thumImage);
        p.levelText = LevelBadge(p.iconBgImage.transform, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(130, 46), 30);
        p.categoryText = Text(card, "CategoryText", "용사 강화", 28, GOLD, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(262, -22), new Vector2(400, 38), false, false);
        p.titleText = Text(card, "TitleText", "충전 가속", 46, Color.white, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(260, -58), new Vector2(560, 64), true, false, 28);
        p.descriptionText = Text(card, "DescText", "스킬 충전 시간 -10%", 34, SUB, TextAlignmentOptions.TopLeft,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(262, -126), new Vector2(560, 90), false, true, 22);
        p.shapeCells = ShapeGrid(card, new Vector2(1, 0.5f), new Vector2(-112, 0), 48, 6, out p.shapeGrid);
    }

    // 2. 세로 카드 360x600 3장: 위 색 띠(분류 글씨) · 큰 아이콘(정예 칸 카드는 같은 자리에 칸 그림) · Lv · 이름 · 설명
    static void CardTall(RectTransform card, LevelUpStatPanel p)
    {
        card.sizeDelta = new Vector2(360, 600);
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = CARD;
        bg.raycastTarget = true;
        // 위 색 띠 = borderImage (카드 색)
        p.borderImage = Img(card, "Border", BOX, Color.white);
        p.borderImage.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(360, 70));
        p.categoryText = Text(card, "CategoryText", "용사 강화", 30, Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(330, 46), true, false);
        p.iconBgImage = IconBox(card, new Vector2(0.5f, 1), new Vector2(0, -210), 220, "Button_Circle_01_White_Bg", out p.thumImage, 0.72f);
        p.levelText = LevelBadge(p.iconBgImage.transform, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(120, 44), 28);
        p.titleText = Text(card, "TitleText", "충전 가속", 40, Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -346), new Vector2(330, 60), true, false, 24);
        p.descriptionText = Text(card, "DescText", "스킬 충전 시간 -10%", 30, SUB, TextAlignmentOptions.Top,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -412), new Vector2(320, 100), false, true, 20);
        p.shapeCells = ShapeGrid(card, new Vector2(0.5f, 1), new Vector2(0, -210), 58, 6, out p.shapeGrid); // 정예 칸 추가 카드는 아이콘이 숨으므로 아이콘 자리에
    }

    // 3. 낮은 줄 1060x200: 왼쪽 색 줄(borderImage) · 아이콘 · 분류 + 이름 · 설명 · 칸 그림 · 오른쪽 큰 Lv
    static void CardCompact(RectTransform card, LevelUpStatPanel p)
    {
        card.sizeDelta = new Vector2(1060, 200);
        Image bg = card.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = CARD;
        bg.raycastTarget = true;
        p.borderImage = Img(card, "Border", ROUND, Color.white);
        p.borderImage.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(14, 170));
        p.iconBgImage = IconBox(card, new Vector2(0, 0.5f), new Vector2(118, 0), 150, ROUND, out p.thumImage);
        p.categoryText = Text(card, "CategoryText", "용사 강화", 26, GOLD, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(218, -18), new Vector2(400, 34), false, false);
        p.titleText = Text(card, "TitleText", "충전 가속", 42, Color.white, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(216, -50), new Vector2(520, 58), true, false, 26);
        p.descriptionText = Text(card, "DescText", "스킬 충전 시간 -10%", 30, SUB, TextAlignmentOptions.TopLeft,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(218, -112), new Vector2(520, 76), false, true, 20);
        p.shapeCells = ShapeGrid(card, new Vector2(1, 0.5f), new Vector2(-250, 0), 40, 5, out p.shapeGrid);
        Image lvBg = Img(card, "LevelBadge", ROUND, new Color(0, 0, 0, 0.45f));
        lvBg.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-90, 0), new Vector2(140, 90));
        p.levelText = Text(lvBg.transform, "LevelText", "Lv.2", 40, GOLD, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140, 90), true, false, 24);
    }

    // 미니언 강화 다시 뽑기 (미니언 강화 단계만 켜짐): 초록 버튼 + 횟수 알약(광고 아이콘·"2/2")
    static void Reroll(RectTransform root, bool floating)
    {
        Button btn = ArtButton(root, "MinionEnhanceRerollButton", "Button_01_Green", "HeroUpgrade_RerollButton", "다시 뽑기", 36, out TMP_Text label);
        RectTransform b = (RectTransform)btn.transform;
        b.sizeDelta = new Vector2(300, 120);
        label.rectTransform.Stretch(10, 50, 10, 6);
        Image price = Img(b, "PricePanel", ROUND, new Color(0, 0, 0, 0.6f));
        price.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(150, 40));
        var hl = price.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 6;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        Image ad = Img(price.transform, "AD", null);
        ad.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/Currency/Ad.png");
        ad.preserveAspect = true;
        ad.rectTransform.sizeDelta = new Vector2(30, 30);
        ad.gameObject.SetActive(false);
        TMP_Text count = Label(price.transform, "CountText", "2/2", 26, Color.white, TextAlignmentOptions.Center, false);
        count.rectTransform.sizeDelta = new Vector2(80, 40);
        if (floating) // 가로 카드 줄 → 버튼은 줄 아래에 따로
        {
            b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            b.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(300, 120));
        }
    }

    // ================================================================
    // ② 스탯 변화 화면 (StatChangeScreen) — (2026-12-11 사용자) 지금 모양과 상관없이 다른 형태 3종
    //   코드가 쓰는 이름·경로만 지킴: HeaderText(/LevelUpRewardPanel/RewardRow/ValueText) · Contents/{Title, NewSkill, Title (1), StatChangeText,
    //   LevelStep(BasicFrame_Chevron_01, Group/PreLvText·CurLvText), Stats(PreLvStat·CurLvStat), EliteBuffDesc} · StatChangeConfirmButton
    //   첫 레벨업(용사를 고른 Lv.1) = 코드가 PreLvText·화살표·PreLvStat을 숨김 / 새 스킬이 없는 레벨 = NewSkill·Title 숨김 / 스탯 줄이 많으면 Stats 높이가 늘어남
    // ================================================================
    [MenuItem("Tools/UI/LevelUpCanvas/Create Stat Change Candidates (3)")]
    public static void BuildStatAll()
    {
        // 예전 후보(1_Panel·2_LevelFirst·3_Compact) 정리
        foreach (string old in new[] { "LevelUpStat_1_Panel", "LevelUpStat_2_LevelFirst", "LevelUpStat_3_Compact" })
            AssetDatabase.DeleteAsset($"{StatChangeTarget.folder}/{old}.prefab");
        BuildSet(StatChangeTarget.folder, STAT_FILES, "StatChangeScreen",
            new System.Action<RectTransform>[] { BuildStatMedal, BuildStatSheet, BuildStatCompare, BuildStatBand, BuildStatTable, BuildStatSkill, BuildStatSkillBox }, "스탯 변화");
    }

    static RectTransform StatRoot(RectTransform root, float w, float h, float y)
    {
        root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(w, h));
        Image hit = root.gameObject.AddComponent<Image>(); // 바탕 없이 눌림만 (뒤로 새지 않게)
        hit.color = new Color(0, 0, 0, 0);
        hit.raycastTarget = true;
        return root;
    }

    static RectTransform VContents(RectTransform root, float w, float top, float spacing, bool reverse = false)
    {
        RectTransform c = Node(root, "Contents").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, top), new Vector2(w, 900));
        var vl = c.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = spacing;
        vl.reverseArrangement = reverse;
        vl.childAlignment = TextAnchor.UpperCenter;
        vl.childControlWidth = vl.childControlHeight = false;
        vl.childForceExpandWidth = vl.childForceExpandHeight = false;
        c.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return c;
    }

    // "레벨 업! Lv.N" + 보상 줄("레벨업 보상 [코인] +1"). rewardRight = 보상 줄을 제목 오른쪽 끝에 (아니면 제목 위)
    static TMP_Text Header(RectTransform root, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float font, Color color,
        TextAlignmentOptions align, bool rewardRight)
    {
        TMP_Text h = Text(root, "HeaderText", "레벨 업!", font, color, align, anchor, pivot, pos, size, true, false);
        RectTransform reward = Node(h.transform, "LevelUpRewardPanel");
        if (rewardRight)
            reward.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(440, 80));
        else
            reward.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(600, 80));
        if (rewardRight)
        {
            Image pill = Img(reward, "Bg", ROUND, new Color(0, 0, 0, 0.45f));
            pill.rectTransform.Stretch();
        }
        RectTransform row = Node(reward, "RewardRow").Stretch();
        var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 8;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        TMP_Text title = Label(row, "TitleText", "레벨업 보상", rewardRight ? 32 : 40, SUB, TextAlignmentOptions.Right, true);
        title.rectTransform.sizeDelta = new Vector2(rewardRight ? 200 : 240, 70);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.Key("LevelUp_Reward");
        Image coin = Img(row, "DiceCoinIcon", null);
        coin.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/Currency/DiceCoin.png");
        coin.preserveAspect = true;
        coin.rectTransform.sizeDelta = new Vector2(rewardRight ? 50 : 60, rewardRight ? 50 : 60);
        TMP_Text value = Label(row, "ValueText", "+1", rewardRight ? 44 : 52, GOLD, TextAlignmentOptions.Left, true);
        value.rectTransform.sizeDelta = new Vector2(90, 70);
        return h;
    }

    // 작은 묶음 제목 (금색 글씨 + 옆 줄). left = 왼쪽 정렬
    static RectTransform MiniTitle(RectTransform parent, string name, string key, string kr, float w, bool left, out TMP_Text text)
    {
        RectTransform t = Node(parent, name);
        t.sizeDelta = new Vector2(w, 50);
        text = Text(t, "TitleText", kr, 34, GOLD, left ? TextAlignmentOptions.Left : TextAlignmentOptions.Center,
            new Vector2(left ? 0 : 0.5f, 0.5f), new Vector2(left ? 0 : 0.5f, 0.5f), Vector2.zero, new Vector2(left ? w : 520, 50), true, false, 22);
        if (!left)
        {
            float lw = (w - 560) / 2;
            if (lw > 20)
            {
                Img(t, "LineL", "LineFrame_01_s_White", new Color(1, 0.83f, 0.35f, 0.35f)).rectTransform.Center(-(280 + lw / 2), 0, lw, 6);
                Img(t, "LineR", "LineFrame_01_s_White", new Color(1, 0.83f, 0.35f, 0.35f)).rectTransform.Center(280 + lw / 2, 0, lw, 6);
            }
        }
        if (!string.IsNullOrEmpty(key))
            text.Key(key);
        return t;
    }

    // 새 스킬 칸 (LevelUpNewSkillPanel). vertical = 위 아이콘 · 아래 이름·설명 (좁은 칸)
    static RectTransform NewSkill(RectTransform parent, Vector2 size, bool vertical, TMP_Text header, GameObject headerRoot, Color bgColor)
    {
        RectTransform n = Node(parent, "NewSkill");
        n.sizeDelta = size;
        Image bg = n.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = bgColor;
        var p = n.gameObject.AddComponent<LevelUpNewSkillPanel>();
        p.headerText = header;
        p.headerRoot = headerRoot;
        p.borderImage = Img(n, "Border", BORDER, Hex("33B5FD"));
        p.borderImage.rectTransform.Stretch(-6, -6, -6, -6);
        if (vertical)
        {
            p.iconBgImage = IconBox(n, new Vector2(0.5f, 1), new Vector2(0, -110), 170, ROUND, out p.thumImage);
            p.levelText = LevelBadge(p.iconBgImage.transform, new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(120, 42), 28);
            p.titleText = Text(n, "TitleText", "화염구", 40, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -214), new Vector2(size.x - 40, 56), true, false, 24);
            p.descText = Text(n, "DescText", "설명", 28, SUB, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -274), new Vector2(size.x - 40, size.y - 290), false, true, 18);
            return n;
        }
        float icon = size.y - 50;
        p.iconBgImage = IconBox(n, new Vector2(0, 0.5f), new Vector2(icon / 2 + 26, 0), icon, ROUND, out p.thumImage);
        p.levelText = LevelBadge(p.iconBgImage.transform, new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(icon * 0.7f, 42), 28);
        float x = icon + 56;
        p.titleText = Text(n, "TitleText", "화염구", 42, Color.white, TextAlignmentOptions.Left,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -22), new Vector2(size.x - x - 30, 58), true, false, 26);
        p.descText = Text(n, "DescText", "설명", 30, SUB, TextAlignmentOptions.TopLeft,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -84), new Vector2(size.x - x - 30, size.y - 100), false, true, 20);
        return n;
    }

    // 이전 / 지금 열 (첫 글씨 = 줄 템플릿). 정렬·색만 다르게
    static RectTransform Column(Transform stats, string name, float w, Color color, float font, TextAlignmentOptions align, float rowH = 52)
    {
        RectTransform col = Node(stats, name);
        col.sizeDelta = new Vector2(w, rowH);
        var vl = col.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.childAlignment = TextAnchor.UpperCenter;
        vl.childControlWidth = vl.childControlHeight = false;
        vl.childForceExpandWidth = vl.childForceExpandHeight = false;
        string[] rows = { "체력 100", "공격력 10", "방어력 5" };
        for (int i = 0; i < rows.Length; i++)
        {
            TMP_Text t = Label(col, $"Text_{i}", rows[i], font, color, align, false);
            t.rectTransform.sizeDelta = new Vector2(w - 40, rowH);
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        return col;
    }

    static RectTransform StatsBox(RectTransform parent, Vector2 size, float spacing, Color bg)
    {
        RectTransform s = Node(parent, "Stats");
        s.sizeDelta = size;
        if (bg.a > 0)
        {
            Image img = s.gameObject.AddComponent<Image>();
            img.sprite = Sp(BOX);
            img.type = Image.Type.Sliced;
            img.color = bg;
        }
        var hl = s.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(0, 0, 18, 18);
        hl.spacing = spacing;
        hl.childAlignment = TextAnchor.UpperCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        return s;
    }

    static GameObject Chevron(Transform parent, float size, float rotZ)
    {
        RectTransform c = Part(parent, "BasicFrame_Chevron_01", "BasicFrame_Chevron_01");
        foreach (TMP_Text old in c.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        Clean(c);
        c.Center(0, 0, size, size);
        c.localRotation = Quaternion.Euler(0, 0, rotZ);
        return c.gameObject;
    }

    static void ExtraText(RectTransform parent, float w)
    {
        TMP_Text extra = Text(parent, "StatChangeText", "", 36, Color.white, TextAlignmentOptions.Top,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(w, 70), false, true);
        extra.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        extra.gameObject.SetActive(false);
    }

    static TMP_Text EliteDesc(RectTransform parent, float w, TextAlignmentOptions align)
    {
        TMP_Text elite = Text(parent, "EliteBuffDesc", "정예 버프", 34, SUB, align,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(w, 56), false, true);
        elite.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        elite.gameObject.SetActive(false);
        return elite;
    }

    static void Confirm(RectTransform root, string prefab, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        Button ok = ArtButton(root, "StatChangeConfirmButton", prefab, "Nickname_Confirm", "확인", 50, out _);
        ok.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        ((RectTransform)ok.transform).Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
    }

    // ---------- 1. 메달: 판 없이, 빛줄기 + 큰 원형 메달 안 "Lv.3" (위 작은 Lv.2 ▼), 아래로 스탯 · 정예 버프 · 새 스킬 ----------
    static void BuildStatMedal(RectTransform root)
    {
        StatRoot(root, 1100, 1320, 440);
        Header(root, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 205), new Vector2(1000, 120), 96, GOLD, TextAlignmentOptions.Center, false);
        RectTransform c = VContents(root, 1000, 0, 18);

        RectTransform step = Node(c, "LevelStep");
        step.sizeDelta = new Vector2(1000, 400);
        Image rays = Img(step, "Rays", "ChestLight", new Color(1, 0.85f, 0.4f, 0.55f));
        rays.preserveAspect = true;
        rays.rectTransform.Center(0, -40, 640, 640);
        Image disc = Img(step, "Disc", "BasicFrame_Circle_H96_White_Bg", Hex("231F1C"));
        disc.rectTransform.Center(0, -50, 290, 290);
        Image ring = Img(step, "Ring", "BasicFrame_Circle_H96_White_Border", GOLD);
        ring.rectTransform.Center(0, -50, 300, 300);
        foreach (int side in new[] { -1, 1 })
        {
            Image star = Img(step, side < 0 ? "StarL" : "StarR", "Economy_Star_01_Yellow");
            star.preserveAspect = true;
            star.rectTransform.Center(side * 205, -100, 64, 64);
        }
        RectTransform group = Node(step, "Group").Stretch();
        Text(group, "PreLvText", "Lv.1", 42, SUB, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(300, 56), true, false);
        Text(group, "CurLvText", "Lv.2", 96, GOLD, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(280, 130), true, false, 50);
        GameObject chev = Chevron(step, 40, -90);
        ((RectTransform)chev.transform).anchoredPosition = new Vector2(0, 128);
        chev.transform.SetSiblingIndex(group.GetSiblingIndex()); // 글씨 뒤

        MiniTitle(c, "Title (1)", "LevelUp_StatChange", "스텟 변화", 900, false, out _);
        RectTransform stats = StatsBox(c, new Vector2(800, 210), 0, new Color(1, 1, 1, 0.06f));
        Column(stats, "PreLvStat", 400, SUB, 36, TextAlignmentOptions.Center);
        Column(stats, "CurLvStat", 400, Color.white, 36, TextAlignmentOptions.Center);
        EliteDesc(c, 900, TextAlignmentOptions.Top);
        ExtraText(c, 900);
        RectTransform title = MiniTitle(c, "Title", null, "1단계 스킬 개방!", 900, false, out TMP_Text skillHeader);
        NewSkill(c, new Vector2(900, 200), false, skillHeader, title.gameObject, Hex("1E2A33"));

        Confirm(root, "Button_01_Orange", new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(520, 120));
    }

    // ---------- 2. 아래 시트: 화면 아래에서 올라온 넓은 판, 왼쪽 큰 레벨 칸 · 오른쪽 스탯 · 아래 새 스킬 가로 ----------
    static void BuildStatSheet(RectTransform root)
    {
        StatRoot(root, 1242, 1330, 330);
        Image sheet = Img(root, "Sheet", BOX, Hex("1E1D1C"), true);
        sheet.rectTransform.Stretch(0, -200, 0, 0); // 화면 아래 밖까지
        Image accent = Img(root, "Accent", null, GOLD);
        accent.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(1242, 8));
        Image grab = Img(root, "Grabber", ROUND, new Color(1, 1, 1, 0.25f));
        grab.rectTransform.Top(0, -22, 120, 10);

        Header(root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -46), new Vector2(1142, 100), 72, Color.white, TextAlignmentOptions.Left, true);

        RectTransform c = Node(root, "Contents").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(1142, 900));

        // 왼쪽 레벨 칸 (세로: Lv.2 / ▼ / Lv.3)
        RectTransform step = Node(c, "LevelStep").Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(330, 420));
        Image lvBg = Img(step, "Bg", "BasicFrame_Gradient_01_White", new Color(1, 0.75f, 0.25f, 0.35f));
        lvBg.type = Image.Type.Sliced;
        lvBg.rectTransform.Stretch();
        Image lvBorder = Img(step, "Border", BORDER, new Color(1, 0.83f, 0.35f, 0.8f));
        lvBorder.rectTransform.Stretch(-4, -4, -4, -4);
        RectTransform group = Node(step, "Group").Stretch();
        Text(group, "PreLvText", "Lv.1", 52, SUB, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(300, 70), true, false);
        Text(group, "CurLvText", "Lv.2", 100, GOLD, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(310, 140), true, false, 50);
        GameObject chev = Chevron(step, 56, -90);
        ((RectTransform)chev.transform).anchoredPosition = new Vector2(0, 40);
        chev.transform.SetSiblingIndex(group.GetSiblingIndex());

        // 오른쪽 스탯 (줄이 늘면 아래로 커짐, 정예 버프 설명은 그 아래 고정 자리 → 6줄까지 여유)
        RectTransform statTitle = MiniTitle(c, "Title (1)", "LevelUp_StatChange", "스텟 변화", 780, true, out _);
        statTitle.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(362, 0), new Vector2(780, 50));
        RectTransform stats = StatsBox(c, new Vector2(780, 360), 0, Hex("2A2827"));
        stats.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(362, -60), new Vector2(780, 360));
        Column(stats, "PreLvStat", 340, SUB, 36, TextAlignmentOptions.Left);
        Column(stats, "CurLvStat", 400, Color.white, 38, TextAlignmentOptions.Left);
        TMP_Text elite = EliteDesc(c, 780, TextAlignmentOptions.TopLeft);
        elite.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(362, -440), new Vector2(780, 56));

        // 아래 새 스킬 (가로 전체)
        RectTransform title = MiniTitle(c, "Title", null, "1단계 스킬 개방!", 1142, true, out TMP_Text skillHeader);
        title.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -540), new Vector2(1142, 50));
        RectTransform skill = NewSkill(c, new Vector2(1142, 210), false, skillHeader, title.gameObject, Hex("272A30"));
        skill.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -600), new Vector2(1142, 210));
        ExtraText(c, 1142);
        ((RectTransform)c.Find("StatChangeText")).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -830), new Vector2(1142, 70));

        Confirm(root, "Button_01_Yellow", new Vector2(0.5f, 1), new Vector2(0, -1090), new Vector2(1142, 120));
    }

    // ---------- 3. 이전/지금 카드 비교: 회색 "이전" 카드 ▶ 금테 "지금" 카드 나란히 (첫 레벨업 = 지금 카드만 가운데) ----------
    //   Contents = 아래에서 위로 쌓는 세로 줄(reverseArrangement) → 위에 놓이는 LevelStep(카드 머리 글씨)이 카드 바탕보다 나중에 그려짐
    static void BuildStatCompare(RectTransform root)
    {
        StatRoot(root, 1100, 1120, 440);
        Header(root, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 205), new Vector2(1000, 120), 90, Color.white, TextAlignmentOptions.Center, false);
        RectTransform c = VContents(root, 1040, 0, 26, true);
        const float CARD = 440, GAP = 90, HEAD = 96, SP = 26;

        // (아래 → 위 순서로 만듦) 새 스킬 · 제목 · 추가 글씨 · 정예 버프 · 스탯 카드 · 레벨 머리
        RectTransform title = Node(c, "Title");
        RectTransform skill = NewSkill(c, new Vector2(1000, 220), false, null, title.gameObject, Hex("262628"));
        skill.SetSiblingIndex(0);
        title.sizeDelta = new Vector2(1000, 60);
        RectTransform band = Part(title, "Title_Tapered_01_Dark", "TitleBg");
        foreach (TMP_Text old in band.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        Clean(band);
        band.Center(0, 0, 520, 66);
        TMP_Text skillHeader = Text(title, "TitleText", "1단계 스킬 개방!", 38, Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(440, 56), true, false, 24);
        skill.GetComponent<LevelUpNewSkillPanel>().headerText = skillHeader;
        ExtraText(c, 1000);
        EliteDesc(c, 1000, TextAlignmentOptions.Top);
        // "스텟 변화" 제목은 이 모양에선 안 보임 (카드 머리가 대신) — 이름만 유지
        RectTransform statTitle = MiniTitle(c, "Title (1)", "LevelUp_StatChange", "스텟 변화", 1000, false, out _);
        statTitle.gameObject.SetActive(false);

        RectTransform stats = StatsBox(c, new Vector2(1040, 200), GAP, new Color(0, 0, 0, 0));
        CompareColumn(stats, "PreLvStat", CARD, SUB, Hex("2B2A2A"), Hex("5A5552"), HEAD + SP);
        CompareColumn(stats, "CurLvStat", CARD, Color.white, Hex("2E2718"), GOLD, HEAD + SP);

        RectTransform step = Node(c, "LevelStep");
        step.sizeDelta = new Vector2(1040, HEAD);
        RectTransform group = Node(step, "Group").Stretch();
        var gl = group.gameObject.AddComponent<HorizontalLayoutGroup>();
        gl.spacing = GAP;
        gl.childAlignment = TextAnchor.MiddleCenter;
        gl.childControlWidth = gl.childControlHeight = false;
        gl.childForceExpandWidth = gl.childForceExpandHeight = false;
        TMP_Text pre = Label(group, "PreLvText", "Lv.1", 54, SUB, TextAlignmentOptions.Center, true);
        pre.rectTransform.sizeDelta = new Vector2(CARD, HEAD);
        TMP_Text cur = Label(group, "CurLvText", "Lv.2", 60, GOLD, TextAlignmentOptions.Center, true);
        cur.rectTransform.sizeDelta = new Vector2(CARD, HEAD);
        // 가운데 화살표 배지 (두 카드 사이)
        RectTransform badge = Node(step, "BasicFrame_Chevron_01");
        badge.Center(0, -120, 84, 84);
        Image bd = Img(badge, "Disc", "BasicFrame_Circle_H96_White_Bg", GOLD);
        bd.rectTransform.Stretch();
        GameObject arrow = Chevron(badge, 40, 0);
        arrow.name = "Arrow";
        Image arrowImg = arrow.GetComponentInChildren<Image>();
        if (arrowImg != null)
            foreach (Image i in arrow.GetComponentsInChildren<Image>())
                i.color = Hex("2E2718");

        Confirm(root, "Button_01_Blue", new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(460, 120));
    }

    // ---------- (2026-12-11 사용자) 처음 모양(어두운 판 + 장식 테두리 + 장식 줄 제목)을 바탕으로 다른 형태 3종 ----------
    static void PanelRoot(RectTransform root, float w, float h)
    {
        root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), new Vector2(0, 487), new Vector2(w, h));
        Image bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = PANEL;
        bg.raycastTarget = true;
        RectTransform frame = Part(root, "Popup_Box_01_DecoBorder", "Border").Stretch();
        Clean(frame);
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
    }

    // 처음 모양의 제목: 가운데 흰 글씨 + 아래 장식 줄
    static RectTransform DecoTitle(RectTransform parent, string name, string key, string kr, float w, out TMP_Text text, float font = 46)
    {
        RectTransform t = Node(parent, name);
        t.sizeDelta = new Vector2(w, 78);
        text = Text(t, "TitleText", kr, font, Color.white, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(650, 62), true, false, 26);
        Image deco = Img(t, "TitleBg", "Title_LineDeco_01_s_White", Hex("BDB0AA"));
        deco.preserveAspect = true;
        deco.rectTransform.Center(0, -28, 330, 28);
        if (!string.IsNullOrEmpty(key))
            text.Key(key);
        return t;
    }

    static RectTransform Spacer(RectTransform parent, float h)
    {
        RectTransform s = Node(parent, "Space");
        s.sizeDelta = new Vector2(10, h);
        return s;
    }

    // D. 레벨 띠: 판 안 맨 위 금색 띠에 "Lv.2 ▶ Lv.3" 크게 → 스텟 변화 → 정예 버프 → 새 스킬
    static void BuildStatBand(RectTransform root)
    {
        PanelRoot(root, 1100, 1140);
        Header(root, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1000, 120), 90, Color.white, TextAlignmentOptions.Center, false);
        RectTransform c = VContents(root, 1000, -40, 20);

        RectTransform step = Node(c, "LevelStep");
        step.sizeDelta = new Vector2(1000, 150);
        Image band = Img(step, "Band", "BasicFrame_Gradient_01_White", new Color(1, 0.78f, 0.3f, 0.45f));
        band.type = Image.Type.Sliced;
        band.rectTransform.Stretch();
        Image edge = Img(step, "BandBorder", BORDER, new Color(1, 0.83f, 0.35f, 0.9f));
        edge.rectTransform.Stretch(-4, -4, -4, -4);
        GameObject chev = Chevron(step, 64, 0);
        RectTransform group = Node(step, "Group").Stretch();
        Text(group, "PreLvText", "Lv.1", 66, SUB, TextAlignmentOptions.Right,
            new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(-70, 0), new Vector2(380, 110), true, false);
        Text(group, "CurLvText", "Lv.2", 84, GOLD, TextAlignmentOptions.Left,
            new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(380, 120), true, false, 50);

        DecoTitle(c, "Title (1)", "LevelUp_StatChange", "스텟 변화", 1000, out _);
        RectTransform stats = StatsBox(c, new Vector2(900, 210), 0, new Color(0, 0, 0, 0.3f));
        Column(stats, "PreLvStat", 450, SUB, 38, TextAlignmentOptions.Center);
        Column(stats, "CurLvStat", 450, Color.white, 38, TextAlignmentOptions.Center);
        EliteDesc(c, 920, TextAlignmentOptions.Top);
        ExtraText(c, 900);
        RectTransform title = DecoTitle(c, "Title", null, "1단계 스킬 개방!", 1000, out TMP_Text skillHeader);
        NewSkill(c, new Vector2(920, 230), false, skillHeader, title.gameObject, Hex("2E2A2E"));

        Confirm(root, "Button_01_Blue", new Vector2(0.5f, 0), new Vector2(0, -20), new Vector2(340, 116));
    }

    // E. 표: "스텟 변화" 아래 한 덩어리 표 — 머리 줄(Lv.2 | ▶ | Lv.3)이 두 열 바로 위에 붙음 → 정예 버프 → 새 스킬
    static void BuildStatTable(RectTransform root)
    {
        PanelRoot(root, 1100, 1140);
        Header(root, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1000, 120), 90, Color.white, TextAlignmentOptions.Center, false);
        RectTransform c = VContents(root, 1000, -40, 0);
        const float W = 900, COL = 450;

        DecoTitle(c, "Title (1)", "LevelUp_StatChange", "스텟 변화", 1000, out _);
        Spacer(c, 16);
        // 표 머리 줄 (어두운 띠, 열 바로 위)
        RectTransform step = Node(c, "LevelStep");
        step.sizeDelta = new Vector2(W, 84);
        Image head = Img(step, "Head", BOX, Hex("3A3632"));
        head.rectTransform.Stretch();
        Image headLine = Img(step, "HeadLine", null, new Color(1, 0.83f, 0.35f, 0.6f));
        headLine.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(W - 20, 3));
        GameObject chev = Chevron(step, 44, 0);
        RectTransform group = Node(step, "Group").Stretch();
        Text(group, "PreLvText", "Lv.1", 44, SUB, TextAlignmentOptions.Center,
            new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(COL / 2, 0), new Vector2(COL - 60, 70), true, false);
        Text(group, "CurLvText", "Lv.2", 50, GOLD, TextAlignmentOptions.Center,
            new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-COL / 2, 0), new Vector2(COL - 60, 70), true, false);
        // 표 몸통 (가운데 세로줄)
        RectTransform stats = StatsBox(c, new Vector2(W, 200), 0, Hex("1C1B1B"));
        Image div = Img(stats, "Divider", null, new Color(1, 1, 1, 0.12f));
        div.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        div.rectTransform.anchorMin = new Vector2(0.5f, 0);
        div.rectTransform.anchorMax = new Vector2(0.5f, 1);
        div.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        div.rectTransform.offsetMin = new Vector2(-1.5f, 14);
        div.rectTransform.offsetMax = new Vector2(1.5f, -14);
        Column(stats, "PreLvStat", COL, SUB, 36, TextAlignmentOptions.Center);
        Column(stats, "CurLvStat", COL, Color.white, 38, TextAlignmentOptions.Center);
        Spacer(c, 14);
        EliteDesc(c, 920, TextAlignmentOptions.Top);
        ExtraText(c, 900);
        Spacer(c, 20);
        RectTransform title = DecoTitle(c, "Title", null, "1단계 스킬 개방!", 1000, out TMP_Text skillHeader);
        Spacer(c, 12);
        NewSkill(c, new Vector2(920, 230), false, skillHeader, title.gameObject, Hex("2E2A2E"));

        Confirm(root, "Button_01_Blue", new Vector2(0.5f, 0), new Vector2(0, -20), new Vector2(340, 116));
    }

    // F. 스킬 강조: 새 스킬을 위에 큰 세로 카드(빛 테두리)로 → 작은 "Lv.2 ▶ Lv.3" 알약 → 작은 스탯 → 정예 버프. 넓은 초록 확인
    static void BuildStatSkill(RectTransform root) => BuildStatSkill(root, false);
    static void BuildStatSkillBox(RectTransform root) => BuildStatSkill(root, true);

    // (2026-12-15 사용자) 스탯 = CurLvStat 한 열만 (PreLvStat 없음 → LevelUpCanvas가 "공격력 10 > 12" 한 줄로 채움)
    static void BuildStatSkill(RectTransform root, bool box)
    {
        PanelRoot(root, 1100, 1140);
        Header(root, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1000, 120), 90, Color.white, TextAlignmentOptions.Center, false);
        RectTransform c = VContents(root, 1000, -36, 14);

        RectTransform title = DecoTitle(c, "Title", null, "1단계 스킬 개방!", 1000, out TMP_Text skillHeader, 50);
        RectTransform skill = NewSkill(c, new Vector2(620, 400), true, skillHeader, title.gameObject, Hex("2B2833"));
        Image glow = Img(skill, "Glow", "CardFrame_02_White_FocusGlow", new Color(0.4f, 0.75f, 1f, 0.7f));
        glow.rectTransform.Stretch(-30, -30, -30, -30);
        glow.transform.SetAsFirstSibling();

        RectTransform statTitle = DecoTitle(c, "Title (1)", "LevelUp_StatChange", "스텟 변화", 1000, out _, 40);
        statTitle.gameObject.SetActive(false); // (2026-12-11 사용자) "스텟 변화" 굵은 제목 없음 — 이름만 유지
        Spacer(c, 6);
        RectTransform step = Node(c, "LevelStep");
        step.sizeDelta = new Vector2(460, 70);
        Image pill = Img(step, "Pill", ROUND, new Color(0, 0, 0, 0.5f));
        pill.rectTransform.Stretch();
        GameObject chev = Chevron(step, 34, 0);
        RectTransform group = Node(step, "Group").Stretch();
        Text(group, "PreLvText", "Lv.1", 40, SUB, TextAlignmentOptions.Right,
            new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(180, 60), true, false);
        Text(group, "CurLvText", "Lv.2", 44, GREEN, TextAlignmentOptions.Left,
            new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(180, 60), true, false);
        if (box)
        {
            // G: 어두운 판 안, 왼쪽 정렬 한 줄
            RectTransform stats = StatsBox(c, new Vector2(860, 220), 0, new Color(0, 0, 0, 0.45f));
            stats.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 0, 18, 18);
            Column(stats, "CurLvStat", 780, Color.white, 46, TextAlignmentOptions.Left, 62);
        }
        else
        {
            // F: 판 없이 가운데 한 줄 (2026-12-15 사용자: 이전·지금 두 열 → "공격력 10 > 12" 한 줄, 글씨 크게)
            RectTransform stats = StatsBox(c, new Vector2(900, 190), 0, new Color(0, 0, 0, 0));
            stats.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 0, 4, 4);
            Column(stats, "CurLvStat", 900, Color.white, 48, TextAlignmentOptions.Center, 62);
        }
        EliteDesc(c, 920, TextAlignmentOptions.Top);
        ExtraText(c, 900);

        Confirm(root, "Button_01_Green", new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(940, 110));
    }

    // 비교 카드 한 열: 바탕·테두리는 열의 첫 자식(줄 배치 제외) → 열이 숨으면 같이 숨음, 위로 headExtend만큼 늘려 레벨 머리 글씨를 감쌈
    static void CompareColumn(RectTransform stats, string name, float w, Color textColor, Color bg, Color border, float headExtend)
    {
        RectTransform col = Column(stats, name, w, textColor, 38, TextAlignmentOptions.Center);
        var vl = col.GetComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(0, 0, 6, 26);
        col.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Image card = Img(col, "CardBg", BOX, bg);
        card.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        card.rectTransform.Stretch(0, 0, 0, -headExtend);
        card.transform.SetAsFirstSibling();
        Image line = Img(card.transform, "CardBorder", BORDER, border);
        line.rectTransform.Stretch(-5, -5, -5, -5);
        Image sep = Img(card.transform, "HeadLine", null, new Color(border.r, border.g, border.b, 0.4f));
        sep.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -headExtend + 14), new Vector2(w - 60, 3));
    }

    // ================================================================
    // 미리보기 예시
    // ================================================================
    static string T(string key, string fallback)
    {
        try
        {
            string s = TranslateManager.GetText(key);
            return string.IsNullOrEmpty(s) || s.StartsWith("*") ? fallback : s;
        }
        catch { return fallback; }
    }

    // 화면 공용(어두운 바탕 + SubText 자리, 둘 다 씬 그대로라 후보에 없음)
    static void Backdrop(GameObject go, string subKey, string subKr)
    {
        Transform screen = go.transform.parent;
        if (screen == null)
            return;
        Image dim = Img(screen, "SampleDim", null, new Color(0.03f, 0.03f, 0.04f, 1));
        dim.rectTransform.Stretch();
        dim.transform.SetAsFirstSibling();
        if (subKey != null)
        {
            TMP_Text sub = Label(screen, "SampleSubText", T(subKey, subKr), 46, Color.white, TextAlignmentOptions.Center, true);
            sub.rectTransform.Center(0, 541, 1000, 70);
        }
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
                tt.text.text = T(tt.key, tt.text.text);
    }

    static AbilityData Ability(string path) => AssetDatabase.LoadAssetAtPath<AbilityData>($"Assets/Resources/SlimeGrowth/{path}.asset");

    static readonly Vector2Int[][] SAMPLE_TILES =
    {
        new[] { new Vector2Int(-1, 0), new Vector2Int(1, 0) },
        new[] { new Vector2Int(0, -1), new Vector2Int(1, 1) },
        new[] { new Vector2Int(-1, -1), new Vector2Int(-1, 1) },
    };

    public static void FillHeroSample(GameObject go)
    {
        Backdrop(go, "LevelUp_Sub_Hero", "동경하는 용사를 선택하세요");
        string[] heroes = { "Hero/HeroKnight", "Hero/HeroFireMage", "Hero/HeroRanger" };
        var cards = go.GetComponentsInChildren<HeroSelectCard>(true);
        for (int i = 0; i < cards.Length && i < heroes.Length; i++)
        {
            AbilityData data = Ability(heroes[i]);
            if (data == null)
                continue;
            try { cards[i].Set(data, SAMPLE_TILES[i]); }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[LevelUpCanvas] 용사 카드 예시 실패: {e.Message}");
                cards[i].titleText.text = data.rawTitle;
                cards[i].thumImage.sprite = data.thum;
            }
        }
    }

    public static void FillCardSample(GameObject go, bool minion)
    {
        Backdrop(go, minion ? "LevelUp_Sub_Minion" : "LevelUp_Sub_HeroBoost", minion ? "강화할 미니언을 선택하세요" : "용사를 강화하세요");
        var cards = go.GetComponentsInChildren<LevelUpStatPanel>(true);
        Transform reroll = go.transform.Find("MinionEnhanceRerollButton");
        if (reroll != null)
            reroll.gameObject.SetActive(minion);
        if (!minion)
        {
            // 용사 강화: 충전 가속 Lv.2 / 정예 칸 추가(아이콘 대신 칸 그림) / 에너지 보유 증가 NEW
            Try(() => cards[0].SetData(Ability("HeroBoost/HeroChargeTime"), 2));
            // 정예 칸 추가: 실행 중엔 SetExpandData (에디터엔 슬라임이 없어 중간에 멈춤 → 칸 그림만 직접)
            AbilityData expand = Ability("SlimeBuffTileExpand");
            Try(() => cards[1].SetData(expand, 1));
            cards[1].descriptionText.text += $"\n{string.Format(T("LevelUp_ExtraTile", "추가 칸: {0}"), T("Dir.Down", "아래"))}";
            if (cards[1].iconBgImage != null)
                cards[1].iconBgImage.gameObject.SetActive(false);
            if (cards[1].shapeGrid != null)
            {
                cards[1].shapeGrid.SetActive(true);
                for (int i = 0; i < 9; i++)
                {
                    if (i == 4)
                        continue;
                    var o = new Vector2Int(i % 3 - 1, i / 3 - 1);
                    cards[1].shapeCells[i].color = o == new Vector2Int(0, 1) ? cards[1].expandColor
                        : System.Array.IndexOf(SAMPLE_TILES[0], o) >= 0 ? new Color(1f, 0.85f, 0.3f, 0.6f) : cards[1].shapeEmptyColor;
                }
            }
            Try(() => cards[2].SetData(Ability("HeroBoost/HeroEnergyMax"), 1));
            return;
        }
        // 미니언 강화: 장착 순서 앞 3종 × 공격력·공속·강적 피해 (세 번째 = 행운 ×2 금색)
        var minions = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && GameSetting.IsUsedMinion(m.key))
            .OrderBy(m => GameSetting.GetMinionOrder(m.key)).Take(3).ToList();
        StatType[] stats = { StatType.AttackPower, StatType.AttackSpeed, StatType.EliteBossDamage };
        for (int i = 0; i < cards.Length && i < minions.Count; i++)
        {
            int amount = i == 2 ? MinionEnhanceSystem.LUCKY_AMOUNT : 1;
            int idx = i;
            Try(() =>
            {
                AbilityData card = AbilityData.CreateMinionEnhanceCard(minions[idx].key, stats[idx], amount);
                MinionEnhanceSystem.TryGetInfo(stats[idx], out MinionEnhanceSystem.StatInfo info);
                card.title = $"{T($"Minion.{minions[idx].key}", minions[idx].key)} {info.Name}{(amount > 1 ? $" ×{amount}" : "")}";
                card.thum = minions[idx].thum;
                cards[idx].SetData(card, idx + amount);
            });
        }
    }

    static void Try(System.Action a)
    {
        try { a(); }
        catch (System.Exception e) { Debug.LogWarning($"[LevelUpCanvas] 예시 채우기 실패: {e.Message}"); }
    }

    public static void FillStatSample(GameObject go)
    {
        Backdrop(go, "LevelUp_HeroStronger", "용사가 강해졌어요!");
        Transform h = go.transform.Find("HeaderText");
        if (h != null)
            h.GetComponent<TMP_Text>().text = T("LevelUp_Header", "레벨 업!");
        var skill = go.GetComponentInChildren<LevelUpNewSkillPanel>(true);
        AbilityData heroData = Ability("Hero/HeroFireMage");
        var hero = heroData != null ? heroData.prefab as HeroSlimeAbility : null;
        if (skill != null)
        {
            skill.headerText.text = string.Format(T("LevelUp_SkillOpened", "{0} 개방!"), string.Format(T("Hero_Tier", "{0}단계"), 2) + " 스킬");
            skill.levelText.text = string.Format(T("Hero_Tier", "{0}단계"), 2);
            skill.titleText.text = "화염 폭풍";
            skill.descText.text = "주변 적에게 공격력의 300% 화염 피해\n투지 1개 소모";
            Try(() =>
            {
                if (hero == null)
                    return;
                skill.titleText.text = hero.GetSkillName(1);
                skill.descText.text = LevelUpNewSkillPanel.GetDetailText(hero, 1);
                skill.thumImage.sprite = hero.GetSkillIcon(1);
                Color c = hero.energyColor;
                c.a = 1;
                skill.borderImage.color = c;
                skill.iconBgImage.color = c;
            });
            if (skill.thumImage.sprite == null && heroData != null)
                skill.thumImage.sprite = heroData.thum;
        }
        Transform contents = go.transform.Find("Contents");
        if (contents == null)
            return;
        SetText(contents, "LevelStep/Group/PreLvText", "Lv.2");
        SetText(contents, "LevelStep/Group/CurLvText", "Lv.3");
        string[] pre = { "체력 150", "공격력 24", "방어력 6" };
        string[] cur = { "체력 <color=#7CFF6B>180</color>", "공격력 <color=#7CFF6B>28</color>", "방어력 6" };
        if (contents.Find("Stats/PreLvStat") != null)
        {
            FillColumn(contents.Find("Stats/PreLvStat"), pre);
            FillColumn(contents.Find("Stats/CurLvStat"), cur);
        }
        else // 한 줄 모양 (F·G)
            FillColumn(contents.Find("Stats/CurLvStat"), new[]
            {
                InGame.LevelUpCanvas.FormatOneLine(new InGame.LevelUpCanvas.StatRow("체력", "150", "180")),
                InGame.LevelUpCanvas.FormatOneLine(new InGame.LevelUpCanvas.StatRow("공격력", "24", "28")),
                "방어력 6",
            });
        Transform elite = contents.Find("EliteBuffDesc");
        if (elite != null)
        {
            elite.gameObject.SetActive(true);
            elite.GetComponent<TMP_Text>().text = "정예 버프: 정예 칸 미니언 공격력 10% → <color=#7CFF6B>13%</color>";
        }
    }

    static void SetText(Transform root, string path, string text)
    {
        Transform t = root.Find(path);
        if (t != null)
            t.GetComponent<TMP_Text>().text = text;
    }

    static void FillColumn(Transform col, string[] rows)
    {
        if (col == null)
            return;
        int r = 0;
        foreach (Transform child in col) // 줄 글씨만 (카드 바탕 등 건너뜀)
            if (r < rows.Length && child.TryGetComponent(out TMP_Text t))
                t.text = rows[r++];
    }
}
