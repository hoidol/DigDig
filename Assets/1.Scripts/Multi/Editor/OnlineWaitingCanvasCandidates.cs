using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 로비 온라인 게임 대기 창(OnlineWaitingCanvas = MultiWaitingPanel) 모양 후보 3종 — Layer Lab 부품 조립
//   켜고 끄기 = 캔버스 루트 오브젝트 자체 (MultiWaitingPanel.SetVisible, 씬에서 꺼 둠). 안쪽 창은 항상 켜져 있음 (root 연결 안 함)
//   들어가는 것(지금 씬과 같은 연결): 인원 "1/8"(크게) · 남은 초 · 상태 안내 · AI 봇 안내(작게) · 방 코드 + 방장 표시 · 내 전적 · [친구 초대] · [취소](방이 차면 코드가 숨김)
//   화면 전체를 막음 (대기 중엔 다른 로비 화면 못 씀)
//   1_Card   : 리본 팝업 — 전적 띠 / 큰 인원 + 둥근 시계 / 안내 2줄 / 코드 띠(방장 ★) / [친구 초대][취소] 나란히
//   2_Full   : 화면 전체 연출 — 위 제목, 가운데 빛 + 아주 큰 인원, 남은 초, 안내 / 아래 코드 띠 + 넓은 [친구 초대] + 작은 [취소]
//   3_Sheet  : 아래 시트 (로비가 위로 비침) — 왼쪽 큰 인원 / 오른쪽 남은 초·안내 / 코드 띠 / [친구 초대][취소]
// 비교·적용 = Tools/UI/UI Picker (Lobby 씬). 적용 후 캔버스 루트는 꺼 둠
public static class OnlineWaitingCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/OnlineWaitingCanvas";

    static readonly (string file, string label)[] FILES =
    {
        ("OnlineWaiting_1_Card", "1. 리본 팝업 (인원 + 시계)"),
        ("OnlineWaiting_2_Full", "2. 화면 전체 (아주 큰 인원)"),
        ("OnlineWaiting_3_Sheet", "3. 아래 시트"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "온라인 대기 창 (OnlineWaitingCanvas)",
        componentType = typeof(MultiWaitingPanel),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color BLUE_GLOW = Hex("6FB7FF");

    [MenuItem("Tools/UI/OnlineWaitingCanvas/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildCard);
            Save(scene, FILES[1].file, BuildFull);
            Save(scene, FILES[2].file, BuildSheet);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[OnlineWaitingCanvas] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, Lobby 씬)");
    }

    static void Save(Scene scene, string file, System.Action<MultiWaitingPanel, RectTransform> build)
    {
        var go = new GameObject("OnlineWaitingCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1500; // 지금 씬과 같음 (로비 창들 위)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var p = go.AddComponent<MultiWaitingPanel>();
        p.root = null; // 캔버스 루트째 켜고 끔
        build(p, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 리본 팝업 =================
    static void BuildCard(MultiWaitingPanel p, RectTransform root)
    {
        Block(root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Blue", "Box").Center(0, 40, 1000, 1500);
        Hit(box.gameObject);
        Ribbon(box, "Title_01_Deco_Blue", new Vector2(0, -6), new Vector2(720, 126));

        RecordBand(p, box, -150, 860, 100);
        // 큰 인원 + 둥근 시계 (남은 초)
        RectTransform clock = Node(box, "Clock").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(520, 520));
        Image ring = Img(clock, "Ring", "BasicFrame_Circle_H70_White_Border", Hex("4A7FC0"));
        ring.rectTransform.Stretch();
        Image fill = Img(clock, "Fill", "BasicFrame_Circle_H70_White_Bg", new Color(0.08f, 0.1f, 0.16f, 0.9f));
        fill.rectTransform.Stretch(14, 14, 14, 14);
        p.countText = Big(clock, "CountText", "1/8", 210, Color.white);
        p.countText.rectTransform.Stretch(30, 110, 30, 90);
        p.timerText = Big(clock, "TimerText", "300초", 60, GOLD);
        p.timerText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(360, 80));

        Notices(p, box, -840, 900);
        CodeBand(p, box, -1010, 760, 96);

        RectTransform row = Node(box, "Buttons").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(880, 140));
        p.inviteButton = Btn(row, "Button_02_Blue", "InviteButton", "Multi_Invite", "친구 초대", "friend", new Vector2(-222, 0), new Vector2(420, 140));
        p.cancelButton = Btn(row, "Button_02_Gray", "CancelButton", "Multi_CancelButton", "취소", null, new Vector2(222, 0), new Vector2(420, 140));
    }

    // ================= 2. 화면 전체 =================
    static void BuildFull(MultiWaitingPanel p, RectTransform root)
    {
        Image bg = Img(root, "Panel", null, new Color(0.04f, 0.05f, 0.09f, 0.96f), true);
        bg.rectTransform.Stretch();
        RectTransform safe = Node(bg.transform, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();

        TMP_Text title = Label(safe, "TitleText", "온라인 게임", 70, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -120, 1000, 100);
        title.Key("Multi_StartButton");
        RecordBand(p, safe, -240, 820, 96);

        Image glow = Img(safe, "Glow", "FxCoreGlow", new Color(BLUE_GLOW.r, BLUE_GLOW.g, BLUE_GLOW.b, 0.45f));
        glow.rectTransform.Center(0, 260, 1000, 1000);
        Image earth = Img(safe, "Earth", "Misc_Earth_01", new Color(1, 1, 1, 0.18f));
        earth.preserveAspect = true;
        earth.rectTransform.Center(0, 260, 620, 620);
        p.countText = Big(safe, "CountText", "1/8", 300, Color.white);
        p.countText.rectTransform.Center(0, 270, 1000, 340);
        p.timerText = Big(safe, "TimerText", "300초", 76, GOLD);
        p.timerText.rectTransform.Center(0, 40, 600, 100);
        Notices(p, safe, 0, 1000, center: true, y: -80);

        CodeBand(p, safe, 0, 820, 104, bottom: true, y: 520);
        p.inviteButton = Btn(safe, "Button_03_Blue", "InviteButton", "Multi_Invite", "친구 초대", "friend", new Vector2(0, 330), new Vector2(820, 170), bottom: true);
        p.cancelButton = Btn(safe, "Button_02_Gray", "CancelButton", "Multi_CancelButton", "취소", null, new Vector2(0, 150), new Vector2(360, 110), bottom: true);
        // (2026-12-29 사용자) 대기실: 참가자 목록·빠른 채팅·방장 버튼 (위 묶음 자리도 옮김). 씬의 에너지 안내(EnergeNotice)는 Apply Multi Entry Changes가 넣음
        MultiWaitingRoomBuilder.Build(p, safe, root);
    }

    // ================= 3. 아래 시트 =================
    static void BuildSheet(MultiWaitingPanel p, RectTransform root)
    {
        Block(root, 0.6f);
        RectTransform sheet = Node(root, "Sheet").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(1242, 1060));
        Hit(sheet.gameObject);
        Part(sheet, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        RectTransform content = Node(sheet, "Content").Stretch(70, 70, 70, 60);

        TMP_Text title = Label(content, "TitleText", "온라인 게임", 60, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -10), new Vector2(600, 84));
        title.Key("Multi_StartButton");
        p.recordText = Label(content, "RecordText", "우승 0 · 클리어 0", 34, GOLD, TextAlignmentOptions.Right, true);
        p.recordText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -24), new Vector2(480, 60));

        // 왼쪽 큰 인원 (둥근 판)
        RectTransform left = Node(content, "CountPanel").Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -120), new Vector2(420, 420));
        Image ring = Img(left, "Ring", "BasicFrame_Circle_H70_White_Border", Hex("4A7FC0"));
        ring.rectTransform.Stretch();
        Image fill = Img(left, "Fill", "BasicFrame_Circle_H70_White_Bg", new Color(0.08f, 0.1f, 0.16f, 0.95f));
        fill.rectTransform.Stretch(12, 12, 12, 12);
        p.countText = Big(left, "CountText", "1/8", 170, Color.white);
        p.countText.rectTransform.Stretch(30, 60, 30, 60);

        // 오른쪽 남은 초 + 안내
        RectTransform right = Node(content, "Status").Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -130), new Vector2(620, 400));
        p.timerText = Big(right, "TimerText", "300초", 96, GOLD);
        p.timerText.alignment = TextAlignmentOptions.Left;
        p.timerText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(620, 130));
        p.noticeText = Label(right, "NoticeText", "다른 유저를 기다리는 중…", 38, Color.white, TextAlignmentOptions.TopLeft, true);
        p.noticeText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -150), new Vector2(620, 110));
        p.aiNoticeText = Label(right, "AiNoticeText", "부족한 인원은 AI봇으로 대체됩니다.", 28, GRAY, TextAlignmentOptions.TopLeft);
        p.aiNoticeText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -270), new Vector2(620, 90));

        CodeBand(p, content, -580, 1102, 100);
        RectTransform row = Node(content, "Buttons").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(1102, 150));
        p.inviteButton = Btn(row, "Button_02_Blue", "InviteButton", "Multi_Invite", "친구 초대", "friend", new Vector2(-279, 0), new Vector2(544, 150));
        p.cancelButton = Btn(row, "Button_02_Gray", "CancelButton", "Multi_CancelButton", "취소", null, new Vector2(279, 0), new Vector2(544, 150));
    }

    // ================= 공용 =================
    // 화면 전체 막기 (누르면 아무 일 없음)
    static void Block(RectTransform root, float alpha) => Dim(root, alpha);

    static void Ribbon(RectTransform box, string prefab, Vector2 pos, Vector2 size)
    {
        RectTransform ribbon = Part(box, prefab, "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = "온라인 게임";
            t.fontSize = 56;
            t.Key("Multi_StartButton");
        }
        NoRaycast(ribbon.gameObject);
    }

    static TMP_Text Big(RectTransform parent, string name, string text, float font, Color color)
    {
        TMP_Text t = Label(parent, name, text, font, color, TextAlignmentOptions.Center, true);
        t.enableAutoSizing = true;
        t.fontSizeMin = 24;
        t.fontSizeMax = font;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // 전적 띠: 트로피 + "우승 N · 클리어 N"
    static void RecordBand(MultiWaitingPanel p, RectTransform parent, float y, float width, float height)
    {
        Image bg = Img(parent, "RecordBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        bg.rectTransform.Top(0, y, width, height);
        Image trophy = Img(bg.transform, "Trophy", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(height - 24, height - 24));
        p.recordText = Label(bg.transform, "RecordText", "우승 0 · 클리어 0", 40, GOLD, TextAlignmentOptions.Center, true);
        p.recordText.rectTransform.Stretch(height, 6, 24, 6);
        p.recordText.enableAutoSizing = true;
        p.recordText.fontSizeMin = 20;
        p.recordText.fontSizeMax = 40;
    }

    // 상태 안내 + AI 봇 안내
    static void Notices(MultiWaitingPanel p, RectTransform parent, float topY, float width, bool center = false, float y = 0)
    {
        p.noticeText = Label(parent, "NoticeText", "다른 유저를 기다리는 중…", 40, Color.white, TextAlignmentOptions.Center, true);
        p.aiNoticeText = Label(parent, "AiNoticeText", "부족한 인원은 AI봇으로 대체됩니다.", 28, GRAY, TextAlignmentOptions.Center);
        if (center)
        {
            p.noticeText.rectTransform.Center(0, y, width, 70);
            p.aiNoticeText.rectTransform.Center(0, y - 70, width, 50);
        }
        else
        {
            p.noticeText.rectTransform.Top(0, topY, width, 70);
            p.aiNoticeText.rectTransform.Top(0, topY - 74, width, 50);
        }
    }

    // 코드 띠: 열쇠 + "코드 1234567" + 방장 ★
    static void CodeBand(MultiWaitingPanel p, RectTransform parent, float topY, float width, float height, bool bottom = false, float y = 0)
    {
        Image bg = Img(parent, "CodeBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        if (bottom)
            bg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(width, height));
        else
            bg.rectTransform.Top(0, topY, width, height);
        Image key = Img(bg.transform, "Icon", "Economy_Key_02_Gold");
        key.preserveAspect = true;
        key.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(height - 24, height - 24));
        p.codeText = Label(bg.transform, "CodeText", "코드 1234567", 46, GOLD, TextAlignmentOptions.Center, true);
        p.codeText.rectTransform.Stretch(height, 4, height, 4);
        p.codeText.textWrappingMode = TextWrappingModes.NoWrap;
        // 방장 표시
        Image host = Img(bg.transform, "HostMark", "Label_Tapered_01_White_Bg", GOLD);
        host.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(140, height - 30));
        TMP_Text ht = Label(host.transform, "Text", "방장", 30, Hex("3A2A00"), TextAlignmentOptions.Center);
        ht.rectTransform.Stretch(6, 2, 6, 4);
        ht.enableAutoSizing = true;
        ht.fontSizeMin = 16;
        ht.fontSizeMax = 30;
        ht.Key("Multi_Host");
        host.gameObject.SetActive(false);
        p.hostMark = host.gameObject;
    }

    // Layer Lab 버튼 + 아이콘(선택) + 글씨(번역). 클릭 연결은 코드(Awake)
    static Button Btn(RectTransform parent, string prefab, string name, string key, string kr, string icon, Vector2 pos, Vector2 size, bool bottom = false)
    {
        RectTransform b = Part(parent, prefab, name);
        if (bottom)
            b.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), pos, size);
        else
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

    // ================= 미리보기 예시 (대기 중 3/8, 내가 방장) =================
    public static void FillSample(GameObject go)
    {
        var p = go.GetComponent<MultiWaitingPanel>();
        if (p == null)
            return;
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
            {
                try
                {
                    string s = TranslateManager.GetText(tt.key);
                    if (!string.IsNullOrEmpty(s) && !s.StartsWith("*")) tt.text.text = s;
                }
                catch { }
            }
        p.countText.text = "3/8";
        p.timerText.text = "247초";
        p.recordText.text = "우승 3 · 클리어 12";
        p.codeText.text = "코드 4829163";
        p.hostMark.SetActive(true);
    }
}
