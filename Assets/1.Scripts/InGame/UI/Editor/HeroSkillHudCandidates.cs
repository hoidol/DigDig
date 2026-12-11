using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;
using HeroSkillSlot = HeroSkillHud.HeroSkillSlot;

// (2026-12-11 사용자) wave 중 슬라임 스킬 바(InGame 씬 BottomGameCanvas/Panel/HeroSkillHud) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   에너지 줄(아이콘·이름·"1/2"·충전 바) + 스킬 칸 3개(아이콘·이름·소모 아이콘·쿨타임 덮개·자물쇠 Lv)
//   지킬 것:
//     - 튜토리얼(HoldSkillInfoTutorialStep)이 이름 경로로 찾음 → HeroSkillHud/SkillRow, SkillRow/Skill0~2 이름 유지
//     - 칸 바탕(bg) = 코드가 용사 색 × 0.55로 칠함(잠김 = 회색), 조준 중엔 bg 크기가 커졌다 작아졌다 → bg = 칸 루트(버튼)
//     - costIconTemplate은 꺼 둠(코드가 필요한 개수만큼 복사), cooldownFill = Filled Radial360
//     - 충전 바 채움의 자식 Fill_Bg·Fill_Light 이름 = 용사 색으로 칠해짐
//     - tooltipRoot·Title·Desc(형제 SkillTooltip)는 후보 안에서 연결 못 함 → [씬에 적용] 때 예전 연결을 그대로 이어 줌(UiPickerWindow)
//   1_Cards : 지금 배치 정리 — 위 에너지 알약 줄 + 아래 카드 3칸(아이콘·이름·소모 아이콘)
//   2_Round : 왼쪽 에너지 판(큰 아이콘·"1/2"·충전 바) + 오른쪽 둥근 스킬 버튼 3개(이름은 아래)
//   3_Slim  : 높이 낮춤(240, 판이 더 보임) — 얇은 에너지 줄 + 가로로 긴 칸 3개(왼쪽 아이콘 / 오른쪽 이름·소모)
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class HeroSkillHudCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/HeroSkillHud";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/HeroSkillHud";

    static readonly (string file, string label)[] FILES =
    {
        ("HeroSkillHud_1_Cards", "1. 에너지 알약 줄 + 카드 3칸 (지금 배치 정리)"),
        ("HeroSkillHud_2_Round", "2. 왼쪽 에너지 판 + 둥근 스킬 버튼 3개"),
        ("HeroSkillHud_3_Slim", "3. 낮은 바 (얇은 에너지 줄 + 가로로 긴 칸)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "wave 중 슬라임 스킬 바 (BottomGameCanvas/HeroSkillHud)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color PANEL = new(0.11f, 0.11f, 0.13f, 0.94f);
    static readonly Color SLOT = Hex("666666");
    static readonly Color TEXT = Color.white;
    static readonly Color SUB = Hex("C9C3BA");

    [MenuItem("Tools/UI/HeroSkillHud/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, 323, BuildCards);
            Save(scene, FILES[1].file, 300, BuildRound);
            Save(scene, FILES[2].file, 240, BuildSlim);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroSkillHud] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, float height, System.Action<RectTransform, HeroSkillHud> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "HeroSkillHud", root =>
        {
            root.anchorMin = new Vector2(0, 0);
            root.anchorMax = new Vector2(1, 0);
            root.pivot = new Vector2(0.5f, 0);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0, height);
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = PANEL;
            bg.raycastTarget = true; // 바 위 터치가 뒤 칸 선택으로 안 넘어가게 (지금과 같음)
            // 위 가장자리 줄
            Image edge = Img(root, "TopEdge", null, new Color(1, 1, 1, 0.12f));
            edge.rectTransform.anchorMin = new Vector2(0, 1);
            edge.rectTransform.anchorMax = new Vector2(1, 1);
            edge.rectTransform.pivot = new Vector2(0.5f, 1);
            edge.rectTransform.offsetMin = new Vector2(0, -3);
            edge.rectTransform.offsetMax = Vector2.zero;

            var hud = root.gameObject.AddComponent<HeroSkillHud>();
            hud.slots = new HeroSkillSlot[3];
            build(root, hud);
            foreach (HeroSkillSlot s in hud.slots)
            {
                if (s.costIconTemplate != null) s.costIconTemplate.gameObject.SetActive(false);
                if (s.cooldownObject != null) s.cooldownObject.SetActive(false);
                if (s.lockObject != null) s.lockObject.SetActive(false);
            }
            root.gameObject.SetActive(false); // 지금처럼 꺼 둔 채 (용사를 고르면 코드가 켬)
        });
    }

    // ---------- 공용 부품 ----------
    static RectTransform Row(RectTransform root, float spacing, RectOffset pad)
    {
        RectTransform row = Node(root, "SkillRow");
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.padding = pad;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        return row;
    }

    // 칸 루트 = bg + Button + CanvasGroup
    static HeroSkillSlot SlotRoot(RectTransform row, int idx, string sprite)
    {
        var s = new HeroSkillSlot();
        s.bg = Img(row, $"Skill{idx}", sprite, SLOT, true);
        s.button = s.bg.gameObject.AddComponent<Button>();
        s.button.targetGraphic = s.bg;
        s.group = s.bg.gameObject.AddComponent<CanvasGroup>();
        return s;
    }

    static Image SkillIcon(HeroSkillSlot s, Transform parent, Vector2 anchor, Vector2 pos, float size)
    {
        s.icon = Img(parent, "Icon", null);
        s.icon.preserveAspect = true;
        s.icon.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        return s.icon;
    }

    static TMP_Text SkillName(HeroSkillSlot s, Transform parent, float size, TextAlignmentOptions align)
    {
        s.nameText = Label(parent, "Name", "스킬 이름", size, TEXT, align, true);
        s.nameText.enableAutoSizing = true;
        s.nameText.fontSizeMin = 18;
        s.nameText.fontSizeMax = size;
        s.nameText.textWrappingMode = TextWrappingModes.NoWrap;
        return s.nameText;
    }

    // 소모 아이콘 줄 (템플릿 1개, 꺼 둠)
    static RectTransform Cost(HeroSkillSlot s, Transform parent, float icon, TextAnchor align)
    {
        RectTransform c = Node(parent, "Cost");
        var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4;
        h.childAlignment = align;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        s.costContainer = c;
        s.costIconTemplate = Img(c, "CostIcon", "BasicFrame_Circle_H70_White_Bg");
        s.costIconTemplate.type = Image.Type.Simple;
        s.costIconTemplate.preserveAspect = true;
        s.costIconTemplate.rectTransform.sizeDelta = new Vector2(icon, icon);
        return c;
    }

    // 쿨타임 덮개 (칸 전체를 덮고 시계 방향으로 줄어듦) + 남은 초
    static void Cooldown(HeroSkillSlot s, string sprite, float textSize)
    {
        RectTransform cd = Node(s.bg.transform, "Cooldown").Stretch();
        s.cooldownObject = cd.gameObject;
        Image fill = Img(cd, "CooldownFill", sprite, new Color(0, 0, 0, 0.72f));
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top;
        fill.fillClockwise = false;
        fill.fillAmount = 1f;
        fill.rectTransform.Stretch();
        s.cooldownFill = fill;
        s.cooldownText = Label(cd, "CooldownText", "5", textSize, TEXT, TextAlignmentOptions.Center, true);
        s.cooldownText.rectTransform.Stretch();
    }

    // 잠김 = 자물쇠 + "Lv.N"
    static void Lock(HeroSkillSlot s, Vector2 iconPos, float iconSize, Vector2 lvPos, float lvSize)
    {
        RectTransform l = Node(s.bg.transform, "Lock").Stretch();
        s.lockObject = l.gameObject;
        Image icon = Img(l, "LockIcon", "UI_Common_Lock_01_Silver");
        icon.preserveAspect = true;
        icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), iconPos, new Vector2(iconSize, iconSize));
        s.lockLevelText = Label(l, "LockLevel", "Lv.5", lvSize, Hex("FFD35A"), TextAlignmentOptions.Center, true);
        s.lockLevelText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), lvPos, new Vector2(240, lvSize + 14));
    }

    // 충전 바 (Slider_01 모양, 채움 자식 Fill_Bg·Fill_Light = 용사 색)
    static Slider ChargeSlider(Transform parent)
    {
        RectTransform sl = Node(parent, "ChargeSlider");
        Image bg = Img(sl, "Bg", "Slider_01_White_Bg", Hex("1E1D1E"));
        bg.rectTransform.Stretch();
        RectTransform area = Node(sl, "Fill Area").Stretch(4, 4, 4, 4);
        Image fill = Img(area, "Fill", "Slider_01_White_Fill", Hex("E38D29"));
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0.6f, 1);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        Image light = Img(fill.transform, "Fill_Light", "Slider_01_White_Fill", Color.white);
        light.rectTransform.anchorMin = new Vector2(0, 0.62f);
        light.rectTransform.anchorMax = new Vector2(1, 0.84f);
        light.rectTransform.offsetMin = new Vector2(6, 0);
        light.rectTransform.offsetMax = new Vector2(-6, 0);
        var slider = sl.gameObject.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.fillRect = fill.rectTransform;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 0.6f;
        return slider;
    }

    static void EnergyTexts(HeroSkillHud hud, Transform parent, float nameSize, float countSize)
    {
        hud.energyNameText = Label(parent, "Name", "투지", nameSize, Hex("FF9A3C"), TextAlignmentOptions.Left, true);
        hud.energyNameText.textWrappingMode = TextWrappingModes.NoWrap;
        hud.energyCountText = Label(parent, "Count", "1/2", countSize, TEXT, TextAlignmentOptions.Center, true);
        hud.energyCountText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // ================= 1. 알약 줄 + 카드 3칸 =================
    static void BuildCards(RectTransform root, HeroSkillHud hud)
    {
        // 위 에너지 알약 줄
        RectTransform energy = Node(root, "EnergyRow");
        energy.anchorMin = new Vector2(0, 1);
        energy.anchorMax = new Vector2(1, 1);
        energy.pivot = new Vector2(0.5f, 1);
        energy.offsetMin = new Vector2(30, -82);
        energy.offsetMax = new Vector2(-30, -16);
        Image pill = Img(energy, "Bg", "BasicFrame_Circle_H70_White_Bg", new Color(0, 0, 0, 0.55f));
        pill.rectTransform.Stretch();
        hud.energyIcon = Img(energy, "Icon", null);
        hud.energyIcon.preserveAspect = true;
        hud.energyIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(52, 52));
        EnergyTexts(hud, energy, 30, 34);
        hud.energyNameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(76, 0), new Vector2(150, 50));
        hud.energyCountText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(222, 0), new Vector2(90, 50));
        hud.energySlider = ChargeSlider(energy);
        RectTransform sl = (RectTransform)hud.energySlider.transform;
        sl.anchorMin = new Vector2(0, 0.5f);
        sl.anchorMax = new Vector2(1, 0.5f);
        sl.pivot = new Vector2(0.5f, 0.5f);
        sl.offsetMin = new Vector2(324, -20);
        sl.offsetMax = new Vector2(-18, 20);

        // 아래 카드 3칸
        RectTransform row = Row(root, 18, new RectOffset(30, 30, 0, 0));
        row.anchorMin = new Vector2(0, 0);
        row.anchorMax = new Vector2(1, 0);
        row.pivot = new Vector2(0.5f, 0);
        row.offsetMin = new Vector2(0, 18);
        row.offsetMax = new Vector2(0, 18 + 206);
        for (int i = 0; i < 3; i++)
        {
            HeroSkillSlot s = SlotRoot(row, i, "Button_01_White_Bg");
            Transform b = s.bg.transform;
            Image shade = Img(b, "Shade", "Button_01_White_Bg", new Color(0, 0, 0, 0.22f));
            shade.rectTransform.Stretch(8, 8, 8, 70); // 아이콘 뒤 어두운 창
            SkillIcon(s, b, new Vector2(0.5f, 1), new Vector2(0, -74), 104);
            TMP_Text name = SkillName(s, b, 32, TextAlignmentOptions.Center);
            name.rectTransform.anchorMin = new Vector2(0, 0);
            name.rectTransform.anchorMax = new Vector2(1, 0);
            name.rectTransform.pivot = new Vector2(0.5f, 0);
            name.rectTransform.offsetMin = new Vector2(12, 14);
            name.rectTransform.offsetMax = new Vector2(-12, 60);
            RectTransform cost = Cost(s, b, 30, TextAnchor.UpperRight);
            cost.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -12), new Vector2(120, 30));
            Cooldown(s, "Button_01_White_Bg", 64);
            Lock(s, new Vector2(0, 18), 78, new Vector2(0, -52), 34);
            hud.slots[i] = s;
        }
    }

    // ================= 2. 에너지 판 + 둥근 버튼 =================
    static void BuildRound(RectTransform root, HeroSkillHud hud)
    {
        // 왼쪽 에너지 판
        RectTransform energy = Node(root, "EnergyRow");
        energy.anchorMin = new Vector2(0, 0);
        energy.anchorMax = new Vector2(0, 1);
        energy.pivot = new Vector2(0, 0.5f);
        energy.offsetMin = new Vector2(24, 22);
        energy.offsetMax = new Vector2(24 + 300, -22);
        Image box = Img(energy, "Bg", "BasicFrame_Rectangle_01~04_Bg", new Color(0, 0, 0, 0.45f));
        box.rectTransform.Stretch();
        hud.energyIcon = Img(energy, "Icon", null);
        hud.energyIcon.preserveAspect = true;
        hud.energyIcon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -24), new Vector2(104, 104));
        EnergyTexts(hud, energy, 30, 64);
        hud.energyNameText.alignment = TextAlignmentOptions.Center;
        hud.energyNameText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -26), new Vector2(150, 40));
        hud.energyCountText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -66), new Vector2(150, 70));
        hud.energySlider = ChargeSlider(energy);
        RectTransform sl = (RectTransform)hud.energySlider.transform;
        sl.anchorMin = new Vector2(0, 0);
        sl.anchorMax = new Vector2(1, 0);
        sl.pivot = new Vector2(0.5f, 0);
        sl.offsetMin = new Vector2(20, 22);
        sl.offsetMax = new Vector2(-20, 22 + 40);

        // 오른쪽 둥근 버튼 3개 (이름은 원 아래)
        RectTransform row = Node(root, "SkillRow");
        row.anchorMin = new Vector2(0, 0);
        row.anchorMax = new Vector2(1, 1);
        row.offsetMin = new Vector2(24 + 300 + 20, 0);
        row.offsetMax = new Vector2(-20, 0);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.UpperCenter;
        h.padding = new RectOffset(0, 0, 24, 0);
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = false;
        const float D = 186f;
        for (int i = 0; i < 3; i++)
        {
            HeroSkillSlot s = SlotRoot(row, i, "BasicFrame_Circle_H70_White_Bg");
            s.bg.type = Image.Type.Simple;
            s.bg.rectTransform.sizeDelta = new Vector2(D, D);
            Transform b = s.bg.transform;
            Image ring = Img(b, "Ring", "BasicFrame_Circle_H70_White_Border", new Color(1, 1, 1, 0.55f));
            ring.type = Image.Type.Simple;
            ring.rectTransform.Stretch(-4, -4, -4, -4);
            Image inner = Img(b, "Inner", "BasicFrame_Circle_H70_White_Bg", new Color(0, 0, 0, 0.25f));
            inner.type = Image.Type.Simple;
            inner.rectTransform.Stretch(16, 16, 16, 16);
            SkillIcon(s, b, new Vector2(0.5f, 0.5f), Vector2.zero, 112);
            TMP_Text name = SkillName(s, b, 30, TextAlignmentOptions.Center);
            name.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(270, 44));
            RectTransform cost = Cost(s, b, 30, TextAnchor.MiddleCenter);
            cost.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(120, 30));
            Cooldown(s, "BasicFrame_Circle_H70_White_Bg", 60);
            s.cooldownFill.type = Image.Type.Filled;
            Lock(s, new Vector2(0, 14), 74, new Vector2(0, -50), 30);
            cost.SetAsLastSibling(); // 소모 아이콘은 덮개 위
            hud.slots[i] = s;
        }
    }

    // ================= 3. 낮은 바 =================
    static void BuildSlim(RectTransform root, HeroSkillHud hud)
    {
        // 얇은 에너지 줄
        RectTransform energy = Node(root, "EnergyRow");
        energy.anchorMin = new Vector2(0, 1);
        energy.anchorMax = new Vector2(1, 1);
        energy.pivot = new Vector2(0.5f, 1);
        energy.offsetMin = new Vector2(30, -60);
        energy.offsetMax = new Vector2(-30, -12);
        hud.energyIcon = Img(energy, "Icon", null);
        hud.energyIcon.preserveAspect = true;
        hud.energyIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(44, 44));
        EnergyTexts(hud, energy, 26, 30);
        hud.energyNameText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(52, 0), new Vector2(120, 44));
        hud.energySlider = ChargeSlider(energy);
        RectTransform sl = (RectTransform)hud.energySlider.transform;
        sl.anchorMin = new Vector2(0, 0.5f);
        sl.anchorMax = new Vector2(1, 0.5f);
        sl.pivot = new Vector2(0.5f, 0.5f);
        sl.offsetMin = new Vector2(180, -14);
        sl.offsetMax = new Vector2(-96, 14);
        hud.energyCountText.alignment = TextAlignmentOptions.Right;
        hud.energyCountText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(88, 44));

        // 가로로 긴 칸 3개
        RectTransform row = Row(root, 14, new RectOffset(30, 30, 0, 0));
        row.anchorMin = new Vector2(0, 0);
        row.anchorMax = new Vector2(1, 0);
        row.pivot = new Vector2(0.5f, 0);
        row.offsetMin = new Vector2(0, 16);
        row.offsetMax = new Vector2(0, 16 + 152);
        for (int i = 0; i < 3; i++)
        {
            HeroSkillSlot s = SlotRoot(row, i, "Button_01_White_Bg");
            Transform b = s.bg.transform;
            Image well = Img(b, "IconBg", "Button_01_White_Bg", new Color(0, 0, 0, 0.28f));
            well.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(128, 128));
            SkillIcon(s, b, new Vector2(0, 0.5f), new Vector2(74, 0), 108);
            TMP_Text name = SkillName(s, b, 30, TextAlignmentOptions.Left);
            name.rectTransform.anchorMin = new Vector2(0, 0.5f);
            name.rectTransform.anchorMax = new Vector2(1, 1);
            name.rectTransform.offsetMin = new Vector2(148, 0);
            name.rectTransform.offsetMax = new Vector2(-10, -14);
            name.textWrappingMode = TextWrappingModes.Normal;
            name.alignment = TextAlignmentOptions.BottomLeft;
            RectTransform cost = Cost(s, b, 30, TextAnchor.MiddleLeft);
            cost.anchorMin = new Vector2(0, 0);
            cost.anchorMax = new Vector2(1, 0.5f);
            cost.offsetMin = new Vector2(148, 20);
            cost.offsetMax = new Vector2(-10, -8);
            Cooldown(s, "Button_01_White_Bg", 56);
            s.cooldownText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(74, 0), new Vector2(128, 128)); // 남은 초 = 아이콘 위 (이름 안 가림)
            Lock(s, new Vector2(-40, 0), 70, new Vector2(46, 0), 34);
            s.lockLevelText.rectTransform.sizeDelta = new Vector2(120, 48);
            hud.slots[i] = s;
        }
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
        }
        go.SetActive(true);
        var hud = go.GetComponent<HeroSkillHud>();
        if (hud == null)
            return;
        HeroSlimeAbility hero = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/3.Prefabs/SlimeAbility/Hero" })
            .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Select(g => g != null ? g.GetComponent<HeroSlimeAbility>() : null)
            .Where(h => h != null)
            .OrderBy(h => h.name.Contains("FireMage") ? 0 : 1).FirstOrDefault();
        Color col = hero != null ? hero.energyColor : Hex("FF9A3C");
        col.a = 1f;
        Sprite energy = hero != null ? hero.energyIcon : null;

        if (hud.energyIcon != null)
        {
            hud.energyIcon.sprite = energy != null ? energy : Sp("BasicFrame_Circle_H70_White_Bg");
            hud.energyIcon.color = energy != null ? Color.white : col;
        }
        if (hud.energyNameText != null) { hud.energyNameText.text = "투지"; hud.energyNameText.color = col; }
        if (hud.energyCountText != null) hud.energyCountText.text = "1/2";
        if (hud.energySlider != null)
        {
            hud.energySlider.value = 0.6f;
            if (hud.energySlider.fillRect != null && hud.energySlider.fillRect.TryGetComponent(out Image f))
            {
                f.color = col;
                foreach (Transform c in hud.energySlider.fillRect)
                    if (c.TryGetComponent(out Image shine))
                        shine.color = c.name == "Fill_Bg" ? col : Color.Lerp(col, Color.white, 0.2f);
            }
        }

        string[] names = { "화염구", "불기둥", "용사의 함성" };
        int[] costs = { 1, 1, 2 };
        for (int i = 0; i < hud.slots.Length; i++)
        {
            HeroSkillSlot s = hud.slots[i];
            if (s == null)
                continue;
            bool locked = i == 2;
            Sprite icon = null;
            if (hero != null && !locked)
            {
                try { icon = hero.GetSkillIcon(i); } catch { }
            }
            if (s.icon != null)
            {
                s.icon.sprite = icon;
                s.icon.enabled = icon != null;
            }
            if (s.nameText != null)
            {
                s.nameText.text = names[i];
                s.nameText.gameObject.SetActive(!locked);
            }
            Color bg = col * new Color(0.55f, 0.55f, 0.55f, 1f);
            bg.a = 1f;
            if (s.bg != null) s.bg.color = locked ? new Color(0.25f, 0.25f, 0.25f, 1f) : bg;
            if (s.lockObject != null) s.lockObject.SetActive(locked);
            if (s.costContainer != null && s.costIconTemplate != null)
            {
                s.costContainer.gameObject.SetActive(!locked);
                for (int k = 0; k < costs[i] && !locked; k++)
                {
                    Image copy = Object.Instantiate(s.costIconTemplate, s.costContainer);
                    copy.gameObject.SetActive(true);
                    if (energy != null) copy.sprite = energy;
                    Color c = energy != null ? Color.white : col;
                    c.a = k < 1 ? 1f : 0.3f;
                    copy.color = c;
                }
            }
            if (s.cooldownObject != null)
            {
                s.cooldownObject.SetActive(i == 1);
                if (s.cooldownFill != null) s.cooldownFill.fillAmount = 0.45f;
                if (s.cooldownText != null) s.cooldownText.text = "4";
            }
        }
    }
}
