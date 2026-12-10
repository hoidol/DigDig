using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-10 사용자) UI 후보 고르기 창 (SoundPicker처럼): 창마다 Layer Lab 부품으로 만든 후보 프리팹 여러 개를 미리보기로 비교하고 골라 씬에 적용
// - 창 = Tools/UI/UI Picker. 위에서 대상(예: HeroInfoCanvas) 고르기 → [후보 다시 만들기] = 빌더 실행 → 후보마다 미리보기 그림(예시 데이터 채움)
// - [씬에 적용] = 열린 씬의 그 창(컴포넌트 타입으로 찾음)을 후보 복사본(프리팹 연결 없음)으로 교체: 이름·부모·순서·켜짐 유지, Undo 가능, 씬 저장은 직접
// - 후보 프리팹 = Assets/3.Prefabs/UI/Candidates/{대상}/ (적용 후에도 남김 → 다시 비교 가능), 미리보기 PNG = Library/UiPicker/
// - 새 대상 = 아래 TARGETS에 빌더 클래스(후보 이름·만들기·예시 채우기) 추가
public class UiPickerWindow : EditorWindow
{
    public class Target
    {
        public string title;
        public Type componentType;          // 씬에서 교체할 창 컴포넌트
        public string folder;               // 후보 프리팹 폴더
        public (string file, string label)[] candidates;
        public Action build;                // 후보 전부 다시 만들기
        public Action<GameObject> fillSample; // 미리보기용 예시 데이터 (실행 중 매니저 없이)
    }

    static readonly Target[] TARGETS =
    {
        HeroInfoCanvasCandidates.Target,
        MinionInfoCanvasCandidates.Target,
        MinionEquipCanvasCandidates.Target,
        ShopCanvasCandidates.Target,
        MinionManageCanvasCandidates.Target,
        MultiMenuCanvasCandidates.Target,
    };

    const int PREVIEW_W = 621, PREVIEW_H = 1104; // 1242x2208 절반
    const string PREVIEW_DIR = "Library/UiPicker";

    int targetIndex;
    Vector2 scroll;
    readonly Dictionary<string, Texture2D> previews = new();

    [MenuItem("Tools/UI/UI Picker")]
    public static void Open() => GetWindow<UiPickerWindow>("UI Picker");

    Target Current => TARGETS[Mathf.Clamp(targetIndex, 0, TARGETS.Length - 1)];
    static string PrefKey(Target t) => $"UiPicker.Chosen.{t.componentType.Name}";

    void OnDisable()
    {
        foreach (Texture2D tex in previews.Values)
            if (tex != null)
                DestroyImmediate(tex);
        previews.Clear();
    }

    void OnGUI()
    {
        string[] titles = TARGETS.Select(t => t.title).ToArray();
        targetIndex = EditorGUILayout.Popup("대상", targetIndex, titles);
        Target target = Current;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("후보 다시 만들기", GUILayout.Height(26)))
            {
                target.build();
                RefreshPreviews(target);
            }
            if (GUILayout.Button("미리보기 다시 그리기", GUILayout.Height(26)))
                RefreshPreviews(target);
        }
        string chosen = EditorPrefs.GetString(PrefKey(target), "");
        EditorGUILayout.HelpBox("[씬에 적용] = 열린 씬의 창을 이 후보로 교체 (Undo 가능, 씬 저장은 직접). ★ = 마지막으로 적용한 후보", MessageType.None);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        float cellW = Mathf.Max(200f, (position.width - 40f) / Mathf.Max(1, target.candidates.Length));
        float imgH = cellW * PREVIEW_H / PREVIEW_W;
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (var (file, label) in target.candidates)
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(cellW)))
                {
                    string path = $"{target.folder}/{file}.prefab";
                    bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
                    GUILayout.Label((chosen == file ? "★ " : "") + label, EditorStyles.boldLabel);
                    Rect r = GUILayoutUtility.GetRect(cellW - 8, imgH);
                    Texture2D tex = GetPreview(target, file);
                    if (tex != null)
                        GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                    else
                        EditorGUI.HelpBox(r, exists ? "미리보기 없음 → [미리보기 다시 그리기]" : "후보 없음 → [후보 다시 만들기]", MessageType.Info);
                    using (new EditorGUI.DisabledScope(!exists))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("프리팹 보기"))
                                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                            if (GUILayout.Button("씬에 적용"))
                                ApplyToScene(target, file);
                        }
                    }
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    Texture2D GetPreview(Target target, string file)
    {
        string key = $"{target.componentType.Name}/{file}";
        if (previews.TryGetValue(key, out Texture2D tex) && tex != null)
            return tex;
        string png = Path.Combine(PREVIEW_DIR, target.componentType.Name, file + ".png");
        if (!File.Exists(png))
            return null;
        tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(png));
        previews[key] = tex;
        return tex;
    }

    void RefreshPreviews(Target target)
    {
        foreach (var (file, _) in target.candidates)
        {
            string key = $"{target.componentType.Name}/{file}";
            if (previews.TryGetValue(key, out Texture2D old) && old != null)
                DestroyImmediate(old);
            previews.Remove(key);
        }
        RenderPreviews(target);
        Repaint();
    }

    // 후보마다 미리보기 PNG (Library/UiPicker/{타입}/{후보}.png). 반환 = 만든 파일들
    public static List<string> RenderPreviews(Target target)
    {
        var files = new List<string>();
        string dir = Path.Combine(PREVIEW_DIR, target.componentType.Name);
        Directory.CreateDirectory(dir);
        foreach (var (file, _) in target.candidates)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{target.folder}/{file}.prefab");
            if (prefab == null)
                continue;
            Texture2D tex = RenderPrefab(prefab, PREVIEW_W * 2, PREVIEW_H * 2, target.fillSample);
            string png = Path.Combine(dir, file + ".png");
            File.WriteAllBytes(png, tex.EncodeToPNG());
            DestroyImmediate(tex);
            files.Add(Path.GetFullPath(png));
        }
        return files;
    }

    // 미리보기 씬(로비 씬과 별개)에 후보를 놓고 카메라로 찍음
    public static Texture2D RenderPrefab(GameObject prefab, int w, int h, Action<GameObject> fill)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        try
        {
            var camGo = new GameObject("PreviewCam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.2f, 0.26f, 1f); // 로비 배경 대신
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.targetTexture = rt;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.SetActive(true);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            if (scaler != null)
                typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(scaler, null);

            try { fill?.Invoke(go); }
            catch (Exception e) { Debug.LogWarning($"[UiPicker] 예시 데이터 채우기 실패 ({prefab.name}): {e.Message}"); }

            foreach (ThumColorBackdrop b in go.GetComponentsInChildren<ThumColorBackdrop>(true))
                b.Refresh();
            for (int pass = 0; pass < 3; pass++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var lg in go.GetComponentsInChildren<LayoutGroup>(true))
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lg.transform);
                foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
                    t.ForceMeshUpdate(true, true);
            }
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            rt.Release();
            DestroyImmediate(rt);
        }
    }

    // 열린 씬의 창을 후보 복사본으로 교체
    public static void ApplyToScene(Target target, string file)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{target.folder}/{file}.prefab");
        var old = Resources.FindObjectsOfTypeAll(target.componentType).OfType<Component>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(c));
        if (prefab == null || old == null)
        {
            Debug.LogWarning($"[UiPicker] {(prefab == null ? "후보 프리팹" : $"씬의 {target.componentType.Name}")} 없음");
            return;
        }
        GameObject oldGo = old.gameObject;
        Transform parent = oldGo.transform.parent;
        int sibling = oldGo.transform.GetSiblingIndex();
        bool active = oldGo.activeSelf;
        string name = oldGo.name;
        Scene scene = oldGo.scene;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(go, $"UI Picker {file}");
        if (parent != null)
            go.transform.SetParent(parent, false);
        go.transform.SetSiblingIndex(sibling);
        go.name = name;
        go.SetActive(active);
        Undo.DestroyObjectImmediate(oldGo);

        EditorPrefs.SetString(PrefKey(target), file);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Debug.Log($"[UiPicker] {target.componentType.Name} ← {file} 적용 (씬 저장은 직접)");
    }

    public static Target FindTarget(Type type) => TARGETS.FirstOrDefault(t => t.componentType == type);
}
