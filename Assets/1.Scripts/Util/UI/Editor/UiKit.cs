using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-10 사용자) UI 후보 빌더 공용 도우미: Layer Lab(GUI Pro-MinimalGame Theme_Dark) 부품·그림으로 UI를 조립
//   - Part = Layer Lab 프리팹을 복사(프리팹 연결 없음)해서 붙임, Sp = 그림 이름으로 찾기(Layer Lab 우선)
//   - 글씨는 전부 Main_Regular SDF(한글) + 크기 32 이상은 Outline 재질
// 후보 고르기 창 = UiPickerWindow (Tools/UI/UI Picker)
public static class UiKit
{
    public const string LL_PREFABS = "Assets/Layer Lab/GUI Pro-MinimalGame/Theme_Dark/Prefabs/";
    const string LL_SPRITES = "Assets/Layer Lab/GUI Pro-MinimalGame/";
    const string FONT = "Assets/Font/Main_Regular SDF.asset";
    const string FONT_OUTLINE = "Assets/Font/Main_Regular Outline.mat";

    static readonly Dictionary<string, Sprite> spriteCache = new();
    static readonly Dictionary<string, GameObject> prefabCache = new();
    static TMP_FontAsset font;
    static Material outlineMat;

    public static void ClearCache()
    {
        spriteCache.Clear();
        prefabCache.Clear();
        font = null;
        outlineMat = null;
    }

    // ---------- 찾기 ----------
    public static Sprite Sp(string name)
    {
        if (spriteCache.TryGetValue(name, out Sprite s) && s != null)
            return s;
        string[] paths = AssetDatabase.FindAssets($"{name} t:Sprite").Select(AssetDatabase.GUIDToAssetPath).ToArray();
        string path = paths.Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == name)
            .OrderBy(p => p.StartsWith(LL_SPRITES) ? 0 : p.StartsWith("Assets/2.Sprites/UI") ? 1 : 2).FirstOrDefault();
        s = path != null ? AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault() : null;
        if (s == null)
            Debug.LogWarning($"[UiKit] 그림 없음: {name}");
        spriteCache[name] = s;
        return s;
    }

    public static GameObject PrefabAsset(string name)
    {
        if (prefabCache.TryGetValue(name, out GameObject g) && g != null)
            return g;
        string path = AssetDatabase.FindAssets($"{name} t:Prefab", new[] { LL_PREFABS.TrimEnd('/') })
            .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == name);
        g = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
        if (g == null)
            Debug.LogWarning($"[UiKit] Layer Lab 프리팹 없음: {name}");
        prefabCache[name] = g;
        return g;
    }

    public static TMP_FontAsset Font => font != null ? font : font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT);
    public static Material OutlineMat => outlineMat != null ? outlineMat : outlineMat = AssetDatabase.LoadAssetAtPath<Material>(FONT_OUTLINE);

    // ---------- 만들기 ----------
    public static RectTransform Node(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // 부모 기준 위치: anchor(0~1) 한 점 + pivot + 위치 + 크기
    public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    // 위쪽 가운데 기준 (y는 아래로 음수)
    public static RectTransform Top(this RectTransform rt, float x, float y, float w, float h)
        => rt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(w, h));

    public static RectTransform Center(this RectTransform rt, float x, float y, float w, float h)
        => rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));

    // 부모 꽉 채움 (안쪽 여백)
    public static RectTransform Stretch(this RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    public static Image Img(Transform parent, string name, string sprite, Color color, bool raycast = false)
    {
        RectTransform rt = Node(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        if (!string.IsNullOrEmpty(sprite))
        {
            img.sprite = Sp(sprite);
            if (img.sprite != null && img.sprite.border != Vector4.zero)
                img.type = Image.Type.Sliced;
        }
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static Image Img(Transform parent, string name, string sprite) => Img(parent, name, sprite, Color.white);

    public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = false)
    {
        RectTransform rt = Node(parent, name);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Font;
        if (outline && OutlineMat != null)
            t.fontSharedMaterial = OutlineMat;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    public static TranslateText Key(this TMP_Text t, string key, string formatArg = null)
    {
        var tt = t.gameObject.AddComponent<TranslateText>();
        tt.text = t;
        tt.key = key;
        tt.formatArg = formatArg;
        return tt;
    }

    // Layer Lab 프리팹 복사본 (연결 없음) + 글씨를 한글 폰트로
    public static RectTransform Part(Transform parent, string prefabName, string name = null)
    {
        GameObject asset = PrefabAsset(prefabName);
        if (asset == null)
            return Node(parent, name ?? prefabName);
        var go = Object.Instantiate(asset, parent, false);
        go.name = name ?? prefabName;
        FixFonts(go);
        return (RectTransform)go.transform;
    }

    public static void FixFonts(GameObject root)
    {
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            t.font = Font;
            t.fontSharedMaterial = t.fontSize >= 32 && OutlineMat != null ? OutlineMat : Font.material;
        }
    }

    // 프리팹 안 Image 색 바꾸기 (이름으로)
    public static void Tint(Transform root, string childName, Color color)
    {
        foreach (Image img in root.GetComponentsInChildren<Image>(true))
            if (img.name == childName)
                img.color = color;
    }

    public static void NoRaycast(GameObject root)
    {
        foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false;
    }

    // 버튼 + 고정 연결 (씬에서 눌림 → target.method)
    public static Button OnClick(GameObject go, UnityAction call, Graphic target = null)
    {
        var b = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        if (target == null)
        {
            target = go.GetComponent<Graphic>();
            if (target == null)
            {
                Image hit = go.AddComponent<Image>();
                hit.color = new Color(0, 0, 0, 0);
                target = hit;
            }
        }
        target.raycastTarget = true;
        b.targetGraphic = target;
        if (call != null)
            UnityEventTools.AddPersistentListener(b.onClick, call);
        return b;
    }

    public static void Layout<T>(GameObject go, float spacing, RectOffset pad, TextAnchor align, bool expandW = false, bool expandH = false)
        where T : HorizontalOrVerticalLayoutGroup
    {
        var l = go.GetComponent<T>() ?? go.AddComponent<T>();
        l.spacing = spacing;
        l.padding = pad ?? new RectOffset();
        l.childAlignment = align;
        l.childControlWidth = expandW;
        l.childControlHeight = expandH;
        l.childForceExpandWidth = expandW;
        l.childForceExpandHeight = false;
    }

    // ---------- 창 공용 부품 (2026-12-10, MinionInfoCanvas 후보부터) ----------
    // 화면 전체 어둡게 (뒤 클릭 막음)
    public static Image Dim(Transform root, float alpha)
    {
        Image dim = Img(root, "Dim", null, new Color(0, 0, 0, alpha), true);
        dim.rectTransform.Stretch();
        return dim;
    }

    // 투명 클릭 판 (창 안 클릭이 뒤로 새지 않게 / 버튼 누르는 영역)
    public static Image Hit(GameObject go)
    {
        Image hit = go.GetComponent<Image>() ?? go.AddComponent<Image>();
        if (hit.sprite == null)
            hit.color = new Color(0, 0, 0, 0);
        hit.raycastTarget = true;
        return hit;
    }

    // Layer Lab Label_Tapered 표 (예: "용사"/"미니언")
    public static RectTransform Badge(Transform parent, string prefab, string key, string kr, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform b = Part(parent, prefab, "Badge").Place(anchor, new Vector2(0.5f, 0.5f), pos, size);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = kr;
            t.fontSize = 32;
            t.Key(key);
        }
        NoRaycast(b.gameObject);
        return b;
    }

    // 섹션 제목: 가운데 글씨 + 양옆 줄 / leftAligned = 왼쪽 글씨 + 오른쪽 줄
    public static RectTransform SectionHeader(Transform parent, float y, float width, string key, string kr, Color lineColor, bool leftAligned = false)
    {
        RectTransform h = Node(parent, $"Header_{kr}").Top(0, y, width, 56);
        TMP_Text t = Label(h, "Text", kr, 40, Color.white, leftAligned ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, true);
        t.Key(key);
        if (leftAligned)
        {
            t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(320, 56));
            Image l = Img(h, "Line", "LineFrame_01_s_White", lineColor);
            l.rectTransform.anchorMin = new Vector2(0, 0.5f);
            l.rectTransform.anchorMax = new Vector2(1, 0.5f);
            l.rectTransform.pivot = new Vector2(0, 0.5f);
            l.rectTransform.offsetMin = new Vector2(230, -4.5f);
            l.rectTransform.offsetMax = new Vector2(0, 4.5f);
        }
        else
        {
            t.rectTransform.Center(0, 0, 360, 56);
            float lw = (width - 400) / 2;
            Img(h, "LineL", "LineFrame_01_s_White", lineColor).rectTransform.Center(-(200 + lw / 2), 0, lw, 9);
            Img(h, "LineR", "LineFrame_01_s_White", lineColor).rectTransform.Center(200 + lw / 2, 0, lw, 9);
        }
        return h;
    }

    // 말풍선/설명 상자: 글씨 높이에 맞게 늘어남, 누르면 onClick. title·desc 반환
    public static RectTransform TooltipBox(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, float minHeight,
        UnityAction onClick, out TMP_Text title, out TMP_Text desc)
    {
        RectTransform tip = Node(parent, name).Place(anchor, pivot, pos, new Vector2(width, 200));
        Image hit = Hit(tip.gameObject);
        RectTransform frame = Part(tip, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        NoRaycast(frame.gameObject);
        var l = tip.gameObject.AddComponent<VerticalLayoutGroup>();
        l.padding = new RectOffset(56, 56, 46, 48);
        l.spacing = 10;
        l.childAlignment = TextAnchor.UpperLeft;
        l.childControlWidth = l.childControlHeight = true;
        l.childForceExpandWidth = true;
        l.childForceExpandHeight = false;
        tip.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        if (minHeight > 0)
            tip.gameObject.AddComponent<LayoutElement>().minHeight = minHeight;
        title = Label(tip, "Title", "<b>이름</b>", 42, Color.white, TextAlignmentOptions.Left, true);
        desc = Label(tip, "Desc", "설명", 32, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        OnClick(tip.gameObject, onClick, hit);
        tip.gameObject.SetActive(false);
        return tip;
    }

    // ◀ 값 ▶ (+ 위/왼쪽 제목). 버튼은 화살표 주변을 크게 눌러도 되게 투명 판 추가
    public static RectTransform Stepper(Transform parent, string titleKey, string titleKr, float width, bool titleLeft, Color numBgColor,
        UnityAction onDown, UnityAction onUp, out TMP_Text valueText, out GameObject downButton, out GameObject upButton)
    {
        RectTransform lv = Node(parent, "Stepper");
        TMP_Text title = Label(lv, "Title", titleKr, 28, Hex("B8B0A8"), titleLeft ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
        title.Key(titleKey);
        Image numBg = Img(lv, "ValueBg", "BasicFrame_Rectangle_01~04_Bg", numBgColor);
        valueText = Label(numBg.transform, "ValueText", "1", 56, Color.white, TextAlignmentOptions.Center, true);
        valueText.rectTransform.Stretch();
        RectTransform down = Part(lv, "ArrowButton_02_Prev", "DownButton");
        RectTransform up = Part(lv, "ArrowButton_02_Next", "UpButton");
        if (titleLeft)
        {
            lv.sizeDelta = new Vector2(width, 80);
            title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(200, 60));
            down.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(230, 0), new Vector2(46, 76));
            numBg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(370, 0), new Vector2(200, 78));
            up.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(510, 0), new Vector2(46, 76));
        }
        else
        {
            lv.sizeDelta = new Vector2(width, 130);
            title.rectTransform.Top(0, 0, width, 40);
            numBg.rectTransform.Top(0, -46, 220, 82);
            down.Top(-185, -49, 46, 76);
            up.Top(185, -49, 46, 76);
        }
        foreach (RectTransform arrow in new[] { down, up })
            Img(arrow, "Hit", null, new Color(0, 0, 0, 0), true).rectTransform.Center(0, 0, 120, 120);
        OnClick(down.gameObject, onDown);
        OnClick(up.gameObject, onUp);
        downButton = down.gameObject;
        upButton = up.gameObject;
        return lv;
    }

    // 큰 버튼 (Layer Lab Button_01_xxx 등) + 글씨 key
    public static RectTransform BigButton(Transform parent, string prefab, string name, string key, string kr, Vector2 size, UnityAction onClick)
    {
        RectTransform b = Part(parent, prefab, name);
        b.sizeDelta = size;
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.text = kr;
            t.fontSize = 52;
            t.fontSharedMaterial = OutlineMat;
            t.Key(key);
        }
        NoRaycast(b.gameObject);
        if (onClick != null)
            OnClick(b.gameObject, onClick, Hit(b.gameObject));
        return b;
    }

    // (2026-12-11) 화면 한 부분(캔버스 없는 후보, 예: BottomGameCanvas/Panel/BreaktimePanel)을 프리팹으로: 임시 캔버스(1242x2208) 아래에서 만들고 루트만 저장
    public static void SavePart(Scene scene, string path, string rootName, System.Action<RectTransform> build)
    {
        var canvasGo = new GameObject("BuildCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.layer = 5;
        SceneManager.MoveGameObjectToScene(canvasGo, scene);
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        RectTransform root = Node(canvasGo.transform, rootName);
        build(root);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Object.DestroyImmediate(canvasGo);
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out Color c);
        return c;
    }
}
