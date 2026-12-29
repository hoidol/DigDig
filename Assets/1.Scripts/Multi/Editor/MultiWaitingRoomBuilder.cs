using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-29 사용자) 멀티 대기실 기능을 열린 Lobby 씬의 OnlineWaitingCanvas(= 후보 2_Full 화면 전체)에 추가 — 다시 실행해도 됨(전에 만든 것 지우고 새로), Undo 가능
//   위 묶음(빛·인원·남은 초·안내·에너지 안내)을 위로 올리고 그 자리에:
//   · PlayerList  : 참가자 8칸(2열 × 4) — 템플릿 Row(MultiWaitingRow) 1개, 실행 중 복사. 닉네임 누르면 신고·숨기기, 줄 오른쪽 = 채팅 말풍선
//   · ChatButton  : [채팅] → ChatMenu(문구 6 + 슬라임 이모지 6, 꺼 둠) · ChatMenuClose(화면 전체 투명, 누르면 닫힘)
//   · HostButtons : [봇 추가](봇 수 "0/5") [게임 시작] — 방장만 · HostOnlyText(방장이 아닐 때 안내)
//   자리·색은 씬에서 직접 고치면 됨 (코드는 연결된 오브젝트만 씀)
public static class MultiWaitingRoomBuilder
{
    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.95f);
    static readonly Color ROW = new(0.19f, 0.18f, 0.18f, 0.95f);
    static readonly Color ROW_BG = new(1f, 1f, 1f, 0.08f);
    static readonly Color ME = new(0.43f, 0.72f, 1f, 0.28f);
    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");

    static readonly string[] BUILT = { "PlayerList", "ChatButton", "ChatMenu", "ChatMenuClose", "HostButtons", "HostOnlyText" };

    const float ROW_H = 104, ROW_GAP = 14, LIST_W = 1100;

    [MenuItem("Tools/Lobby/Apply Multi Waiting Room")]
    public static void Apply()
    {
        ClearCache();
        MultiWaitingPanel p = Object.FindFirstObjectByType<MultiWaitingPanel>(FindObjectsInactive.Include);
        if (p == null)
        {
            Debug.LogWarning("[MultiWaitingRoom] 열린 씬에 MultiWaitingPanel 없음 → Lobby 씬을 열고 실행");
            return;
        }
        RectTransform safe = p.transform.Find("Panel/SafeArea") as RectTransform;
        if (safe == null)
        {
            Debug.LogWarning("[MultiWaitingRoom] Panel/SafeArea 없음 (화면 전체 2_Full 모양 기준) → UI Picker로 '2. 화면 전체'를 적용한 뒤 실행");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(p.gameObject, "Multi Waiting Room");
        foreach (string n in BUILT)
        {
            Transform old = safe.Find(n) ?? p.transform.Find(n);
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);
        }
        Build(p, safe, (RectTransform)p.transform, true);
        EditorUtility.SetDirty(p);
        EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
        Debug.Log("[MultiWaitingRoom] 대기실(참가자 목록·채팅·방장 버튼) 적용 → 씬 저장 필요");
    }

    // 후보 2_Full(OnlineWaitingCanvasCandidates.BuildFull)도 같이 씀 → UI Picker로 다시 적용해도 대기실 기능이 남음
    public static void Build(MultiWaitingPanel p, RectTransform safe, RectTransform canvasRoot, bool undo = false)
    {
        // ---- 위 묶음 올리기 (센터 기준, 1242×2208)
        Move(safe, "Glow", 0, 640, 820, 820);
        Move(safe, "Earth", 0, 640, 480, 480);
        Move(safe, "CountText", 0, 680, 1000, 220);
        if (p.countText != null) { p.countText.fontSizeMax = 200; p.countText.fontSize = 200; }
        Move(safe, "TimerText", 0, 530, 600, 84);
        Move(safe, "NoticeText", 0, 450, 1000, 64);
        Move(safe, "AiNoticeText", 0, 395, 1000, 46);
        Move(safe, "EnergeNotice", 0, -300, 820, 96);

        // ---- 참가자 목록 (2열 × 4)
        float listH = 4 * ROW_H + 3 * ROW_GAP;
        RectTransform list = Node(safe, "PlayerList");
        list.Center(0, 345 - listH / 2, LIST_W, listH);
        var grid = list.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2((LIST_W - ROW_GAP) / 2, ROW_H);
        grid.spacing = new Vector2(ROW_GAP, ROW_GAP);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        p.rowTemplate = Row(list);
        p.rowContainer = list;

        // ---- 채팅 버튼 + 메뉴
        p.chatButton = Btn(safe, "Button_02_Blue", "ChatButton", "Multi_ChatButton", "채팅", "Icon_Chat_01", new Vector2(0, -190), new Vector2(360, 104));
        Image close = Img(canvasRoot, "ChatMenuClose", null, new Color(0, 0, 0, 0.35f), true);
        close.rectTransform.Stretch();
        p.chatMenuCloseButton = close.gameObject.AddComponent<Button>();
        p.chatMenuCloseButton.targetGraphic = close;
        p.chatMenuCloseButton.transition = Selectable.Transition.None;
        close.gameObject.SetActive(false);
        p.emojis = MultiGameUiCandidates.LoadEmojis();
        p.chatMenu = ChatMenu(canvasRoot, p.emojis).gameObject;
        MultiAdminChatInputBuilder.Add(p.chatMenu); // (2026-12-29 사용자) 운영자 자유 채팅 입력 칸 (운영자 빌드에서만 보임)

        // ---- 방장 버튼 / 안내 (아래 코드 띠 위)
        RectTransform host = Node(safe, "HostButtons").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 680), new Vector2(1000, 130));
        p.addBotButton = Btn(host, "Button_02_Mint", "AddBotButton", "Multi_AddBot", "봇 추가", null, new Vector2(-255, 0), new Vector2(490, 130));
        p.botCountText = Label(p.addBotButton.transform, "BotCountText", "0/5", 34, GOLD, TextAlignmentOptions.Right, true);
        p.botCountText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26, 4), new Vector2(110, 60));
        p.startNowButton = Btn(host, "Button_02_Yellow", "StartNowButton", "Multi_StartNow", "게임 시작", null, new Vector2(255, 0), new Vector2(490, 130));
        p.hostButtonsRoot = host.gameObject;
        p.hostOnlyText = Label(safe, "HostOnlyText", "방장이 봇을 추가하거나 게임을 시작할 수 있어요.", 34, GRAY, TextAlignmentOptions.Center);
        p.hostOnlyText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 680), new Vector2(1000, 80));
        p.hostOnlyText.Key("Multi_HostCanStart");
        p.hostOnlyText.gameObject.SetActive(false);

        if (undo)
            foreach (Transform t in new Transform[] { list, p.chatButton.transform, host, p.hostOnlyText.transform, close.transform, p.chatMenu.transform })
                Undo.RegisterCreatedObjectUndo(t.gameObject, "Multi Waiting Room");
    }

    static void Move(RectTransform safe, string name, float x, float y, float w, float h)
    {
        if (safe.Find(name) is RectTransform rt)
            rt.Center(x, y, w, h);
        else
            Debug.LogWarning($"[MultiWaitingRoom] {name} 없음 (건너뜀)");
    }

    // 참가자 줄 템플릿 (꺼 둠)
    static MultiWaitingRow Row(RectTransform list)
    {
        Image bg = Img(list, "Row", "BasicFrame_Rectangle_01~04_Bg", ROW_BG);
        var row = bg.gameObject.AddComponent<MultiWaitingRow>();

        RectTransform filled = Node(bg.transform, "Filled").Stretch();
        Image me = Img(filled, "MeMark", "BasicFrame_Rectangle_01~04_Bg", ME);
        me.rectTransform.Stretch();
        me.gameObject.SetActive(false);
        row.meMark = me.gameObject;

        row.nicknameText = Label(filled, "NicknameText", "닉네임", 40, Color.white, TextAlignmentOptions.Left, true);
        row.nicknameText.rectTransform.Stretch(28, 8, 150, 8);
        row.nicknameText.enableAutoSizing = true;
        row.nicknameText.fontSizeMin = 22;
        row.nicknameText.fontSizeMax = 40;
        row.nicknameText.textWrappingMode = TextWrappingModes.NoWrap;
        row.nicknameText.overflowMode = TextOverflowModes.Ellipsis;
        row.nicknameText.raycastTarget = true;
        row.nicknameButton = row.nicknameText.gameObject.AddComponent<Button>();
        row.nicknameButton.targetGraphic = row.nicknameText;
        row.nicknameButton.transition = Selectable.Transition.None;

        Image hostMark = Img(filled, "HostMark", "Label_Tapered_01_White_Bg", GOLD);
        hostMark.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(120, 56));
        TMP_Text ht = Label(hostMark.transform, "Text", "방장", 28, Hex("3A2A00"), TextAlignmentOptions.Center);
        ht.rectTransform.Stretch(6, 2, 6, 4);
        ht.enableAutoSizing = true;
        ht.fontSizeMin = 16;
        ht.fontSizeMax = 28;
        ht.Key("Multi_Host");
        hostMark.gameObject.SetActive(false);
        row.hostMark = hostMark.gameObject;
        row.filledObject = filled.gameObject;

        TMP_Text empty = Label(bg.transform, "EmptyText", "빈자리", 34, new Color(GRAY.r, GRAY.g, GRAY.b, 0.6f), TextAlignmentOptions.Center);
        empty.rectTransform.Stretch(10, 6, 10, 6);
        empty.Key("Multi_EmptySeat");
        empty.gameObject.SetActive(false);
        row.emptyObject = empty.gameObject;

        row.chatBubble = Bubble(bg.transform);
        bg.gameObject.SetActive(false);
        return row;
    }

    // 말풍선: 줄 오른쪽 위에 겹침 (꺼 둠, MultiChatBubble이 3초 뒤 끔)
    static MultiChatBubble Bubble(Transform row)
    {
        Image bg = Img(row, "ChatBubble", "BubbleFrame_03_White_Right_Bg", Color.white);
        bg.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 6), new Vector2(300, 88));
        var b = bg.gameObject.AddComponent<MultiChatBubble>();
        b.text = Label(bg.transform, "Text", "좋아요!", 30, DARK, TextAlignmentOptions.Center);
        b.text.rectTransform.Stretch(16, 8, 28, 8);
        b.text.enableAutoSizing = true;
        b.text.fontSizeMin = 18;
        b.text.fontSizeMax = 32;
        b.text.textWrappingMode = TextWrappingModes.NoWrap;
        b.emoji = Img(bg.transform, "Emoji", null);
        b.emoji.preserveAspect = true;
        b.emoji.rectTransform.Stretch(16, 4, 28, 4);
        b.emoji.gameObject.SetActive(false);
        bg.gameObject.SetActive(false);
        return b;
    }

    // 채팅 메뉴: 문구 2열 × 3 + 슬라임 이모지 3열 × 2 (화면 가운데, 꺼 둠)
    static RectTransform ChatMenu(RectTransform root, Sprite[] emojis)
    {
        const float w = 960, pad = 24, phraseH = 100, gap = 12, emojiH = 150;
        float phrasesH = 3 * phraseH + 2 * gap;
        float emojisH = 2 * emojiH + gap;
        float h = pad + phrasesH + gap * 2 + emojisH + pad;
        Image bg = Img(root, "ChatMenu", "BasicFrame_Rectangle_01~04_Bg", PANEL, true);
        bg.rectTransform.Center(0, -60 + h / 2, w, h);

        RectTransform phrases = Node(bg.transform, "Phrases");
        phrases.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -pad), new Vector2(w - pad * 2, phrasesH));
        var pg = phrases.gameObject.AddComponent<GridLayoutGroup>();
        pg.cellSize = new Vector2((w - pad * 2 - gap) / 2, phraseH);
        pg.spacing = new Vector2(gap, gap);
        pg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        pg.constraintCount = 2;
        for (int i = 0; i < MultiChat.PHRASE_COUNT; i++)
        {
            Image b = Img(phrases, $"Phrase{i + 1}", "BasicFrame_Rectangle_01~04_Bg", ROW, true);
            TMP_Text t = Label(b.transform, "Text", "문구", 40, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(12, 6, 12, 6);
            t.enableAutoSizing = true;
            t.fontSizeMin = 22;
            t.fontSizeMax = 42;
            t.Key(MultiChat.PhraseKey(i));
            Item(b, MultiChat.PhraseId(i));
        }

        RectTransform emo = Node(bg.transform, "Emojis");
        emo.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, pad), new Vector2(w - pad * 2, emojisH));
        var eg = emo.gameObject.AddComponent<GridLayoutGroup>();
        eg.cellSize = new Vector2((w - pad * 2 - gap * 2) / 3, emojiH);
        eg.spacing = new Vector2(gap, gap);
        eg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        eg.constraintCount = 3;
        for (int i = MultiChat.MENU_EMOJI_START; i < MultiChat.EMOJI_NAMES.Length; i++)
        {
            Image b = Img(emo, $"Emoji{i + 1}", "BasicFrame_Rectangle_01~04_Bg", ROW, true);
            Image ic = Img(b.transform, "Icon", null);
            ic.sprite = emojis != null && i < emojis.Length ? emojis[i] : null;
            ic.preserveAspect = true;
            ic.rectTransform.Stretch(10, 10, 10, 10);
            Item(b, MultiChat.EmojiId(i));
            b.gameObject.AddComponent<UiPressScale>();
        }
        bg.gameObject.SetActive(false);
        return bg.rectTransform;
    }

    static void Item(Image bg, string id)
    {
        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        bg.gameObject.AddComponent<MultiChatItemButton>().id = id;
    }

    // Layer Lab 버튼 + 아이콘(선택) + 글씨(번역). 클릭 연결은 코드(MultiWaitingPanel.Awake)
    static Button Btn(RectTransform parent, string prefab, string name, string key, string kr, string icon, Vector2 pos, Vector2 size)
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
        float left = 24;
        if (!string.IsNullOrEmpty(icon))
        {
            Image ic = Img(b, "Icon", icon);
            ic.preserveAspect = true;
            ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.5f + 10, 4), new Vector2(size.y * 0.55f, size.y * 0.55f));
            left = size.y * 0.8f;
        }
        TMP_Text t = Label(b, "Text", kr, Mathf.Min(52, size.y * 0.38f), Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(left, 10, 24, 16);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.Key(key);
        return btn;
    }
}
