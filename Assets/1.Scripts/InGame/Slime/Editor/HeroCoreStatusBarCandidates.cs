using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-16 사용자) wave 중 HUD 아이템 줄(BottomGameCanvas/Panel/HeroCoreStatusBar) 모양 후보 3종 — UI Picker 부분 교체
//   지킬 것: 루트 = HeroCoreStatusBar(컴포넌트) · 칸 템플릿 ItemSlot_Template(꺼 둠, HeroCoreStatusSlot) → 실행 중 보유 칸 수만큼 복사
//     HeroCoreStatusSlot 연결: popTarget(통 튀는 부분) · frame(등급 색) · icon · activeObject/activeFill(발동 중) · cooldownFill(쿨타임) · timeText · countText/countObject
//   (2026-12-16) 칸 누르면 정보 말풍선 → 칸마다 hitArea(Raycast Target 켬) 하나, 나머지 그림은 Raycast 끔
//   1_Row    : 스킬 바 위 왼쪽 가로 줄, 네모 칸 (발동 = 노란 테두리 + 아래에서 차오름, 쿨타임 = 원형 덮개)
//   2_Column : 화면 오른쪽 세로 줄, 동그란 칸 (발동 = 빛 고리, 쿨타임 = 원형 덮개, 남은 초는 칸 왼쪽)
//   3_Chips  : 스킬 바 위 왼쪽(1과 같은 자리) 작은 칩 (아이콘 + 아래 얇은 막대: 발동 = 노란 막대 줄어듦, 쿨타임 = 회색 막대 줄어듦)
//   (2026-12-16 사용자) 싱글·멀티 위치가 다름 → 대상 2개 (SingleTarget / MultiTarget, 폴더 HeroCoreStatusBar / HeroCoreStatusBar_Multi)
//     싱글 = 스킬 바(HeroSkillHud 위쪽) 바로 위 · 멀티 = wave 중에도 카드 창(BreaktimePanel)이 스킬 바 위에 붙어 있음 → 카드 창 위로 (MULTI_Y)
// 비교·적용 = Tools/UI/UI Picker (SingleGameUI·MultiGameUI 씬, BottomGameCanvas/Panel/HeroCoreStatusBar가 있어야 함 → 없으면 메뉴 Tools/Hero/Add Item Status Bar To Scene)
//   (2026-12-16 사용자) HeroSkillHud 안 → 밖(Panel 아래): 자리 = 화면 아래 기준 HUD_TOP + baseY
public static class HeroCoreStatusBarCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/ItemStatusBar";
    public const string MULTI_FOLDER = "Assets/3.Prefabs/UI/Candidates/ItemStatusBar_Multi";
    public const float HUD_TOP = 323f;  // HeroSkillHud 높이 (화면 아래에서 HUD 위 끝까지)
    public const float SINGLE_Y = 12f;  // HeroSkillHud 위쪽에서 위로
    public const float MULTI_Y = 277f;  // 멀티: 카드 창(BreaktimePanel, 화면 아래에서 148~588) 위 = 600 (2026-12-16 MultiGameUI 씬 기준, 이전 330은 HUD 안 기준)
    static float baseY = SINGLE_Y;      // 지금 만드는 후보의 높이
    public const string SCENE_PATH = "BottomGameCanvas/Panel/ItemStatusBar";

    static readonly (string file, string label)[] FILES =
    {
        ("ItemStatusBar_1_Row", "1. 스킬 바 위 가로 줄 (네모 칸)"),
        ("ItemStatusBar_2_Column", "2. 오른쪽 세로 줄 (동그란 칸)"),
        ("ItemStatusBar_3_Chips", "3. 가운데 작은 칩 + 아래 막대"),
    };

    public static readonly UiPickerWindow.Target SingleTarget = new()
    {
        title = "wave 중 아이템 발동 줄 · 싱글 (Panel/ItemStatusBar)",
        id = "ItemStatusBar_Single",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = go => FillSample(go, false),
        scenes = new[] { "SingleGameUI" },
    };

    public static readonly UiPickerWindow.Target MultiTarget = new()
    {
        title = "wave 중 아이템 발동 줄 · 멀티 (카드 창 위)",
        id = "ItemStatusBar_Multi",
        scenePath = SCENE_PATH,
        folder = MULTI_FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = go => FillSample(go, true),
        scenes = new[] { "MultiGameUI" },
    };

    public static float YFor(string sceneName) => sceneName == "MultiGameUI" ? MULTI_Y : SINGLE_Y;

    const int SLOTS = ItemManager.UI_SLOT_COUNT;
    static readonly Color ACTIVE = new(1f, 0.88f, 0.3f, 1f);
    static readonly Color DARK = new(0.08f, 0.08f, 0.1f, 0.92f);

    [MenuItem("Tools/UI/ItemStatusBar/Create Candidates (3)")]
    public static void BuildAll()
    {
        ClearCache();
        foreach (var (folder, y) in new[] { (FOLDER, SINGLE_Y), (MULTI_FOLDER, MULTI_Y) })
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
            Scene scene = EditorSceneManager.NewPreviewScene();
            baseY = y;
            try
            {
                SavePart(scene, $"{folder}/{FILES[0].file}.prefab", "ItemStatusBar", BuildRow);
                SavePart(scene, $"{folder}/{FILES[1].file}.prefab", "ItemStatusBar", BuildColumn);
                SavePart(scene, $"{folder}/{FILES[2].file}.prefab", "ItemStatusBar", BuildChips);
            }
            finally
            {
                baseY = SINGLE_Y;
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemStatusBar] 후보 {FILES.Length}개 × 싱글·멀티 → {FOLDER}, {MULTI_FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    // 루트 공통: 레이아웃 + HeroCoreStatusBar + 칸 템플릿 하나 (꺼 둠)
    static HeroCoreStatusSlot Root(RectTransform root, bool vertical, float gap, TextAnchor align, Vector2 slotSize)
    {
        HorizontalOrVerticalLayoutGroup layout = vertical
            ? root.gameObject.AddComponent<VerticalLayoutGroup>()
            : root.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = gap;
        layout.childAlignment = align;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var bar = root.gameObject.AddComponent<HeroCoreStatusBar>();

        RectTransform slotRt = Node(root, "ItemSlot_Template");
        slotRt.sizeDelta = slotSize;
        var slot = slotRt.gameObject.AddComponent<HeroCoreStatusSlot>();
        slot.popTarget = Node(slotRt, "Pop").Stretch();
        bar.slotTemplate = slot;
        return slot;
    }

    static void Finish(RectTransform root, HeroCoreStatusSlot slot)
    {
        NoRaycast(root.gameObject);
        if (slot.hitArea != null) // (2026-12-16) 칸 누르면 아이템 정보 말풍선
            slot.hitArea.raycastTarget = true;
        slot.gameObject.SetActive(false);
    }

    static Image Filled(Transform parent, string name, string sprite, Color color, Image.FillMethod method, int origin, bool clockwise = true)
    {
        Image img = Img(parent, name, sprite, color);
        img.type = Image.Type.Filled;
        img.fillMethod = method;
        img.fillOrigin = origin;
        img.fillClockwise = clockwise;
        return img;
    }

    static void CountBadge(HeroCoreStatusSlot slot, Transform parent, Vector2 anchor, Vector2 pos, float size, float font)
    {
        RectTransform bg = Img(parent, "CountBg", "BasicFrame_Circle_H70_White_Bg", new Color(0.12f, 0.12f, 0.15f, 0.95f)).rectTransform
            .Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        slot.countObject = bg.gameObject;
        slot.countText = Label(bg, "Count", "2", font, new Color(1f, 0.92f, 0.5f), TextAlignmentOptions.Center, true);
        slot.countText.rectTransform.Stretch();
        slot.countText.textWrappingMode = TextWrappingModes.NoWrap;
        bg.gameObject.SetActive(false);
    }

    // ================= 1. 스킬 바 위 가로 줄 (네모 칸) =================
    // 씬 메뉴(HeroCoreStatusBarBuilder)용: 그 씬 높이로 기본 모양 (2026-12-16 사용자 결정 = 3번 칩)
    public static void BuildDefault(RectTransform root, float y)
    {
        baseY = y;
        try { BuildChips(root); }
        finally { baseY = SINGLE_Y; }
    }

    static void BuildRow(RectTransform root)
    {
        const float S = 84, GAP = 10;
        root.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, HUD_TOP + baseY), new Vector2(SLOTS * S + (SLOTS - 1) * GAP, S));
        HeroCoreStatusSlot slot = Root(root, false, GAP, TextAnchor.LowerLeft, new Vector2(S, S));
        Transform pop = slot.popTarget;

        Image active = Img(pop, "Active", "Button_01_White_Bg", ACTIVE);
        active.rectTransform.Stretch(-6, -6, -6, -6);
        slot.activeObject = active.gameObject;
        active.gameObject.SetActive(false);
        slot.frame = Img(pop, "Frame", "Button_01_White_Bg", Color.white);
        slot.frame.rectTransform.Stretch();
        slot.hitArea = slot.frame;
        Img(pop, "IconBg", "Button_01_White_Bg", DARK).rectTransform.Stretch(5, 5, 5, 5);
        slot.icon = Img(pop, "Icon", null);
        slot.icon.rectTransform.Stretch(10, 10, 10, 10);
        slot.icon.preserveAspect = true;
        slot.activeFill = Filled(pop, "ActiveFill", null, new Color(1f, 0.85f, 0.25f, 0.28f), Image.FillMethod.Vertical, (int)Image.OriginVertical.Bottom);
        slot.activeFill.rectTransform.Stretch(5, 5, 5, 5);
        slot.cooldownFill = Filled(pop, "Cooldown", null, new Color(0, 0, 0, 0.65f), Image.FillMethod.Radial360, (int)Image.Origin360.Top, false);
        slot.cooldownFill.rectTransform.Stretch(5, 5, 5, 5);
        slot.cooldownFill.fillAmount = 0f;
        slot.timeText = Label(pop, "Time", "", 30, Color.white, TextAlignmentOptions.Center, true);
        slot.timeText.rectTransform.Stretch();
        slot.timeText.fontStyle = FontStyles.Bold;
        CountBadge(slot, pop, new Vector2(1, 1), new Vector2(-8, -8), 40, 24);
        Finish(root, slot);
    }

    // ================= 2. 오른쪽 세로 줄 (동그란 칸) =================
    static void BuildColumn(RectTransform root)
    {
        const float S = 92, GAP = 12;
        // HUD 위쪽 오른쪽에서 위로 쌓임 (아래 = 첫 칸)
        root.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, HUD_TOP + baseY + 4), new Vector2(S + 70, SLOTS * S + (SLOTS - 1) * GAP));
        HeroCoreStatusSlot slot = Root(root, true, GAP, TextAnchor.LowerRight, new Vector2(S + 70, S));
        var layout = root.GetComponent<VerticalLayoutGroup>();
        layout.reverseArrangement = true; // 첫 칸이 맨 아래
        Transform pop = Node(slot.popTarget, "Circle").Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(S, S));
        slot.popTarget = (RectTransform)pop;

        Image glow = Img(pop, "Active", "BasicFrame_Circle_H70_White_Bg", new Color(1f, 0.85f, 0.25f, 0.9f));
        glow.rectTransform.Stretch(-8, -8, -8, -8);
        slot.activeObject = glow.gameObject;
        glow.gameObject.SetActive(false);
        slot.frame = Img(pop, "Frame", "BasicFrame_Circle_H70_White_Bg", Color.white);
        slot.frame.rectTransform.Stretch();
        slot.hitArea = slot.frame;
        Img(pop, "IconBg", "BasicFrame_Circle_H70_White_Bg", DARK).rectTransform.Stretch(5, 5, 5, 5);
        slot.icon = Img(pop, "Icon", null);
        slot.icon.rectTransform.Stretch(16, 16, 16, 16);
        slot.icon.preserveAspect = true;
        // 발동 중 남은 시간 = 바깥 고리가 시계 방향으로 줄어듦
        slot.activeFill = Filled(pop, "ActiveFill", "BasicFrame_Circle_H70_White_Border", ACTIVE, Image.FillMethod.Radial360, (int)Image.Origin360.Top, false);
        slot.activeFill.rectTransform.Stretch(-4, -4, -4, -4);
        slot.cooldownFill = Filled(pop, "Cooldown", "BasicFrame_Circle_H70_White_Bg", new Color(0, 0, 0, 0.65f), Image.FillMethod.Radial360, (int)Image.Origin360.Top, false);
        slot.cooldownFill.rectTransform.Stretch(5, 5, 5, 5);
        slot.cooldownFill.fillAmount = 0f;
        CountBadge(slot, pop, new Vector2(1, 1), new Vector2(-10, -10), 38, 22);

        // 남은 초 = 칸 왼쪽 (원 안 아이콘을 가리지 않게)
        slot.timeText = Label(slot.transform.Find("Pop"), "Time", "", 32, Color.white, TextAlignmentOptions.Right, true);
        slot.timeText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(64, 50));
        slot.timeText.fontStyle = FontStyles.Bold;
        slot.timeText.textWrappingMode = TextWrappingModes.NoWrap;
        Finish(root, slot);
    }

    // ================= 3. 가운데 작은 칩 + 아래 막대 =================
    static void BuildChips(RectTransform root)
    {
        const float W = 96, H = 112, GAP = 8;
        // 1번과 같은 자리 (스킬 바 위 왼쪽)
        root.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, HUD_TOP + baseY), new Vector2(SLOTS * W + (SLOTS - 1) * GAP, H));
        HeroCoreStatusSlot slot = Root(root, false, GAP, TextAnchor.LowerLeft, new Vector2(W, H));
        Transform pop = slot.popTarget;

        Image plate = Img(pop, "Plate", "Button_01_White_Bg", new Color(0.06f, 0.06f, 0.08f, 0.85f));
        plate.rectTransform.Stretch();
        slot.hitArea = plate;
        Image active = Img(pop, "Active", "Button_01_White_Bg", new Color(1f, 0.85f, 0.25f, 0.35f));
        active.rectTransform.Stretch();
        slot.activeObject = active.gameObject;
        active.gameObject.SetActive(false);
        // 등급 = 위쪽 얇은 띠
        slot.frame = Img(pop, "Frame", null, Color.white);
        slot.frame.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(W - 16, 5));
        slot.icon = Img(pop, "Icon", null);
        slot.icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(62, 62));
        slot.icon.preserveAspect = true;
        // 아래 막대: 배경 + 쿨타임(회색) + 발동(노랑)
        RectTransform track = Img(pop, "BarBg", null, new Color(0, 0, 0, 0.6f)).rectTransform
            .Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(W - 16, 8));
        slot.cooldownFill = Filled(track, "Cooldown", null, new Color(0.75f, 0.75f, 0.8f, 1f), Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left);
        slot.cooldownFill.rectTransform.Stretch();
        slot.cooldownFill.fillAmount = 0f;
        slot.activeFill = Filled(track, "ActiveFill", null, ACTIVE, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left);
        slot.activeFill.rectTransform.Stretch();
        slot.timeText = Label(pop, "Time", "", 22, Color.white, TextAlignmentOptions.Center, true);
        slot.timeText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(W, 26));
        slot.timeText.textWrappingMode = TextWrappingModes.NoWrap;
        CountBadge(slot, pop, new Vector2(1, 1), new Vector2(-12, -18), 34, 20);
        Finish(root, slot);
    }

    // ================= 미리보기: 아래 HUD 자리 + 예시 칸 5개 (발동 중 · 쿨타임 · 횟수 · 통 튐 · 기본) =================
    public static void FillSample(GameObject go, bool multi)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
        }
        // HeroSkillHud 자리 (아래 꽉, 높이 323)
        RectTransform hud = Img(screen, "SampleHud", null, Hex("1B1F27")).rectTransform;
        hud.anchorMin = new Vector2(0, 0);
        hud.anchorMax = new Vector2(1, 0);
        hud.pivot = new Vector2(0.5f, 0);
        hud.sizeDelta = new Vector2(0, 323);
        hud.anchoredPosition = Vector2.zero;
        for (int i = 0; i < 3; i++)
        {
            Image g = Img(hud, $"SampleSkill{i}", "BasicFrame_Rectangle_01~04_Bg", new Color(1, 1, 1, 0.12f));
            g.rectTransform.Place(new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(215 + i * 406, 20), new Vector2(390, 210));
        }
        Image energy = Img(hud, "SampleEnergy", null, new Color(1, 1, 1, 0.08f));
        energy.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 245), new Vector2(1202, 64));
        if (multi)
        {
            // 멀티: 카드 창(BreaktimePanel) = 아래에서 148~588 (자원 줄·카드·경험치·다시 뽑기, 2026-12-16 씬 기준)
            Image brk = Img(hud, "SampleBreaktime", null, Hex("232836"));
            brk.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 148), new Vector2(1242, 440)); // hud 아래 끝 = 화면 아래 기준
            void Ghost(string n, float x, float y, float w, float h)
            {
                Image g = Img(brk.transform, n, "BasicFrame_Rectangle_01~04_Bg", new Color(1, 1, 1, 0.12f));
                g.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));
            }
            Ghost("SampleRes", 0, 230, 480, 84);
            Ghost("SampleCards", 0, 55, 700, 250);
            Ghost("SampleExp", -485, 85, 210, 200);
            Ghost("SampleReroll", 485, 55, 210, 130);
        }
        go.transform.SetAsLastSibling(); // HUD 밖(같은 화면 아래), HUD 위에 그림
        FillSlots(go.GetComponent<HeroCoreStatusBar>());
    }

    // 예시 칸 5개 (쿨타임 · 발동 중 · 횟수 · 통 튐 · 기본) — 브레이크타임 줄 위치 후보 미리보기도 씀
    public static void FillSlots(HeroCoreStatusBar bar)
    {
        if (bar == null || bar.slotTemplate == null)
            return;
        ItemData[] items = ItemDataTable.Instance != null ? ItemDataTable.Instance.items.Where(d => d.icon != null).ToArray() : new ItemData[0];
        string[] keys = { "Pulse", "Preemptive", "ShieldBreaker", "Purgatory", "GiantHunter" };
        for (int i = 0; i < keys.Length; i++)
        {
            HeroCoreStatusSlot s = Object.Instantiate(bar.slotTemplate, bar.slotTemplate.transform.parent);
            s.gameObject.SetActive(true);
            ItemData d = items.FirstOrDefault(x => x.key == keys[i]) ?? (items.Length > 0 ? items[i % items.Length] : null);
            if (s.icon != null && d != null)
                s.icon.sprite = d.icon;
            if (s.frame != null && d != null)
                s.frame.color = HeroCoreStatusSlot.GradeColor(d.grade);
            if (s.activeFill != null) s.activeFill.enabled = false;
            if (s.cooldownFill != null) s.cooldownFill.enabled = false;
            if (s.timeText != null) s.timeText.text = "";
            switch (i)
            {
                case 0: // 쿨타임 (맥박 다음 발동까지)
                    if (s.cooldownFill != null) { s.cooldownFill.enabled = true; s.cooldownFill.fillAmount = 0.55f; }
                    if (s.timeText != null) s.timeText.text = "11";
                    break;
                case 1: // 발동 중 (선제공격 남은 시간)
                    if (s.activeObject != null) s.activeObject.SetActive(true);
                    if (s.activeFill != null) { s.activeFill.enabled = true; s.activeFill.fillAmount = 0.6f; }
                    if (s.timeText != null) s.timeText.text = "8.7";
                    break;
                case 2: // 남은 횟수
                    if (s.countObject != null) s.countObject.SetActive(true);
                    if (s.countText != null) s.countText.text = "2";
                    break;
                case 3: // 발동 순간 (통 튐)
                    if (s.popTarget != null) s.popTarget.localScale = Vector3.one * 1.3f;
                    break;
            }
        }
    }
}
