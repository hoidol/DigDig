using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 칸 선택 표시(InGame 씬 BottomGameCanvas/Panel/TilePointer) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   칸을 누르면 그 칸 위로 옮겨 가 눌림 연출(PunchScale). 루트 = TilePointer, obj = 자식 "Image"(켜고 끔) → 이름 유지
//   크기 = 칸 크기에 맞춤: 칸 간격 월드 1.65 ≈ 화면 140~170 (기준 해상도 1242 폭) → 칸 = 150
//   1_Hand    : 지금 손 + 칸 가운데 옅은 빛
//   2_Bracket : 칸 네 모서리 괄호(금색) + 위 작은 ▼
//   3_Arrow   : 칸 위 큰 화살표(금색) + 칸 둘레 빛 고리
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class TilePointerCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/TilePointer";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/TilePointer";

    static readonly (string file, string label)[] FILES =
    {
        ("TilePointer_1_Hand", "1. 손 + 칸 가운데 빛 (지금 모양 정리)"),
        ("TilePointer_2_Bracket", "2. 네 모서리 괄호 + 위 ▼"),
        ("TilePointer_3_Arrow", "3. 위 큰 화살표 + 빛 고리"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "칸 선택 표시 (BottomGameCanvas/TilePointer)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    const float TILE = 150f;
    static readonly Color GOLD = Hex("FFD35A");

    [MenuItem("Tools/UI/TilePointer/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildHand);
            Save(scene, FILES[1].file, BuildBracket);
            Save(scene, FILES[2].file, BuildArrow);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[TilePointer] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<RectTransform> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "TilePointer", root =>
        {
            root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TILE, TILE));
            var p = root.gameObject.AddComponent<TilePointer>();
            RectTransform obj = Node(root, "Image").Stretch(); // 코드가 켜고 끄고 눌림 연출하는 부분 (이름 유지)
            p.obj = obj.gameObject;
            build(obj);
            NoRaycast(obj.gameObject); // 칸 누르기를 막지 않게
        });
    }

    static Image Glow(RectTransform obj, float size, Color color)
    {
        Image g = Img(obj, "Glow", "FxCoreGlow", color);
        g.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
        return g;
    }

    // ================= 1. 손 + 빛 =================
    static void BuildHand(RectTransform obj)
    {
        Glow(obj, TILE * 1.3f, new Color(1, 1, 1, 0.35f));
        Image dot = Img(obj, "Center", "BasicFrame_Circle_H70_White_Bg", new Color(1, 1, 1, 0.5f));
        dot.type = Image.Type.Simple;
        dot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
        Image hand = Img(obj, "Hand", "hand");
        hand.preserveAspect = true;
        hand.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(51, -59), new Vector2(100, 100));
        var sh = hand.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.45f);
        sh.effectDistance = new Vector2(4, -4);
    }

    // ================= 2. 네 모서리 괄호 =================
    static void BuildBracket(RectTransform obj)
    {
        const float LEN = 46f, THICK = 10f, H = TILE / 2f + 4f;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                RectTransform c = Node(obj, $"Corner_{(sy > 0 ? "T" : "B")}{(sx > 0 ? "R" : "L")}");
                c.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(sx * H, sy * H), Vector2.zero);
                // 가로 막대 + 세로 막대 (모서리에서 안쪽으로)
                Bar(c, "H", new Vector2(-sx * (LEN / 2 - THICK / 2), 0), new Vector2(LEN, THICK));
                Bar(c, "V", new Vector2(0, -sy * (LEN / 2 - THICK / 2)), new Vector2(THICK, LEN));
            }
        Image arrow = Img(obj, "Arrow", "Dropdown_01_Icon_Arrow", GOLD);
        arrow.preserveAspect = true;
        arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, H + 34), new Vector2(44, 44));
        var o = arrow.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0, 0, 0, 0.6f);
        o.effectDistance = new Vector2(2, -2);
    }

    static void Bar(RectTransform parent, string name, Vector2 pos, Vector2 size)
    {
        Image b = Img(parent, name, null, GOLD); // 각진 막대 (두 막대가 모서리에서 이어짐)
        b.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var o = b.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0, 0, 0, 0.55f);
        o.effectDistance = new Vector2(2, -2);
    }

    // ================= 3. 큰 화살표 + 고리 =================
    static void BuildArrow(RectTransform obj)
    {
        Glow(obj, TILE * 1.25f, new Color(GOLD.r, GOLD.g, GOLD.b, 0.35f));
        Image ring = Img(obj, "Ring", "BasicFrame_Circle_H70_White_Border", GOLD);
        ring.type = Image.Type.Simple;
        ring.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TILE * 0.95f, TILE * 0.95f));
        Image arrow = Img(obj, "Arrow", "Slider_Upgrade_01_Icon_Arrow_Up", GOLD);
        arrow.preserveAspect = true;
        arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, TILE / 2 + 52), new Vector2(76, 76));
        arrow.rectTransform.localEulerAngles = new Vector3(0, 0, 180); // 아래(칸)를 가리킴
        var o = arrow.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0, 0, 0, 0.6f);
        o.effectDistance = new Vector2(3, -3);
    }

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            // 칸 3x3 (간격 = 칸 크기), 가운데 칸 = 고른 칸
            int idx = 1;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    Image t = Img(screen, $"SampleTile{idx}", "Button_01_White_Bg", x == 0 && y == 0 ? Hex("8C7A5A") : Hex("5A6B4A"));
                    t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x * (TILE + 8), y * (TILE + 8)), new Vector2(TILE - 8, TILE - 8));
                    t.transform.SetSiblingIndex(idx++);
                }
            TMP_Text label = Label(screen, "SampleText", "고른 칸 (가운데)", 34, new Color(1, 1, 1, 0.6f));
            label.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -300), new Vector2(600, 60));
            label.transform.SetSiblingIndex(idx);
        }
        var p = go.GetComponent<TilePointer>();
        if (p != null && p.obj != null)
            p.obj.SetActive(true);
        go.transform.SetAsLastSibling();
    }
}
