using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 인게임 칸 정보(InGame 씬 BottomGameCanvas/Panel/TileItemInfoPanel = TileRuneInfoPanel) 모양 후보 3종 — 부분 교체 (UI Picker scenePath)
//   칸을 누르면 유닛 정보(AllySettingPanel) 바로 위에 뜸: 룬 정보(그림·이름 Lv·설명) / 정예 버프 정보(설명) — 둘 다 켜질 수 있음
//   지금 씬은 thumImage(룬 그림)가 연결 안 돼 있음 → 후보는 모두 룬 그림을 넣음
//   자리 = 지금과 같음(아래 가운데 기준 (-161, 700), 830x184) → 오른쪽 유닛 버튼 줄을 가리지 않음
//   1_Cards  : 지금 배치 정리 — 카드 2장 나란히 (룬 = 그림 + 이름 + 설명, 정예 = 금색 왕관 + 금색 제목 + 설명)
//   2_Strips : 가로 띠 2줄 (위아래) — 왼쪽 이름표(룬 = 회색, 정예 = 노란 Label_Tapered) + 오른쪽 설명 한 줄, 하나만 켜지면 아래에 붙음
//   3_Bubble : 말풍선 하나 — 룬 줄과 정예 줄을 구분선으로 나눠 위아래로, 내용만큼 위로 커짐 + 아래 꼬리
// 비교·적용 = Tools/UI/UI Picker (InGame 씬을 열고 [씬에 적용])
public static class TileItemInfoPanelCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/TileItemInfoPanel";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/TileItemInfoPanel";

    static readonly (string file, string label)[] FILES =
    {
        ("TileInfo_1_Cards", "1. 카드 2장 나란히 (지금 배치 정리)"),
        ("TileInfo_2_Strips", "2. 가로 띠 2줄 (이름표 + 설명)"),
        ("TileInfo_3_Bubble", "3. 말풍선 하나 (룬 / 정예 구분선)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "인게임 칸 정보 (BottomGameCanvas/TileItemInfoPanel)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    static readonly Vector2 POS = new(-161, 700);
    static readonly Vector2 SIZE = new(830, 184);
    static readonly Color BG = Hex("2C2B29");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color DESC = Hex("E8E2DA");

    [MenuItem("Tools/UI/TileItemInfoPanel/Create Candidates (3)")]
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
            Save(scene, FILES[0].file, BuildCards);
            Save(scene, FILES[1].file, BuildStrips);
            Save(scene, FILES[2].file, BuildBubble);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[TileItemInfoPanel] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker, InGame 씬)");
    }

    static void Save(Scene scene, string file, System.Action<RectTransform, TileRuneInfoPanel> build)
    {
        SavePart(scene, $"{FOLDER}/{file}.prefab", "TileItemInfoPanel", root =>
        {
            root.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), POS, SIZE);
            var p = root.gameObject.AddComponent<TileRuneInfoPanel>();
            build(root, p);
            if (p.runeObj != null) p.runeObj.SetActive(false);
            if (p.eliteObj != null) p.eliteObj.SetActive(false);
        });
    }

    // ================= 1. 카드 2장 나란히 =================
    static void BuildCards(RectTransform root, TileRuneInfoPanel p)
    {
        var h = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 14;
        h.childAlignment = TextAnchor.LowerLeft;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        // 룬 카드: 왼쪽 그림 / 오른쪽 이름 + 설명
        RectTransform rune = Card(root, "Rune", Hex("7A7068"));
        p.runeObj = rune.gameObject;
        p.thumImage = Icon(rune, "Tile", 112, out _);
        p.runeTitleText = Title(rune, "룬 이름 Lv.1", Color.white, 134);
        p.runeDescText = Desc(rune, 134);

        // 정예 카드: 금색 왕관 / 금색 제목(번역) + 설명
        RectTransform elite = Card(root, "EliteBuff", GOLD);
        p.eliteObj = elite.gameObject;
        Icon(elite, "Tile", 112, out Image crown);
        crown.sprite = Sp("Economy_Crown_01_Gold");
        Title(elite, "정예 버프", GOLD, 134).Key("HeroSelect_EliteBuff");
        p.eliteDescText = Desc(elite, 134);
    }

    // 카드 바탕 + 위쪽 색 줄
    static RectTransform Card(Transform parent, string name, Color accent)
    {
        Image bg = Img(parent, name, "BasicFrame_Rectangle_01~04_Bg", BG);
        bg.rectTransform.sizeDelta = new Vector2(408, 170);
        RectTransform border = Part(bg.transform, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        NoRaycast(border.gameObject);
        Image line = Img(bg.transform, "AccentLine", "RoundSquareBody", accent);
        line.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(360, 6));
        return bg.rectTransform;
    }

    // 왼쪽 그림 (룬 바탕 Tile 위에 무늬). 반환 = 무늬 Image
    static Image Icon(RectTransform card, string bgSprite, float size, out Image glyph)
    {
        Image back = Img(card, "IconBg", bgSprite, new Color(1, 1, 1, 0.9f));
        back.preserveAspect = true;
        back.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, -4), new Vector2(size, size));
        glyph = Img(back.transform, "Thum", null);
        glyph.preserveAspect = true;
        glyph.rectTransform.Stretch(10, 10, 10, 10);
        return glyph;
    }

    static TMP_Text Title(RectTransform card, string kr, Color color, float left)
    {
        TMP_Text t = Label(card, "TitleText", kr, 34, color, TextAlignmentOptions.Left, true);
        t.rectTransform.anchorMin = new Vector2(0, 1);
        t.rectTransform.anchorMax = new Vector2(1, 1);
        t.rectTransform.pivot = new Vector2(0.5f, 1);
        t.rectTransform.offsetMin = new Vector2(left, -60);
        t.rectTransform.offsetMax = new Vector2(-14, -12);
        t.enableAutoSizing = true;
        t.fontSizeMin = 20;
        t.fontSizeMax = 34;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static TMP_Text Desc(RectTransform card, float left)
    {
        TMP_Text t = Label(card, "DescText", "설명", 26, DESC, TextAlignmentOptions.TopLeft);
        t.rectTransform.Stretch(left, 12, 14, 64);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = 26;
        return t;
    }

    // ================= 2. 가로 띠 2줄 =================
    static void BuildStrips(RectTransform root, TileRuneInfoPanel p)
    {
        var v = root.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 10;
        v.childAlignment = TextAnchor.LowerCenter; // 하나만 켜지면 아래(유닛 정보 쪽)에 붙음
        v.childControlWidth = true;
        v.childControlHeight = false;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // 위 줄 = 룬, 아래 줄 = 정예 (둘 다면 정예가 유닛 정보에 가까움)
        RectTransform rune = Strip(root, "Rune", "Label_Tapered_01_Gray", out TMP_Text runeTag);
        p.runeObj = rune.gameObject;
        p.runeTitleText = runeTag;
        runeTag.text = "룬 이름 Lv.1";
        StripIcon(rune, "Tile", out Image glyph);
        p.thumImage = glyph;
        p.runeDescText = StripDesc(rune);

        RectTransform elite = Strip(root, "EliteBuff", "Label_Tapered_01_Yellow", out TMP_Text eliteTag);
        p.eliteObj = elite.gameObject;
        eliteTag.text = "정예 버프";
        eliteTag.Key("HeroSelect_EliteBuff");
        StripIcon(elite, "Tile", out Image crown);
        crown.sprite = Sp("Economy_Crown_01_Gold");
        p.eliteDescText = StripDesc(elite);
    }

    // 띠 하나: 어두운 바탕 + 왼쪽 그림 + 이름표(Label_Tapered) + 오른쪽 설명
    static RectTransform Strip(Transform parent, string name, string tagPrefab, out TMP_Text tag)
    {
        Image bg = Img(parent, name, "BasicFrame_Rectangle_01~04_Bg", new Color(0.12f, 0.11f, 0.11f, 0.92f));
        bg.rectTransform.sizeDelta = new Vector2(SIZE.x, 86);
        RectTransform t = Part(bg.transform, tagPrefab, "Tag");
        if (t.GetComponent<Image>() == null && t.childCount == 0)
        {
            // 부품이 없으면 단색 이름표
            Image f = t.gameObject.AddComponent<Image>();
            f.sprite = Sp("Label_Tapered_01_White_Bg");
            f.color = tagPrefab.Contains("Yellow") ? GOLD : Hex("8A8178");
        }
        t.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(250, 62));
        foreach (TMP_Text old in t.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(t.gameObject);
        tag = Label(t, "TitleText", "", 30, Color.white, TextAlignmentOptions.Center, true);
        tag.rectTransform.Stretch(18, 4, 18, 6);
        tag.enableAutoSizing = true;
        tag.fontSizeMin = 18;
        tag.fontSizeMax = 30;
        tag.textWrappingMode = TextWrappingModes.NoWrap;
        return bg.rectTransform;
    }

    static bool StripIcon(RectTransform strip, string bgSprite, out Image glyph)
    {
        Image back = Img(strip, "IconBg", bgSprite);
        back.preserveAspect = true;
        back.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(72, 72));
        glyph = Img(back.transform, "Thum", null);
        glyph.preserveAspect = true;
        glyph.rectTransform.Stretch(6, 6, 6, 6);
        return true;
    }

    static TMP_Text StripDesc(RectTransform strip)
    {
        TMP_Text t = Label(strip, "DescText", "설명", 26, DESC, TextAlignmentOptions.Left);
        t.rectTransform.Stretch(348, 6, 16, 6);
        t.enableAutoSizing = true;
        t.fontSizeMin = 16;
        t.fontSizeMax = 26;
        return t;
    }

    // ================= 3. 말풍선 하나 =================
    static void BuildBubble(RectTransform root, TileRuneInfoPanel p)
    {
        // 말풍선 = 아래 기준으로 내용만큼 위로 커짐. 둘 다 꺼지면 obj(말풍선)째 숨김
        Image bubble = Img(root, "Bubble", "BasicFrame_Rectangle_01~04_Bg", BG);
        bubble.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(SIZE.x - 60, 120));
        p.obj = bubble.gameObject;
        var v = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 18, 20);
        v.spacing = 10;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        bubble.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform border = Part(bubble.transform, "BasicFrame_Rectangle_01_Border_Dark", "Border").Stretch();
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        NoRaycast(border.gameObject);

        // 아래 꼬리 (돌린 네모)
        Image tail = Img(bubble.transform, "Tail", null, BG);
        tail.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(-140, 2), new Vector2(36, 36));
        tail.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
        tail.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        tail.transform.SetAsFirstSibling();
        p.tailObj = tail.gameObject; // 미니언 없는 칸(맨 아래 자리)에선 숨김

        // 룬 줄: 그림 + (이름 / 설명)
        RectTransform rune = Row(bubble.transform, "Rune");
        p.runeObj = rune.gameObject;
        p.thumImage = RowIcon(rune, "Tile", out _);
        RectTransform rCol = Col(rune);
        p.runeTitleText = RowTitle(rCol, "룬 이름 Lv.1", Color.white);
        p.runeDescText = RowDesc(rCol);

        // 정예 줄: 구분선 + 왕관 + (금색 제목 / 설명)
        RectTransform elite = Node(bubble.transform, "EliteBuff");
        var ev = elite.gameObject.AddComponent<VerticalLayoutGroup>();
        ev.spacing = 10;
        ev.childControlWidth = ev.childControlHeight = true;
        ev.childForceExpandWidth = true;
        ev.childForceExpandHeight = false;
        p.eliteObj = elite.gameObject;
        Image divider = Img(elite, "Divider", null, new Color(1, 1, 1, 0.15f));
        divider.gameObject.AddComponent<LayoutElement>().preferredHeight = 3;
        RectTransform eRow = Row(elite, "Row");
        RowIcon(eRow, null, out Image crown);
        crown.sprite = Sp("Economy_Crown_01_Gold");
        RectTransform eCol = Col(eRow);
        RowTitle(eCol, "정예 버프", GOLD).Key("HeroSelect_EliteBuff");
        p.eliteDescText = RowDesc(eCol);
    }

    static RectTransform Row(Transform parent, string name)
    {
        RectTransform r = Node(parent, name);
        var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 16;
        h.childAlignment = TextAnchor.UpperLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return r;
    }

    static Image RowIcon(RectTransform row, string bgSprite, out Image glyph)
    {
        Image back = Img(row, "IconBg", bgSprite, string.IsNullOrEmpty(bgSprite) ? new Color(0, 0, 0, 0) : Color.white);
        back.preserveAspect = true;
        var le = back.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 84;
        le.preferredHeight = le.minHeight = 84;
        glyph = Img(back.transform, "Thum", null);
        glyph.preserveAspect = true;
        glyph.rectTransform.Stretch(6, 6, 6, 6);
        return glyph;
    }

    static RectTransform Col(RectTransform row)
    {
        RectTransform c = Node(row, "Texts");
        var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        c.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        return c;
    }

    static TMP_Text RowTitle(RectTransform col, string kr, Color color)
        => Label(col, "TitleText", kr, 34, color, TextAlignmentOptions.Left, true);

    static TMP_Text RowDesc(RectTransform col)
        => Label(col, "DescText", "설명", 27, DESC, TextAlignmentOptions.TopLeft);

    // ================= 미리보기 예시 =================
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
        {
            // 뒤 게임 판 + 아래 유닛 정보(AllySettingPanel) 자리
            Image board = Img(screen, "SampleBoard", null, Hex("2E3B2A"));
            board.rectTransform.Stretch();
            board.transform.SetAsFirstSibling();
            Image ally = Img(screen, "SampleAllySettingPanel", null, new Color(0, 0, 0, 0.55f));
            ally.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(1242, 630));
            ally.transform.SetSiblingIndex(1);
            TMP_Text t = Label(ally.transform, "Text", "유닛 정보 (AllySettingPanel)", 36, new Color(1, 1, 1, 0.5f));
            t.rectTransform.Stretch();
        }
        var p = go.GetComponent<TileRuneInfoPanel>();
        if (p == null)
            return;
        RuneData data = AssetDatabase.FindAssets("t:RuneData")
            .Select(g => AssetDatabase.LoadAssetAtPath<RuneData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(r => r != null && r.thum != null)
            .OrderBy(r => r.key != null && r.key.Contains("Critical") ? 0 : 1).FirstOrDefault();
        if (p.obj != null) p.obj.SetActive(true);
        p.runeObj.SetActive(true);
        p.eliteObj.SetActive(true);
        string title = "크리티컬 룬", desc = "치명타 확률이 10% 증가합니다.";
        if (data != null)
        {
            try { title = data.Title; } catch { title = data.runeName; }
            try { desc = data.GetDescription(); } catch { }
            if (string.IsNullOrEmpty(desc) || desc.StartsWith("*")) desc = "치명타 확률이 10% 증가합니다.";
            if (p.thumImage != null) p.thumImage.sprite = data.thum;
        }
        p.runeTitleText.text = $"{title} Lv.1";
        p.runeDescText.text = desc;
        p.eliteDescText.text = "공격 시 10% 확률로 2발 발사합니다.";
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
}
