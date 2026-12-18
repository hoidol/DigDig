using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-17 사용자) 전리품 창 카드 합성 표시 후보 3종 — 고르면 자동 합성되는 아이템·등급이 잘 보이게
//   교체 = LootCanvas/Panel 아래 Cards (UI Picker parts, 창 틀·제목·다시 뽑기 버튼은 그대로)
//   (2026-12-17 사용자) 전리품 창엔 보유 아이템 안 보임 (보유 영역 삭제 = 메뉴 Tools/InGame/Remove Owned Items From Loot Canvas)
//   공통: 카드 3장(340×680, 지금 씬과 같은 자리) + 합성될 때 결과 등급 색 테두리 깜빡임(mergeGlow)
//   1_Band    : 설명 자리 → 합성 띠 ("합성!" 배지 + 결과 아이콘 + 등급·이름)
//   2_Result  : 카드 전체가 결과 아이템으로 바뀜 (위 리본 "합성!" + 아이콘 아래 [보유 재료 + 이 아이템] 알약)
//   3_Formula : 설명 자리 → [보유 재료] + [이 아이템] = [결과] 공식 + "{이름} 합성", 오른쪽 위 "합성!" 꼬리표
//               (2026-12-17 사용자) 3번 선택, 공식 아이콘을 누르면 그 아이템 설명 창(LootCanvas.OnClickItemInfo)
//   카드 합성 표시 필드 = ItemShopCard (merge*), 미리보기 계산 = ItemShop.GetMergePreview
// 비교·적용 = Tools/UI/UI Picker "전리품 카드 합성 표시" (InGame / MultiGame 씬의 LootCanvas)
public static class LootCardMergeCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/LootCardMerge";
    public const string MERGE_VIEW = "MergeView"; // LootCanvasRestyleBuilder가 이 카드는 건드리지 않음
    const string PANEL_PATH = "LootCanvas/Panel";
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";
    const string BORDER = "Popup_Box_01~03_White_Border";
    const float CARD_W = 340, CARD_H = 680;

    static readonly Color CARD = Hex("2A2828");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color DARK = Hex("161414");

    static readonly (string file, string label)[] FILES =
    {
        ("LootCardMerge_1_Band", "1. 설명 자리 → 합성 띠 (배지 + 결과 아이콘·등급·이름)"),
        ("LootCardMerge_2_Result", "2. 카드가 결과 아이템으로 바뀜 (리본 + 재료 알약)"),
        ("LootCardMerge_3_Formula", "3. [보유 재료] + [이 아이템] = [결과] 공식"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "전리품 카드 합성 표시 (LootCanvas 카드·보유 칸)",
        id = "LootCardMerge",
        scenePath = PANEL_PATH,
        parts = new[] { "Cards" }, // (2026-12-17 사용자) 전리품 창엔 보유 아이템 영역 없음 → 카드만
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "[씬에 적용] = 열린 씬(InGame / MultiGame) LootCanvas/Panel의 카드·보유 칸 교체 + LootCanvas 연결(cards·slots·보유 수) 다시 잡기. 씬 저장은 직접.",
    };

    enum Style { Band, Result, Formula }

    [MenuItem("Tools/UI/LootCanvas/Create Card Merge Candidates (3)")]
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
            SavePart(scene, $"{FOLDER}/{FILES[0].file}.prefab", "LootPanelParts", r => Build(r, Style.Band));
            SavePart(scene, $"{FOLDER}/{FILES[1].file}.prefab", "LootPanelParts", r => Build(r, Style.Result));
            SavePart(scene, $"{FOLDER}/{FILES[2].file}.prefab", "LootPanelParts", r => Build(r, Style.Formula));
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[LootCardMerge] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    // 루트 = 창 Panel(1160×1460)을 꽉 채우는 빈 판 → 자식 위치는 Panel 위 기준 (지금 씬과 같은 자리)
    static void Build(RectTransform root, Style style)
    {
        root.Stretch();
        RectTransform cards = Node(root, "Cards").Top(0, -200, 1080, CARD_H);
        var hl = cards.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 30;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        for (int i = 0; i < 3; i++)
            Card(cards, i, style);
    }

    // ================= 카드 =================
    static void Card(RectTransform row, int i, Style style)
    {
        RectTransform card = Node(row, i == 0 ? "ItemShopCard" : $"ItemShopCard ({i})");
        card.sizeDelta = new Vector2(CARD_W, CARD_H);
        var p = card.gameObject.AddComponent<ItemShopCard>();
        Image bg = card.gameObject.AddComponent<Image>(); // 카드 누름 = 설명 창 (Raycast Target)
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = CARD;

        // 합성될 때 결과 등급 색 깜빡임 (카드 밖으로 살짝)
        p.mergeGlow = Img(card, "MergeGlow", BORDER, Color.white);
        p.mergeGlow.rectTransform.Stretch(-14, -14, -14, -14);
        p.mergeGlow.gameObject.SetActive(false);
        Image border = Img(card, "Border", BORDER, Color.white);
        border.rectTransform.Stretch(-5, -5, -5, -5);
        p.gradeImage = border;

        RectTransform content = Node(card, "Content").Stretch();
        p.contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        Image iconBg = Img(content, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        iconBg.rectTransform.Top(0, -36, 220, 220);
        p.thumImage = Img(iconBg.transform, "Thum", null);
        p.thumImage.preserveAspect = true;
        p.thumImage.rectTransform.Center(0, 0, 163, 163);
        p.gradeText = Text(content, "GradeText", "레어", 28, GOLD, -266, 310, 36, false, 18);
        p.nameText = Text(content, "NameText", "아이템 이름", 40, Color.white, -304, 310, 60, true, 24);
        Image line = Img(content, "Line", "LineFrame_01_s_White", new Color(1, 1, 1, 0.2f));
        line.rectTransform.Top(0, -370, 260, 5);
        p.descText = Text(content, "DescText", "아이템 설명", 28, SUB, -388, 304, 150, false, 18);
        p.descText.alignment = TextAlignmentOptions.Top;

        // 합성 표시 (카드 전체를 덮는 빈 판, 꺼 둠 → 합성될 때만 켜짐)
        RectTransform view = Node(card, MERGE_VIEW).Stretch();
        p.mergeObj = view.gameObject;
        switch (style)
        {
            case Style.Band: BuildBand(p, view); p.hideOnMerge = new[] { p.descText.gameObject, line.gameObject }; break;
            case Style.Result: BuildResult(p, view); p.showResultInfo = true; break;
            case Style.Formula: BuildFormula(p, view); p.hideOnMerge = new[] { p.descText.gameObject, line.gameObject }; break;
        }
        if (style != Style.Formula)
            NoRaycast(view.gameObject);
        else
            foreach (Graphic g in view.GetComponentsInChildren<Graphic>(true))
                g.raycastTarget = g.GetComponent<Button>() != null; // 공식 아이콘만 눌림
        view.gameObject.SetActive(false);

        Button buy = ArtButton(card, "BuyButton", "Button_01_Green", 260, 110, out RectTransform inner);
        buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(260, 110));
        TMP_Text t = Label(inner, "Text (TMP)", "선택", 44, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(8, 8, 8, 8);
        t.Key("ItemShop_Buy");
        p.buyButton = buy;
    }

    // 1. 설명 자리 → 합성 띠
    static void BuildBand(ItemShopCard p, RectTransform view)
    {
        Image bg = Img(view, "Band", BOX, new Color(DARK.r, DARK.g, DARK.b, 0.96f));
        RectTransform band = bg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(316, 200));
        p.mergeGradeImage = Img(band, "Frame", BORDER, Color.white);
        p.mergeGradeImage.rectTransform.Stretch(-4, -4, -4, -4);

        Image badge = Img(band, "Badge", ROUND, Color.white);
        badge.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(180, 50));
        p.mergeBadgeText = Label(badge.transform, "BadgeText", "합성!", 32, Color.white, TextAlignmentOptions.Center, true);
        p.mergeBadgeText.rectTransform.Stretch(6, 2, 6, 2);
        p.mergeBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
        p.mergeBadgeText.enableAutoSizing = true;
        p.mergeBadgeText.fontSizeMin = 18;
        p.mergeBadgeText.fontSizeMax = 32;

        Image iconFrame = Img(band, "ResultFrame", BORDER, Color.white);
        iconFrame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -12), new Vector2(116, 116));
        Image iconBg = Img(iconFrame.transform, "Bg", ROUND, new Color(1, 1, 1, 0.08f));
        iconBg.rectTransform.Stretch(6, 6, 6, 6);
        p.mergeIcon = Img(iconFrame.transform, "Icon", null);
        p.mergeIcon.preserveAspect = true;
        p.mergeIcon.rectTransform.Center(0, 0, 92, 92);
        p.mergeTint = new[] { badge, iconFrame };

        p.mergeGradeText = Label(band, "ResultGrade", "에픽", 28, GOLD, TextAlignmentOptions.Left, true);
        p.mergeGradeText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(146, 26), new Vector2(160, 40));
        p.mergeNameText = Label(band, "ResultName", "결과 아이템", 34, Color.white, TextAlignmentOptions.TopLeft, true);
        p.mergeNameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1f), new Vector2(146, 8), new Vector2(158, 86));
        p.mergeNameText.enableAutoSizing = true;
        p.mergeNameText.fontSizeMin = 20;
        p.mergeNameText.fontSizeMax = 34;
    }

    // 2. 카드가 결과 아이템으로 (리본 + 재료 알약)
    static void BuildResult(ItemShopCard p, RectTransform view)
    {
        Image ribbon = Img(view, "Ribbon", ROUND, Color.white);
        ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(240, 66));
        Image ribbonEdge = Img(ribbon.transform, "Edge", BORDER, new Color(1, 1, 1, 0.55f));
        ribbonEdge.rectTransform.Stretch(-3, -3, -3, -3);
        p.mergeBadgeText = Label(ribbon.transform, "BadgeText", "합성!", 36, Color.white, TextAlignmentOptions.Center, true);
        p.mergeBadgeText.rectTransform.Stretch(8, 2, 8, 2);
        p.mergeBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
        p.mergeBadgeText.enableAutoSizing = true;
        p.mergeBadgeText.fontSizeMin = 20;
        p.mergeBadgeText.fontSizeMax = 36;
        p.mergeTint = new[] { ribbon };

        // 아이콘 아래쪽에 겹친 알약: [보유 재료] + [이 아이템]
        Image pill = Img(view, "RecipePill", ROUND, new Color(0, 0, 0, 0.82f));
        RectTransform pr = pill.rectTransform.Top(0, -186, 236, 70);
        p.mergeMaterialFrame = SmallIcon(pr, "Material", -66, out p.mergeMaterialIcon);
        TMP_Text plus = Label(pr, "Plus", "+", 40, Color.white, TextAlignmentOptions.Center, true);
        plus.rectTransform.Center(0, 0, 40, 60);
        p.mergePickedFrame = SmallIcon(pr, "Picked", 66, out p.mergePickedIcon);
    }

    // 3. [보유 재료] + [이 아이템] = [결과] 공식
    static void BuildFormula(ItemShopCard p, RectTransform view)
    {
        Image bg = Img(view, "Formula", BOX, new Color(DARK.r, DARK.g, DARK.b, 0.96f));
        RectTransform f = bg.rectTransform.Top(0, -376, 316, 166);
        p.mergeGradeImage = Img(f, "Frame", BORDER, Color.white);
        p.mergeGradeImage.rectTransform.Stretch(-4, -4, -4, -4);

        RectTransform row = Node(f, "Row").Top(0, -10, 296, 100);
        p.mergeMaterialFrame = SmallIcon(row, "Material", -112, out p.mergeMaterialIcon, 72);
        TMP_Text plus = Label(row, "Plus", "+", 36, Color.white, TextAlignmentOptions.Center, true);
        plus.rectTransform.Center(-63, 0, 26, 60);
        p.mergePickedFrame = SmallIcon(row, "Picked", -14, out p.mergePickedIcon, 72);
        TMP_Text eq = Label(row, "Equals", "=", 36, Color.white, TextAlignmentOptions.Center, true);
        eq.rectTransform.Center(35, 0, 26, 60);
        Image resultFrame = SmallIcon(row, "Result", 98, out p.mergeIcon, 96);
        p.mergeTint = new[] { resultFrame };

        // (2026-12-17 사용자) 아이콘 누르면 그 아이템 정보
        p.mergeMaterialButton = IconButton(p.mergeMaterialFrame);
        p.mergePickedButton = IconButton(p.mergePickedFrame);
        p.mergeResultButton = IconButton(resultFrame);

        p.mergeText = Label(f, "MergeText", "결과 아이템 합성", 28, Color.white, TextAlignmentOptions.Center, true);
        p.mergeText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(296, 46));
        p.mergeText.enableAutoSizing = true;
        p.mergeText.fontSizeMin = 18;
        p.mergeText.fontSizeMax = 28;
        p.mergeText.textWrappingMode = TextWrappingModes.NoWrap;

        // 오른쪽 위 꼬리표
        Image tag = Img(view, "Tag", ROUND, Color.white);
        tag.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-46, -22), new Vector2(150, 52));
        tag.rectTransform.localRotation = Quaternion.Euler(0, 0, -10);
        p.mergeBadgeText = Label(tag.transform, "BadgeText", "합성!", 30, Color.white, TextAlignmentOptions.Center, true);
        p.mergeBadgeText.rectTransform.Stretch(6, 2, 6, 2);
        p.mergeBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
        p.mergeBadgeText.enableAutoSizing = true;
        p.mergeBadgeText.fontSizeMin = 16;
        p.mergeBadgeText.fontSizeMax = 30;
        p.mergeTint = new[] { resultFrame, tag };
    }

    // 아이콘 칸을 누를 수 있게 (테두리 그림이 눌림 판정, 눌림 효과 = 살짝 어둡게)
    static Button IconButton(Image frame)
    {
        frame.raycastTarget = true;
        var b = frame.gameObject.AddComponent<Button>();
        b.targetGraphic = frame;
        return b;
    }

    // 작은 아이콘 칸 (테두리 = 등급 색, 반환), 가운데 기준 x
    static Image SmallIcon(RectTransform parent, string name, float x, out Image icon, float size = 60)
    {
        Image frame = Img(parent, name + "Frame", BORDER, Color.white);
        frame.rectTransform.Center(x, 0, size, size);
        Image bg = Img(frame.transform, "Bg", ROUND, new Color(1, 1, 1, 0.1f));
        bg.rectTransform.Stretch(4, 4, 4, 4);
        icon = Img(frame.transform, "Icon", null);
        icon.preserveAspect = true;
        icon.rectTransform.Center(0, 0, size * 0.78f, size * 0.78f);
        return frame;
    }

    // ================= 공용 =================
    static TMP_Text Text(RectTransform parent, string name, string text, float size, Color color, float y, float w, float h, bool outline, float minSize)
    {
        TMP_Text t = Label(parent, name, text, size, color, TextAlignmentOptions.Center, outline);
        t.rectTransform.Top(0, y, w, h);
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = size;
        return t;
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

    // ================= 적용: 부분 교체 + LootCanvas 연결 다시 잡기 =================
    static void Apply(string file)
    {
        UiPickerWindow.ApplyToScene(Target, file);
        GameObject panel = UiPickerWindow.FindInScene(Target);
        LootCanvas lc = panel != null ? panel.GetComponentInParent<LootCanvas>(true) : null;
        if (lc == null)
        {
            Debug.LogWarning("[LootCardMerge] 열린 씬에 LootCanvas/Panel 없음 (InGame 또는 MultiGame 씬을 여세요)");
            return;
        }
        Undo.RecordObject(lc, "LootCardMerge Apply");
        Transform p = panel.transform;
        lc.cards = p.Find("Cards")?.GetComponentsInChildren<ItemShopCard>(true) ?? lc.cards;
        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(lc.gameObject.scene);
        Debug.Log($"[LootCardMerge] {lc.gameObject.scene.name}: 카드 {lc.cards.Length}장 · 보유 칸 {lc.slots.Length}개 연결 (씬 저장은 직접)");
    }

    // ================= 미리보기 예시 =================
    // 창 틀(가운데 팝업)을 그리고, 카드 1 = 연쇄 합성 · 카드 2 = 합성 · 카드 3 = 합성 없음
    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var root = (RectTransform)go.transform;
        Transform screen = root.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            Image dim = Img(screen, "SampleDim", null, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.transform.SetSiblingIndex(1);
            RectTransform box = Part(screen, "Popup_Box_02_DecoLine_Basic", "SampleBox").Center(0, 40, 1160, 1070);
            box.SetSiblingIndex(2);
        }
        root.Center(0, 40, 1160, 1070);

        ItemShopCard[] cards = go.GetComponentsInChildren<ItemShopCard>(true);
        (string pick, string result, string mat, int steps)[] samples =
        {
            ("AttackUp", "AwakenEcho", "Preemptive", 2),
            ("ShieldBreaker", "GiantHunter", "Concussion", 1),
            ("SevenCrit", null, null, 0),
        };
        for (int i = 0; i < cards.Length && i < samples.Length; i++)
        {
            ItemData pick = ItemManager.Get(samples[i].pick);
            if (pick == null)
                continue;
            ItemShop.MergePreview m = samples[i].result == null ? null : new ItemShop.MergePreview
            {
                result = ItemManager.Get(samples[i].result),
                first = ItemManager.Get(samples[i].result),
                material = ItemManager.Get(samples[i].mat),
                steps = samples[i].steps,
            };
            cards[i].Set(new ItemShop.Offer { item = pick }, m);
            if (cards[i].mergeGlow != null)
                cards[i].mergeGlow.color = m != null ? ItemManager.GetGradeColor(m.result.grade) : Color.clear; // 미리보기는 깜빡임 없이
        }

    }
}
