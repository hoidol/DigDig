using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 자판 위 입력 글씨 띠(KeyboardInputPreview) — 프리팹을 만들고 입력칸이 있는 씬(Title·Lobby·InGame)에 넣음
//   프리팹 = 3.Prefabs/UI/KeyboardInputPreview.prefab (모양은 프리팹에서 수정하면 세 씬 모두 바뀜)
//   메뉴 Tools/UI/Add Keyboard Input Preview To Scenes: 프리팹을 (다시) 만들고, 세 씬을 차례로 열어 없으면 넣고 저장 → 처음 열려 있던 씬으로 돌아옴
public static class KeyboardInputPreviewBuilder
{
    const string PREFAB = "Assets/3.Prefabs/UI/KeyboardInputPreview.prefab";
    static readonly string[] SCENES = { "Assets/4.Scenes/Title.unity", "Assets/4.Scenes/Lobby.unity", "Assets/4.Scenes/InGame.unity" };

    [MenuItem("Tools/UI/Build Keyboard Input Preview Prefab")]
    public static GameObject BuildPrefab()
    {
        ClearCache();
        var go = new GameObject("KeyboardInputPreview", typeof(RectTransform));
        go.layer = 5;
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000; // 모든 창·토스트 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        // GraphicRaycaster 없음: 띠는 터치를 막지 않음
        var p = go.AddComponent<KeyboardInputPreview>();
        p.canvas = canvas;

        Image bar = Img(go.transform, "Bar", null, new Color(0.08f, 0.08f, 0.1f, 0.96f));
        RectTransform b = bar.rectTransform;
        b.anchorMin = new Vector2(0, 0);
        b.anchorMax = new Vector2(1, 0);
        b.pivot = new Vector2(0.5f, 0);
        b.offsetMin = new Vector2(0, 0);
        b.offsetMax = new Vector2(0, 120);
        Image line = Img(b, "TopLine", null, new Color(1, 1, 1, 0.18f));
        line.rectTransform.anchorMin = new Vector2(0, 1);
        line.rectTransform.anchorMax = new Vector2(1, 1);
        line.rectTransform.pivot = new Vector2(0.5f, 1);
        line.rectTransform.offsetMin = new Vector2(0, -3);
        line.rectTransform.offsetMax = Vector2.zero;
        Image box = Img(b, "TextBox", "Button_02_White_Bg", Hex("2B2A2B"));
        box.rectTransform.Stretch(24, 14, 24, 14);
        p.previewText = Label(box.transform, "PreviewText", "입력 중인 글씨", 44, Color.white, TextAlignmentOptions.Left);
        p.previewText.rectTransform.Stretch(26, 4, 26, 4);
        p.previewText.textWrappingMode = TextWrappingModes.NoWrap;
        p.previewText.overflowMode = TextOverflowModes.Ellipsis;
        p.previewText.richText = true;
        p.bar = b;
        bar.gameObject.SetActive(false);

        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PREFAB));
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(go, PREFAB);
        Object.DestroyImmediate(go);
        Debug.Log($"[KeyboardInputPreview] 프리팹 → {PREFAB}");
        return asset;
    }

    [MenuItem("Tools/UI/Add Keyboard Input Preview To Scenes")]
    public static void AddToScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        string start = SceneManager.GetActiveScene().path;
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB) ?? BuildPrefab();
        foreach (string path in SCENES)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (Object.FindFirstObjectByType<KeyboardInputPreview>(FindObjectsInactive.Include) != null)
            {
                Debug.Log($"[KeyboardInputPreview] {path}: 이미 있음");
                continue;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            inst.name = "KeyboardInputPreview";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[KeyboardInputPreview] {path}: 넣고 저장");
        }
        if (!string.IsNullOrEmpty(start))
            EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
    }
}
