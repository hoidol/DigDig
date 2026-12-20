using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-19 사용자) 보급품 창 "내 각인" 4칸 (HeroCoreSlotsPanel) 모양 후보 3종
//   각인 = wave 10·20·30·40에 하나씩, 4개가 따로 적용 → 4칸 고정 (안 받은 칸 = "wave N에 획득", 지금 고르는 칸 = 강조)
//   공통(코드 연결): 제목("내 각인", HeroCore_Title) · 개수(countText "2 / 4") · 칸 4개(HeroCoreSlotView: wave · 등급 · 아이콘 · 이름 · 설명 · 빈 칸 · 고르는 중)
//   1_Rows    : 세로 4줄 (왼쪽 wave·등급 · 아이콘 · 이름 + 설명 두 줄)
//   2_Grid    : 2×2 카드 (설명이 가장 넉넉함)
//   3_Columns : 가로 4칸 세로 카드 (wave 진행이 왼→오로 한눈에)
//   4_Icons   : (2026-12-19 사용자) 아이콘만 4칸 + 아래 wave · 누르면 상세 정보(CoreOwnedInfo) — 보급품 창 3번(Banner) 기본
//   처음 넣기 = Tools/InGame/Add HeroCore Panel To Supply Canvas (씬의 CoreOwnedPanel 자리를 대신함)
//   비교·적용 = Tools/UI/UI Picker "보급품 창 · 내 각인" (씬에 있는 HeroCoreSlotsPanel을 교체)
public static class HeroCoreSlotsPanelCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/EngraveSlotsPanel";
    public const float WIDTH = 1040, HEIGHT = 600;
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string ROUND = "RoundSquareBody";
    const string BORDER = "Popup_Box_01~03_White_Border";

    public enum Style { Rows, Grid, Columns, Icons }
    public const float ICONS_HEIGHT = 340;

    static readonly (string file, string label)[] FILES =
    {
        ("EngraveSlots_1_Rows", "1. 세로 4줄 (wave · 아이콘 · 이름 + 설명)"),
        ("EngraveSlots_2_Grid", "2. 2×2 카드 (설명 넉넉)"),
        ("EngraveSlots_3_Columns", "3. 가로 4칸 (wave 진행이 한눈에)"),
        ("EngraveSlots_4_Icons", "4. 아이콘만 4칸 (누르면 상세)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "보급품 창 · 내 각인 (HeroCoreSlotsPanel)",
        componentType = typeof(HeroCoreSlotsPanel),
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "[씬에 적용] = 씬의 HeroCoreSlotsPanel을 이 후보로 교체. 씬에 없으면 먼저 Tools/InGame/Add HeroCore Panel To Supply Canvas (내 보급품 칸 자리를 대신함). 씬 저장은 직접.",
    };

    static readonly Color PANEL = Hex("141318");
    static readonly Color SLOT = Hex("2A2828");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GRAY = Hex("8E8780");

    [MenuItem("Tools/UI/HeroCoreSlotsPanel/Create Candidates (3)")]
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
            for (int i = 0; i < FILES.Length; i++)
            {
                Style style = (Style)i;
                SavePart(scene, $"{FOLDER}/{FILES[i].file}.prefab", "EngraveSlotsPanel", root =>
                {
                    root.sizeDelta = new Vector2(WIDTH, style == Style.Icons ? ICONS_HEIGHT : HEIGHT);
                    Build(root, style);
                });
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroCoreSlotsPanel] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    // root = 이미 크기가 정해진 빈 RectTransform → 그 안을 채우고 HeroCoreSlotsPanel을 붙임
    public static HeroCoreSlotsPanel Build(RectTransform root, Style style)
    {
        ClearCache();
        var p = root.gameObject.AddComponent<HeroCoreSlotsPanel>();
        Image bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = PANEL;
        bg.raycastTarget = false;
        Image border = Img(root, "Border", BORDER, new Color(1, 1, 1, 0.12f));
        border.rectTransform.Stretch(-4, -4, -4, -4);

        RectTransform head = Node(root, "Header");
        head.anchorMin = new Vector2(0, 1);
        head.anchorMax = new Vector2(1, 1);
        head.pivot = new Vector2(0.5f, 1);
        head.offsetMin = new Vector2(30, -80);
        head.offsetMax = new Vector2(-30, -14);
        TMP_Text title = Label(head, "Title", "내 각인", 40, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Stretch();
        title.Key("HeroCore_Title");
        p.countText = Label(head, "CountText", "2 / 4", 36, GOLD, TextAlignmentOptions.Right, true);
        p.countText.rectTransform.Stretch();

        RectTransform body = Node(root, "Slots").Stretch(20, 20, 20, 92);
        Vector2 rootSize = root.sizeDelta.x > 0 ? root.sizeDelta : new Vector2(WIDTH, HEIGHT);
        float bw = rootSize.x - 40, bh = rootSize.y - 112;
        int n = 4;
        p.slots = new HeroCoreSlotView[n];
        for (int i = 0; i < n; i++)
        {
            Rect r = style switch
            {
                Style.Rows => new Rect(0, -i * (bh / n), bw, bh / n - 10),
                Style.Grid => new Rect(i % 2 * (bw / 2 + 8), -(i / 2) * (bh / 2 + 6), bw / 2 - 8, bh / 2 - 6),
                Style.Icons => IconRect(i, n, bw, bh),
                _ => new Rect(i * (bw / n + 4), 0, bw / n - 12, bh),
            };
            p.slots[i] = style switch
            {
                Style.Rows => RowSlot(body, i, r),
                Style.Grid => CardSlot(body, i, r, false),
                Style.Icons => IconSlot(body, i, r),
                _ => CardSlot(body, i, r, true),
            };
        }
        return p;
    }

    // 칸 공통: 배경 · 등급 테두리 · 받은 것(Filled) / 안 받은 것(Empty) / 고르는 중(Current) 묶음
    static HeroCoreSlotView SlotBase(RectTransform parent, int index, Rect r, out RectTransform filled, out RectTransform empty)
    {
        RectTransform slot = Node(parent, $"Slot{index + 1}");
        slot.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(r.x, r.y), new Vector2(r.width, r.height));
        slot.pivot = new Vector2(0, 1);
        slot.anchoredPosition = new Vector2(r.x, r.y);
        Image bg = slot.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = SLOT;
        bg.raycastTarget = false;
        var v = slot.gameObject.AddComponent<HeroCoreSlotView>();
        Image gb = Img(slot, "Grade", BORDER, Color.white);
        gb.rectTransform.Stretch(-3, -3, -3, -3);
        v.gradeImage = gb;

        Image cur = Img(slot, "Current", BORDER, GOLD);
        cur.rectTransform.Stretch(-8, -8, -8, -8);
        v.currentObj = cur.gameObject;
        cur.gameObject.SetActive(false);

        filled = Node(slot, "Filled").Stretch();
        empty = Node(slot, "Empty").Stretch();
        v.filledObj = filled.gameObject;
        v.emptyObj = empty.gameObject;
        return v;
    }

    // 1. 줄: 왼쪽 wave·등급 | 아이콘 | 이름 + 설명
    static HeroCoreSlotView RowSlot(RectTransform parent, int index, Rect r)
    {
        HeroCoreSlotView v = SlotBase(parent, index, r, out RectTransform filled, out RectTransform empty);
        RectTransform slot = (RectTransform)v.transform;
        float h = r.height;
        v.waveText = TextAt(slot, "WaveText", "wave 10", 28, Color.white, 16, -10, 130, h * 0.5f - 6, true, 18);
        v.gradeText = TextAt(slot, "GradeText", "일반", 24, GOLD, 16, -h * 0.5f, 130, h * 0.5f - 8, false, 16);
        float icon = h - 20;
        Image frame = Img(filled, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
        frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(156, 0), new Vector2(icon, icon));
        v.icon = Img(frame.transform, "Icon", null);
        v.icon.preserveAspect = true;
        v.icon.rectTransform.Center(0, 0, icon * 0.76f, icon * 0.76f);
        float x = 156 + icon + 16, tw = r.width - x - 16;
        v.nameText = TextAt(filled, "NameText", "각인 이름", 30, Color.white, x, -6, tw, 38, true, 20);
        v.descText = TextAt(filled, "DescText", "각인 설명", 22, SUB, x, -44, tw, h - 50, false, 14);
        v.descText.alignment = TextAlignmentOptions.TopLeft;
        v.emptyText = TextAt(empty, "EmptyText", "wave 10에 획득", 28, GRAY, 156, 0, r.width - 172, h, false, 18);
        v.emptyText.rectTransform.anchoredPosition = new Vector2(156, 0);
        v.emptyText.alignment = TextAlignmentOptions.MidlineLeft;
        return v;
    }

    // 2·3. 카드: 위 = wave · 등급 / 아이콘 · 이름 / 아래 = 설명 (tall = 세로 카드: 아이콘을 이름 위에)
    static HeroCoreSlotView CardSlot(RectTransform parent, int index, Rect r, bool tall)
    {
        HeroCoreSlotView v = SlotBase(parent, index, r, out RectTransform filled, out RectTransform empty);
        RectTransform slot = (RectTransform)v.transform;
        float w = r.width, h = r.height;
        v.waveText = TextAt(slot, "WaveText", "wave 10", 28, Color.white, 14, -10, w * 0.55f, 38, true, 18);
        v.gradeText = TextAt(slot, "GradeText", "일반", 24, GOLD, w * 0.55f, -12, w * 0.45f - 14, 36, false, 16);
        v.gradeText.alignment = TextAlignmentOptions.Right;
        if (tall)
        {
            const float ICON = 96;
            Image frame = Img(filled, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
            frame.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(ICON, ICON));
            v.icon = Img(frame.transform, "Icon", null);
            v.icon.preserveAspect = true;
            v.icon.rectTransform.Center(0, 0, ICON * 0.76f, ICON * 0.76f);
            v.nameText = TextAt(filled, "NameText", "각인 이름", 28, Color.white, 10, -160, w - 20, 64, true, 18);
            v.nameText.alignment = TextAlignmentOptions.Center;
            v.descText = TextAt(filled, "DescText", "각인 설명", 21, SUB, 12, -230, w - 24, h - 240, false, 13);
            v.descText.alignment = TextAlignmentOptions.Top;
        }
        else
        {
            const float ICON = 76;
            Image frame = Img(filled, "IconBg", ROUND, new Color(1, 1, 1, 0.08f));
            frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -54), new Vector2(ICON, ICON));
            v.icon = Img(frame.transform, "Icon", null);
            v.icon.preserveAspect = true;
            v.icon.rectTransform.Center(0, 0, ICON * 0.76f, ICON * 0.76f);
            float x = 12 + ICON + 12;
            v.nameText = TextAt(filled, "NameText", "각인 이름", 30, Color.white, x, -56, w - x - 12, ICON, true, 18);
            v.nameText.alignment = TextAlignmentOptions.MidlineLeft;
            v.descText = TextAt(filled, "DescText", "각인 설명", 22, SUB, 14, -54 - ICON - 8, w - 28, h - ICON - 70, false, 14);
            v.descText.alignment = TextAlignmentOptions.TopLeft;
        }
        v.emptyText = TextAt(empty, "EmptyText", "wave 10에 획득", 28, GRAY, 10, -50, w - 20, h - 60, false, 18);
        v.emptyText.alignment = TextAlignmentOptions.Center;
        return v;
    }

    // 4. 아이콘 칸: 가운데 정사각형 (가로 4칸 고르게)
    static Rect IconRect(int i, int n, float bw, float bh)
    {
        float size = Mathf.Min(bh - 4, (bw - (n - 1) * 30f) / n);
        float gap = (bw - size * n) / (n - 1);
        return new Rect(i * (size + gap), -(bh - size) * 0.5f, size, size);
    }

    // 4. 아이콘만: 등급 테두리 · 아이콘 · 아래 wave 글씨 / 안 받은 칸 = 흐린 "wave N" · 누르면 상세 (Button)
    static HeroCoreSlotView IconSlot(RectTransform parent, int index, Rect r)
    {
        HeroCoreSlotView v = SlotBase(parent, index, r, out RectTransform filled, out RectTransform empty);
        RectTransform slot = (RectTransform)v.transform;
        float s = r.width;
        v.icon = Img(filled, "Icon", null);
        v.icon.preserveAspect = true;
        v.icon.rectTransform.Center(0, 10, s * 0.68f, s * 0.68f);
        Image waveBg = Img(slot, "WaveBg", ROUND, new Color(0, 0, 0, 0.6f));
        waveBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(s * 0.8f, 44));
        v.waveText = Label(waveBg.transform, "WaveText", "wave 10", 28, Color.white, TextAlignmentOptions.Center, true);
        v.waveText.rectTransform.Stretch(4, 4, 2, 2);
        v.waveText.enableAutoSizing = true;
        v.waveText.fontSizeMin = 16;
        v.waveText.fontSizeMax = 28;
        TMP_Text lockMark = Label(empty, "EmptyMark", "?", s * 0.4f, new Color(1, 1, 1, 0.2f), TextAlignmentOptions.Center, false);
        lockMark.rectTransform.Center(0, 14, s * 0.6f, s * 0.6f);
        var b = slot.gameObject.AddComponent<Button>();
        b.targetGraphic = slot.GetComponent<Image>();
        v.button = b;
        return v;
    }

    static TMP_Text TextAt(RectTransform parent, string name, string text, float size, Color color, float x, float y, float w, float h, bool outline, float minSize)
    {
        TMP_Text t = Label(parent, name, text, size, color, TextAlignmentOptions.Left, outline);
        t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = size;
        return t;
    }

    // ================= 보급품 창에 넣기 =================
    // 열린(활성) 씬의 CoreCanvas/Panel: 내 보급품 칸(CoreOwnedPanel) 자리에 "내 각인" 4칸을 넣음 (내 보급품 칸은 지움)
    //   이미 내 각인 칸이 있으면 지우고 다시. 모양 = UI Picker에서 고른 후보 (없으면 1_Rows). 씬 저장은 직접
    [MenuItem("Tools/InGame/Add HeroCore Panel To Supply Canvas")]
    public static void AddToCoreCanvas()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        CoreCanvas lc = Object.FindObjectsByType<CoreCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        Transform box = lc != null ? lc.transform.Find("Panel") : null;
        if (box == null)
        {
            Debug.LogWarning("[HeroCoreSlotsPanel] 열린(활성) 씬에 CoreCanvas/Panel이 없어요. InGame 씬을 활성으로 두고 실행하세요.");
            return;
        }
        var old = lc.ownedPanel != null ? (RectTransform)lc.ownedPanel.transform
            : lc.engravePanel != null ? (RectTransform)lc.engravePanel.transform : null;
        if (old == null)
        {
            Debug.LogWarning("[HeroCoreSlotsPanel] 자리를 잡을 CoreOwnedPanel이 없어요 → 먼저 Tools/InGame/Add Supply Owned Panel To Supply Canvas");
            return;
        }
        Undo.RecordObject(lc, "Add HeroCore Panel");
        Transform parent = old.parent;
        int sibling = old.GetSiblingIndex();
        Vector2 aMin = old.anchorMin, aMax = old.anchorMax, pivot = old.pivot, pos = old.anchoredPosition, size = old.sizeDelta;
        if (lc.engravePanel != null && lc.engravePanel.transform != old)
            Undo.DestroyObjectImmediate(lc.engravePanel.gameObject);
        Undo.DestroyObjectImmediate(old.gameObject);

        string chosen = EditorPrefs.GetString($"UiPicker.Chosen.{nameof(HeroCoreSlotsPanel)}", FILES[0].file);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FOLDER}/{chosen}.prefab")
            ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{FOLDER}/{FILES[0].file}.prefab");
        RectTransform rt;
        if (prefab != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            rt = (RectTransform)go.transform;
        }
        else
        {
            rt = Node(parent, "EngraveSlotsPanel");
            rt.sizeDelta = new Vector2(WIDTH, HEIGHT);
            Build(rt, Style.Rows);
        }
        rt.name = "EngraveSlotsPanel";
        rt.SetSiblingIndex(sibling);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Undo.RegisterCreatedObjectUndo(rt.gameObject, "Add HeroCore Panel");
        lc.ownedPanel = null;
        lc.engravePanel = rt.GetComponent<HeroCoreSlotsPanel>();
        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = rt.gameObject;
        Debug.Log($"[HeroCoreSlotsPanel] {scene.name}: 내 보급품 칸 → 내 각인 4칸 ({chosen}) (씬 저장은 직접)");
    }

    static void Apply(string file)
    {
        if (UiPickerWindow.FindInScene(Target) == null)
        {
            Debug.LogWarning("[HeroCoreSlotsPanel] 씬에 내 각인 칸이 없어요 → 먼저 Tools/InGame/Add HeroCore Panel To Supply Canvas");
            return;
        }
        UiPickerWindow.ApplyToScene(Target, file);
    }

    // ================= 미리보기 예시: wave 10·20 받음, 30 고르는 중, 40 아직 =================
    static readonly string[] SAMPLE = { "E10:A_Damage+B10_Momentum", "E20:A_Duration+B20_Armored" };

    public static void FillSample(GameObject go)
    {
        ResultCanvasCandidates.TranslateAll(go);
        var p = go.GetComponent<HeroCoreSlotsPanel>();
        if (p == null)
            return;
        p.Show(w =>
        {
            foreach (string key in SAMPLE)
                if (key.StartsWith($"E{w}:"))
                    return HeroCoreManager.Get(key);
            return null;
        }, 30);
    }
}
