using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 멀티 판 전용 UI(MultiGameUI 씬 MultiGameUICanvas 아래 4개 창) 모양 후보 — Layer Lab 부품 조립, UI Picker 대상 4개
//   옛 MultiGame 씬(아이템 상점·강화·슬라임 관리)은 안 쓰는 씬이라 제외
//   ① PlayersPanel  (MultiPlayersPanel, 판 중 오른쪽 위 다른 유저 7명) — 고민 = "누가 앞서 가나, 누구 판을 볼까" + 내 판을 가리지 않기
//        (2026-12-13 사용자) 4~6 = InGame 위쪽 HUD가 바뀌어 겹치지 않는 위치·크기 후보, 미리보기에 HUD 자리를 빨간 반투명 상자로 표시
//        1_Card   : 이름·용사 2줄 + 오른쪽 WAVE·진행 막대 + 눈 버튼
//        2_Slim   : 좁은 한 줄(이름 · WAVE) + 아래 얇은 진행 막대, 줄 전체가 [보기]
//        3_Bar    : 이름·용사 한 줄 + 진행 막대 안에 WAVE 글씨 + 눈 버튼
//   ② ReadyPanel    (MultiReadyPanel, 시작 전 8명 + 카운트다운 + READY)
//        1_Popup  : 파란 리본 팝업 · 둥근 카운트다운 · 8줄(방장·READY 표) · 초록 [READY]
//        2_Grid   : 화면 전체 · 큰 카운트다운 + 빛 · 2×4 카드(초상 원 · READY 띠) · 넓은 [READY]
//        3_Sheet  : 아래 시트(판이 위로 비침) · 제목 + 오른쪽 카운트다운 · 2열 칩(체크 원) · [READY]
//   ③ ResultPanel   (MultiResultPanel, 내 판이 끝나면 순위 8명 + 우승/클리어/게임 종료 + 전적)
//        1_Popup  : 노란 리본 팝업 · 트로피 · 전적 띠 · 8줄(1~3등 메달) · [로비로]
//        2_Full   : 화면 전체 · 큰 트로피 + 빛 · 큰 제목 · 카드 줄 · 넓은 [로비로]
//        3_Sheet  : 아래 시트 · 제목·전적 왼쪽 / 트로피 오른쪽 · 촘촘한 줄 · [로비로]
//   ④ SpectatePanel (MultiSpectatePanel, [보기] = 다른 유저 판 카메라 화면 RawImage)
//        1_Frame  : 이름 리본 + 정보 · 테두리 안 화면 · 양옆 < > · 아래 [닫기]
//        2_Overlay: 화면 전체가 판 · 위 반투명 띠(눈·이름·정보·X) · 아래 반투명 띠(< >) → 판을 가장 크게
//        3_Plate  : 위 "보기" 표 · 가로 꽉 찬 화면 · 아래 이름판(양끝 < >) · [닫기]
//   줄은 씬처럼 꺼 둔 템플릿 1개(코드가 복사). 줄 스크립트 선택 필드: MultiStatusRow.waveFill(진행 막대), MultiResultRow.rankMarks(메달)
//   [씬에 적용] = MultiGameUI 씬을 열고 (Spectate의 world·Players의 spectatePanel 연결은 UI Picker가 자동으로 이어 줌)
public static class MultiGameUiCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MultiGameUI";
    const string MAP = "Assets/2.Sprites/Map.png"; // 미리보기 배경·보기 화면 예시

    static readonly (string, string)[] PLAYERS =
    {
        ("Players_1_Card", "1. 2줄 카드 + 막대 + 눈 버튼"),
        ("Players_2_Slim", "2. 좁은 한 줄 (줄 전체가 보기)"),
        ("Players_3_Bar", "3. 막대 안 WAVE + 눈 버튼"),
        // (2026-12-13 사용자) InGame 위쪽 HUD가 바뀌어(오른쪽 위 배속·피해 집계·미션 버튼 줄) 겹침 → 위치·크기 후보
        ("Players_4_RightNarrow", "4. 오른쪽 버튼 줄 아래 · 좁은 줄"),
        ("Players_5_RightBeside", "5. 버튼 줄 왼쪽 옆 · 좁은 줄"),
        ("Players_6_ChipsTop", "6. 위쪽 HUD 아래 가로 칩 4×2"),
        // (2026-12-13 사용자) 오른쪽 아래 (용사 스킬 HUD 위 ↔ 브레이크타임 카드 창 위) + 빠른 채팅
        ("Players_7_BottomChat", "7. 오른쪽 아래 + 빠른 채팅"),
    };
    static readonly (string, string)[] READY =
    {
        ("Ready_1_Popup", "1. 리본 팝업 + 8줄"),
        ("Ready_2_Grid", "2. 화면 전체 2×4 카드"),
        ("Ready_3_Sheet", "3. 아래 시트 2열 칩"),
    };
    static readonly (string, string)[] RESULT =
    {
        ("Result_1_Popup", "1. 리본 팝업 + 메달 줄"),
        ("Result_2_Full", "2. 화면 전체 큰 트로피"),
        ("Result_3_Sheet", "3. 아래 시트"),
    };
    static readonly (string, string)[] SPECTATE =
    {
        ("Spectate_1_Frame", "1. 테두리 화면 + 양옆 화살표"),
        ("Spectate_2_Overlay", "2. 화면 전체 + 반투명 띠"),
        ("Spectate_3_Plate", "3. 가로 꽉 찬 화면 + 이름판"),
    };

    public static readonly UiPickerWindow.Target PlayersTarget = new()
    {
        title = "멀티 판 다른 유저 목록 (MultiGameUI/PlayersPanel)",
        componentType = typeof(MultiPlayersPanel),
        folder = FOLDER, candidates = PLAYERS, build = BuildPlayers, fillSample = FillPlayers,
    };
    public static readonly UiPickerWindow.Target ReadyTarget = new()
    {
        title = "멀티 시작 전 Ready 창 (MultiGameUI/ReadyPanel)",
        componentType = typeof(MultiReadyPanel),
        folder = FOLDER, candidates = READY, build = BuildReady, fillSample = FillReady,
    };
    public static readonly UiPickerWindow.Target ResultTarget = new()
    {
        title = "멀티 결과 창 (MultiGameUI/ResultPanel)",
        componentType = typeof(MultiResultPanel),
        folder = FOLDER, candidates = RESULT, build = BuildResult, fillSample = FillResult,
    };
    public static readonly UiPickerWindow.Target SpectateTarget = new()
    {
        title = "멀티 보기 화면 (MultiGameUI/SpectatePanel)",
        componentType = typeof(MultiSpectatePanel),
        folder = FOLDER, candidates = SPECTATE, build = BuildSpectate, fillSample = FillSpectate,
    };

    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.9f);
    static readonly Color ROW = new(0.19f, 0.18f, 0.18f, 0.95f);
    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color CYAN = Hex("8FE3FF");
    static readonly Color GREEN = Hex("4CC85C");
    static readonly Color BLUE = Hex("3F86E0");

    // ================= 만들기 =================
    [MenuItem("Tools/UI/MultiGameUI/Create All Candidates (4x3)")]
    public static void BuildAllTargets()
    {
        BuildPlayers();
        BuildReady();
        BuildResult();
        BuildSpectate();
    }

    [MenuItem("Tools/UI/MultiGameUI/Create Players Candidates (7)")]
    public static void BuildPlayers() => Build("PlayersPanel", PLAYERS, BuildPlayersCard, BuildPlayersSlim, BuildPlayersBar,
        BuildPlayersRightNarrow, BuildPlayersRightBeside, BuildPlayersChipsTop, BuildPlayersBottomChat);

    [MenuItem("Tools/UI/MultiGameUI/Create Ready Candidates (3)")]
    public static void BuildReady() => Build("ReadyPanel", READY, BuildReadyPopup, BuildReadyGrid, BuildReadySheet);

    [MenuItem("Tools/UI/MultiGameUI/Create Result Candidates (3)")]
    public static void BuildResult() => Build("ResultPanel", RESULT, BuildResultPopup, BuildResultFull, BuildResultSheet);

    [MenuItem("Tools/UI/MultiGameUI/Create Spectate Candidates (3)")]
    public static void BuildSpectate() => Build("SpectatePanel", SPECTATE, BuildSpectateFrame, BuildSpectateOverlay, BuildSpectatePlate);

    static void Build(string rootName, (string file, string label)[] files, params System.Action<RectTransform>[] builders)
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
            for (int i = 0; i < files.Length; i++)
                SavePart(scene, $"{FOLDER}/{files[i].file}.prefab", rootName, builders[i]);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MultiGameUI] {rootName} 후보 {files.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, MultiGameUI 씬)");
    }

    // ================= ① 다른 유저 목록 =================
    // 1. 2줄 카드
    static void BuildPlayersCard(RectTransform root)
    {
        var p = root.gameObject.AddComponent<MultiPlayersPanel>();
        root.Place(Vector2.one, Vector2.one, new Vector2(-12, -150), new Vector2(540, 860));
        p.toggleButton = ToggleHeader(root, new Vector2(300, 68), out p.toggleText);

        const float rowH = 100, gap = 6;
        Image list = Img(root, "List", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.5f));
        list.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(0, -76), new Vector2(540, 7 * rowH + 6 * gap + 16));
        Layout<VerticalLayoutGroup>(list.gameObject, gap, new RectOffset(8, 8, 8, 8), TextAnchor.UpperCenter, true, true);
        p.listRoot = list.gameObject;
        p.rowContainer = list.transform;

        Image rowBg = Img(list.transform, "StatusRow_Template", "BasicFrame_Rectangle_01~04_Bg", ROW);
        Height(rowBg.gameObject, rowH);
        var row = rowBg.gameObject.AddComponent<MultiStatusRow>();
        row.nicknameText = Line(rowBg.transform, "NicknameText", "닉네임", 32, Color.white, 22, 18, 300);
        row.slimeText = Line(rowBg.transform, "SlimeText", "Lv.5 기사", 24, GRAY, 22, -22, 300);
        row.waveText = Label(rowBg.transform, "WaveText", "WAVE 12", 28, CYAN, TextAlignmentOptions.Right, true);
        row.waveText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-112, 16), new Vector2(150, 36));
        row.waveText.textWrappingMode = TextWrappingModes.NoWrap;
        Image bar = Bar(rowBg.transform, "WaveBar", CYAN, out row.waveFill);
        bar.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-112, -20), new Vector2(150, 14));
        row.viewButton = IconButton(rowBg.transform, "ViewButton", "Item_Eye_01", BLUE, new Vector2(1, 0.5f), new Vector2(-50, 0), 80);
        row.reachedMark = Crown(rowBg.transform, new Vector2(0, 1), new Vector2(8, -2), 40);
        rowBg.gameObject.SetActive(false);
        p.rowTemplate = row;
    }

    // 2. 좁은 한 줄
    static void BuildPlayersSlim(RectTransform root)
    {
        var p = root.gameObject.AddComponent<MultiPlayersPanel>();
        root.Place(Vector2.one, Vector2.one, new Vector2(-12, -150), new Vector2(400, 700));
        p.toggleButton = ToggleHeader(root, new Vector2(240, 60), out p.toggleText);

        const float rowH = 76, gap = 4;
        RectTransform list = Node(root, "List").Place(Vector2.one, Vector2.one, new Vector2(0, -66), new Vector2(400, 7 * rowH + 6 * gap));
        Layout<VerticalLayoutGroup>(list.gameObject, gap, new RectOffset(), TextAnchor.UpperCenter, true, true);
        p.listRoot = list.gameObject;
        p.rowContainer = list;

        Image rowBg = Img(list, "StatusRow_Template", "BasicFrame_Rectangle_01~04_Bg", new Color(0.08f, 0.08f, 0.09f, 0.78f));
        Height(rowBg.gameObject, rowH);
        var row = rowBg.gameObject.AddComponent<MultiStatusRow>();
        row.reachedMark = Crown(rowBg.transform, new Vector2(0, 0.5f), new Vector2(30, 4), 38, center: true);
        row.nicknameText = Line(rowBg.transform, "NicknameText", "닉네임", 28, Color.white, 58, 4, 150);
        row.waveText = Label(rowBg.transform, "WaveText", "WAVE 12", 26, CYAN, TextAlignmentOptions.Right, true);
        row.waveText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 4), new Vector2(140, 34));
        row.waveText.textWrappingMode = TextWrappingModes.NoWrap;
        Image bar = Bar(rowBg.transform, "WaveBar", CYAN, out row.waveFill, 2);
        bar.rectTransform.anchorMin = new Vector2(0, 0);
        bar.rectTransform.anchorMax = new Vector2(1, 0);
        bar.rectTransform.pivot = new Vector2(0.5f, 0);
        bar.rectTransform.offsetMin = new Vector2(12, 8);
        bar.rectTransform.offsetMax = new Vector2(-12, 16);
        // 줄 전체가 [보기]
        row.viewButton = rowBg.gameObject.AddComponent<Button>();
        rowBg.raycastTarget = true;
        row.viewButton.targetGraphic = rowBg;
        rowBg.gameObject.SetActive(false);
        p.rowTemplate = row;
    }

    // 3. 막대 안 WAVE
    static void BuildPlayersBar(RectTransform root)
    {
        var p = root.gameObject.AddComponent<MultiPlayersPanel>();
        root.Place(Vector2.one, Vector2.one, new Vector2(-12, -150), new Vector2(500, 860));
        p.toggleButton = ToggleHeader(root, new Vector2(280, 64), out p.toggleText, "Label_Tapered_01_White_Bg", Hex("2C4E7A"));

        const float rowH = 104, gap = 8;
        RectTransform list = Node(root, "List").Place(Vector2.one, Vector2.one, new Vector2(0, -74), new Vector2(500, 7 * rowH + 6 * gap));
        Layout<VerticalLayoutGroup>(list.gameObject, gap, new RectOffset(), TextAnchor.UpperCenter, true, true);
        p.listRoot = list.gameObject;
        p.rowContainer = list;

        Image rowBg = Img(list, "StatusRow_Template", "BasicFrame_Rectangle_01~04_Bg", PANEL);
        Height(rowBg.gameObject, rowH);
        var row = rowBg.gameObject.AddComponent<MultiStatusRow>();
        RectTransform border = Part(rowBg.transform, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        NoRaycast(border.gameObject);
        row.nicknameText = Line(rowBg.transform, "NicknameText", "닉네임", 30, Color.white, 20, 22, 270);
        row.slimeText = Label(rowBg.transform, "SlimeText", "Lv.5 기사", 24, GRAY, TextAlignmentOptions.Right);
        row.slimeText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-106, 22), new Vector2(170, 34));
        row.slimeText.textWrappingMode = TextWrappingModes.NoWrap;
        row.slimeText.overflowMode = TextOverflowModes.Ellipsis;
        Image bar = Bar(rowBg.transform, "WaveBar", Hex("3A8FD8"), out row.waveFill, 3);
        bar.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, -22), new Vector2(370, 36));
        row.waveText = Label(bar.transform, "WaveText", "WAVE 12", 24, Color.white, TextAlignmentOptions.Center, true);
        row.waveText.rectTransform.Stretch();
        row.waveText.textWrappingMode = TextWrappingModes.NoWrap;
        row.viewButton = IconButton(rowBg.transform, "ViewButton", "Item_Eye_01", BLUE, new Vector2(1, 0.5f), new Vector2(-48, -8), 72);
        row.reachedMark = Crown(rowBg.transform, new Vector2(1, 1), new Vector2(-18, 8), 40, center: true);
        rowBg.gameObject.SetActive(false);
        p.rowTemplate = row;
    }

    // ---- (2026-12-13 사용자) 위치·크기 후보: InGame 위쪽 HUD(1242×2208 기준) 오른쪽 위 = 배속 x -290~-130 · 피해 집계/미션 버튼 x -116~-6, y -20~-256,
    //      왼쪽 위 = wave 띠 y -44~-140 · 적 정보 y -270~-410 → 이 자리를 피함. 줄 모양 = 2 Slim(좁은 한 줄, 줄 전체가 [보기])을 작게
    // 4. 오른쪽 버튼 줄 아래 (미션 버튼 밑부터)
    static void BuildPlayersRightNarrow(RectTransform root) =>
        NarrowList(root, new Vector2(-12, -272), 360, new Vector2(220, 56), 60, 4, 26, 24);

    // 5. 버튼 줄 왼쪽 옆 (배속 버튼 밑, 피해 집계·미션 버튼 왼쪽)
    static void BuildPlayersRightBeside(RectTransform root) =>
        NarrowList(root, new Vector2(-128, -124), 340, new Vector2(200, 52), 58, 4, 25, 23);

    static void NarrowList(RectTransform root, Vector2 pos, float width, Vector2 header, float rowH, float gap, float nameSize, float waveSize)
    {
        var p = root.gameObject.AddComponent<MultiPlayersPanel>();
        float listH = 7 * rowH + 6 * gap;
        root.Place(Vector2.one, Vector2.one, pos, new Vector2(width, header.y + 6 + listH));
        p.toggleButton = ToggleHeader(root, header, out p.toggleText);
        p.toggleText.fontSize = header.y * 0.48f;

        RectTransform list = Node(root, "List").Place(Vector2.one, Vector2.one, new Vector2(0, -(header.y + 6)), new Vector2(width, listH));
        Layout<VerticalLayoutGroup>(list.gameObject, gap, new RectOffset(), TextAnchor.UpperCenter, true, true);
        p.listRoot = list.gameObject;
        p.rowContainer = list;
        p.rowTemplate = SlimRow(list, rowH, nameSize, waveSize, 112);
    }

    // 좁은 한 줄: 왕관 · 이름 · 오른쪽 WAVE · 아래 얇은 막대, 줄 전체가 [보기]
    static MultiStatusRow SlimRow(Transform parent, float rowH, float nameSize, float waveSize, float waveWidth)
    {
        Image rowBg = Img(parent, "StatusRow_Template", "BasicFrame_Rectangle_01~04_Bg", new Color(0.08f, 0.08f, 0.09f, 0.78f));
        Height(rowBg.gameObject, rowH);
        var row = rowBg.gameObject.AddComponent<MultiStatusRow>();
        row.reachedMark = Crown(rowBg.transform, new Vector2(0, 0.5f), new Vector2(24, 3), rowH * 0.5f, center: true);
        row.nicknameText = Line(rowBg.transform, "NicknameText", "닉네임", nameSize, Color.white, 46, 3, waveWidth + 14);
        row.waveText = Label(rowBg.transform, "WaveText", "WAVE 12", waveSize, CYAN, TextAlignmentOptions.Right, true);
        row.waveText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 3), new Vector2(waveWidth, waveSize * 1.3f));
        row.waveText.textWrappingMode = TextWrappingModes.NoWrap;
        Image bar = Bar(row.transform, "WaveBar", CYAN, out row.waveFill, 2);
        bar.rectTransform.anchorMin = new Vector2(0, 0);
        bar.rectTransform.anchorMax = new Vector2(1, 0);
        bar.rectTransform.pivot = new Vector2(0.5f, 0);
        bar.rectTransform.offsetMin = new Vector2(10, 6);
        bar.rectTransform.offsetMax = new Vector2(-10, 12);
        row.viewButton = rowBg.gameObject.AddComponent<Button>();
        rowBg.raycastTarget = true;
        row.viewButton.targetGraphic = rowBg;
        rowBg.gameObject.SetActive(false);
        return row;
    }

    // 6. 위쪽 HUD(적 정보) 아래 가로 칩 4×2 (판 위쪽 끝에 얇게, 접으면 머리글만)
    static void BuildPlayersChipsTop(RectTransform root)
    {
        var p = root.gameObject.AddComponent<MultiPlayersPanel>();
        const float chipW = 290, chipH = 62, gap = 8, headerH = 52;
        float listH = 2 * chipH + gap;
        root.anchorMin = new Vector2(0, 1);
        root.anchorMax = new Vector2(1, 1);
        root.pivot = new Vector2(0.5f, 1);
        root.offsetMin = new Vector2(20, -(424 + headerH + 6 + listH));
        root.offsetMax = new Vector2(-20, -424);
        p.toggleButton = ToggleHeader(root, new Vector2(200, headerH), out p.toggleText);
        p.toggleText.fontSize = 25;

        RectTransform list = Node(root, "List");
        list.anchorMin = new Vector2(0, 1);
        list.anchorMax = new Vector2(1, 1);
        list.pivot = new Vector2(0.5f, 1);
        list.offsetMin = new Vector2(0, -(headerH + 6 + listH));
        list.offsetMax = new Vector2(0, -(headerH + 6));
        var grid = list.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(chipW, chipH);
        grid.spacing = new Vector2(gap, gap);
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        p.listRoot = list.gameObject;
        p.rowContainer = list;
        p.rowTemplate = SlimRow(list, chipH, 23, 21, 100);
    }

    // ---- (2026-12-13 사용자) 7. 오른쪽 아래 + 빠른 채팅
    //   자리 = 씬의 자리표 2개(PlayersSlot_Wave: 바닥 위 BOTTOM_WAVE_Y = 용사 스킬 HUD 323 위 / PlayersSlot_Break: BOTTOM_BREAK_Y = 카드 창 550 위)
    //   맨 아래 줄 = [채팅][참가자 ▼], 목록은 그 위로 펼쳐짐. 채팅 메뉴(문구 6 + 이모티콘 8)는 채팅 버튼 위로
    public const float BOTTOM_WAVE_Y = 332f;
    public const float BOTTOM_BREAK_Y = 558f;
    const float BC_W = 360, BC_HEADER = 56, BC_ROW = 60, BC_GAP = 4, BC_CHAT_W = 76;
    const string EMOJI_DIR = "Assets/2.Sprites/emoji";
    const string SLIME_EMOJI_DIR = "Assets/Resources/Emoji";
    const float EMOJI_CELL_H = 140, EMOJIS_H = 2 * EMOJI_CELL_H + 8;

    static void BuildPlayersBottomChat(RectTransform root)
    {
        var p = root.gameObject.AddComponent<MultiPlayersPanel>();
        p.listAbove = true;
        float listH = 7 * BC_ROW + 6 * BC_GAP;
        Vector2 br = new Vector2(1, 0);
        root.Place(br, br, new Vector2(-12, BOTTOM_WAVE_Y), new Vector2(BC_W, BC_HEADER + 6 + listH));

        // 목록 (머리글 위, 아래부터 채움)
        RectTransform list = Node(root, "List").Place(br, br, new Vector2(0, BC_HEADER + 6), new Vector2(BC_W, listH));
        Layout<VerticalLayoutGroup>(list.gameObject, BC_GAP, new RectOffset(), TextAnchor.LowerCenter, true, true);
        p.listRoot = list.gameObject;
        p.rowContainer = list;
        MultiStatusRow row = SlimRow(list, BC_ROW, 26, 24, 112);
        // 줄 왼쪽 바깥 말풍선 (꼬리 오른쪽 = 그 줄을 가리킴)
        row.chatBubble = ChatBubble(row.transform, "ChatBubble", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(250, 58), false);
        p.rowTemplate = row;

        // 맨 아래 줄: [채팅][참가자 ▼]
        p.toggleButton = ToggleHeader(root, new Vector2(BC_W - BC_CHAT_W - 8, BC_HEADER), out p.toggleText);
        ((RectTransform)p.toggleButton.transform).Place(br, br, Vector2.zero, new Vector2(BC_W - BC_CHAT_W - 8, BC_HEADER));
        p.toggleText.fontSize = 27;
        Image chatBg = Img(root, "ChatButton", "BasicFrame_Rectangle_01~04_Bg", Hex("2C4E7A"), true);
        chatBg.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(BC_CHAT_W, BC_HEADER));
        Image chatIcon = Img(chatBg.transform, "Icon", "Icon_Chat_01");
        chatIcon.preserveAspect = true;
        chatIcon.rectTransform.Stretch(12, 8, 12, 8);
        p.chatButton = chatBg.gameObject.AddComponent<Button>();
        p.chatButton.targetGraphic = chatBg;

        // 접혀 있을 때 받은 말 (이름 + 말, 머리글 위)
        p.latestBubble = ChatBubble(root, "LatestBubble", br, br, new Vector2(0, BC_HEADER + 6), new Vector2(BC_W, 64), true);
        // 내가 보낸 말 (채팅 버튼 왼쪽)
        p.myBubble = ChatBubble(root, "MyBubble", new Vector2(0, 0), new Vector2(1, 0), new Vector2(-6, 0), new Vector2(230, BC_HEADER), false);

        p.emojis = LoadEmojis();
        p.chatMenu = ChatMenu(root, p.emojis).gameObject;
        MultiAdminChatInputBuilder.Add(p.chatMenu); // (2026-12-29 사용자) 운영자 자유 채팅 입력 칸 (운영자 빌드에서만 보임)
    }

    // 말풍선: 흰 바탕(꼬리 오른쪽) + 이름(선택) + 글씨 / 이모티콘
    static MultiChatBubble ChatBubble(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool withName)
    {
        Image bg = Img(parent, name, "BubbleFrame_03_White_Right_Bg", Color.white);
        bg.rectTransform.Place(anchor, pivot, pos, size);
        bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // 줄의 레이아웃에 끼지 않게
        var b = bg.gameObject.AddComponent<MultiChatBubble>();
        float left = 14;
        if (withName)
        {
            b.nameText = Label(bg.transform, "NameText", "닉네임", 22, Hex("2C4E7A"), TextAlignmentOptions.Left);
            b.nameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(130, size.y - 12));
            b.nameText.textWrappingMode = TextWrappingModes.NoWrap;
            b.nameText.overflowMode = TextOverflowModes.Ellipsis;
            left = 150;
        }
        b.text = Label(bg.transform, "Text", "좋아요!", 26, DARK, TextAlignmentOptions.Center);
        b.text.rectTransform.Stretch(left, 6, 24, 6);
        b.text.enableAutoSizing = true;
        b.text.fontSizeMin = 16;
        b.text.fontSizeMax = 28;
        b.text.textWrappingMode = TextWrappingModes.NoWrap;
        b.emoji = Img(bg.transform, "Emoji", null);
        b.emoji.preserveAspect = true;
        b.emoji.rectTransform.Stretch(left, 4, 24, 4);
        b.emoji.gameObject.SetActive(false);
        bg.gameObject.SetActive(false);
        return b;
    }

    // 채팅 메뉴: 문구 2열 × 3 + 이모티콘 3열 × 2 (채팅 버튼 위, 꺼 둠)
    static RectTransform ChatMenu(RectTransform root, Sprite[] emojis)
    {
        const float w = 560, pad = 12, phraseH = 60, gap = 8;
        float phrasesH = 3 * phraseH + 2 * gap;
        float h = pad + phrasesH + gap * 2 + EMOJIS_H + pad;
        Image bg = Img(root, "ChatMenu", "BasicFrame_Rectangle_01~04_Bg", PANEL, true);
        bg.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, BC_HEADER + 8), new Vector2(w, h));
        // 오른쪽 끝을 채팅 버튼에 맞춤 → 왼쪽으로 펼쳐짐
        bg.rectTransform.pivot = new Vector2(1, 0);
        bg.rectTransform.anchoredPosition = new Vector2(BC_CHAT_W, BC_HEADER + 8);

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
            TMP_Text t = Label(b.transform, "Text", "문구", 26, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(8, 4, 8, 4);
            t.enableAutoSizing = true;
            t.fontSizeMin = 16;
            t.fontSizeMax = 28;
            t.Key(MultiChat.PhraseKey(i));
            ChatItem(b, MultiChat.PhraseId(i));
        }

        EmojiGrid(bg.transform, emojis);
        bg.gameObject.SetActive(false);
        return bg.rectTransform;
    }

    // 이모티콘 칸: 3열 × 2 (메뉴 아래쪽). (2026-12-27 사용자) 슬라임 이모지 6개
    static void EmojiGrid(Transform menu, Sprite[] emojis)
    {
        const float gap = 8, w = 536;
        RectTransform emo = Node(menu, "Emojis");
        emo.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(w, EMOJIS_H));
        var eg = emo.gameObject.AddComponent<GridLayoutGroup>();
        eg.cellSize = new Vector2((w - gap * 2) / 3, EMOJI_CELL_H);
        eg.spacing = new Vector2(gap, gap);
        eg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        eg.constraintCount = 3;
        for (int i = MultiChat.MENU_EMOJI_START; i < MultiChat.EMOJI_NAMES.Length; i++)
        {
            Image b = Img(emo, $"Emoji{i + 1}", "BasicFrame_Rectangle_01~04_Bg", ROW, true);
            Image ic = Img(b.transform, "Icon", null);
            ic.sprite = emojis != null && i < emojis.Length ? emojis[i] : null;
            ic.preserveAspect = true;
            ic.rectTransform.Stretch(8, 8, 8, 8);
            ChatItem(b, MultiChat.EmojiId(i));
            b.gameObject.AddComponent<UiPressScale>();
        }
    }

    public static Sprite[] LoadEmojis() => MultiChat.EMOJI_NAMES.Select((n, i) =>
    {
        string path = $"{(i < MultiChat.MENU_EMOJI_START ? EMOJI_DIR : SLIME_EMOJI_DIR)}/{n}.png";
        Sprite sp = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (sp == null)
            Debug.LogWarning($"[MultiGameUI] 이모티콘 그림 없음: {path}");
        return sp;
    }).ToArray();

    // (2026-12-27 사용자) MultiGameUI 씬 채팅 메뉴의 이모티콘 칸만 슬라임 이모지 6개로 교체 (문구·위치 등 나머지는 그대로) + 그림 최대 크기 256 + 씬 저장
    [MenuItem("Tools/UI/MultiGameUI/Apply Slime Emojis To Chat")]
    public static void ApplySlimeEmojis()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[MultiGameUI] 플레이 중에는 적용 안 함");
            return;
        }
        ClearCache();
        for (int i = MultiChat.MENU_EMOJI_START; i < MultiChat.EMOJI_NAMES.Length; i++)
            if (AssetImporter.GetAtPath($"{SLIME_EMOJI_DIR}/{MultiChat.EMOJI_NAMES[i]}.png") is TextureImporter ti && ti.maxTextureSize > 256)
            {
                ti.maxTextureSize = 256; // 화면에서 140px 정도 → 앱 용량
                ti.SaveAndReimport();
            }
        const string scenePath = "Assets/4.Scenes/MultiGameUI.unity";
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool opened = !scene.isLoaded;
        if (!opened && scene.isDirty)
        {
            Debug.LogWarning("[MultiGameUI] MultiGameUI 씬에 저장 안 한 변경이 있음 → 저장하거나 되돌린 뒤 다시 실행");
            return;
        }
        if (opened)
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            MultiPlayersPanel p = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<MultiPlayersPanel>(true)).FirstOrDefault(x => x != null);
            if (p == null || p.chatMenu == null)
            {
                Debug.LogWarning("[MultiGameUI] MultiPlayersPanel.chatMenu 없음 → 메뉴 Tools/UI/MultiGameUI/Apply Players Bottom + Chat 먼저");
                return;
            }
            p.emojis = LoadEmojis();
            Transform menu = p.chatMenu.transform;
            if (menu.Find("Emojis") is RectTransform old)
            {
                var menuRt = (RectTransform)menu;
                menuRt.sizeDelta += new Vector2(0, EMOJIS_H - old.sizeDelta.y); // 칸이 커진 만큼 메뉴도 위로
                Object.DestroyImmediate(old.gameObject);
            }
            EmojiGrid(menu, p.emojis);
            EditorUtility.SetDirty(p);
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            Debug.Log($"[MultiGameUI] 채팅 이모티콘 = 슬라임 이모지 {MultiChat.MenuEmojiCount}개, 씬 저장 {saved}");
        }
        finally
        {
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void ChatItem(Image bg, string id)
    {
        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        bg.gameObject.AddComponent<MultiChatItemButton>().id = id;
    }

    // (2026-12-13 사용자) 7번을 MultiGameUI 씬에 적용 + 자리표 2개(PlayersSlot_Wave·PlayersSlot_Break) 만들고 연결 + 씬 저장
    [MenuItem("Tools/UI/MultiGameUI/Apply Players Bottom + Chat")]
    public static void ApplyPlayersBottomChat()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[MultiGameUI] 플레이 중에는 적용 안 함");
            return;
        }
        BuildPlayers();
        const string scenePath = "Assets/4.Scenes/MultiGameUI.unity";
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool opened = false;
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            opened = true;
        }
        UiPickerWindow.ApplyToScene(PlayersTarget, "Players_7_BottomChat");
        MultiPlayersPanel p = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            if ((p = r.GetComponentInChildren<MultiPlayersPanel>(true)) != null)
                break;
        if (p == null)
        {
            Debug.LogWarning("[MultiGameUI] MultiGameUI 씬에 MultiPlayersPanel 없음");
            return;
        }
        Transform canvas = p.transform.parent;
        p.waveSlot = Slot(canvas, "PlayersSlot_Wave", BOTTOM_WAVE_Y);
        p.breakSlot = Slot(canvas, "PlayersSlot_Break", BOTTOM_BREAK_Y);
        EditorUtility.SetDirty(p);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log("[MultiGameUI] 참가자 목록 = 7 오른쪽 아래 + 빠른 채팅, 자리표 PlayersSlot_Wave·PlayersSlot_Break (씬에서 옮겨 위치 조절) → 씬 저장");
    }

    // 자리표 = 빈 RectTransform (오른쪽 아래 기준, 이미 있으면 위치를 건드리지 않음)
    static RectTransform Slot(Transform canvas, string name, float y)
    {
        Transform t = canvas.Find(name);
        if (t != null)
            return (RectTransform)t;
        RectTransform rt = Node(canvas, name);
        rt.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, y), new Vector2(BC_W, 60));
        Undo.RegisterCreatedObjectUndo(rt.gameObject, name);
        return rt;
    }

    static Button ToggleHeader(RectTransform root, Vector2 size, out TMP_Text text, string sprite = "BasicFrame_Rectangle_01~04_Bg", Color? color = null)
    {
        Image bg = Img(root, "ToggleButton", sprite, color ?? PANEL, true);
        bg.rectTransform.Place(Vector2.one, Vector2.one, Vector2.zero, size);
        Image icon = Img(bg.transform, "Icon", "UI_Social_Friends_01");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(size.y - 18, size.y - 18));
        text = Label(bg.transform, "Text", "참가자 ▲", 30, Color.white, TextAlignmentOptions.Right, true);
        text.rectTransform.Stretch(size.y, 4, 20, 4);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        return b;
    }

    // ================= ② Ready 창 =================
    static MultiReadyPanel ReadyRoot(RectTransform root)
    {
        root.Stretch();
        var p = root.gameObject.AddComponent<MultiReadyPanel>();
        p.root = root.gameObject;
        return p;
    }

    // 1. 리본 팝업
    static void BuildReadyPopup(RectTransform root)
    {
        MultiReadyPanel p = ReadyRoot(root);
        Dim(root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Blue", "Box").Center(0, 0, 980, 1640);
        Hit(box.gameObject);
        p.titleText = Ribbon(box, "Title_01_Deco_Blue", "곧 시작합니다!", "Multi_ReadyTitle", new Vector2(720, 126));

        RectTransform clock = Node(box, "Clock").Top(0, -120, 240, 240);
        Ring(clock, Hex("4A7FC0"));
        p.countdownText = Big(clock, "CountdownText", "10", 130, GOLD);
        p.countdownText.rectTransform.Stretch(20, 20, 20, 20);

        const float rowH = 96, gap = 8;
        RectTransform rows = Node(box, "Rows").Top(0, -390, 860, 8 * rowH + 7 * gap);
        Layout<VerticalLayoutGroup>(rows.gameObject, gap, new RectOffset(), TextAnchor.UpperCenter, true, true);
        p.rowContainer = rows;

        Image rowBg = Img(rows, "PlayerRow_Template", "BasicFrame_Rectangle_01~04_Bg", ROW);
        Height(rowBg.gameObject, rowH);
        var row = rowBg.gameObject.AddComponent<MultiPlayerRow>();
        row.meMark = MeBorder(rowBg.transform);
        Image icon = Img(rowBg.transform, "Icon", "UI_Social_Friends_01", new Color(1, 1, 1, 0.6f));
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(56, 56));
        row.nicknameText = Line(rowBg.transform, "NicknameText", "닉네임", 36, Color.white, 96, 0, 360);
        row.hostMark = Pill(rowBg.transform, "HostMark", "방장", "Multi_Host", GOLD, Hex("3A2A00"), 28, new Vector2(-226, 0), new Vector2(120, 50));
        row.readyMark = Pill(rowBg.transform, "ReadyMark", "READY", "Multi_Ready", GREEN, Color.white, 30, new Vector2(-20, 0), new Vector2(180, 60), "Icon_Check");
        rowBg.gameObject.SetActive(false);
        p.rowTemplate = row;

        p.readyButton = Btn(box, "Button_02_Green", "ReadyButton", null, "READY", null, new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(560, 150), out p.readyButtonText);
    }

    // 2. 화면 전체 2×4 카드
    static void BuildReadyGrid(RectTransform root)
    {
        MultiReadyPanel p = ReadyRoot(root);
        Image bg = Img(root, "Bg", null, new Color(0.04f, 0.05f, 0.09f, 0.94f), true);
        bg.rectTransform.Stretch();
        RectTransform safe = Safe(root);

        p.titleText = Label(safe, "TitleText", "곧 시작합니다!", 64, Color.white, TextAlignmentOptions.Center, true);
        p.titleText.rectTransform.Top(0, -110, 1000, 90);
        p.titleText.Key("Multi_ReadyTitle");
        Image glow = Img(safe, "Glow", "FxCoreGlow", new Color(GOLD.r, GOLD.g, GOLD.b, 0.35f));
        glow.rectTransform.Top(0, -130, 640, 420);
        p.countdownText = Big(safe, "CountdownText", "10", 220, GOLD);
        p.countdownText.rectTransform.Top(0, -210, 600, 250);

        RectTransform rows = Node(safe, "Rows").Top(0, -500, 1100, 4 * 200 + 3 * 20);
        var grid = rows.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(540, 200);
        grid.spacing = new Vector2(20, 20);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.childAlignment = TextAnchor.UpperCenter;
        p.rowContainer = rows;

        Image card = Img(rows, "PlayerRow_Template", "BasicFrame_Rectangle_01~04_Bg", ROW);
        var row = card.gameObject.AddComponent<MultiPlayerRow>();
        Image avatar = Img(card.transform, "Avatar", "BasicFrame_Circle_H70_White_Bg", Hex("2E3442"));
        avatar.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(136, 136));
        Image face = Img(avatar.transform, "Icon", "UI_Social_Friends_01", new Color(1, 1, 1, 0.75f));
        face.preserveAspect = true;
        face.rectTransform.Stretch(26, 26, 26, 26);
        row.nicknameText = Label(card.transform, "NicknameText", "닉네임", 36, Color.white, TextAlignmentOptions.Left, true);
        row.nicknameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(180, 34), new Vector2(340, 56));
        row.nicknameText.textWrappingMode = TextWrappingModes.NoWrap;
        row.nicknameText.overflowMode = TextOverflowModes.Ellipsis;
        row.hostMark = Pill(card.transform, "HostMark", "방장", "Multi_Host", GOLD, Hex("3A2A00"), 26, Vector2.zero, new Vector2(110, 46));
        ((RectTransform)row.hostMark.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(180, -34), new Vector2(110, 46));
        row.readyMark = Pill(card.transform, "ReadyMark", "READY", "Multi_Ready", GREEN, Color.white, 28, Vector2.zero, new Vector2(170, 54), "Icon_Check");
        ((RectTransform)row.readyMark.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 16), new Vector2(170, 54));
        row.meMark = MeBorder(card.transform);
        card.gameObject.SetActive(false);
        p.rowTemplate = row;

        p.readyButton = Btn(safe, "Button_03_Green", "ReadyButton", null, "READY", null, new Vector2(0.5f, 0), new Vector2(0, 200), new Vector2(900, 170), out p.readyButtonText);
    }

    // 3. 아래 시트 2열 칩
    static void BuildReadySheet(RectTransform root)
    {
        MultiReadyPanel p = ReadyRoot(root);
        Dim(root, 0.45f);
        RectTransform content = Sheet(root, 1060);

        p.titleText = Label(content, "TitleText", "곧 시작합니다!", 60, Color.white, TextAlignmentOptions.Left, true);
        p.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -40), new Vector2(760, 84));
        p.titleText.Key("Multi_ReadyTitle");
        TMP_Text ai = Label(content, "AiNotice", "부족한 인원은 AI봇으로 대체됩니다.", 28, GRAY, TextAlignmentOptions.Left);
        ai.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -130), new Vector2(760, 44));
        ai.Key("Multi_AiNotice");
        RectTransform clock = Node(content, "Clock").Place(Vector2.one, Vector2.one, new Vector2(0, 0), new Vector2(200, 200));
        Ring(clock, Hex("4A7FC0"));
        p.countdownText = Big(clock, "CountdownText", "10", 110, GOLD);
        p.countdownText.rectTransform.Stretch(16, 16, 16, 16);

        RectTransform rows = Node(content, "Rows").Top(0, -230, 1122, 4 * 100 + 3 * 14);
        var grid = rows.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(553, 100);
        grid.spacing = new Vector2(16, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        p.rowContainer = rows;

        Image chip = Img(rows, "PlayerRow_Template", "BasicFrame_Rectangle_01~04_Bg", ROW);
        var row = chip.gameObject.AddComponent<MultiPlayerRow>();
        Image dot = Img(chip.transform, "ReadyDot", "BasicFrame_Circle_H70_White_Bg", Hex("3A3838"));
        dot.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(64, 64));
        Image on = Img(dot.transform, "ReadyMark", "BasicFrame_Circle_H70_White_Bg", GREEN);
        on.rectTransform.Stretch();
        Image check = Img(on.transform, "Icon", "Icon_Check");
        check.preserveAspect = true;
        check.rectTransform.Stretch(12, 12, 12, 12);
        row.readyMark = on.gameObject;
        row.nicknameText = Line(chip.transform, "NicknameText", "닉네임", 34, Color.white, 100, 0, 70);
        row.hostMark = Crown(chip.transform, new Vector2(1, 0.5f), new Vector2(-40, 0), 48, center: true);
        row.meMark = MeBorder(chip.transform);
        chip.gameObject.SetActive(false);
        p.rowTemplate = row;

        p.readyButton = Btn(content, "Button_02_Green", "ReadyButton", null, "READY", null, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(1122, 160), out p.readyButtonText);
    }

    // ================= ③ 결과 창 =================
    static MultiResultPanel ResultRoot(RectTransform root)
    {
        root.Stretch();
        var p = root.gameObject.AddComponent<MultiResultPanel>();
        p.root = root.gameObject;
        return p;
    }

    // 1. 리본 팝업
    static void BuildResultPopup(RectTransform root)
    {
        MultiResultPanel p = ResultRoot(root);
        Dim(root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Yellow", "Box").Center(0, 0, 980, 1760);
        Hit(box.gameObject);
        p.titleText = Ribbon(box, "Title_01_Deco_Yellow", "우승!", null, new Vector2(720, 126));

        Image glow = Img(box, "Glow", "FxCoreGlow", new Color(GOLD.r, GOLD.g, GOLD.b, 0.4f));
        glow.rectTransform.Top(0, -60, 420, 320);
        Image trophy = Img(box, "Trophy", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Top(0, -110, 200, 200);
        p.recordText = RecordBand(box, -330, 760, 84);

        p.rowContainer = ResultRows(box, -440, 880, 96, 8, out p.rowTemplate, 34);
        p.lobbyButton = Btn(box, "Button_02_Blue", "LobbyButton", "Multi_ToLobby", "로비로", "UI_Common_Home_01_Blue", new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(560, 150), out _);
    }

    // 2. 화면 전체
    static void BuildResultFull(RectTransform root)
    {
        MultiResultPanel p = ResultRoot(root);
        Image bg = Img(root, "Bg", null, new Color(0.04f, 0.05f, 0.09f, 0.95f), true);
        bg.rectTransform.Stretch();
        RectTransform safe = Safe(root);

        Image glow = Img(safe, "Glow", "FxCoreGlow", new Color(GOLD.r, GOLD.g, GOLD.b, 0.4f));
        glow.rectTransform.Top(0, -20, 900, 640);
        Image trophy = Img(safe, "Trophy", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Top(0, -120, 320, 320);
        p.titleText = Big(safe, "TitleText", "우승!", 110, GOLD);
        p.titleText.rectTransform.Top(0, -450, 1000, 130);
        p.recordText = Label(safe, "RecordText", "우승 0 · 클리어 0", 38, Color.white, TextAlignmentOptions.Center, true);
        p.recordText.rectTransform.Top(0, -585, 1000, 56);

        p.rowContainer = ResultRows(safe, -680, 1080, 104, 10, out p.rowTemplate, 40);
        p.lobbyButton = Btn(safe, "Button_03_Blue", "LobbyButton", "Multi_ToLobby", "로비로", "UI_Common_Home_01_Blue", new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(900, 170), out _);
    }

    // 3. 아래 시트
    static void BuildResultSheet(RectTransform root)
    {
        MultiResultPanel p = ResultRoot(root);
        Dim(root, 0.5f);
        RectTransform content = Sheet(root, 1440);

        p.titleText = Label(content, "TitleText", "우승!", 84, GOLD, TextAlignmentOptions.Left, true);
        p.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -30), new Vector2(760, 110));
        p.recordText = Label(content, "RecordText", "우승 0 · 클리어 0", 34, Color.white, TextAlignmentOptions.Left, true);
        p.recordText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -150), new Vector2(760, 50));
        Image trophy = Img(content, "Trophy", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-10, -10), new Vector2(190, 190));

        p.rowContainer = ResultRows(content, -240, 1122, 88, 8, out p.rowTemplate, 34);
        p.lobbyButton = Btn(content, "Button_02_Blue", "LobbyButton", "Multi_ToLobby", "로비로", "UI_Common_Home_01_Blue", new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(1122, 150), out _);
    }

    // 순위 줄 목록 + 템플릿 (메달·왕관·나 테두리)
    static Transform ResultRows(RectTransform parent, float y, float width, float rowH, float gap, out MultiResultRow template, float font)
    {
        RectTransform rows = Node(parent, "Rows").Top(0, y, width, 8 * rowH + 7 * gap);
        Layout<VerticalLayoutGroup>(rows.gameObject, gap, new RectOffset(), TextAnchor.UpperCenter, true, true);

        Image rowBg = Img(rows, "ResultRow_Template", "BasicFrame_Rectangle_01~04_Bg", ROW);
        Height(rowBg.gameObject, rowH);
        var row = rowBg.gameObject.AddComponent<MultiResultRow>();
        float medal = rowH - 14;
        string[] medals = { "UI_Rewards_Medal_01_Gold", "UI_Rewards_Medal_01_Silver", "UI_Rewards_Medal_01_Bronze" };
        row.rankMarks = new GameObject[3];
        for (int i = 0; i < 3; i++)
        {
            Image m = Img(rowBg.transform, $"Medal{i + 1}", medals[i]);
            m.preserveAspect = true;
            m.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60, 0), new Vector2(medal, medal));
            m.gameObject.SetActive(false);
            row.rankMarks[i] = m.gameObject;
        }
        row.rankText = Label(rowBg.transform, "RankText", "1", font + 6, Color.white, TextAlignmentOptions.Center, true);
        row.rankText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60, 0), new Vector2(100, rowH));
        row.nicknameText = Line(rowBg.transform, "NicknameText", "닉네임", font, Color.white, 124, 0, 0);
        row.nicknameText.rectTransform.anchorMax = new Vector2(0.62f, 0.5f);
        row.nicknameText.rectTransform.offsetMax = new Vector2(0, row.nicknameText.rectTransform.offsetMax.y);
        row.statusText = Label(rowBg.transform, "StatusText", "도착 12:34", font - 4, CYAN, TextAlignmentOptions.Right, true);
        row.statusText.rectTransform.anchorMin = new Vector2(0.62f, 0);
        row.statusText.rectTransform.anchorMax = new Vector2(1, 1);
        row.statusText.rectTransform.offsetMin = Vector2.zero;
        row.statusText.rectTransform.offsetMax = new Vector2(-28, 0);
        row.statusText.textWrappingMode = TextWrappingModes.NoWrap;
        row.championMark = Crown(rowBg.transform, new Vector2(0, 1), new Vector2(6, 4), 42);
        row.meMark = MeBorder(rowBg.transform);
        rowBg.gameObject.SetActive(false);
        template = row;
        return rows;
    }

    // ================= ④ 보기 화면 =================
    static MultiSpectatePanel SpectateRoot(RectTransform root, Color bg)
    {
        root.Stretch();
        Image img = root.gameObject.AddComponent<Image>();
        img.color = bg;
        img.raycastTarget = true;
        var p = root.gameObject.AddComponent<MultiSpectatePanel>();
        p.root = root.gameObject;
        return p;
    }

    static RawImage View(RectTransform board)
    {
        RectTransform rt = Node(board, "View").Stretch();
        var raw = rt.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        raw.color = Color.white;
        return raw;
    }

    // 1. 테두리 화면 + 양옆 화살표
    static void BuildSpectateFrame(RectTransform root)
    {
        MultiSpectatePanel p = SpectateRoot(root, new Color(0.05f, 0.05f, 0.07f, 0.98f));
        RectTransform safe = Safe(root);

        RectTransform plate = Part(safe, "Title_Tapered_01_Dark", "NamePlate").Top(0, -40, 900, 110);
        foreach (TMP_Text old in plate.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(plate.gameObject);
        p.nicknameText = Big(plate, "NicknameText", "닉네임", 52, Color.white);
        p.nicknameText.rectTransform.Stretch(60, 10, 60, 14);
        p.infoText = Label(safe, "InfoText", "WAVE 12 · Lv.5 기사", 36, CYAN, TextAlignmentOptions.Center, true);
        p.infoText.rectTransform.Top(0, -160, 1100, 56);

        RectTransform board = Node(safe, "Board").Top(0, -236, 1140, 1600);
        RectTransform frame = Part(board, "Popup_Box_01_DecoBorder", "Frame").Stretch(-14, -14, -14, -14);
        NoRaycast(frame.gameObject);
        RectTransform viewArea = Node(board, "ViewArea").Stretch(14, 14, 14, 14);
        p.viewImage = View(viewArea);
        viewArea.gameObject.AddComponent<RectMask2D>();

        p.prevButton = Arrow(board, "PrevButton", "ArrowButton_02_Prev", new Vector2(0, 0.5f), new Vector2(54, 0), new Vector2(100, 140));
        p.nextButton = Arrow(board, "NextButton", "ArrowButton_02_Next", new Vector2(1, 0.5f), new Vector2(-54, 0), new Vector2(100, 140));
        p.closeButton = Btn(safe, "Button_02_Gray", "CloseButton", "Multi_Close", "닫기", null, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(480, 140), out _);
    }

    // 2. 화면 전체 + 반투명 띠
    static void BuildSpectateOverlay(RectTransform root)
    {
        MultiSpectatePanel p = SpectateRoot(root, Color.black);
        RectTransform board = Node(root, "Board").Stretch();
        p.viewImage = View(board);

        Image top = Img(root, "TopBar", null, new Color(0, 0, 0, 0.55f));
        top.rectTransform.anchorMin = new Vector2(0, 1);
        top.rectTransform.anchorMax = Vector2.one;
        top.rectTransform.pivot = new Vector2(0.5f, 1);
        top.rectTransform.sizeDelta = new Vector2(0, 250);
        top.rectTransform.anchoredPosition = Vector2.zero;
        Image bottom = Img(root, "BottomBar", null, new Color(0, 0, 0, 0.55f));
        bottom.rectTransform.anchorMin = Vector2.zero;
        bottom.rectTransform.anchorMax = new Vector2(1, 0);
        bottom.rectTransform.pivot = new Vector2(0.5f, 0);
        bottom.rectTransform.sizeDelta = new Vector2(0, 260);
        bottom.rectTransform.anchoredPosition = Vector2.zero;

        RectTransform safe = Safe(root);
        Image eye = Img(safe, "EyeIcon", "Item_Eye_01");
        eye.preserveAspect = true;
        eye.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -60), new Vector2(84, 84));
        p.nicknameText = Label(safe, "NicknameText", "닉네임", 50, Color.white, TextAlignmentOptions.Left, true);
        p.nicknameText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(144, -42), new Vector2(860, 70));
        p.nicknameText.textWrappingMode = TextWrappingModes.NoWrap;
        p.nicknameText.overflowMode = TextOverflowModes.Ellipsis;
        p.infoText = Label(safe, "InfoText", "WAVE 12 · Lv.5 기사", 34, CYAN, TextAlignmentOptions.Left, true);
        p.infoText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(144, -116), new Vector2(860, 50));
        p.infoText.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform close = Part(safe, "Button_Close_Circle_01", "CloseButton").Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-80, -100), new Vector2(110, 110));
        p.closeButton = ClearButton(close);

        p.prevButton = Arrow(safe, "PrevButton", "ArrowButton_02_Prev", Vector2.zero, new Vector2(130, 130), new Vector2(110, 150));
        p.nextButton = Arrow(safe, "NextButton", "ArrowButton_02_Next", new Vector2(1, 0), new Vector2(-130, 130), new Vector2(110, 150));
        Image people = Img(safe, "PlayersIcon", "UI_Social_Friends_01", new Color(1, 1, 1, 0.8f));
        people.preserveAspect = true;
        people.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 130), new Vector2(90, 90));
    }

    // 3. 가로 꽉 찬 화면 + 이름판
    static void BuildSpectatePlate(RectTransform root)
    {
        MultiSpectatePanel p = SpectateRoot(root, new Color(0.06f, 0.06f, 0.08f, 0.98f));
        RectTransform safe = Safe(root);

        GameObject badge = Pill(safe, "ViewBadge", "보기", "Multi_View", Hex("D9443A"), Color.white, 34, Vector2.zero, new Vector2(200, 70), "Item_Eye_01");
        ((RectTransform)badge.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -50), new Vector2(200, 70));
        badge.SetActive(true); // 항상 보이는 표

        RectTransform board = Node(safe, "Board").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1242, 1460));
        p.viewImage = View(board);
        Image line = Img(safe, "Line", null, GOLD);
        line.rectTransform.Top(0, -1610, 1242, 6);

        Image plate = Img(safe, "NamePlate", "BasicFrame_Rectangle_01~04_Bg", PANEL);
        plate.rectTransform.Top(0, -1640, 1180, 200);
        RectTransform border = Part(plate.transform, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        NoRaycast(border.gameObject);
        p.nicknameText = Big((RectTransform)plate.transform, "NicknameText", "닉네임", 56, Color.white);
        p.nicknameText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(860, 76));
        p.infoText = Label(plate.transform, "InfoText", "WAVE 12 · Lv.5 기사", 34, CYAN, TextAlignmentOptions.Center, true);
        p.infoText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -44), new Vector2(860, 50));
        p.infoText.textWrappingMode = TextWrappingModes.NoWrap;
        p.prevButton = Arrow(plate.transform, "PrevButton", "ArrowButton_02_Prev", new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(100, 140));
        p.nextButton = Arrow(plate.transform, "NextButton", "ArrowButton_02_Next", new Vector2(1, 0.5f), new Vector2(-70, 0), new Vector2(100, 140));

        p.closeButton = Btn(safe, "Button_02_Gray", "CloseButton", "Multi_Close", "닫기", null, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(700, 140), out _);
    }

    // ================= 공용 부품 =================
    static RectTransform Safe(RectTransform root)
    {
        RectTransform safe = Node(root, "SafeArea").Stretch();
        safe.gameObject.AddComponent<SafeAreaAdjuster>();
        return safe;
    }

    // 아래 시트 (테두리 상자) → 안쪽 여백 판
    static RectTransform Sheet(RectTransform root, float height)
    {
        RectTransform sheet = Node(root, "Sheet").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(1242, height));
        Hit(sheet.gameObject);
        Part(sheet, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        return Node(sheet, "Content").Stretch(60, 60, 60, 60);
    }

    static void Height(GameObject go, float h)
    {
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = h;
    }

    // 한 줄 글씨 (y = 가운데 기준, 왼쪽 여백 left, 오른쪽 여백 right)
    static TMP_Text Line(Transform parent, string name, string text, float size, Color color, float left, float y, float right)
    {
        TMP_Text t = Label(parent, name, text, size, color, TextAlignmentOptions.Left, size >= 32);
        t.rectTransform.anchorMin = new Vector2(0, 0.5f);
        t.rectTransform.anchorMax = new Vector2(1, 0.5f);
        t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        t.rectTransform.offsetMin = new Vector2(left, y - size * 0.7f);
        t.rectTransform.offsetMax = new Vector2(-right, y + size * 0.7f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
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

    // 진행 막대 (바탕 + Filled 채움)
    static Image Bar(Transform parent, string name, Color fillColor, out Image fill, float inset = 2)
    {
        Image bg = Img(parent, name, null, new Color(0, 0, 0, 0.6f));
        fill = Img(bg.transform, "Fill", null, fillColor);
        fill.rectTransform.Stretch(inset, inset, inset, inset);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 0.4f;
        return bg;
    }

    static Button IconButton(Transform parent, string name, string icon, Color color, Vector2 anchor, Vector2 pos, float size)
    {
        Image bg = Img(parent, name, "BasicFrame_Circle_H70_White_Bg", color, true);
        bg.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        Image ic = Img(bg.transform, "Icon", icon);
        ic.preserveAspect = true;
        ic.rectTransform.Stretch(size * 0.18f, size * 0.18f, size * 0.18f, size * 0.18f);
        var b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        return b;
    }

    // 왕관 표 (꺼 둠) — center = 앵커 점이 가운데, 아니면 왼쪽 위
    static GameObject Crown(Transform parent, Vector2 anchor, Vector2 pos, float size, bool center = false)
    {
        Image c = Img(parent, "Crown", "Economy_Crown_01_Gold");
        c.preserveAspect = true;
        c.rectTransform.Place(anchor, center ? new Vector2(0.5f, 0.5f) : new Vector2(0, 1), pos, new Vector2(size, size));
        if (!center)
            c.rectTransform.localEulerAngles = new Vector3(0, 0, 20);
        c.gameObject.SetActive(false);
        return c.gameObject;
    }

    // 나 표시 = 금색 테두리 (꺼 둠)
    static GameObject MeBorder(Transform parent)
    {
        Image b = Img(parent, "MeMark", "BasicFrame_Rectangle_01~04_Border1", GOLD);
        b.rectTransform.Stretch(-3, -3, -3, -3);
        b.gameObject.SetActive(false);
        return b.gameObject;
    }

    // 알약 표 (방장·READY 등): 오른쪽 가운데 기준 pos, 아이콘 선택. 꺼 둠
    static GameObject Pill(Transform parent, string name, string kr, string key, Color bg, Color textColor, float font, Vector2 pos, Vector2 size, string icon = null)
    {
        Image img = Img(parent, name, "Label_Tapered_01_White_Bg", bg);
        img.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), pos, size);
        float left = 8;
        if (!string.IsNullOrEmpty(icon))
        {
            Image ic = Img(img.transform, "Icon", icon);
            ic.preserveAspect = true;
            ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(size.y - 20, size.y - 20));
            left = size.y - 2;
        }
        TMP_Text t = Label(img.transform, "Text", kr, font, textColor, TextAlignmentOptions.Center, font >= 32);
        t.rectTransform.Stretch(left, 2, 10, 4);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = font;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (key != null)
            t.Key(key);
        img.gameObject.SetActive(false);
        return img.gameObject;
    }

    static void Ring(RectTransform clock, Color color)
    {
        Img(clock, "Ring", "BasicFrame_Circle_H70_White_Border", color).rectTransform.Stretch();
        Img(clock, "Fill", "BasicFrame_Circle_H70_White_Bg", new Color(0.08f, 0.1f, 0.16f, 0.92f)).rectTransform.Stretch(12, 12, 12, 12);
    }

    // 리본 제목 → 글씨 (key가 null이면 코드가 쓰는 글씨)
    static TMP_Text Ribbon(RectTransform box, string prefab, string kr, string key, Vector2 size)
    {
        RectTransform ribbon = Part(box, prefab, "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), size);
        NoRaycast(ribbon.gameObject);
        TMP_Text t = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (t == null)
        {
            t = Label(ribbon, "TitleText", kr, 56, Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Stretch(60, 10, 60, 20);
        }
        t.name = "TitleText";
        t.text = kr;
        t.fontSize = 56;
        if (key != null)
            t.Key(key);
        return t;
    }

    static TMP_Text RecordBand(RectTransform parent, float y, float width, float height)
    {
        Image bg = Img(parent, "RecordBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        bg.rectTransform.Top(0, y, width, height);
        Image trophy = Img(bg.transform, "Trophy", "UI_Rewards_Trophy_01_Gold");
        trophy.preserveAspect = true;
        trophy.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(height - 24, height - 24));
        TMP_Text t = Label(bg.transform, "RecordText", "우승 0 · 클리어 0", 38, GOLD, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(height, 6, 24, 6);
        t.enableAutoSizing = true;
        t.fontSizeMin = 20;
        t.fontSizeMax = 38;
        return t;
    }

    static Button Arrow(Transform parent, string name, string prefab, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform a = Part(parent, prefab, name).Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        Img(a, "Hit", null, new Color(0, 0, 0, 0), true).rectTransform.Center(0, 0, size.x + 40, size.y + 40);
        return ClearButton(a);
    }

    // Layer Lab 버튼의 고정 연결 지우기 (클릭은 코드 Awake에서 연결)
    static Button ClearButton(RectTransform b)
    {
        Button btn = b.GetComponent<Button>() ?? b.gameObject.AddComponent<Button>();
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(btn.onClick, i);
        if (btn.targetGraphic == null)
            btn.targetGraphic = Hit(b.gameObject);
        return btn;
    }

    // Layer Lab 버튼 + 아이콘(선택) + 글씨(key가 null이면 코드가 쓰는 글씨). 앵커 점 기준 pos
    static Button Btn(RectTransform parent, string prefab, string name, string key, string kr, string icon, Vector2 anchor, Vector2 pos, Vector2 size, out TMP_Text text)
    {
        RectTransform b = Part(parent, prefab, name).Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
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
        text = Label(b, "Text", kr, Mathf.Min(56, size.y * 0.38f), Color.white, TextAlignmentOptions.Center, true);
        text.rectTransform.Stretch(left, 10, 24, 16);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        if (key != null)
            text.Key(key);
        return btn;
    }

    // ================= 미리보기 예시 =================
    static readonly string[] NAMES = { "불꽃슬라임", "젤리왕", "Mochi [AI]", "용사지망생", "Slayer99", "말랑이 [AI]", "푸딩", "나" };

    // 부모(화면 전체 판)에 게임 판 그림 깔기 + 번역 글씨
    static void Prepare(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            RectTransform bg = Node(screen, "SampleMap").Stretch();
            bg.gameObject.AddComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(MAP);
            bg.SetAsFirstSibling();
        }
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
    }

    // (2026-12-13 사용자) 미리보기에만: 지금 InGame 위쪽 HUD 자리(GameCanvas/Panel, 2026-12-13 씬 값)를 반투명 상자로 → 겹치는지 보임
    static void HudGhosts(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen == null)
            return;
        void Ghost(string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            Image g = Img(screen, "HUD_" + name, null, new Color(1f, 0.35f, 0.35f, 0.35f));
            g.rectTransform.Place(anchor, pivot, pos, size);
            g.raycastTarget = false;
            TMP_Text t = Label(g.transform, "Label", name, 22, Color.white, TextAlignmentOptions.Center);
            t.rectTransform.Stretch();
            g.transform.SetSiblingIndex(1); // 지도 위, 후보 창 아래
        }
        Vector2 tl = new Vector2(0, 1), tr = Vector2.one, c = new Vector2(0.5f, 0.5f);
        Ghost("Wave", tl, tl, new Vector2(20, -44), new Vector2(540, 96));
        Ghost("적 정보", tl, c, new Vector2(370, -340), new Vector2(700, 140));
        Ghost("배속", tr, c, new Vector2(-210, -67), new Vector2(160, 84));
        Ghost("피해", tr, c, new Vector2(-61, -75), new Vector2(110, 110));
        Ghost("미션", tr, c, new Vector2(-61, -201), new Vector2(110, 110));
        Vector2 bc = new Vector2(0.5f, 0);
        Ghost("용사 스킬 HUD (wave 중)", bc, bc, Vector2.zero, new Vector2(1242, 323));
        Ghost("브레이크타임 카드 창", bc, bc, new Vector2(0, 323), new Vector2(1242, 550 - 323)); // 카드 창 550 중 스킬 HUD 위쪽 부분
    }

    static T[] CloneRows<T>(T template, int n) where T : Component
    {
        template.gameObject.SetActive(false);
        var list = new T[n];
        for (int i = 0; i < n; i++)
        {
            list[i] = Object.Instantiate(template, template.transform.parent);
            list[i].gameObject.SetActive(true);
        }
        return list;
    }

    static void SetText(TMP_Text t, string s)
    {
        if (t != null) t.text = s;
    }

    static void SetOn(GameObject g, bool on)
    {
        if (g != null) g.SetActive(on);
    }

    public static void FillPlayers(GameObject go)
    {
        Prepare(go);
        HudGhosts(go);
        var p = go.GetComponent<MultiPlayersPanel>();
        if (p == null)
            return;
        SetOn(p.listRoot, true);
        SetText(p.toggleText, "참가자 ▲");
        int[] waves = { 50, 31, 28, 27, 22, 17, 12 };
        string[] heroes = { "Lv.9 드래곤 슬레이어", "Lv.8 기사", "Lv.7 레인저", "Lv.7 화염술사", "Lv.6 기사", "Lv.5 가디언", "Lv.4 레인저" };
        MultiStatusRow[] rows = CloneRows(p.rowTemplate, 7);
        for (int i = 0; i < rows.Length; i++)
        {
            MultiStatusRow r = rows[i];
            SetText(r.nicknameText, NAMES[i]);
            SetText(r.waveText, $"WAVE {waves[i]}");
            SetText(r.slimeText, heroes[i]);
            SetOn(r.reachedMark, i == 0);
            if (r.waveFill != null) r.waveFill.fillAmount = i == 0 ? 1f : waves[i] / 50f;
        }
        // (2026-12-13) 빠른 채팅 미리보기: 2번째 줄 말풍선 = 문구, 4번째 = 이모티콘, 내 말 = 이모티콘
        if (rows.Length > 3 && rows[1].chatBubble != null)
        {
            // 문구는 번역(TranslateManager)이 실행 중에만 있어 미리보기에선 글씨를 직접 넣음
            MultiChatBubble b1 = rows[1].chatBubble;
            b1.Show(null, MultiChat.EmojiId(MultiChat.MENU_EMOJI_START), p.emojis);
            SetOn(b1.emoji != null ? b1.emoji.gameObject : null, false);
            SetOn(b1.text != null ? b1.text.gameObject : null, true);
            SetText(b1.text, "좋아요!");
            rows[3].chatBubble?.Show(null, MultiChat.EmojiId(MultiChat.MENU_EMOJI_START + 1), p.emojis);
        }
        if (p.myBubble != null)
            p.myBubble.Show(null, MultiChat.EmojiId(MultiChat.MENU_EMOJI_START), p.emojis);
        if (p.listAbove)
            SetText(p.toggleText, "참가자 ▼");
    }

    public static void FillReady(GameObject go)
    {
        Prepare(go);
        var p = go.GetComponent<MultiReadyPanel>();
        if (p == null)
            return;
        SetText(p.countdownText, "7");
        SetText(p.readyButtonText, "READY");
        string[] names = { "나", "불꽃슬라임", "젤리왕", "Mochi [AI]", "용사지망생", "Slayer99", "말랑이 [AI]", "푸딩" };
        bool[] ready = { false, true, true, true, false, true, true, false };
        MultiPlayerRow[] rows = CloneRows(p.rowTemplate, 8);
        for (int i = 0; i < rows.Length; i++)
        {
            SetText(rows[i].nicknameText, names[i]);
            SetOn(rows[i].readyMark, ready[i]);
            SetOn(rows[i].meMark, i == 0);
            SetOn(rows[i].hostMark, i == 2);
        }
    }

    public static void FillResult(GameObject go)
    {
        Prepare(go);
        var p = go.GetComponent<MultiResultPanel>();
        if (p == null)
            return;
        SetText(p.titleText, "클리어!");
        SetText(p.recordText, "우승 3 · 클리어 12");
        string[] names = { "불꽃슬라임", "나", "젤리왕", "Mochi [AI]", "용사지망생", "Slayer99", "말랑이 [AI]", "푸딩" };
        string[] status = { "도착 38:12", "도착 41:05", "WAVE 47", "WAVE 39", "WAVE 33", "WAVE 30", "WAVE 24", "WAVE 18" };
        MultiResultRow[] rows = CloneRows(p.rowTemplate, 8);
        for (int i = 0; i < rows.Length; i++)
        {
            MultiResultRow r = rows[i];
            if (r.rankMarks != null)
                for (int m = 0; m < r.rankMarks.Length; m++)
                    SetOn(r.rankMarks[m], m == i);
            SetText(r.rankText, (i + 1).ToString());
            SetText(r.nicknameText, names[i]);
            SetText(r.statusText, status[i]);
            SetOn(r.meMark, i == 1);
            SetOn(r.championMark, i == 0);
        }
    }

    public static void FillSpectate(GameObject go)
    {
        Prepare(go);
        var p = go.GetComponent<MultiSpectatePanel>();
        if (p == null)
            return;
        SetText(p.nicknameText, "젤리왕");
        SetText(p.infoText, "WAVE 28 · Lv.7 레인저");
        if (p.viewImage != null)
            p.viewImage.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(MAP);
    }
}
