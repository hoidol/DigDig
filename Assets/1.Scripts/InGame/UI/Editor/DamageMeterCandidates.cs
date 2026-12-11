using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 피해량 측정 버튼 + 목록(DamageMeterSystem) 모양 후보 3종 — UI Picker parts 교체 (InGame 씬 GameCanvas/Panel)
//   들어가는 것(지금 씬과 같은 이름·연결):
//     DamageMeterSystemButton    (DamageMeterSystemButton + Button, container = 아래 목록) — 오른쪽 위 (-61,-75)
//     DamageMeterSystemContainer (DamageMeterSystemContainer, 줄 DamageMeterSystemPanel 6개 = 장착 5 + 슬라임 1)
//       줄은 Rows 안에 둠 (코드가 피해 순서대로 SetSiblingIndex → 제목과 섞이지 않게)
//   목록 자리 = 버튼 줄(x -116 ~ 0) 왼쪽에 열림 → 열려도 피해 집계·미션 버튼이 가려지지 않음 (지금 씬은 미션 버튼을 덮음)
//   InGameMissionButton.damageButton(밖 → 이 버튼)은 적용 때 자동으로 새 버튼으로 옮겨짐
//   1_List    : 지금 모양 정리 (버튼 = 어두운 네모 + 공격 아이콘) — 둥근 그림 + 주황 바 안 피해량 + 오른쪽 %
//   2_Rank    : 제목 "피해량" + 이름·슬라임 스킬 % + 얇은 바, 오른쪽 피해량/% 두 줄 (넓게)
//   3_Compact : 좁은 목록 — 그림 + 큰 % + 작은 피해량, 아래 얇은 바
//   4_Chosen  : (2026-12-11 사용자 선택) 버튼 = 1번 네모 + 지금 씬 아이콘(UI_Social_Ranking_01_Yellow), 목록 = 3번 좁은 목록
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class DamageMeterCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/DamageMeter";
    public const string PARENT_PATH = "GameCanvas/Panel";
    const int ROWS = 6;

    static readonly (string file, string label)[] FILES =
    {
        ("DamageMeter_1_List", "1. 지금 모양 정리 (바 안 피해량)"),
        ("DamageMeter_2_Rank", "2. 제목 + 이름 + 피해량/% 두 줄"),
        ("DamageMeter_3_Compact", "3. 좁게 (큰 % + 얇은 바)"),
        ("DamageMeter_4_Chosen", "4. 선택: 1번 네모 버튼(지금 아이콘) + 3번 목록"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 피해량 측정 버튼·목록 (DamageMeterSystem)",
        scenePath = PARENT_PATH,
        parts = new[] { "DamageMeterSystemButton", "DamageMeterSystemContainer" },
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.92f);
    static readonly Color DARK = Hex("252425");
    static readonly Color BAR_BG = Hex("373333");
    static readonly Color ORANGE = Hex("E38D29");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color SUB = Hex("B8B0A8");

    enum Style { List, Rank, Compact }

    [MenuItem("Tools/UI/DamageMeter/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, Style.List, 440);
            Save(scene, FILES[1].file, Style.Rank, 520);
            Save(scene, FILES[2].file, Style.Compact, 330);
            Save(scene, FILES[3].file, Style.Compact, 330, Style.List, CURRENT_ICON);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[DamageMeter] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    const string CURRENT_ICON = "UI_Social_Ranking_01_Yellow"; // 지금 InGame 씬 DamageMeterSystemButton 그림

    // buttonStyle 비우면 목록과 같은 모양, icon 비우면 모양별 기본 아이콘
    static void Save(Scene scene, string file, Style style, float width, Style? buttonStyle = null, string icon = null)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "DamageMeter", root =>
        {
            root.Stretch();
            DamageMeterSystemButton button = MeterButton(root, buttonStyle ?? style, icon);
            DamageMeterSystemContainer container = Container(root, style, width);
            button.container = container;
            container.gameObject.SetActive(false); // DamageMeterSystemButton.Awake와 같게
        });
    }

    // ================= 버튼 =================
    static DamageMeterSystemButton MeterButton(RectTransform root, Style style, string iconName = null)
    {
        RectTransform b = Node(root, "DamageMeterSystemButton").Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-61, -75), new Vector2(110, 110));
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = Hit(b.gameObject);
        switch (style)
        {
            case Style.List:
            {
                Image bg = Img(b, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
                bg.rectTransform.Stretch(4, 4, 4, 4);
                RectTransform border = Part(b, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch(4, 4, 4, 4);
                Clean(border);
                Image icon = Img(b, "Icon", iconName ?? "Stat_AttackSpeed_01");
                icon.preserveAspect = true;
                icon.rectTransform.Stretch(22, 22, 22, 22);
                break;
            }
            case Style.Rank:
            {
                Image bg = Img(b, "Bg", "BasicFrame_Rectangle_01~04_Bg", PANEL);
                bg.rectTransform.Stretch();
                Image icon = Img(b, "Icon", "UI_Play_Battle_01");
                icon.preserveAspect = true;
                icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -42), new Vector2(60, 60));
                TMP_Text t = Label(b, "Text", "피해량", 24, Color.white, TextAlignmentOptions.Center, false);
                t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(104, 34));
                t.enableAutoSizing = true;
                t.fontSizeMin = 16;
                t.fontSizeMax = 24;
                t.Key("DamageMeter_Title");
                break;
            }
            default:
            {
                Image bg = Img(b, "Bg", "Button_Circle_01_White_Bg", Hex("3A3532"));
                bg.rectTransform.Stretch(6, 6, 6, 6);
                Image ring = Img(b, "Ring", "Button_Circle_01_White_Bg", ORANGE);
                ring.rectTransform.Stretch(2, 2, 2, 2);
                ring.transform.SetAsFirstSibling();
                Image icon = Img(b, "Icon", "Gear_Weapons_Sword_01");
                icon.preserveAspect = true;
                icon.rectTransform.Stretch(26, 26, 26, 26);
                break;
            }
        }
        return b.gameObject.AddComponent<DamageMeterSystemButton>();
    }

    // ================= 목록 =================
    static DamageMeterSystemContainer Container(RectTransform root, Style style, float width)
    {
        RectTransform c = Node(root, "DamageMeterSystemContainer").Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-126, -20), new Vector2(width, 400));
        Image bg = c.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = PANEL;
        bg.raycastTarget = true; // 목록을 눌러도 뒤 게임 판이 반응하지 않게
        RectTransform border = Part(c, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        NoRaycast(border.gameObject);

        var l = c.gameObject.AddComponent<VerticalLayoutGroup>();
        l.padding = style == Style.Compact ? new RectOffset(12, 12, 12, 12) : new RectOffset(16, 16, 16, 16);
        l.spacing = 8;
        l.childAlignment = TextAnchor.UpperCenter;
        l.childControlWidth = l.childControlHeight = true;
        l.childForceExpandWidth = true;
        l.childForceExpandHeight = false;
        c.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (style == Style.Rank)
        {
            TMP_Text title = Label(c, "Title", "피해량", 36, Color.white, TextAlignmentOptions.Left, true);
            title.Key("DamageMeter_Title");
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
        }

        RectTransform rows = Node(c, "Rows");
        var rl = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rl.spacing = style == Style.Rank ? 10 : 8;
        rl.childControlWidth = rl.childControlHeight = true;
        rl.childForceExpandWidth = true;
        rl.childForceExpandHeight = false;

        var panels = new DamageMeterSystemPanel[ROWS];
        for (int i = 0; i < ROWS; i++)
            panels[i] = Row(rows, $"DamageMeterSystemPanel{i + 1}", style);
        var container = c.gameObject.AddComponent<DamageMeterSystemContainer>();
        container.damageMeterSystemPanels = panels;
        return container;
    }

    static DamageMeterSystemPanel Row(Transform parent, string name, Style style)
    {
        float h = style switch { Style.Rank => 92, Style.Compact => 70, _ => 76 };
        RectTransform row = Node(parent, name);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = h;
        var p = row.gameObject.AddComponent<DamageMeterSystemPanel>();

        switch (style)
        {
            case Style.List:
            {
                Image frame = Img(row, "ThumBg", "Button_Circle_01_White_Bg", DARK);
                frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38, 0), new Vector2(72, 72));
                p.thumImage = Thum(row, new Vector2(38, 0), 58);
                p.slider = Bar(row, 30);
                StretchX((RectTransform)p.slider.transform, 84, 92, 48);
                p.damageText = Text(p.slider.transform, "DamageText", 30, Color.white, TextAlignmentOptions.Left);
                p.damageText.rectTransform.Stretch(14, 0, 8, 0);
                p.percentText = Text(row, "PercentText", 30, GOLD, TextAlignmentOptions.Right);
                p.percentText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(84, 60));
                break;
            }
            case Style.Rank:
            {
                Image frame = Img(row, "ThumBg", "ItemFrame_01_White_Bg", Hex("625E5A"));
                frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44, 0), new Vector2(86, 86));
                p.thumImage = Thum(row, new Vector2(44, 0), 70);
                p.nameText = Text(row, "NameText", 28, Color.white, TextAlignmentOptions.Left);
                StretchX(p.nameText.rectTransform, 102, 150, 40, 1, -6);
                p.detailText = Text(row, "DetailText", 22, GOLD, TextAlignmentOptions.Right);
                StretchX(p.detailText.rectTransform, 102, 150, 40, 1, -6);
                p.slider = Bar(row, 18);
                StretchX((RectTransform)p.slider.transform, 102, 150, 18, 0, 14);
                p.damageText = Text(row, "DamageText", 30, Color.white, TextAlignmentOptions.Right);
                p.damageText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4, -6), new Vector2(136, 42));
                p.percentText = Text(row, "PercentText", 24, SUB, TextAlignmentOptions.Right);
                p.percentText.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-4, 6), new Vector2(136, 36));
                break;
            }
            default:
            {
                p.thumImage = Thum(row, new Vector2(32, 4), 56);
                p.percentText = Text(row, "PercentText", 36, Color.white, TextAlignmentOptions.Left);
                p.percentText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(72, 4), new Vector2(110, 50));
                p.damageText = Text(row, "DamageText", 26, SUB, TextAlignmentOptions.Right);
                p.damageText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-4, 4), new Vector2(130, 44));
                p.slider = Bar(row, 8);
                StretchX((RectTransform)p.slider.transform, 72, 4, 8, 0, 2);
                break;
            }
        }
        return p;
    }

    // ================= 공용 =================
    // 가로로 늘어나는 칸 (왼쪽 left, 오른쪽 right 여백). anchorY 0 = 아래 기준(y 위로), 1 = 위 기준(y 아래로), 0.5 = 가운데
    static void StretchX(RectTransform rt, float left, float right, float height, float anchorY = 0.5f, float y = 0)
    {
        rt.anchorMin = new Vector2(0, anchorY);
        rt.anchorMax = new Vector2(1, anchorY);
        rt.pivot = new Vector2(0.5f, anchorY);
        rt.sizeDelta = new Vector2(-(left + right), height);
        rt.anchoredPosition = new Vector2((left - right) / 2, y);
    }

    // 썸네일: 고정 크기 칸 (ThumSizeFitter가 처음 크기를 칸으로 기억)
    static Image Thum(Transform row, Vector2 pos, float size)
    {
        Image img = Img(row, "Thum", null);
        img.preserveAspect = true;
        img.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        return img;
    }

    static TMP_Text Text(Transform parent, string name, float size, Color color, TextAlignmentOptions align)
    {
        TMP_Text t = Label(parent, name, "0", size, color, align, true);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // 조작 안 되는 바 (1위 대비): 어두운 바탕 + 주황 채움
    static Slider Bar(Transform parent, float height)
    {
        RectTransform s = Node(parent, "Slider");
        s.sizeDelta = new Vector2(100, height);
        Image bg = Img(s, "Bg", "Slider_02_White_Bg", BAR_BG);
        bg.rectTransform.Stretch();
        RectTransform area = Node(s, "Fill Area").Stretch(height > 20 ? 4 : 0, height > 20 ? 4 : 0, height > 20 ? 4 : 0, height > 20 ? 4 : 0);
        Image fill = Img(area, "Fill", "Slider_02_White_Bg", ORANGE);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0.5f, 1);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        Slider slider = s.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 0.5f;
        return slider;
    }

    static void Clean(RectTransform art)
    {
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
        NoRaycast(art.gameObject);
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

    // ================= 미리보기 예시 (목록 열림: 미니언 5 + 슬라임) =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            // 미션 버튼 자리
            Image slot = Img(screen, "SampleMissionButton", "BasicFrame_Rectangle_01~04_Bg", new Color(1, 1, 1, 0.18f));
            slot.rectTransform.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-61, -201), new Vector2(110, 100));
        }
        foreach (TranslateText tt in go.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key))
                tt.text.text = T(tt.key, tt.text.text);

        var container = go.GetComponentInChildren<DamageMeterSystemContainer>(true);
        if (container == null)
            return;
        container.gameObject.SetActive(true);
        var minions = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && GameSetting.IsUsedMinion(m.key))
            .OrderBy(m => GameSetting.GetMinionOrder(m.key)).Take(5).ToList();
        double[] damages = { 48210, 31877, 20540, 12960, 6420, 3105 };
        var entries = minions.Select((m, i) => new DamageMeterSystem.Entry { name = T($"Minion.{m.key}", m.key), thum = m.thum, damage = damages[i] }).ToList();
        Sprite slime = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Icons/Slime.png");
        entries.Insert(2, new DamageMeterSystem.Entry
        {
            name = T("DamageMeter_Slime", "슬라임"),
            thum = slime,
            damage = 26300,
            detail = string.Format(T("DamageMeter_SlimeSkill", "스킬 {0}%"), 42),
            isSlime = true,
        });
        entries = entries.OrderByDescending(e => e.damage).ToList();
        double total = entries.Sum(e => e.damage);
        for (int i = 0; i < container.damageMeterSystemPanels.Length; i++)
        {
            DamageMeterSystemPanel p = container.damageMeterSystemPanels[i];
            bool show = i < entries.Count;
            p.gameObject.SetActive(show);
            if (!show)
                continue;
            p.SetData(entries[i], entries[0].damage, total);
        }
    }
}
