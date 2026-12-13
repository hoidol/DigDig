using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-10 사용자) 미니언 관리 화면(MinionManageCanvas, 로비 [미니언] 탭) 모양 후보 3종 — Layer Lab 부품 조립
//   공통: 화면 위 10%(로비 위 줄)·아래 10%(탭 줄)는 비움, UI는 Panel/SafeArea 아래(노치), 위 = 출전 미니언 5칸 + 프리셋 1·2·3, 아래 = 미니언 목록(스크롤)
//   카드 그림 = 정보 창과 같은 뒤 빛·그림자·색 자동(ThumColorBackdrop), 잠김 = 검은 그림 + 자물쇠 + Lv.N
//   1_CardGrid : 카드 3열 (카드 아래 이름 띠 · 특징 글씨 · [사용하기]/[사용중])
//   2_Tiles    : 프리셋 세로 탭 + 작은 정사각 타일 4열 (이름 · 사용중 표, 장착은 정보 창에서)
//   3_Rows     : 한 줄에 하나 (그림 · 이름 · 특징 · 오른쪽 [사용하기]/[사용중])
// 칸은 템플릿 1개 (MinionManageCanvas가 미니언 수만큼 복사). 비교·적용 = Tools/UI/UI Picker
public static class MinionManageCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MinionManageCanvas";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "미니언 관리 화면 (MinionManageCanvas)",
        componentType = typeof(MinionManageCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("MinionManage_1_CardGrid", "1. 카드 3열"),
            ("MinionManage_2_Tiles", "2. 타일 4열 (프리셋 세로)"),
            ("MinionManage_3_Rows", "3. 줄 목록"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color PANEL2 = Hex("3A3838");
    static readonly Color LINE = Hex("413939");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD95A");

    [MenuItem("Tools/UI/MinionManageCanvas/Create Candidates (3)")]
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
            Save(scene, "MinionManage_1_CardGrid", BuildCardGrid);
            Save(scene, "MinionManage_2_Tiles", BuildTiles);
            Save(scene, "MinionManage_3_Rows", BuildRows);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionManageCanvas] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<MinionManageCanvas, RectTransform> build)
    {
        var go = new GameObject("MinionManageCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<MinionManageCanvas>();
        c.state = LobbyState.Minion;

        // 배경(화면 전체) + SafeArea(UI)
        Image panel = Img(go.transform, "Panel", null, Color.black, true);
        panel.rectTransform.Stretch();
        RectTransform safe = Node(panel.transform, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();
        build(c, safe);

        c.equipedSlotPanels = go.GetComponentsInChildren<MinionEquipedSlotPanel>(true);
        c.entryPanels = go.GetComponentsInChildren<MinionEntryPanel>(true);
        c.presetButtons = go.GetComponentsInChildren<MinionPresetButton>(true);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 카드 3열 =================
    static void BuildCardGrid(MinionManageCanvas c, RectTransform safe)
    {
        DeckWithHeader(safe, 200, 300, true);
        RectTransform content = ListArea(safe, out _);
        GridContent(c, content, new Vector2(340, 470), 3, 22);
        EntryCard(content, new Vector2(340, 470));
    }

    // ================= 2. 타일 4열 (프리셋 세로) =================
    static void BuildTiles(MinionManageCanvas c, RectTransform safe)
    {
        RectTransform deck = DeckBox(safe);
        // 프리셋: 왼쪽 세로 탭
        RectTransform presets = Node(deck, "PresetButtons").Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(100, 340));
        Layout<VerticalLayoutGroup>(presets.gameObject, 14, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 3; i++)
            PresetButton(presets, i, new Vector2(100, 100));
        TMP_Text title = Label(deck, "Title", "출전 미니언", 34, GRAY, TextAlignmentOptions.Center);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(60, -34), new Vector2(600, 46));
        title.Key("MinionManage_Deck");
        RectTransform row = Node(deck, "EquiptContainer").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(66, -20), new Vector2(940, 250));
        Layout<HorizontalLayoutGroup>(row.gameObject, 14, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 5; i++)
            EquipSlot(row, i, new Vector2(176, 240), false);

        RectTransform content = ListArea(safe, out _);
        GridContent(c, content, new Vector2(250, 300), 4, 18);
        EntryTile(content, new Vector2(250, 300));
    }

    // ================= 3. 줄 목록 =================
    static void BuildRows(MinionManageCanvas c, RectTransform safe)
    {
        DeckWithHeader(safe, 200, 300, true);
        RectTransform content = ListArea(safe, out _);
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 16;
        v.padding = new RectOffset(0, 0, 10, 10);
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = false;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        c.ownContainer = content;
        EntryRow(content, 190);
    }

    // ================= 위: 출전 미니언 =================
    static RectTransform DeckBox(RectTransform safe)
    {
        RectTransform deck = Node(safe, "DeckPanel");
        deck.anchorMin = new Vector2(0, 0.655f);
        deck.anchorMax = new Vector2(1, 0.895f);
        deck.offsetMin = new Vector2(50, 0);
        deck.offsetMax = new Vector2(-50, 0);
        Part(deck, "Popup_Box_02_DecoLine_Basic", "Frame").Stretch();
        return deck;
    }

    // 제목 "출전 미니언"(왼쪽) + 프리셋 1·2·3(오른쪽) + 카드 5칸
    static void DeckWithHeader(RectTransform safe, float slotW, float slotH, bool names)
    {
        RectTransform deck = DeckBox(safe);
        TMP_Text title = Label(deck, "Title", "출전 미니언", 42, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -34), new Vector2(500, 70));
        title.Key("MinionManage_Deck");
        RectTransform presets = Node(deck, "PresetButtons").Place(Vector2.one, Vector2.one, new Vector2(-50, -30), new Vector2(330, 86));
        Layout<HorizontalLayoutGroup>(presets.gameObject, 12, null, TextAnchor.MiddleRight);
        for (int i = 0; i < 3; i++)
            PresetButton(presets, i, new Vector2(96, 86));
        RectTransform row = Node(deck, "EquiptContainer").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(1060, slotH));
        Layout<HorizontalLayoutGroup>(row.gameObject, 14, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 5; i++)
            EquipSlot(row, i, new Vector2(slotW, slotH), names);
    }

    static void PresetButton(Transform parent, int idx, Vector2 size)
    {
        RectTransform b = Part(parent, "BasicFrame_Rectangle_04_Border_Dark", $"PresetButton_{idx + 1}");
        b.sizeDelta = size;
        NoRaycast(b.gameObject);
        Image hit = Hit(b.gameObject);
        var btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        var p = b.gameObject.AddComponent<MinionPresetButton>();
        p.button = btn;
        p.presetIdx = idx;
        p.numberTmp = Label(b, "Number", (idx + 1).ToString(), 48, Color.white, TextAlignmentOptions.Center, true);
        p.numberTmp.rectTransform.Stretch();
        p.selectedTextColor = new Color(1f, 0.782f, 0.259f, 1f);
    }

    // 출전 칸: 카드(색 자동) + 아래 이름 띠(선택). 누르면 정보 창 (MinionEquipedSlotPanel이 코드로 연결)
    static void EquipSlot(Transform parent, int idx, Vector2 size, bool name)
    {
        RectTransform root = Node(parent, $"EquipSlot_{idx + 1}");
        root.sizeDelta = size;
        var slot = root.gameObject.AddComponent<MinionEquipedSlotPanel>();
        slot.idx = idx;
        Image thum = Card(root, size, size.x * 0.78f, name ? 44 : 0, out TMP_Text nameText);
        slot.thumImage = thum;
        slot.titleText = nameText;
        Image hit = Hit(root.gameObject);
        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        slot.slotButton = btn;
    }

    // 카드: CardFrame_02_Gray + Bg(Mask) 안 그림(뒤 빛·그림자·색 자동) + 아래 이름 띠(barH > 0)
    static Image Card(Transform parent, Vector2 size, float thumSize, float barH, out TMP_Text nameText)
    {
        RectTransform card = Part(parent, "CardFrame_02_Gray", "Card").Stretch();
        NoRaycast(card.gameObject);
        Transform focus = card.Find("Focus");
        if (focus != null)
            Object.DestroyImmediate(focus.gameObject);
        Transform mask = card.Find("Bg(Mask)");
        foreach (Transform ch in mask.Cast<Transform>().ToArray())
            Object.DestroyImmediate(ch.gameObject);
        Image thum = Img(mask, "Thum", null);
        thum.rectTransform.Center(0, barH * 0.5f, thumSize, thumSize);
        thum.preserveAspect = true;
        thum.gameObject.AddComponent<ThumSizeFitter>().box = new Vector2(thumSize, thumSize);
        ThumBackdropBuilder.Install(thum, false);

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
                nameText = Label(card, "NameText", "이름", Mathf.Min(30, barH * 0.68f), Color.white, TextAlignmentOptions.Center, true);
                nameText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(size.x - 16, barH));
                nameText.enableAutoSizing = true;
                nameText.fontSizeMin = 16;
                nameText.fontSizeMax = nameText.fontSize;
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }
        return thum;
    }

    // ================= 아래: 목록 =================
    // 제목 "미니언 리스트" + 스크롤 영역. 반환 = 칸이 들어갈 content
    static RectTransform ListArea(RectTransform safe, out ScrollRect scroll)
    {
        RectTransform header = Node(safe, "ListHeader");
        header.anchorMin = header.anchorMax = new Vector2(0.5f, 0.625f);
        header.sizeDelta = new Vector2(1060, 60);
        SectionHeader(header, 0, 1060, "Minion_List", "미니언 리스트", LINE).Stretch();

        RectTransform area = Node(safe, "ListPanel");
        area.anchorMin = new Vector2(0, 0.1f);
        area.anchorMax = new Vector2(1, 0.6f);
        area.offsetMin = new Vector2(50, 10);
        area.offsetMax = new Vector2(-50, 0);
        Img(area, "Bg", "BasicFrame_Rectangle_01~04_Bg", Hex("262526")).rectTransform.Stretch();

        RectTransform view = Node(area, "Viewport").Stretch(16, 16, 16, 16);
        view.gameObject.AddComponent<RectMask2D>();
        Hit(view.gameObject);
        RectTransform content = Node(view, "OwnContainer");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0, 400);
        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30;
        return content;
    }

    static void GridContent(MinionManageCanvas c, RectTransform content, Vector2 cell, int cols, float spacing)
    {
        var g = content.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = cell;
        g.spacing = new Vector2(spacing, spacing);
        g.padding = new RectOffset(0, 0, 14, 14);
        g.childAlignment = TextAnchor.UpperCenter;
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        c.ownContainer = content;
    }

    static MinionEntryPanel NewEntry(Transform parent, Vector2 size)
    {
        RectTransform root = Node(parent, "MinionEntry");
        root.sizeDelta = size;
        Hit(root.gameObject); // 카드 어디를 눌러도 정보 창 (MinionEntryPanel.OnPointerClick)
        var e = root.gameObject.AddComponent<MinionEntryPanel>();
        e.minionPanel = root.gameObject.AddComponent<Lobby.MinionPanel>();
        return e;
    }

    // 잠김 덮개: 어두운 판 + 검은 그림 + 자물쇠 + Lv.N
    static void Locked(MinionEntryPanel e, Transform root, Vector2 thumPos, float thumSize, Vector2 lvPos)
    {
        RectTransform locked = Node(root, "LockedObject").Stretch();
        RectTransform frame = Part(locked, "CardFrame_02_Disable", "Frame").Stretch();
        Transform lockMask = frame.Find("Bg(Mask)");
        if (lockMask != null)
            foreach (Transform ch in lockMask.Cast<Transform>().ToArray())
                Object.DestroyImmediate(ch.gameObject);
        NoRaycast(locked.gameObject);
        e.lockedThumImage = Img(locked, "Thum", null, Color.black);
        e.lockedThumImage.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), thumPos, new Vector2(thumSize, thumSize));
        e.lockedThumImage.preserveAspect = true;
        Image lockIcon = Img(locked, "Icon_Lock", "Slider_Upgrade_01_Icon_Lock");
        lockIcon.preserveAspect = true;
        lockIcon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), thumPos, new Vector2(thumSize * 0.42f, thumSize * 0.42f));
        e.unlockLevelText = Label(locked, "UnlockLvText", "Lv.5", 44, GOLD, TextAlignmentOptions.Center, true);
        e.unlockLevelText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), lvPos, new Vector2(240, 60));
        e.lockedObject = locked.gameObject;
        locked.gameObject.SetActive(false);
    }

    // [사용하기] / [사용중] 같은 자리
    static void UseButtons(MinionEntryPanel e, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float fontSize)
    {
        RectTransform use = BigButton(parent, "Button_02_Green", "UseButton", "Minion_Use", "사용하기", size, null);
        use.Place(anchor, pivot, pos, size);
        use.GetComponentInChildren<TMP_Text>(true).fontSize = fontSize;
        Image hit = Hit(use.gameObject);
        var btn = use.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        e.useButton = btn; // 클릭 연결은 MinionEntryPanel.Awake
        RectTransform usingObj = Part(parent, "BasicFrame_Rectangle_04_Border_Dark", "Using").Place(anchor, pivot, pos, size);
        NoRaycast(usingObj.gameObject);
        TMP_Text t = Label(usingObj, "Text", "사용중", fontSize, GOLD, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch();
        t.Key("Minion_Using");
        usingObj.gameObject.SetActive(false);
        e.usingObject = usingObj.gameObject;
    }

    static TMP_Text RoleText(Transform parent, float size)
    {
        TMP_Text t = Label(parent, "RoleText", "다중 공격형 · 딜러형", size, GRAY, TextAlignmentOptions.Center);
        t.enableAutoSizing = true;
        t.fontSizeMin = 14;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // 1번 칸: 카드(이름 띠) + 특징 + [사용하기]
    static void EntryCard(Transform parent, Vector2 size)
    {
        MinionEntryPanel e = NewEntry(parent, size);
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, 320));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, 230, 52, out TMP_Text name);
        e.minionPanel.titleText = name;
        e.roleText = RoleText(owned, 24);
        e.roleText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -328), new Vector2(size.x - 10, 34));
        UseButtons(e, owned, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(size.x - 40, 92), 38);
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(0, 40), 220, new Vector2(0, -150));
    }

    // 2번 칸: 정사각 카드 + 아래 이름, 사용중 = 왼쪽 위 초록 표
    static void EntryTile(Transform parent, Vector2 size)
    {
        MinionEntryPanel e = NewEntry(parent, size);
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, size.x));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, size.x * 0.76f, 0, out _);
        e.minionPanel.titleText = Label(owned, "NameText", "이름", 30, Color.white, TextAlignmentOptions.Center, true);
        e.minionPanel.titleText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(size.x, size.y - size.x - 4));
        e.minionPanel.titleText.enableAutoSizing = true;
        e.minionPanel.titleText.fontSizeMin = 16;
        e.minionPanel.titleText.fontSizeMax = 30;
        RectTransform badge = Badge(owned, "Label_Tapered_01_Green", "Minion_Using", "사용중", new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(170, 46));
        badge.GetComponentInChildren<TMP_Text>(true).fontSize = 26;
        badge.gameObject.SetActive(false);
        e.usingObject = badge.gameObject;
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(0, 26), 170, new Vector2(0, -116));
    }

    // 3번 줄: 왼쪽 카드 · 이름 · 특징 · 오른쪽 버튼
    static void EntryRow(Transform parent, float h)
    {
        MinionEntryPanel e = NewEntry(parent, new Vector2(1100, h));
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        Part(owned, "ListFrame_02", "Bg").Stretch();
        Transform focus = owned.Find("Bg/Focus");
        if (focus != null)
            Object.DestroyImmediate(focus.gameObject);
        NoRaycast(owned.gameObject);
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(h - 24, h - 24));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, (h - 24) * 0.8f, 0, out _);
        e.minionPanel.titleText = Label(owned, "NameText", "이름", 44, Color.white, TextAlignmentOptions.BottomLeft, true);
        e.minionPanel.titleText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0f), new Vector2(h + 14, 4), new Vector2(520, 64));
        e.roleText = RoleText(owned, 28);
        e.roleText.alignment = TextAlignmentOptions.TopLeft;
        e.roleText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1f), new Vector2(h + 14, -6), new Vector2(520, 44));
        UseButtons(e, owned, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(250, 100), 40);
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(-550 + 14 + (h - 24) / 2, 0), h - 50, new Vector2(400, 0));
    }

    // ================= 미리보기 예시 (실행 중 매니저 없이) =================
    public static void FillSample(GameObject go)
    {
        var c = go.GetComponent<MinionManageCanvas>();
        var all = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && GameSetting.IsUsedMinion(m.key))
            .OrderBy(m => GameSetting.GetMinionOrder(m.key)).ToList();
        if (c == null || all.Count == 0)
            return;

        MinionEquipedSlotPanel[] slots = go.GetComponentsInChildren<MinionEquipedSlotPanel>(true);
        for (int i = 0; i < slots.Length && i < all.Count; i++)
        {
            slots[i].thumImage.SetThum(all[i].thum);
            if (slots[i].titleText != null)
                slots[i].titleText.text = all[i].Title;
        }
        foreach (MinionPresetButton p in go.GetComponentsInChildren<MinionPresetButton>(true))
            if (p.numberTmp != null)
            {
                p.numberTmp.text = (p.presetIdx + 1).ToString();
                p.numberTmp.color = p.presetIdx == 0 ? p.selectedTextColor : p.normalTextColor;
            }

        MinionEntryPanel[] entries = go.GetComponentsInChildren<MinionEntryPanel>(true);
        if (entries.Length == 0)
            return;
        var list = new List<MinionEntryPanel>(entries);
        while (list.Count < Mathf.Min(all.Count, 12))
            list.Add(Object.Instantiate(entries[0], entries[0].transform.parent));
        for (int i = 0; i < list.Count; i++)
        {
            MinionEntryPanel e = list[i];
            MinionData m = all[i];
            bool owned = i < 8;
            if (e.ownedObject != null) e.ownedObject.SetActive(owned);
            if (e.lockedObject != null) e.lockedObject.SetActive(!owned);
            if (e.minionPanel.thumImge != null) e.minionPanel.thumImge.SetThum(m.thum);
            if (e.minionPanel.titleText != null) e.minionPanel.titleText.text = m.Title;
            if (e.lockedThumImage != null) { e.lockedThumImage.sprite = m.thum; e.lockedThumImage.color = Color.black; }
            if (e.unlockLevelText != null) e.unlockLevelText.text = $"Lv.{i - 2}";
            if (e.roleText != null) { e.roleText.text = m.RoleDisplay; e.roleText.gameObject.SetActive(Lobby.MinionEntryPanel.SHOW_ROLE_TEXT); }
            bool equipping = owned && i < 5;
            if (e.useButton != null) e.useButton.gameObject.SetActive(owned && !equipping);
            if (e.usingObject != null) e.usingObject.SetActive(equipping);
        }
    }
}
