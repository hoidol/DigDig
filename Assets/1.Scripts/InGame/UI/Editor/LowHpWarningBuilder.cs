using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 위기 연출: InGame 씬 루트 LowHpWarningCanvas (오버레이 정렬 -3 = 필드 위·화면 번쩍임과 다른 UI 아래)
// 화면 가득 비네트 Image(2.Sprites/UI/Vignette_LowHp, 투명도 0, 터치 안 막음). 이미 있으면 지우고 새로. 씬 저장은 직접
public static class LowHpWarningBuilder
{
    const string VIGNETTE = "Assets/2.Sprites/UI/Vignette_LowHp.png";

    [MenuItem("Tools/InGame/Add LowHpWarning To Scene")]
    public static void Add()
    {
        var old = Object.FindFirstObjectByType<LowHpWarning>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        var go = new GameObject("LowHpWarningCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(go, "Add LowHpWarning");
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -3;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        var comp = go.AddComponent<LowHpWarning>();

        RectTransform rt = SkillScreenBorderBuilder.NewRect("Vignette", go.transform);
        SkillScreenBorderBuilder.Stretch(rt);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = LoadVignette();
        img.color = new Color(comp.color.r, comp.color.g, comp.color.b, 0f);
        img.raycastTarget = false;
        comp.vignetteImage = img;

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("[LowHpWarningBuilder] 생성: LowHpWarningCanvas (씬 저장은 직접)");
    }

    static Sprite LoadVignette()
    {
        var importer = AssetImporter.GetAtPath(VIGNETTE) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[LowHpWarningBuilder] 그림 없음: {VIGNETTE}");
            return null;
        }
        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(VIGNETTE);
    }
}
