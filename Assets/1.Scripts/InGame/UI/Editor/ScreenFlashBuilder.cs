using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-11 사용자) 화면 전체 번쩍임: InGame 씬 루트 ScreenFlashCanvas (오버레이 정렬 -2 = 필드 위·스킬 테두리와 다른 UI 아래)
// 화면 가득 흰 Image(투명도 0, 터치 안 막음). 이미 있으면 지우고 새로. 씬 저장은 직접
public static class ScreenFlashBuilder
{
    [MenuItem("Tools/InGame/Add ScreenFlash To Scene")]
    public static void Add()
    {
        var old = Object.FindFirstObjectByType<ScreenFlash>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        var go = new GameObject("ScreenFlashCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(go, "Add ScreenFlash");
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -2;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        var comp = go.AddComponent<ScreenFlash>();

        RectTransform rt = SkillScreenBorderBuilder.NewRect("Flash", go.transform);
        SkillScreenBorderBuilder.Stretch(rt);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0f);
        img.raycastTarget = false;
        comp.flashImage = img;

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("[ScreenFlashBuilder] 생성: ScreenFlashCanvas (씬 저장은 직접)");
    }
}
