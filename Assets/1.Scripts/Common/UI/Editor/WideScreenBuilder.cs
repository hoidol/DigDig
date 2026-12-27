using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-27 사용자) 넓은 화면 9:16 대응 붙이기 (WideScreen). 새 캔버스·씬을 만든 뒤 다시 실행해도 됨 (이미 붙은 것은 건너뜀)
//   1) 띠 프리팹 Resources/Init/WideScreenBars (없을 때만 만듦)  2) 캔버스 프리팹  3) 빌드에 들어가는 씬 전부의 카메라·캔버스
public static class WideScreenBuilder
{
    const string BARS_PATH = "Assets/Resources/Init/WideScreenBars.prefab";
    static readonly string[] PREFAB_FOLDERS = { "Assets/Resources/Init", "Assets/3.Prefabs/Lobby", "Assets/3.Prefabs/Tutorial" };

    [MenuItem("Tools/UI/Apply Wide Screen 9:16")]
    static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[WideScreenBuilder] Play 중에는 실행할 수 없음");
            return;
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                Debug.LogWarning("[WideScreenBuilder] 저장 안 한 씬이 있음 → 저장한 뒤 다시 실행");
                return;
            }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(BARS_PATH) == null)
            CreateBars();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", PREFAB_FOLDERS))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (path == BARS_PATH || !asset.GetComponentsInChildren<Canvas>(true).Any(NeedsCanvas))
                continue;
            using var scope = new PrefabUtility.EditPrefabContentsScope(path);
            foreach (Canvas c in scope.prefabContentsRoot.GetComponentsInChildren<Canvas>(true).Where(NeedsCanvas))
            {
                c.gameObject.AddComponent<WideScreenCanvas>();
                Debug.Log($"[WideScreenBuilder] {path}: {c.name}");
            }
        }

        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes.Where(s => s.enabled))
            ApplyScene(EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single));
        if (setup.Length > 0)
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        Debug.Log("[WideScreenBuilder] 완료");
    }

    static void ApplyScene(Scene scene)
    {
        bool changed = false;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true).Where(NeedsCanvas))
            {
                Undo.AddComponent<WideScreenCanvas>(c.gameObject);
                changed = true;
                Debug.Log($"[WideScreenBuilder] {scene.name}: 캔버스 {c.name}");
            }
            // 메인 카메라만 (관전 카메라는 RenderTexture에 그림)
            foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
            {
                if (!cam.CompareTag("MainCamera") || cam.GetComponent<LetterBoxer>() != null)
                    continue;
                Undo.AddComponent<LetterBoxer>(cam.gameObject);
                changed = true;
                Debug.Log($"[WideScreenBuilder] {scene.name}: 카메라 {cam.name}");
            }
            // Title: 가로 맞춤 → Expand (넓은 화면에서 9:16 영역 = 기준 크기가 되게, 세로로 긴 폰은 결과가 같음)
            if (scene.name != "Title")
                continue;
            foreach (CanvasScaler scaler in root.GetComponentsInChildren<CanvasScaler>(true))
            {
                if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
                    continue;
                Undo.RecordObject(scaler, "Wide Screen");
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                changed = true;
            }
        }
        if (!changed)
            return;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // 다른 캔버스 안에 있지 않은 Overlay 캔버스 (꺼진 오브젝트 아래에서는 isRootCanvas를 믿을 수 없어 부모로 확인)
    static bool NeedsCanvas(Canvas c) =>
        c.renderMode == RenderMode.ScreenSpaceOverlay
        && (c.transform.parent == null || c.transform.parent.GetComponentInParent<Canvas>(true) == null)
        && c.GetComponent<WideScreenCanvas>() == null;

    static void CreateBars()
    {
        var go = new GameObject("WideScreenBars", typeof(Canvas), typeof(GraphicRaycaster), typeof(WideScreenBars));
        go.layer = LayerMask.NameToLayer("UI");
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var bars = go.GetComponent<WideScreenBars>();
        bars.canvas = canvas;
        bars.left = Bar("Left", go.transform, 0f);
        bars.right = Bar("Right", go.transform, 1f);
        PrefabUtility.SaveAsPrefabAsset(go, BARS_PATH);
        Object.DestroyImmediate(go);
        Debug.Log($"[WideScreenBuilder] 띠 프리팹 만듦: {BARS_PATH}");
    }

    static RectTransform Bar(string name, Transform parent, float x)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Image)).transform;
        rt.gameObject.layer = parent.gameObject.layer;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(x, 0f);
        rt.anchorMax = new Vector2(x, 1f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.GetComponent<Image>().color = Color.black; // 터치도 막음 (띠 뒤 UI·필드가 눌리지 않게)
        return rt;
    }
}

