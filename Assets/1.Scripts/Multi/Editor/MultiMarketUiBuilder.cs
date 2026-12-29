using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-29 사용자) MultiGameUI 씬에 공용 미니언 교환 창(MultiCommonMinionPanel) + 공용 시장 창(MultiMarketPanel)을 만듦
//   새 캔버스 MultiMarketCanvas (정렬 300 = 게임 UI 위, 토스트 아래), 두 창은 꺼 둔 채 저장 → 코드가 켬
//   다시 실행하면 지우고 새로 만듦 (씬에서 고친 모양도 사라짐 → 처음 한 번 만든 뒤엔 씬에서 직접 수정). 씬 저장은 직접(또는 CLI scene save)
public static class MultiMarketUiBuilder
{
    const string CANVAS_NAME = "MultiMarketCanvas";
    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.97f);
    static readonly Color CARD = new(0.2f, 0.19f, 0.19f, 1f);
    static readonly Color INFO = new(0.07f, 0.07f, 0.07f, 0.9f);
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color RED = Hex("FF6B5A");
    static readonly Color BLUE = new(0.43f, 0.72f, 1f, 0.35f);
    const string FRAME_BG = "BasicFrame_Rectangle_01~04_Bg";
    const string FRAME_BORDER = "BasicFrame_Rectangle_01~04_Border1";

    [MenuItem("Tools/Multi/Add Market UI")]
    public static void Build()
    {
        ClearCache();
        Scene scene = SceneManager.GetSceneByName(MultiMatchManager.UI_SCENE_NAME);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogWarning($"[MultiMarketUi] {MultiMatchManager.UI_SCENE_NAME} 씬을 열고 실행 (추가로 열어도 됨)");
            return;
        }
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == CANVAS_NAME)
                Undo.DestroyObjectImmediate(r);

        var root = new GameObject(CANVAS_NAME, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.layer = 5;
        SceneManager.MoveGameObjectToScene(root, scene);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242f, 2208f);
        scaler.matchWidthOrHeight = 0f;

        BuildCommon(root.transform);
        BuildMarket(root.transform, scene);
        Undo.RegisterCreatedObjectUndo(root, "Add Market UI");
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[MultiMarketUi] 공용 미니언 교환 창 + 공용 시장 창 생성 (MultiGameUI 씬 저장 필요)");
    }

    // ---------------- 공용 미니언 교환 창
    static void BuildCommon(Transform parent)
    {
        RectTransform panelRt = Node(parent, "CommonMinionPanel").Stretch();
        var panel = panelRt.gameObject.AddComponent<MultiCommonMinionPanel>();
        panel.root = panelRt.gameObject;
        Dim(panelRt, 0.82f);
        Image win = Img(panelRt, "Window", FRAME_BG, PANEL, true);
        win.rectTransform.Center(0, 0, 1140, 1760);

        Title(win.transform, "Title", "공용 미니언", "CommonMinion_Title", 790);
        TMP_Text sub = Label(win.transform, "SubText", "이번 판 모든 플레이어가 받는 미니언", 34, GRAY);
        sub.rectTransform.Center(0, 710, 1040, 56);
        sub.Key("CommonMinion_Sub");
        panel.countdownText = Label(win.transform, "CountdownText", "20", 80, GOLD, TextAlignmentOptions.Center, true);
        panel.countdownText.rectTransform.Center(470, 790, 140, 110);

        // 공용 미니언 카드
        Image common = Img(win.transform, "CommonCard", FRAME_BG, CARD, true);
        common.rectTransform.Center(0, 480, 380, 380);
        Img(common.transform, "Border", FRAME_BORDER, GOLD).rectTransform.Stretch();
        panel.commonIcon = Img(common.transform, "Icon", null);
        panel.commonIcon.preserveAspect = true;
        panel.commonIcon.rectTransform.Center(0, 34, 250, 250);
        panel.commonNameText = Label(common.transform, "NameText", "미니언", 44, Color.white, TextAlignmentOptions.Center, true);
        panel.commonNameText.rectTransform.Center(0, -140, 360, 64);
        panel.commonButton = OnClick(common.gameObject, null, common);

        panel.guideText = Label(win.transform, "GuideText", "덱에서 뺄 미니언을 고르세요", 40, Color.white, TextAlignmentOptions.Center, true);
        panel.guideText.rectTransform.Center(0, 236, 1060, 64);

        // 덱 5칸
        RectTransform deck = Node(win.transform, "Deck").Center(0, 70, 1080, 240);
        Layout<HorizontalLayoutGroup>(deck.gameObject, 14, null, TextAnchor.MiddleCenter);
        panel.slotContainer = deck;
        panel.slotTemplate = DeckSlot(deck);

        // 설명 상자
        Image info = Img(win.transform, "InfoBox", FRAME_BG, INFO);
        info.rectTransform.Center(0, -330, 1060, 500);
        panel.infoNameText = Label(info.transform, "InfoName", "<b>이름</b>", 44, GOLD, TextAlignmentOptions.TopLeft, true);
        panel.infoNameText.rectTransform.Stretch(40, 420, 40, 26);
        panel.infoDescText = Label(info.transform, "InfoDesc", "설명", 32, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        panel.infoDescText.rectTransform.Stretch(40, 26, 40, 96);
        panel.infoDescText.enableAutoSizing = true;
        panel.infoDescText.fontSizeMin = 20;
        panel.infoDescText.fontSizeMax = 32;

        panel.confirmButton = Btn(win.transform, "Button_02_Yellow", "ConfirmButton", "CommonMinion_Confirm", "교환하기", new Vector2(0, -720), new Vector2(560, 150));
        panelRt.gameObject.SetActive(false);
    }

    static MultiDeckSlot DeckSlot(RectTransform deck)
    {
        Image bg = Img(deck, "Slot", FRAME_BG, CARD, true);
        bg.rectTransform.sizeDelta = new Vector2(200, 236);
        var le = bg.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 200;
        le.preferredHeight = 236;
        var slot = bg.gameObject.AddComponent<MultiDeckSlot>();
        slot.icon = Img(bg.transform, "Icon", null);
        slot.icon.preserveAspect = true;
        slot.icon.rectTransform.Center(0, 22, 150, 150);
        slot.nameText = Label(bg.transform, "NameText", "미니언", 28, Color.white, TextAlignmentOptions.Center, true);
        slot.nameText.rectTransform.Center(0, -84, 190, 48);
        slot.nameText.enableAutoSizing = true;
        slot.nameText.fontSizeMin = 18;
        slot.nameText.fontSizeMax = 28;
        Image sel = Img(bg.transform, "SelectedMark", FRAME_BORDER, RED);
        sel.rectTransform.Stretch(-6, -6, -6, -6);
        TMP_Text x = Label(sel.transform, "OutText", "OUT", 34, RED, TextAlignmentOptions.Center, true);
        x.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -4), new Vector2(160, 48));
        slot.selectedMark = sel.gameObject;
        sel.gameObject.SetActive(false);
        Image com = Img(bg.transform, "CommonMark", FRAME_BORDER, GOLD);
        com.rectTransform.Stretch(-4, -4, -4, -4);
        slot.commonMark = com.gameObject;
        com.gameObject.SetActive(false);
        slot.button = OnClick(bg.gameObject, null, bg);
        bg.gameObject.SetActive(false);
        return slot;
    }

    // ---------------- 공용 시장 창
    static void BuildMarket(Transform parent, Scene scene)
    {
        RectTransform panelRt = Node(parent, "MarketPanel").Stretch();
        var panel = panelRt.gameObject.AddComponent<MultiMarketPanel>();
        panel.root = panelRt.gameObject;
        Dim(panelRt, 0.86f);

        panel.titleText = Title(panelRt, "Title", "공용 시장 · WAVE 15", null, 930);
        panel.statusText = Label(panelRt, "StatusText", "시장 준비 중…", 46, Color.white, TextAlignmentOptions.Center, true);
        panel.statusText.rectTransform.Center(0, 830, 1160, 72);
        panel.countdownText = Label(panelRt, "CountdownText", "7", 96, GOLD, TextAlignmentOptions.Center, true);
        panel.countdownText.rectTransform.Center(0, 728, 220, 120);

        // 물건 카드 (4열 × 2줄)
        RectTransform cards = Node(panelRt, "Cards").Center(0, 180, 1160, 1000);
        var grid = cards.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(278, 486);
        grid.spacing = new Vector2(16, 24);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        grid.childAlignment = TextAnchor.MiddleCenter;
        panel.cardContainer = cards;
        panel.cardTemplate = MarketCard(cards);

        // 차례 목록 (2열)
        TMP_Text orderTitle = Label(panelRt, "OrderTitle", "차례 (체력 낮은 순)", 36, GRAY);
        orderTitle.rectTransform.Center(0, -400, 1100, 56);
        orderTitle.Key("Market_OrderTitle");
        RectTransform rows = Node(panelRt, "Order").Center(0, -660, 1120, 440);
        var rg = rows.gameObject.AddComponent<GridLayoutGroup>();
        rg.cellSize = new Vector2(552, 96);
        rg.spacing = new Vector2(16, 12);
        rg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        rg.constraintCount = 2;
        rg.childAlignment = TextAnchor.UpperCenter;
        panel.rowContainer = rows;
        panel.rowTemplate = OrderRow(rows);

        // 그림: 코인 = 씬 주사위 코인 칸 그림, 회복 = 하트, 막힌 칸 해제 = 곡괭이
        panel.coinSprite = FindDiceSprite(scene) ?? Sp("Economy_Star_01_Yellow");
        panel.healSprite = Sp("Economy_Heart_Red");
        panel.unblockSprite = Sp("Gear_Weapons_Pickaxe_01");
        panelRt.gameObject.SetActive(false);
    }

    static MultiMarketCard MarketCard(RectTransform parent)
    {
        Image bg = Img(parent, "Card", FRAME_BG, CARD, true);
        var card = bg.gameObject.AddComponent<MultiMarketCard>();
        Image pick = Img(bg.transform, "PickableMark", FRAME_BORDER, GOLD);
        pick.rectTransform.Stretch(-6, -6, -6, -6);
        card.pickableMark = pick.gameObject;
        card.icon = Img(bg.transform, "Icon", null);
        card.icon.preserveAspect = true;
        card.icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(180, 180));
        card.levelText = Label(bg.transform, "LevelText", "Lv.2", 34, GOLD, TextAlignmentOptions.Right, true);
        card.levelText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16, -12), new Vector2(120, 48));
        card.nameText = Label(bg.transform, "NameText", "이름", 34, Color.white, TextAlignmentOptions.Center, true);
        card.nameText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -214), new Vector2(256, 56));
        card.nameText.enableAutoSizing = true;
        card.nameText.fontSizeMin = 20;
        card.nameText.fontSizeMax = 34;
        card.descText = Label(bg.transform, "DescText", "설명", 24, Hex("E8E2DA"), TextAlignmentOptions.Top);
        card.descText.rectTransform.Stretch(14, 16, 14, 276);
        card.descText.enableAutoSizing = true;
        card.descText.fontSizeMin = 16;
        card.descText.fontSizeMax = 24;

        Image taken = Img(bg.transform, "TakenMark", FRAME_BG, new Color(0, 0, 0, 0.72f));
        taken.rectTransform.Stretch();
        card.takenMark = taken.gameObject;
        card.takenText = Label(taken.transform, "TakenText", "닉네임", 32, Color.white, TextAlignmentOptions.Center, true);
        card.takenText.rectTransform.Stretch(10, 0, 10, 0);
        taken.gameObject.SetActive(false);

        Image mine = Img(bg.transform, "MineMark", FRAME_BORDER, Hex("6FD36B"));
        mine.rectTransform.Stretch(-6, -6, -6, -6);
        TMP_Text mineText = Label(mine.transform, "MineText", "내 것", 32, Hex("6FD36B"), TextAlignmentOptions.Center, true);
        mineText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(200, 48));
        mineText.Key("Market_Mine");
        card.mineMark = mine.gameObject;
        mine.gameObject.SetActive(false);

        card.button = OnClick(bg.gameObject, null, bg);
        bg.gameObject.SetActive(false);
        return card;
    }

    static MultiMarketRow OrderRow(RectTransform parent)
    {
        Image bg = Img(parent, "Row", FRAME_BG, CARD);
        var row = bg.gameObject.AddComponent<MultiMarketRow>();
        Image me = Img(bg.transform, "MeMark", FRAME_BG, BLUE);
        me.rectTransform.Stretch();
        row.meMark = me.gameObject;
        me.gameObject.SetActive(false);
        Image cur = Img(bg.transform, "CurrentMark", FRAME_BORDER, GOLD);
        cur.rectTransform.Stretch(-4, -4, -4, -4);
        row.currentMark = cur.gameObject;
        cur.gameObject.SetActive(false);
        row.turnText = Label(bg.transform, "TurnText", "1", 40, GOLD, TextAlignmentOptions.Center, true);
        row.turnText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(70, 80));
        row.nameText = Label(bg.transform, "NameText", "닉네임", 34, Color.white, TextAlignmentOptions.Left, true);
        row.nameText.rectTransform.Stretch(90, 8, 100, 8);
        row.nameText.textWrappingMode = TextWrappingModes.NoWrap;
        row.nameText.overflowMode = TextOverflowModes.Ellipsis;
        row.pickedIcon = Img(bg.transform, "PickedIcon", null);
        row.pickedIcon.preserveAspect = true;
        row.pickedIcon.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(76, 76));
        bg.gameObject.SetActive(false);
        return row;
    }

    // ---------------- 공용
    static TMP_Text Title(Transform parent, string name, string kr, string key, float y)
    {
        TMP_Text t = Label(parent, name, kr, 64, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Center(0, y, 1000, 90);
        if (key != null)
            t.Key(key);
        return t;
    }

    static Button Btn(Transform parent, string prefab, string name, string key, string kr, Vector2 pos, Vector2 size)
    {
        RectTransform b = Part(parent, prefab, name);
        b.Center(pos.x, pos.y, size.x, size.y);
        foreach (TMP_Text old in b.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(b.gameObject);
        Button btn = b.GetComponent<Button>() ?? b.gameObject.AddComponent<Button>();
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(btn.onClick, i);
        btn.targetGraphic = Hit(b.gameObject);
        TMP_Text t = Label(b, "Text", kr, Mathf.Min(54, size.y * 0.38f), Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(24, 10, 24, 16);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.Key(key);
        return btn;
    }

    static Sprite FindDiceSprite(Scene scene)
    {
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (DiceCoinPanel dice in r.GetComponentsInChildren<DiceCoinPanel>(true))
                foreach (Image img in dice.GetComponentsInChildren<Image>(true))
                    if (img.gameObject.name == "Image" && img.sprite != null)
                        return img.sprite;
        return null;
    }
}
