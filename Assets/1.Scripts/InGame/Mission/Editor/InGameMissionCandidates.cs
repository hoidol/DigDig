using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 미션 버튼 + 미션 창 모양 후보 3종 — UI Picker parts 교체 (InGame 씬 GameCanvas/Panel)
//   들어가는 것(지금 씬과 같은 이름·연결):
//     MissionButton (InGameMissionButton + Button, panel = MissionPanel) — 오른쪽 위 피해 집계 버튼 아래 (-61,-201)
//       damageButton은 후보에선 비움 → 적용 때 씬의 예전 연결을 그대로 이어 줌 (없으면 코드가 Awake에서 찾음)
//     MissionPanel  (InGameMissionPanel, lineTemplate = 꺼 둔 TMP 한 줄 → 미션 수만큼 복사, 자식도 함께 복사됨)
//   창 자리 = 버튼 줄(x -116 ~ 0) 왼쪽에 열림 → 버튼을 가리지 않음
//   1_Board     : 어두운 판 + 미션 아이콘 제목 / 버튼 = 어두운 네모 + 미션 아이콘
//   2_Ribbon    : Layer Lab 리본 제목 + 테두리 판 / 버튼 = 아이콘 + 아래 "미션" 글씨
//   3_Checklist : 줄마다 금색 마름모 점 / 버튼 = 둥근 판 + 아이콘
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class InGameMissionCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/InGameMission";
    public const string PARENT_PATH = "GameCanvas/Panel";
    const string ICON = "UI_Common_Mission_01_Blue";

    static readonly (string file, string label)[] FILES =
    {
        ("Mission_1_Board", "1. 어두운 판 + 아이콘 제목"),
        ("Mission_2_Ribbon", "2. 리본 제목 / 글씨 버튼"),
        ("Mission_3_Checklist", "3. 체크 목록 (줄마다 점)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 미션 버튼·창 (MissionButton, MissionPanel)",
        scenePath = PARENT_PATH,
        parts = new[] { "MissionButton", "MissionPanel" },
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.92f);
    static readonly Color GOLD = Hex("FFD35A");

    enum Style { Board, Ribbon, Checklist }

    [MenuItem("Tools/UI/InGameMission/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, Style.Board);
            Save(scene, FILES[1].file, Style.Ribbon);
            Save(scene, FILES[2].file, Style.Checklist);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[InGameMission] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, Style style)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "InGameMission", root =>
        {
            root.Stretch();
            InGameMissionButton button = MissionButton(root, style);
            GameObject panel = MissionPanel(root, style);
            button.panel = panel;
            panel.SetActive(false); // InGameMissionButton.Awake와 같게
        });
    }

    // ================= 버튼 =================
    static InGameMissionButton MissionButton(RectTransform root, Style style)
    {
        RectTransform b = Node(root, "MissionButton").Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-61, -201), new Vector2(110, 110));
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        switch (style)
        {
            case Style.Board:
            {
                Image bg = Img(b, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
                bg.rectTransform.Stretch(4, 4, 4, 4);
                Icon(b, 20, 20, 20, 20);
                break;
            }
            case Style.Ribbon:
            {
                Image bg = Img(b, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
                bg.rectTransform.Stretch();
                Image icon = Img(b, "Icon", ICON);
                icon.preserveAspect = true;
                icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -42), new Vector2(62, 62));
                TMP_Text t = Label(b, "Text", "미션", 26, Color.white, TextAlignmentOptions.Center, false);
                t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(104, 34));
                t.enableAutoSizing = true;
                t.fontSizeMin = 16;
                t.fontSizeMax = 26;
                t.Key("Mission_Title");
                break;
            }
            default:
            {
                Image ring = Img(b, "Ring", "Button_Circle_01_White_Bg", GOLD);
                ring.rectTransform.Stretch(2, 2, 2, 2);
                Image bg = Img(b, "Bg", "Button_Circle_01_White_Bg", Hex("3A3532"));
                bg.rectTransform.Stretch(6, 6, 6, 6);
                Icon(b, 24, 24, 24, 24);
                break;
            }
        }
        return b.gameObject.AddComponent<InGameMissionButton>();
    }

    static void Icon(RectTransform b, float l, float bt, float r, float t)
    {
        Image icon = Img(b, "Icon", ICON);
        icon.preserveAspect = true;
        icon.rectTransform.Stretch(l, bt, r, t);
    }

    // ================= 창 =================
    static GameObject MissionPanel(RectTransform root, Style style)
    {
        float width = style == Style.Checklist ? 520 : 560;
        RectTransform p = Node(root, "MissionPanel").Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-126, -150), new Vector2(width, 200));
        Image bg = p.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = PANEL;
        bg.raycastTarget = true; // 창을 눌러도 뒤 게임 판이 반응하지 않게
        if (style != Style.Board)
        {
            RectTransform border = Part(p, style == Style.Ribbon ? "BasicFrame_Rectangle_02_Border_Dark" : "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
            border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            NoRaycast(border.gameObject);
        }

        var l = p.gameObject.AddComponent<VerticalLayoutGroup>();
        l.padding = style == Style.Ribbon ? new RectOffset(24, 24, 18, 22) : new RectOffset(20, 20, 16, 20);
        l.spacing = 8;
        l.childAlignment = TextAnchor.UpperLeft;
        l.childControlWidth = l.childControlHeight = true;
        l.childForceExpandWidth = true;
        l.childForceExpandHeight = false;
        p.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 제목
        switch (style)
        {
            case Style.Board:
            {
                RectTransform head = Node(p, "Title");
                head.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
                Image icon = Img(head, "Icon", ICON);
                icon.preserveAspect = true;
                icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(48, 48));
                TMP_Text t = Label(head, "Text", "미션", 36, Color.white, TextAlignmentOptions.Left, true);
                t.rectTransform.Stretch(60, 0, 0, 0);
                t.Key("Mission_Title");
                Image line = Img(p, "Line", null, new Color(1, 1, 1, 0.15f));
                line.gameObject.AddComponent<LayoutElement>().preferredHeight = 3;
                break;
            }
            case Style.Ribbon:
            {
                RectTransform head = Node(p, "Title");
                head.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
                RectTransform ribbon = Part(head, "Label_Tapered_01_Blue", "Ribbon");
                foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
                    Object.DestroyImmediate(old.gameObject);
                NoRaycast(ribbon.gameObject);
                ribbon.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 60));
                TMP_Text t = Label(head, "Text", "미션", 36, Color.white, TextAlignmentOptions.Center, true);
                t.rectTransform.Stretch();
                t.Key("Mission_Title");
                break;
            }
            default:
            {
                TMP_Text t = Label(p, "Title", "미션", 34, GOLD, TextAlignmentOptions.Left, true);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
                t.Key("Mission_Title");
                break;
            }
        }

        // 줄 템플릿 (꺼 둠, 코드가 복사)
        TMP_Text line0 = Label(p, "MissionLine_Template", "미션 내용 0/5", 28, Color.white, TextAlignmentOptions.Left, false);
        line0.textWrappingMode = TextWrappingModes.Normal;
        if (style == Style.Checklist)
        {
            line0.margin = new Vector4(36, 0, 0, 0);
            Image dot = Img(line0.transform, "Bullet", "RoundSquareBody", GOLD);
            dot.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(14, -18), new Vector2(14, 14));
            dot.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }
        else if (style == Style.Board)
            line0.margin = new Vector4(6, 0, 0, 0);
        line0.gameObject.SetActive(false);

        var panel = p.gameObject.AddComponent<InGameMissionPanel>();
        panel.lineTemplate = line0;
        return p.gameObject;
    }

    static string T(string key, string fallback)
    {
        try
        {
            string s = TranslateManager.GetText(key);
            return string.IsNullOrEmpty(s) || s.StartsWith("*") ? fallback : s;
        }
        catch { return fallback; }
    }

    // ================= 미리보기 예시 (창 열림, 줄 3개: 진행 / 완료 / 실패) =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            // 피해 집계 버튼 자리
            Image slot = Img(screen, "SampleDamageButton", "BasicFrame_Rectangle_01~04_Bg", new Color(1, 1, 1, 0.18f));
            slot.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-61, -75), new Vector2(110, 110));
        }
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
                tt.text.text = T(tt.key, tt.text.text);

        var panel = go.GetComponentInChildren<InGameMissionPanel>(true);
        if (panel == null || panel.lineTemplate == null)
            return;
        panel.gameObject.SetActive(true);
        (string text, Color color)[] lines =
        {
            (string.Format(T("Mission_PlaceMinions", "미니언 Lv.{0} {1}기 배치하기"), 2, 3) + " 1/3", panel.progressColor),
            (string.Format(T("Mission_MergeInBreakTime", "한 브레이크타임에 머지 {0}번 하기"), 4) + " " + T("Mission_Done", "(완료)"), panel.completeColor),
            (string.Format(T("Mission_ClearWaveWithMinions", "미니언 {0}기로 Wave {1} 클리어하기"), 4, 10) + " " + T("Mission_Failed", "(실패)"), panel.failedColor),
        };
        foreach (var (text, color) in lines)
        {
            TMP_Text line = Object.Instantiate(panel.lineTemplate, panel.lineTemplate.transform.parent);
            line.gameObject.SetActive(true);
            line.text = text;
            line.color = color;
        }
    }
}
