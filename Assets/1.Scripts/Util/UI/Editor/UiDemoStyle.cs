using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-24 사용자) 로비 UI = Layer Lab 데모(Prefabs~DemoScenes) 스타일로: 차콜 바탕 #242424 · 제목(아이콘 + 큰 글씨 + 아래 장식 줄 Title_LineDeco_02_s)
//   · 진한 띠 구역 #1B1B1B · 밝은 회색 글씨 #D6D4D3 · 카드 = CardFrame_02 (장착 = 오른쪽 위 체크) · 이름/진행 바 = Slider_02 바탕
//   데모 프리팹 = Layer Lab Theme_Dark/Prefabs/Prefabs~DemoScenes(화면)·Prefabs~DemoLayout(목록 칸 등) — 이름이 ~로 끝나지 않아 Unity가 가져옴, 그대로 부품으로 씀
//   후보 빌더(MinionManageCanvasCandidates·HeroManagementCanvasCandidates·LobbyFrameCandidates)가 공용으로 씀
public static class UiDemoStyle
{
    public const string DEMO = "Assets/Layer Lab/GUI Pro-MinimalGame/Theme_Dark/Prefabs/Prefabs~Demo";
    public static readonly Color BG = Hex("242424");
    public static readonly Color BAND = Hex("1B1B1B");
    public static readonly Color TEXT = Hex("D6D4D3");
    public static readonly Color TEXT_DIM = Hex("8F8A86");
    public static readonly Color LINE = Hex("413939");
    public static readonly Color BAR = Hex("373434");
    public static readonly Color RED = Hex("7A2E2E");
    public static readonly Color GOLD = Hex("FFD95A");

    public static Sprite Load(string path, string name = null)
    {
        Sprite s = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(x => name == null || x.name == name);
        if (s == null)
            Debug.LogWarning($"[UiDemoStyle] 그림 없음: {path} {name}");
        return s;
    }

    // 데모 부품 복사본 (연결 없음). path = "Layout/ListItem_Hero" · "Scenes/Lobby_Default" 처럼
    public static RectTransform DemoPart(Transform parent, string path, string name = null)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(DEMO + path + ".prefab");
        if (asset == null)
        {
            Debug.LogWarning($"[UiDemoStyle] 데모 프리팹 없음: {path}");
            return Node(parent, name ?? path);
        }
        var go = Object.Instantiate(asset, parent, false);
        go.name = name ?? asset.name;
        FixFonts(go);
        return (RectTransform)go.transform;
    }

    // 화면 제목: [아이콘] 큰 글씨 + 아래 장식 줄. 위쪽 가운데 기준 (y = 위에서 아래로 음수)
    public static RectTransform Title(RectTransform parent, Vector2 anchor, float y, Sprite icon, string key, string kr, out TMP_Text text)
    {
        RectTransform t = Node(parent, "Title");
        t.Place(anchor, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(954, 150));
        Image line = Img(t, "LineDeco", "Title_LineDeco_02_s_White", LINE);
        line.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(954, 31));
        RectTransform group = Node(t, "Group").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(954, 116));
        var h = group.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 14;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        if (icon != null)
        {
            Image img = Img(group, "Icon", null);
            img.sprite = icon;
            img.preserveAspect = true;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 104;
        }
        text = Label(group, "Text", kr, 58, TEXT, TextAlignmentOptions.Center, true);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        if (key != null)
            text.Key(key);
        return t;
    }

    // 화면 폭 띠 (부모 가로 꽉, 위 기준 y·높이)
    public static Image Band(RectTransform parent, string name, Vector2 anchorTop, float y, float h, Color color)
    {
        Image b = Img(parent, name, null, color);
        RectTransform rt = b.rectTransform;
        rt.anchorMin = new Vector2(0, anchorTop.y);
        rt.anchorMax = new Vector2(1, anchorTop.y);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, y);
        rt.sizeDelta = new Vector2(0, h);
        return b;
    }

    // 작은 구역 글씨 (왼쪽 정렬)
    public static TMP_Text Section(Transform parent, string key, string kr, float size = 40)
    {
        TMP_Text t = Label(parent, "SectionText", kr, size, TEXT, TextAlignmentOptions.Left, true);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (key != null)
            t.Key(key);
        return t;
    }

    // 이름·수치 바 (데모 카드 아래 Slider_02 바탕)
    public static TMP_Text NameBar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string sample, out Image bg)
    {
        bg = Img(parent, "NameBar", "Slider_02_White_Bg", BAR);
        bg.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = Label(bg.transform, "NameText", sample, Mathf.Min(30, size.y * 0.72f), TEXT, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(6, 0, 6, 2);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = t.fontSize;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // 장착 표시: 카드 위 밝은 테두리 + 오른쪽 위 체크 (데모 Character_Hero_List 첫 칸)
    public static GameObject EquippedMark(RectTransform card)
    {
        RectTransform m = Node(card, "Using").Stretch();
        Image glow = Img(m, "Glow", "CardFrame_02_White_FocusGlow", Hex("C6AD45"));
        glow.rectTransform.Stretch(-7, -7, -7, -7);
        Img(m, "Border", "CardFrame_02_White_FocusBorder", Hex("F7F3DE")).rectTransform.Stretch();
        Image check = Img(m, "Icon_Check", "Toggle_Check_02_On");
        check.preserveAspect = true;
        check.rectTransform.Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-14, -12), new Vector2(80, 76));
        NoRaycast(m.gameObject);
        m.gameObject.SetActive(false);
        return m.gameObject;
    }
}
