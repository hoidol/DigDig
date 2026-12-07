using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-07) 용사 스킬 화면 테두리: InGame 씬 루트 SkillScreenBorderCanvas (오버레이 정렬 -1 = 필드 위·다른 UI 아래)
// 그림 = 2.Sprites/UI/SkillBorderGlow.png(넓고 흐린 빛) · SkillBorderEdge.png(가장자리 선), 둘 다 흰색 9-slice → 실행 중 용사 에너지 색으로 칠함
// 이미 있으면 지우고 새로. 씬 저장은 직접
public static class SkillScreenBorderBuilder
{
    const string GLOW_PATH = "Assets/2.Sprites/UI/SkillBorderGlow.png";
    const string EDGE_PATH = "Assets/2.Sprites/UI/SkillBorderEdge.png";

    [MenuItem("Tools/InGame/Add SkillScreenBorder To Scene")]
    public static void Add()
    {
        Sprite glow = MakeSprite(GLOW_PATH, 160, 72, 2.2f, 76);
        Sprite edge = MakeSprite(EDGE_PATH, 64, 14, 1.2f, 20);

        var old = Object.FindFirstObjectByType<SkillScreenBorder>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        TMPro.TMP_FontAsset font = null;
        foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.font != null && t.font.name.Contains("Main_Regular")) { font = t.font; break; }

        var go = new GameObject("SkillScreenBorderCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(go, "Add SkillScreenBorder");
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        var comp = go.AddComponent<SkillScreenBorder>();

        RectTransform root = NewRect("Root", go.transform);
        Stretch(root);
        comp.root = root.gameObject.AddComponent<CanvasGroup>();
        comp.root.blocksRaycasts = false;
        comp.root.interactable = false;

        comp.glowImage = MakeBorder(root, "Glow", glow, 0.45f);
        comp.edgeImage = MakeBorder(root, "Edge", edge, 1f);

        // 위쪽 가운데 "OO 발동 중"
        RectTransform lr = NewRect("Label", root);
        lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1f);
        lr.pivot = new Vector2(0.5f, 1f);
        lr.anchoredPosition = new Vector2(0f, -120f);
        lr.sizeDelta = new Vector2(900f, 80f);
        var label = lr.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
        if (font != null)
            label.font = font;
        label.fontSize = 52;
        label.fontStyle = TMPro.FontStyles.Bold;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(0, 0, 0, 200);
        label.raycastTarget = false;
        label.text = "칼날 회오리 발동 중";
        comp.label = label;

        root.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("[SkillScreenBorderBuilder] 생성: SkillScreenBorderCanvas (씬 저장은 직접)");
    }

    static Image MakeBorder(Transform parent, string name, Sprite sprite, float ppuMul)
    {
        RectTransform rt = NewRect(name, parent);
        Stretch(rt);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.fillCenter = false;
        img.pixelsPerUnitMultiplier = ppuMul; // 작을수록 테두리가 두꺼움
        img.raycastTarget = false;
        return img;
    }

    // 흰색 테두리 그림: 가장자리 alpha 1 → 안쪽 width 픽셀에 걸쳐 0 (falloff 지수), 모서리는 둥글게. border = 9-slice 여백
    static Sprite MakeSprite(string path, int size, int width, float falloff, int border)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float corner = width * 0.9f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float dx = Mathf.Min(px, size - px);
            float dy = Mathf.Min(py, size - py);
            float d = Mathf.Min(dx, dy);
            // 모서리: 안쪽 원 기준 거리 (가장자리 빛이 모서리에서 둥글게 이어짐)
            if (dx < corner && dy < corner)
                d = Mathf.Min(d, corner - Mathf.Sqrt((corner - dx) * (corner - dx) + (corner - dy) * (corner - dy)));
            d = Mathf.Max(0f, d);
            float a = Mathf.Pow(Mathf.Clamp01(1f - d / width), falloff);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.spriteBorder = new Vector4(border, border, border, border);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
