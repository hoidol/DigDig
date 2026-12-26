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
// (2026-12-16 사용자) 개편 후보 추가 (1~3은 그대로)
//   0_Now        : Lobby 씬 지금 MinionManageCanvas 복사 (비교용, 씬을 고친 뒤엔 [후보 다시 만들기])
//   4_DeckBottom : 목록이 위로 넓게(카드 3열) + 출전 미니언 상자를 아래(탭 줄 위)에 고정
//   5_WideCards  : 위 출전 상자 + 목록 2열 가로 카드 (왼쪽 그림 · 오른쪽 이름 · [사용하기])
//   6_TabDeck    : 프리셋 = 출전 상자 위에 붙은 탭(덱 1·2·3) + 큰 출전 칸 + 목록 4열 (이름 띠 · 작은 [사용])
//   7_CleanA     : 0(지금) 구조 그대로 정리 — 두꺼운 틀 대신 같은 판 2개(출전 · 목록), 제목·프리셋은 판 위 한 줄,
//                  사용 중 = 카드에 금색 테두리 + 체크 (아래 [사용중] 상자 없음), [사용하기]는 미사용 카드만 작게
//   8_CleanB     : 7 + 목록 버튼 없음 (카드만, 사용하기는 정보 창에서) → 한 화면에 더 많이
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
            ("MinionManage_0_Now", "0. 지금 씬 (비교용)"),
            ("MinionManage_1_CardGrid", "1. 카드 3열"),
            ("MinionManage_2_Tiles", "2. 타일 4열 (프리셋 세로)"),
            ("MinionManage_3_Rows", "3. 줄 목록"),
            ("MinionManage_4_DeckBottom", "4. 목록 위 넓게 + 출전 상자 아래"),
            ("MinionManage_5_WideCards", "5. 2열 가로 카드"),
            ("MinionManage_6_TabDeck", "6. 프리셋 탭 + 큰 출전 칸 + 4열"),
            ("MinionManage_7_CleanA", "7. 0번 정리 (사용중 = 카드 테두리·체크)"),
            ("MinionManage_8_CleanB", "8. 0번 정리 + 목록 버튼 없음"),
            ("MinionManage_9_Demo", "9. 데모 스타일 · 카드 회갈색"),
            ("MinionManage_10_DemoBrown", "10. 데모 스타일 · 카드 갈색"),
            ("MinionManage_11_DemoCharcoal", "11. 데모 스타일 · 카드 진회색"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color PANEL2 = Hex("3A3838");
    static readonly Color LINE = Hex("413939");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD95A");

    [MenuItem("Tools/UI/MinionManageCanvas/Create Candidates")]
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
            Save(scene, "MinionManage_4_DeckBottom", BuildDeckBottom);
            Save(scene, "MinionManage_5_WideCards", BuildWideCards);
            Save(scene, "MinionManage_6_TabDeck", BuildTabDeck);
            Save(scene, "MinionManage_7_CleanA", (c, safe) => BuildClean(c, safe, true));
            Save(scene, "MinionManage_8_CleanB", (c, safe) => BuildClean(c, safe, false));
            Save(scene, "MinionManage_9_Demo", (c, safe) => BuildDemo(c, safe, THEME_GRAY));
            Save(scene, "MinionManage_10_DemoBrown", (c, safe) => BuildDemo(c, safe, THEME_BROWN));
            Save(scene, "MinionManage_11_DemoCharcoal", (c, safe) => BuildDemo(c, safe, THEME_CHARCOAL));
            SaveSceneCopy(scene, "MinionManage_0_Now");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionManageCanvas] 후보 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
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

    // ================= 0. 지금 씬 복사 (Lobby 씬이 안 열려 있으면 잠깐 열어 복사하고 닫음) =================
    const string LOBBY_SCENE = "Assets/4.Scenes/Lobby.unity";

    static void SaveSceneCopy(Scene preview, string file)
    {
        Scene lobby = SceneManager.GetSceneByPath(LOBBY_SCENE);
        bool opened = false;
        if (!lobby.IsValid() || !lobby.isLoaded)
        {
            lobby = EditorSceneManager.OpenPreviewScene(LOBBY_SCENE);
            opened = true;
        }
        try
        {
            MinionManageCanvas src = lobby.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<MinionManageCanvas>(true)).FirstOrDefault();
            if (src == null)
            {
                Debug.LogWarning("[MinionManageCanvas] Lobby 씬에 MinionManageCanvas 없음 → 0_Now 건너뜀");
                return;
            }
            GameObject copy = Object.Instantiate(src.gameObject);
            SceneManager.MoveGameObjectToScene(copy, preview);
            copy.name = "MinionManageCanvas";
            copy.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(copy, $"{FOLDER}/{file}.prefab");
            Object.DestroyImmediate(copy);
        }
        finally
        {
            if (opened)
                EditorSceneManager.ClosePreviewScene(lobby);
        }
    }

    // ================= 4. 목록 위 넓게 + 출전 상자 아래 =================
    static void BuildDeckBottom(MinionManageCanvas c, RectTransform safe)
    {
        RectTransform header = Node(safe, "ListHeader");
        header.anchorMin = header.anchorMax = new Vector2(0.5f, 0.875f);
        header.sizeDelta = new Vector2(1060, 60);
        SectionHeader(header, 0, 1060, "Minion_List", "미니언 리스트", LINE).Stretch();
        RectTransform content = ScrollArea(safe, 0.33f, 0.85f);
        GridContent(c, content, new Vector2(340, 440), 3, 22);
        EntryCard(content, new Vector2(340, 440));

        // 아래 출전 상자: 제목·프리셋 한 줄 + 카드 5칸 (이름 띠)
        RectTransform deck = DeckBox(safe, 0.105f, 0.31f);
        TMP_Text title = Label(deck, "Title", "출전 미니언", 40, GOLD, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -26), new Vector2(500, 64));
        title.Key("MinionManage_Deck");
        RectTransform presets = Node(deck, "PresetButtons").Place(Vector2.one, Vector2.one, new Vector2(-44, -22), new Vector2(310, 76));
        Layout<HorizontalLayoutGroup>(presets.gameObject, 12, null, TextAnchor.MiddleRight);
        for (int i = 0; i < 3; i++)
            PresetButton(presets, i, new Vector2(92, 76));
        RectTransform row = Node(deck, "EquiptContainer").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 34), new Vector2(1060, 290));
        Layout<HorizontalLayoutGroup>(row.gameObject, 14, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 5; i++)
            EquipSlot(row, i, new Vector2(196, 280), true);
    }

    // ================= 5. 2열 가로 카드 =================
    static void BuildWideCards(MinionManageCanvas c, RectTransform safe)
    {
        DeckWithHeader(safe, 200, 300, true);
        RectTransform content = ListArea(safe, out _);
        GridContent(c, content, new Vector2(526, 236), 2, 20);
        EntryWide(content, new Vector2(526, 236));
    }

    // 왼쪽 카드 · 오른쪽 이름 + [사용하기]/[사용중]
    static void EntryWide(Transform parent, Vector2 size)
    {
        MinionEntryPanel e = NewEntry(parent, size);
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        Part(owned, "ListFrame_02", "Bg").Stretch();
        Transform focus = owned.Find("Bg/Focus");
        if (focus != null)
            Object.DestroyImmediate(focus.gameObject);
        NoRaycast(owned.gameObject);
        float cs = size.y - 28;
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(cs, cs));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, cs * 0.8f, 0, out _);
        float rx = cs + 30, rw = size.x - rx - 18;
        e.minionPanel.titleText = Label(owned, "NameText", "이름", 40, Color.white, TextAlignmentOptions.Left, true);
        e.minionPanel.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(rx, -22), new Vector2(rw, 60));
        e.minionPanel.titleText.enableAutoSizing = true;
        e.minionPanel.titleText.fontSizeMin = 20;
        e.minionPanel.titleText.fontSizeMax = 40;
        e.minionPanel.titleText.textWrappingMode = TextWrappingModes.NoWrap;
        e.roleText = RoleText(owned, 24);
        e.roleText.alignment = TextAlignmentOptions.Left;
        e.roleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(rx, -84), new Vector2(rw, 34));
        UseButtons(e, owned, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 18), new Vector2(rw, 84), 34);
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(-size.x / 2 + 14 + cs / 2, 0), cs - 30, new Vector2(cs / 2 + 20, 0));
    }

    // ================= 6. 프리셋 탭 + 큰 출전 칸 + 4열 =================
    static void BuildTabDeck(MinionManageCanvas c, RectTransform safe)
    {
        // 출전 상자 (위에 프리셋 탭이 붙음)
        RectTransform deck = DeckBox(safe, 0.64f, 0.85f);
        RectTransform tabs = Node(safe, "PresetButtons");
        tabs.anchorMin = tabs.anchorMax = new Vector2(0, 0.85f);
        tabs.pivot = new Vector2(0, 0);
        tabs.anchoredPosition = new Vector2(80, -6);
        tabs.sizeDelta = new Vector2(600, 84);
        Layout<HorizontalLayoutGroup>(tabs.gameObject, 10, null, TextAnchor.LowerLeft);
        for (int i = 0; i < 3; i++)
        {
            PresetButton(tabs, i, new Vector2(170, 84));
            MinionPresetButton p = tabs.GetChild(i).GetComponent<MinionPresetButton>();
            p.numberTmp.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(60, 70));
            p.numberTmp.alignment = TextAlignmentOptions.Left;
            TMP_Text deckWord = Label(p.transform, "DeckText", "덱", 34, GRAY, TextAlignmentOptions.Right);
            deckWord.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(-4, 0), new Vector2(80, 70));
            deckWord.Key("MinionManage_PresetDeck");
        }
        TMP_Text title = Label(safe, "DeckTitle", "출전 미니언", 34, GRAY, TextAlignmentOptions.Right);
        title.rectTransform.Place(new Vector2(1, 0.85f), new Vector2(1, 0), new Vector2(-80, 10), new Vector2(400, 60));
        title.Key("MinionManage_Deck");
        RectTransform row = Node(deck, "EquiptContainer").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1080, 320));
        Layout<HorizontalLayoutGroup>(row.gameObject, 12, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 5; i++)
            EquipSlot(row, i, new Vector2(204, 310), true);

        RectTransform content = ListArea(safe, out _);
        GridContent(c, content, new Vector2(252, 330), 4, 16);
        EntrySmall(content, new Vector2(252, 330));
    }

    // 4열 작은 카드: 카드(이름 띠) + 아래 작은 [사용]/[사용중]
    static void EntrySmall(Transform parent, Vector2 size)
    {
        MinionEntryPanel e = NewEntry(parent, size);
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, size.y - 72));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, size.x * 0.72f, 44, out TMP_Text name);
        e.minionPanel.titleText = name;
        UseButtons(e, owned, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(size.x - 30, 64), 28);
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(0, 30), 150, new Vector2(0, -110));
    }

    // 스크롤 목록 영역 (anchor y 범위). 반환 = content
    static RectTransform ScrollArea(RectTransform safe, float yMin, float yMax)
    {
        RectTransform area = Node(safe, "ListPanel");
        area.anchorMin = new Vector2(0, yMin);
        area.anchorMax = new Vector2(1, yMax);
        area.offsetMin = new Vector2(50, 0);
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
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30;
        return content;
    }

    // ================= 7·8. 0번(지금) 정리 =================
    static readonly Color PANEL_BG = Hex("262526");

    static void BuildClean(MinionManageCanvas c, RectTransform safe, bool useButton)
    {
        // 위: 제목 + 프리셋 (판 밖 한 줄)
        RectTransform top = Node(safe, "DeckHeader");
        top.anchorMin = top.anchorMax = new Vector2(0.5f, 0.885f);
        top.pivot = new Vector2(0.5f, 1f);
        top.sizeDelta = new Vector2(1142, 84);
        TMP_Text title = Label(top, "Title", "출전 미니언", 42, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(500, 70));
        title.Key("MinionManage_Deck");
        RectTransform presets = Node(top, "PresetButtons").Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(310, 80));
        Layout<HorizontalLayoutGroup>(presets.gameObject, 12, null, TextAnchor.MiddleRight);
        for (int i = 0; i < 3; i++)
            PresetButton(presets, i, new Vector2(92, 80));

        // 출전 판
        RectTransform deck = Node(safe, "DeckPanel");
        deck.anchorMin = deck.anchorMax = new Vector2(0.5f, 0.885f);
        deck.pivot = new Vector2(0.5f, 1f);
        deck.anchoredPosition = new Vector2(0, -98);
        deck.sizeDelta = new Vector2(1142, 310);
        Img(deck, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL_BG).rectTransform.Stretch();
        RectTransform row = Node(deck, "EquiptContainer").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 280));
        Layout<HorizontalLayoutGroup>(row.gameObject, 16, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 5; i++)
            EquipSlot(row, i, new Vector2(200, 272), true);

        // 목록: 제목(왼쪽 정렬) + 같은 판
        float listTop = 1 - (2208 * (1 - 0.885f) + 98 + 310 + 40) / 2208f;
        RectTransform header = Node(safe, "ListHeader");
        header.anchorMin = header.anchorMax = new Vector2(0.5f, listTop);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(1142, 60);
        SectionHeader(header, 0, 1142, "Minion_List", "미니언 리스트", LINE, true).Stretch();
        RectTransform content = ScrollArea(safe, 0.105f, listTop - 76f / 2208f);
        Vector2 cell = useButton ? new Vector2(340, 420) : new Vector2(340, 340);
        GridContent(c, content, cell, 3, 24);
        EntryClean(content, cell, useButton);
    }

    // 카드(이름 띠) + 사용 중 = 금색 테두리·체크 + (useButton) 미사용 카드만 아래 작은 [사용하기]
    static void EntryClean(Transform parent, Vector2 size, bool useButton)
    {
        MinionEntryPanel e = NewEntry(parent, size);
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        const float CARD_H = 340;
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, CARD_H));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, 240, 52, out TMP_Text name);
        e.minionPanel.titleText = name;
        e.roleText = RoleText(owned, 24);
        e.roleText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -CARD_H - 4), new Vector2(size.x - 10, 30));

        // 사용 중: 카드 위 금색 테두리 + 오른쪽 위 체크
        RectTransform usingObj = Node(cardArea, "Using").Stretch();
        // 카드 틀 전용 선택 빛·테두리 (CardFrame_02 Focus 그림) 금색
        Image glow = Img(usingObj, "Glow", "CardFrame_02_White_FocusGlow", new Color(GOLD.r, GOLD.g, GOLD.b, 0.85f));
        glow.rectTransform.Stretch(-7, -7, -7, -7);
        Img(usingObj, "Border", "CardFrame_02_White_FocusBorder", GOLD).rectTransform.Stretch();
        Image check = Img(usingObj, "Check", "Toggle_Check_02_On");
        check.preserveAspect = true;
        check.rectTransform.Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-18, -18), new Vector2(64, 60));
        NoRaycast(usingObj.gameObject);
        usingObj.gameObject.SetActive(false);
        e.usingObject = usingObj.gameObject;

        if (useButton)
        {
            RectTransform use = BigButton(owned, "Button_02_Green", "UseButton", "Minion_Use", "사용하기", new Vector2(size.x - 60, 72), null);
            use.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(size.x - 60, 72));
            use.GetComponentInChildren<TMP_Text>(true).fontSize = 32;
            var btn = use.gameObject.AddComponent<Button>();
            btn.targetGraphic = Hit(use.gameObject);
            e.useButton = btn;
        }
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(0, size.y / 2 - CARD_H / 2 + 24), 180, new Vector2(0, size.y / 2 - CARD_H + 50));
        // 잠김 틀도 카드 높이에 맞춤
        var lockedFrame = e.lockedObject.transform.Find("Frame") as RectTransform;
        if (lockedFrame != null)
            lockedFrame.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, CARD_H));
    }

    // ================= 9. Layer Lab 데모 스타일 (2026-12-24 사용자) =================
    //   데모 Character_Hero_List: 차콜 바탕 · 가운데 제목(아이콘 + "미니언" + 장식 줄) · 진한 띠 안에 출전 5칸 + 프리셋
    //   · 카드 색 = 모두 같은 색(미니언별 자동 색 없음, 9 회갈색 · 10 갈색 · 11 진회색) · 장착 = 카드 자체가 금색 카드(바탕·테두리·이름 바, 체크 없음) · 목록 = 카드 4열, 장착 = 밝은 테두리 + 오른쪽 위 체크, 잠김 = 회색 카드 + 자물쇠 + Lv. 버튼 없음(누르면 정보 창)
    // 카드 색: 바탕(Bg(Mask)) · 안쪽 테두리 · 왼쪽 위 빛
    class CardTheme
    {
        public Color bg, inner, highlight;
        public CardTheme(string b, string i, string h) { bg = Hex(b); inner = Hex(i); highlight = Hex(h); }
    }
    static readonly CardTheme THEME_GRAY = new("54514D", "6E6A65", "8C8780");
    static readonly CardTheme THEME_BROWN = new("5A4636", "7A604A", "9C7E62");
    static readonly CardTheme THEME_CHARCOAL = new("3A3A3C", "545457", "707074");
    static readonly CardTheme THEME_EQUIPPED = new("C9A640", "E7D34A", "FFF3A5"); // 장착 = 데모 노랑 카드 (CardFrame_02_Yellow)
    static readonly Color EQUIPPED_BAR = Hex("A8832A");

    static CardTheme cardTheme; // BuildDemo 동안만: 카드 색 고정

    static void PaintCard(Transform card, CardTheme t)
    {
        foreach (Image img in card.GetComponentsInChildren<Image>(true))
        {
            if (img.name == "Bg(Mask)") img.color = t.bg;
            else if (img.name == "InnerBorder") img.color = t.inner;
            else if (img.name == "HightLight") img.color = t.highlight;
        }
    }

    static void BuildDemo(MinionManageCanvas c, RectTransform safe, CardTheme theme)
    {
        cardTheme = theme;
        try { BuildDemoInner(c, safe); }
        finally { cardTheme = null; }
    }

    static void BuildDemoInner(MinionManageCanvas c, RectTransform safe)
    {
        safe.parent.GetComponent<Image>().color = UiDemoStyle.BG;
        var top = new Vector2(0.5f, 0.895f);
        UiDemoStyle.Title(safe, top, 0, UiDemoStyle.Load("Assets/Resources/Icons/Minion.png"), "Lobby_Minion", "미니언", out _);

        // 출전 띠: 위 줄 = "출전 미니언" + 프리셋, 아래 = 카드 5칸
        const float BAND_Y = -170, BAND_H = 390;
        Image band = UiDemoStyle.Band(safe, "DeckPanel", top, BAND_Y, BAND_H, UiDemoStyle.BAND);
        RectTransform bandRt = band.rectTransform;
        TMP_Text title = UiDemoStyle.Section(bandRt, "MinionManage_Deck", "출전 미니언");
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -18), new Vector2(500, 70));
        RectTransform presets = Node(bandRt, "PresetButtons").Place(Vector2.one, Vector2.one, new Vector2(-60, -16), new Vector2(320, 76));
        Layout<HorizontalLayoutGroup>(presets.gameObject, 12, null, TextAnchor.MiddleRight);
        for (int i = 0; i < 3; i++)
            PresetButton(presets, i, new Vector2(96, 76));
        RectTransform row = Node(bandRt, "EquiptContainer").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(1122, 270));
        Layout<HorizontalLayoutGroup>(row.gameObject, 18, null, TextAnchor.MiddleCenter);
        for (int i = 0; i < 5; i++)
            EquipSlot(row, i, new Vector2(206, 270), true);

        // 목록 글씨 + 스크롤 (판 없이 바탕 그대로)
        float listTopPx = 2208 * (1 - top.y) - BAND_Y + BAND_H + 24;
        RectTransform header = Node(safe, "ListHeader");
        header.anchorMin = header.anchorMax = new Vector2(0.5f, 1 - listTopPx / 2208f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(1122, 64);
        UiDemoStyle.Section(header, "Minion_List", "미니언 리스트").rectTransform.Stretch();
        RectTransform content = ScrollArea(safe, 0.105f, 1 - (listTopPx + 70) / 2208f);
        var listBg = content.parent.parent.Find("Bg");
        if (listBg != null)
            Object.DestroyImmediate(listBg.gameObject);
        Vector2 cell = new Vector2(262, 336);
        GridContent(c, content, cell, 4, 18);
        EntryDemo(content, cell);
    }

    static void EntryDemo(Transform parent, Vector2 size)
    {
        MinionEntryPanel e = NewEntry(parent, size);
        RectTransform owned = Node(e.transform, "OwnedObject").Stretch();
        const float CARD_H = 270;
        RectTransform cardArea = Node(owned, "CardArea").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x - 16, CARD_H));
        e.minionPanel.thumImge = Card(cardArea, cardArea.sizeDelta, 196, 0, out _);
        e.minionPanel.titleText = UiDemoStyle.NameBar(owned, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(size.x - 40, 46), "이름", out Image nameBar);
        // 장착 = 카드 자체가 금색 카드로 (체크 표시 대신): 테두리·빛(카드 위) + 바탕(Mask 안, 그림 뒤) + 이름 바
        Transform card = cardArea.Find("Card");
        RectTransform usingFrame = Node(card, "Using").Stretch();
        usingFrame.SetSiblingIndex(1); // Bg(Mask) 바로 위
        Image inner = Img(usingFrame, "InnerBorder", "CardFrame_02_White_InnerBorder", THEME_EQUIPPED.inner);
        inner.rectTransform.Stretch(4, 4, 4, 4);
        Image hl = Img(usingFrame, "HightLight", "CardFrame_02_White_HighLight", THEME_EQUIPPED.highlight);
        hl.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(16.7f, -12.8f), new Vector2(25, 17));
        NoRaycast(usingFrame.gameObject);
        usingFrame.gameObject.SetActive(false);
        e.usingObject = usingFrame.gameObject;
        Transform mask = card.Find("Bg(Mask)");
        Image usingBg = Img(mask, "UsingBg", "CardFrame_02_White_Bg", THEME_EQUIPPED.bg);
        usingBg.rectTransform.Stretch();
        usingBg.transform.SetAsFirstSibling();
        usingBg.gameObject.SetActive(false);
        Image usingBar = Img(nameBar.transform, "UsingBar", "Slider_02_White_Bg", EQUIPPED_BAR);
        usingBar.rectTransform.Stretch();
        usingBar.transform.SetAsFirstSibling();
        usingBar.gameObject.SetActive(false);
        e.usingExtraObjects = new[] { usingBg.gameObject, usingBar.gameObject };
        e.ownedObject = owned.gameObject;
        Locked(e, e.transform, new Vector2(0, size.y / 2 - CARD_H / 2), 170, new Vector2(0, -size.y / 2 + 26));
        var lockedFrame = e.lockedObject.transform.Find("Frame") as RectTransform;
        if (lockedFrame != null)
            lockedFrame.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x - 16, CARD_H));
        // 잠김 Lv = 이름 바 자리 (데모: 회색 바 + 자물쇠)
        Image lvBar = Img(e.lockedObject.transform, "LvBar", "Slider_02_White_Bg", Hex("424142"));
        lvBar.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(size.x - 40, 46));
        lvBar.transform.SetSiblingIndex(1);
        e.unlockLevelText.fontSize = 32;
    }

    // ================= 위: 출전 미니언 =================
    static RectTransform DeckBox(RectTransform safe, float yMin = 0.655f, float yMax = 0.895f)
    {
        RectTransform deck = Node(safe, "DeckPanel");
        deck.anchorMin = new Vector2(0, yMin);
        deck.anchorMax = new Vector2(1, yMax);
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
        if (cardTheme != null)
        {
            // (2026-12-24 사용자) 미니언마다 다른 카드 색 금지 → 자동 색(ThumColorBackdrop) 빼고 모두 같은 색 (설치 때 칠해진 남색도 덮어씀) + 은은한 흰 빛
            ThumColorBackdrop backdrop = card.GetComponent<ThumColorBackdrop>();
            if (backdrop != null)
                Object.DestroyImmediate(backdrop);
            PaintCard(card, cardTheme);
            Transform glow = mask.Find("Glow");
            if (glow != null)
                glow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.1f);
        }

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
        e.unlockLevelText = Label(locked, "UnlockLvText", "Lv.5", 44, GRAY, TextAlignmentOptions.Center, true); // (2026-12-24 사용자) 잠금 레벨 = 회색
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
        TMP_Text t = Label(parent, "RoleText", "공격형 · 단일", size, GRAY, TextAlignmentOptions.Center);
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
            if (e.usingExtraObjects != null) foreach (GameObject x in e.usingExtraObjects) if (x != null) x.SetActive(equipping);
        }
    }
}
