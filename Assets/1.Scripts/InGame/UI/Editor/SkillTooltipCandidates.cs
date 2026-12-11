using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 스킬 설명 말풍선(InGame 씬 BottomGameCanvas/Panel/SkillTooltip) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   wave 중 슬라임 스킬 칸을 꾹 누르면 뜸 (HeroSkillHud.tooltipRoot / tooltipTitleText / tooltipDescText)
//   Title·Desc는 바로 아래 자식 이름 그대로 → [씬에 적용] 때 HeroSkillHud 연결이 자동으로 새 것으로 옮겨짐
//   Title 글씨는 코드가 "이름  <size=80%><color=용사색>투지 1</color></size>" (잠김이면 금색 "Lv.N에 해방")
//   자리 = 지금과 같음(아래 가운데 기준 y 328, 폭 560), 내용만큼 위로 커짐
//   1_Box    : 지금 모양 정리 — 어두운 판 + Layer Lab 테두리, 제목 / 설명
//   2_Header : 위 어두운 제목 띠 + 아래 설명, 아래 꼬리(스킬 줄 쪽)
//   3_Scroll : 금색 테두리 카드 + 왼쪽 세로 금색 줄, 설명은 연한 글씨
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class SkillTooltipCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/SkillTooltip";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/SkillTooltip";

    static readonly (string file, string label)[] FILES =
    {
        ("SkillTooltip_1_Box", "1. 어두운 판 + 테두리 (지금 모양 정리)"),
        ("SkillTooltip_2_Header", "2. 제목 띠 + 설명 + 아래 꼬리"),
        ("SkillTooltip_3_Scroll", "3. 금색 테두리 + 왼쪽 금색 줄"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 스킬 설명 말풍선 (BottomGameCanvas/SkillTooltip)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    const float WIDTH = 560f;
    const float POS_Y = 328f;
    static readonly Color DESC = Hex("E8E2DA");
    static readonly Color GOLD = Hex("FFD35A");

    [MenuItem("Tools/UI/SkillTooltip/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildBox);
            Save(scene, FILES[1].file, BuildHeader);
            Save(scene, FILES[2].file, BuildScroll);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[SkillTooltip] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<RectTransform> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "SkillTooltip", root =>
        {
            root.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, POS_Y), new Vector2(WIDTH, 140));
            build(root);
        });
    }

    // 세로로 쌓고 내용만큼 커지게
    static void Stack(RectTransform root, RectOffset pad, float spacing)
    {
        var v = root.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = pad;
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    // 레이아웃에 안 끼는 장식
    static T Deco<T>(T c) where T : Component
    {
        c.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return c;
    }

    static TMP_Text Title(RectTransform root, Color color)
        => Label(root, "Title", "스킬 이름", 36, color, TextAlignmentOptions.Left, true);

    static TMP_Text Desc(RectTransform root, Color color, float size = 30)
        => Label(root, "Desc", "설명", size, color, TextAlignmentOptions.TopLeft);

    // ================= 1. 어두운 판 + 테두리 =================
    static void BuildBox(RectTransform root)
    {
        Image bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        bg.raycastTarget = false;
        Stack(root, new RectOffset(28, 28, 22, 26), 10);
        RectTransform border = Part(root, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        Deco(border);
        NoRaycast(border.gameObject);
        Title(root, Color.white);
        Image line = Img(root, "Divider", null, new Color(1, 1, 1, 0.14f));
        line.gameObject.AddComponent<LayoutElement>().preferredHeight = 3;
        Desc(root, DESC);
    }

    // ================= 2. 제목 띠 + 설명 + 꼬리 =================
    // (2026-12-11 사용자: 2번 채택, 미니언 카드 설명 MinionOfferCardInfo도 같은 모양 → OfferCardInfoStyleBuilder가 이 함수를 씀)
    const float HEADER_H = 78f;

    static void BuildHeader(RectTransform root) => HeaderTooltip(root, "Title", "Desc", 36, 30, out _, out _);

    // root = 말풍선 (세로로 쌓고 내용만큼 커짐). 제목 = 띠 안 한 줄(자동 크기), 설명 = 띠 아래
    public static void HeaderTooltip(RectTransform root, string titleName, string descName, float titleSize, float descSize,
        out TMP_Text title, out TMP_Text desc)
    {
        Color body = Hex("23222A");
        Image bg = root.GetComponent<Image>() ?? root.gameObject.AddComponent<Image>();
        bg.enabled = true;
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = body;
        bg.raycastTarget = false;
        float headerH = HEADER_H + (titleSize - 36);
        // 제목은 띠 안(한 줄), 설명은 띠 아래
        Stack(root, new RectOffset(26, 26, 14, 26), 30);

        // 아래 꼬리 (돌린 네모) — 판 뒤
        Image tail = Deco(Img(root, "Tail", null, body));
        tail.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(34, 34));
        tail.rectTransform.localEulerAngles = new Vector3(0, 0, 45);

        // 테두리 (제목 띠보다 먼저 = 뒤에 그림)
        RectTransform border = Deco(Part(root, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch());
        NoRaycast(border.gameObject);

        // 위 제목 띠 (판 위쪽 고정 높이)
        Image header = Deco(Img(root, "HeaderBar", "BasicFrame_Rectangle_01~04_Bg", Hex("0E0D14")));
        RectTransform h = header.rectTransform;
        h.anchorMin = new Vector2(0, 1);
        h.anchorMax = new Vector2(1, 1);
        h.pivot = new Vector2(0.5f, 1);
        h.offsetMin = new Vector2(6, -headerH);
        h.offsetMax = new Vector2(-6, -6);
        Image accent = Img(header.transform, "Accent", null, GOLD);
        accent.rectTransform.anchorMin = new Vector2(0, 0);
        accent.rectTransform.anchorMax = new Vector2(1, 0);
        accent.rectTransform.pivot = new Vector2(0.5f, 0);
        accent.rectTransform.offsetMin = new Vector2(18, 0);
        accent.rectTransform.offsetMax = new Vector2(-18, 3);

        title = Label(root, titleName, "스킬 이름", titleSize, Color.white, TextAlignmentOptions.Left, true);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true;
        title.fontSizeMin = 22;
        title.fontSizeMax = titleSize;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = headerH - 26;
        desc = Label(root, descName, "설명", descSize, DESC, TextAlignmentOptions.TopLeft);
    }

    // ================= 3. 금색 테두리 + 왼쪽 줄 =================
    static void BuildScroll(RectTransform root)
    {
        Image bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sp("BasicFrame_Rectangle_01~04_Bg");
        bg.type = Image.Type.Sliced;
        bg.color = Hex("2A2419");
        bg.raycastTarget = false;
        var o = root.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(GOLD.r, GOLD.g, GOLD.b, 0.85f);
        o.effectDistance = new Vector2(3, -3);
        Stack(root, new RectOffset(44, 26, 22, 26), 8);

        Image bar = Deco(Img(root, "SideBar", "RoundSquareBody", GOLD));
        RectTransform b = bar.rectTransform;
        b.anchorMin = new Vector2(0, 0);
        b.anchorMax = new Vector2(0, 1);
        b.pivot = new Vector2(0, 0.5f);
        b.offsetMin = new Vector2(14, 18);
        b.offsetMax = new Vector2(24, -18);

        Title(root, GOLD);
        Desc(root, Hex("F3E9D2"), 29);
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
            // 아래 스킬 바(HeroSkillHud) 자리
            Image hud = Img(screen, "SampleHeroSkillHud", null, new Color(0, 0, 0, 0.55f));
            hud.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(1242, 323));
            hud.transform.SetSiblingIndex(1);
            TMP_Text t = Label(hud.transform, "Text", "스킬 바 (HeroSkillHud)", 36, new Color(1, 1, 1, 0.5f));
            t.rectTransform.Stretch();
        }
        go.SetActive(true);
        Transform title = go.transform.Find("Title");
        Transform desc = go.transform.Find("Desc");
        if (title != null)
            title.GetComponent<TMP_Text>().text = "화염구  <size=80%><color=#FF9A3C>투지 1</color></size>";
        if (desc != null)
            desc.GetComponent<TMP_Text>().text = "지정한 곳에 화염구를 떨어뜨려 주변 적에게 공격력의 300% 피해를 주고 3초간 불태웁니다.";
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)go.transform);
    }
}
