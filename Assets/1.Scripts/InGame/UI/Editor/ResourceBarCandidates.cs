using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-15 사용자) 브레이크타임 자원 줄 [다이스 코인] [미니언 보유 수] 모양 후보 4종 — UI Picker parts 교체
//   (2026-12-16 사용자) 골드 없음(보급으로 바뀜) → 골드 칸(CoinPanel) 빼고 2칸, 상점 버튼(ItemShopButton)도 삭제 → 줄을 가운데로
//     [씬에 적용] 때 씬에 남은 CoinPanel·ItemShopButton을 지움. 두 씬 한 번에 = 메뉴 Tools/InGame/Remove Gold & Shop Button From Breaktime
//   대상 = SingleGameUI·MultiGameUI 씬 BottomGameCanvas/Panel/BreaktimePanel 의 형제 (씬마다 따로 열고 [씬에 적용])
//   들어가는 것(지금 씬과 같은 이름·연결):
//     ResourceBarBg        (판 하나로 묶는 후보만 그림, 나머지는 빈 오브젝트)
//     DiceCoinPanel        (DiceCoinPanel: coinText, gainText = 멀티 wave 시작 "+3" — 튜토리얼이 이 이름으로 찾음)
//     MinionCountInfoPanel (MinionCountInfoPanel: infoText)
//   높이: 씬마다 줄 높이가 달라서(싱글 y 280, 멀티 y 185) 적용 때 기존 DiceCoinPanel 높이에 맞춰 옮김
// 비교·적용 = Tools/UI/UI Picker
public static class ResourceBarCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/ResourceBar";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/BreaktimePanel";
    static readonly string[] PARTS = { "ResourceBarBg", "DiceCoinPanel", "MinionCountInfoPanel" };
    static readonly string[] REMOVED = { "CoinPanel", "ItemShopButton" }; // (2026-12-16) 적용 때 씬에서 지움

    static readonly (string file, string label)[] FILES =
    {
        ("ResourceBar_1_Pills", "1. 알약 2개"),
        ("ResourceBar_2_Bar", "2. 긴 판 하나 + 구분선"),
        ("ResourceBar_3_BigIcon", "3. 큰 아이콘이 왼쪽에 걸친 칩"),
        ("ResourceBar_4_Tiles", "4. 아이콘 위 · 숫자 아래 타일"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "브레이크타임 자원 줄 (다이스 코인 · 미니언 수)",
        scenePath = SCENE_PATH,
        parts = PARTS,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyLabel = "씬에 적용",
        applyHelp = "[씬에 적용] = 열린 씬(SingleGameUI 또는 MultiGameUI)의 BreaktimePanel 자원 줄을 이 후보로 교체 + 골드 칸·상점 버튼 삭제, 높이는 기존 줄에 맞춤 (Undo 가능, 두 씬 각각 적용·저장).",
    };

    const float BASE_Y = 280f; // 후보를 만드는 기준 높이 (싱글 씬 지금 줄)
    const string RES_BG = "ResourceBar_Bg";
    const string DICE_ICON = "Assets/Resources/Icons/Currency/DiceCoin.png";
    const string MINION_ICON = "Assets/Resources/Icons/Minion.png";
    static readonly Color DARK = new(0, 0, 0, 0.6f);
    static readonly Color DICE_COL = Hex("D9C2FF");
    static readonly Color MINION_COL = Hex("A8F08A");

    class Ctx
    {
        public RectTransform root;
        public RectTransform bg, dice, minion;
        public TMP_Text diceText, minionText;
    }

    [MenuItem("Tools/UI/ResourceBar/Create Candidates (4)")]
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
            Save(scene, FILES[0].file, BuildPills);
            Save(scene, FILES[1].file, BuildBar);
            Save(scene, FILES[2].file, BuildBigIcon);
            Save(scene, FILES[3].file, BuildTiles);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ResourceBar] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, SingleGameUI·MultiGameUI 씬)");
    }

    static void Save(Scene scene, string file, System.Action<Ctx> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "ResourceBar", root =>
        {
            root.Stretch();
            var ctx = new Ctx { root = root };
            ctx.bg = Node(root, "ResourceBarBg").Center(0, BASE_Y, 10, 10);
            ctx.dice = Node(root, "DiceCoinPanel");
            ctx.minion = Node(root, "MinionCountInfoPanel");
            build(ctx);

            var dice = ctx.dice.gameObject.AddComponent<DiceCoinPanel>();
            dice.coinText = ctx.diceText;
            // 멀티 wave 시작 "+3" (꺼 둔 채로, DiceCoinPanel.ShowGain이 켬)
            TMP_Text gain = Label(ctx.dice, "GainText", "+3", 40, DICE_COL, TextAlignmentOptions.Center, true);
            gain.rectTransform.Center(0, 60, 160, 60);
            gain.gameObject.SetActive(false);
            dice.gainText = gain;

            ctx.minion.gameObject.AddComponent<MinionCountInfoPanel>().infoText = ctx.minionText;
        });
    }

    static Sprite Icon(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();

    static Image IconImg(Transform parent, string path, Vector2 pos, float size)
    {
        Image img = Img(parent, "Image", null);
        img.sprite = Icon(path);
        img.preserveAspect = true;
        img.rectTransform.Center(pos.x, pos.y, size, size);
        return img;
    }

    static TMP_Text Num(Transform parent, string sample, float size, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 box)
    {
        TMP_Text t = Label(parent, "CountInfoText", sample, size, color, align, true);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.Center(pos.x, pos.y, box.x, box.y);
        return t;
    }

    // ================= 1. 알약 2개 =================
    static void BuildPills(Ctx ctx)
    {
        const float W = 220, H = 80, GAP = 240;
        Pill(ctx.dice, -GAP / 2, DICE_ICON, 60, out ctx.diceText, "5/5", Color.white);
        Pill(ctx.minion, GAP / 2, MINION_ICON, 50, out ctx.minionText, "8/10", Color.white);

        void Pill(RectTransform p, float x, string icon, float iconSize, out TMP_Text text, string sample, Color col)
        {
            p.Center(x, BASE_Y, W, H);
            Image bg = p.gameObject.AddComponent<Image>();
            bg.sprite = Sp(RES_BG);
            bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = DARK;
            bg.raycastTarget = false;
            IconImg(p, icon, new Vector2(-W / 2 + 40, 0), iconSize);
            text = Num(p, sample, 40, col, TextAlignmentOptions.Center, new Vector2(30, 0), new Vector2(140, 46));
        }
    }

    // ================= 2. 긴 판 하나 + 구분선, 숫자 색 = 자원 색 =================
    static void BuildBar(Ctx ctx)
    {
        const float SEG = 230, H = 84;
        ctx.bg.Center(0, BASE_Y, SEG * 2 + 20, H);
        Image bg = ctx.bg.gameObject.AddComponent<Image>();
        bg.sprite = Sp(RES_BG);
        bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = new Color(0.05f, 0.06f, 0.09f, 0.82f);
        bg.raycastTarget = false;
        Image line = Img(ctx.bg, "Divider0", null, new Color(1, 1, 1, 0.18f));
        line.rectTransform.Center(0, 0, 3, H - 28);
        Seg(ctx.dice, -SEG / 2, DICE_ICON, 58, out ctx.diceText, "5/5", DICE_COL);
        Seg(ctx.minion, SEG / 2, MINION_ICON, 50, out ctx.minionText, "8/10", MINION_COL);

        void Seg(RectTransform p, float x, string icon, float iconSize, out TMP_Text text, string sample, Color col)
        {
            p.Center(x, BASE_Y, SEG, H);
            IconImg(p, icon, new Vector2(-62, 0), iconSize);
            text = Num(p, sample, 42, col, TextAlignmentOptions.Left, new Vector2(42, 0), new Vector2(130, 48));
        }
    }

    // ================= 3. 큰 아이콘이 칩 왼쪽에 걸침 (모바일 게임 재화 줄 느낌) =================
    static void BuildBigIcon(Ctx ctx)
    {
        const float W = 190, H = 60, GAP = 250;
        Chip(ctx.dice, -GAP / 2, DICE_ICON, 88, out ctx.diceText, "5/5");
        Chip(ctx.minion, GAP / 2, MINION_ICON, 74, out ctx.minionText, "8/10");

        void Chip(RectTransform p, float x, string icon, float iconSize, out TMP_Text text, string sample)
        {
            p.Center(x + 20, BASE_Y, W, H);
            Image bg = p.gameObject.AddComponent<Image>();
            bg.sprite = Sp(RES_BG);
            bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.08f, 0.08f, 0.1f, 0.88f);
            bg.raycastTarget = false;
            text = Num(p, sample, 38, Color.white, TextAlignmentOptions.Right, new Vector2(10, 0), new Vector2(W - 70, 46));
            IconImg(p, icon, new Vector2(-W / 2, 2), iconSize).transform.SetAsLastSibling(); // 칩 위에 그림
        }
    }

    // ================= 4. 타일: 아이콘 위, 숫자 아래 =================
    static void BuildTiles(Ctx ctx)
    {
        const float W = 150, H = 100, GAP = 170;
        Tile(ctx.dice, -GAP / 2, DICE_ICON, 50, out ctx.diceText, "5/5", DICE_COL);
        Tile(ctx.minion, GAP / 2, MINION_ICON, 42, out ctx.minionText, "8/10", MINION_COL);

        void Tile(RectTransform p, float x, string icon, float iconSize, out TMP_Text text, string sample, Color col)
        {
            p.Center(x, BASE_Y, W, H);
            Image bg = p.gameObject.AddComponent<Image>();
            bg.sprite = Sp(RES_BG);
            bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = DARK;
            bg.raycastTarget = false;
            Image bar = Img(p, "Accent", null, new Color(col.r, col.g, col.b, 0.9f));
            bar.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(W - 40, 4));
            IconImg(p, icon, new Vector2(0, 22), iconSize);
            text = Num(p, sample, 34, Color.white, TextAlignmentOptions.Center, new Vector2(0, -16), new Vector2(W - 10, 40));
        }
    }

    // ================= 적용: parts 교체 후 기존 줄 높이에 맞춤 =================
    static void Apply(string file)
    {
        GameObject parent = UiPickerWindow.FindInScene(Target);
        if (parent == null)
        {
            Debug.LogWarning("[ResourceBar] 열린 씬에 BottomGameCanvas/Panel/BreaktimePanel 없음 → SingleGameUI 또는 MultiGameUI 씬을 열고 적용");
            return;
        }
        Transform oldDice = parent.transform.Find("DiceCoinPanel");
        float y = oldDice != null ? ((RectTransform)oldDice).anchoredPosition.y : BASE_Y;
        UiPickerWindow.ApplyToScene(Target, file);
        foreach (string name in REMOVED)
        {
            Transform t = parent.transform.Find(name);
            if (t == null)
                continue;
            Undo.DestroyObjectImmediate(t.gameObject);
            Debug.Log($"[ResourceBar] {parent.scene.name}: {name} 삭제");
        }
        float dy = y - BASE_Y;
        if (Mathf.Approximately(dy, 0f))
            return;
        foreach (string part in PARTS)
        {
            var rt = parent.transform.Find(part) as RectTransform;
            if (rt == null)
                continue;
            Undo.RecordObject(rt, "ResourceBar height");
            rt.anchoredPosition += new Vector2(0, dy);
        }
        Debug.Log($"[ResourceBar] 자원 줄 높이를 기존 줄(y {y})에 맞춤");
    }

    // (2026-12-16 사용자) 골드 칸·상점 버튼 빼기: SingleGameUI·MultiGameUI 둘 다 → 2칸 후보로 다시 적용 (마지막 고른 후보, 없으면 2. 긴 판)
    //   열려 있지 않은 씬 = 열어서 적용·저장·닫음 / 이미 열린 씬 = 적용만 (저장은 직접)
    [MenuItem("Tools/InGame/Remove Gold & Shop Button From Breaktime")]
    public static void RemoveGoldAndShopButton()
    {
        BuildAll();
        string file = EditorPrefs.GetString($"UiPicker.Chosen.{Target.Key}", FILES[1].file);
        if (!FILES.Any(f => f.file == file))
            file = FILES[1].file;
        string[] prev = UiPickerWindow.PreferScenes;
        foreach (string sceneName in new[] { "SingleGameUI", "MultiGameUI" })
        {
            string path = $"Assets/4.Scenes/{sceneName}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            UiPickerWindow.PreferScenes = new[] { sceneName };
            Apply(file);
            if (openedHere)
            {
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
            Debug.Log($"[ResourceBar] {sceneName}: 골드 칸·상점 버튼 빼고 {file} 적용" + (openedHere ? " (저장함)" : " (열린 씬 → 저장 필요)"));
        }
        UiPickerWindow.PreferScenes = prev;
    }

    // ================= 미리보기 예시: 화면 아래 브레이크타임 판 자리 =================
    public static void FillSample(GameObject go)
    {
        var rt = (RectTransform)go.transform;
        // 씬의 BreaktimePanel과 같게: 아래 꽉, 높이 550
        rt.anchorMin = new Vector2(0, 0);
        rt.anchorMax = new Vector2(1, 0);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0, 550);
        rt.anchoredPosition = new Vector2(0, 275);

        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
        }
        Image panel = Img(go.transform, "SampleBottom", null, Hex("1B1F27"));
        panel.rectTransform.Stretch();
        panel.transform.SetAsFirstSibling();
        // 카드 줄·경험치·다시 뽑기·START 자리 (싱글 씬 배치)
        Ghost("SampleCards", 0, 103, 700, 250);
        Ghost("SampleExp", -485, 74.6f, 210, 200);
        Ghost("SampleReroll", 485, 43.6f, 210, 130);
        Ghost("SampleStart", 0, -140, 320, 160);

        void Ghost(string name, float x, float y, float w, float h)
        {
            Image g = Img(go.transform, name, "BasicFrame_Rectangle_01~04_Bg", new Color(1, 1, 1, 0.12f));
            g.rectTransform.Center(x, y, w, h);
            g.transform.SetSiblingIndex(1);
        }
    }
}
