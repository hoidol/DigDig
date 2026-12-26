using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-24 사용자) 설명처럼 2줄 이상 보여야 하는 글씨를 빼고 UI 글씨 전체에 AutoSize
//   Max = 지금 글씨 크기(이미 AutoSize면 지금 Max), Min = MIN_SIZE, 한 줄 글씨라 줄바꿈 끔
//   대상 = 빌드 씬 전체 + 프로젝트 UI 프리팹(3.Prefabs·Resources·AddressableResources·Lobby, 후보 프리팹 제외)
//   여러 줄로 보는 글씨(건너뜀) = 이름에 Desc/Body/Message 등 · InfoText/ErrorText · 입력칸 · 흐르는 글씨(Scroll) · 글씨에 줄바꿈 · ContentSizeFitter
//     · 줄바꿈 켜짐 + 칸 높이가 글씨 3.5배 이상(문단 칸) · 줄바꿈 켜짐 + 2줄 들어가는 칸 + 지금 글씨가 실제로 여러 줄
//   열려 있는 씬에 저장 안 한 변경이 있으면 적용만 하고 저장 안 함 (결과 창에 표시)
public static class TextAutoSizeApplier
{
    public const float MIN_SIZE = 10f;
    const float MULTI_LINE_HEIGHT_RATIO = 1.8f; // 높이가 글씨 크기의 이 배 이상 + 줄바꿈 켜짐 + 지금 글씨가 여러 줄 = 여러 줄 글씨
    const float PARAGRAPH_HEIGHT_RATIO = 3.5f;  // 높이가 글씨 크기의 이 배 이상 + 줄바꿈 켜짐 = 문단 칸

    static readonly string[] PREFAB_FOLDERS = { "Assets/3.Prefabs", "Assets/Resources", "Assets/AddressableResources", "Assets/Lobby" };
    static readonly string[] MULTI_LINE_NAME_WORDS = { "desc", "body", "message", "explain", "detail", "story", "notice", "content", "policy", "terms", "help", "tooltip",
        "scroll", "marquee", "ticker" }; // 흐르는 글씨(보스 경고 띠 등)는 원래 크기로 흘러야 해서 제외
    static readonly HashSet<string> MULTI_LINE_EXACT_NAMES = new HashSet<string> { "InfoText", "ErrorText" }; // 안내·오류 문장
    const string LOG_PATH = "Temp/TextAutoSizeReport.txt";

    [MenuItem("Tools/UI/Text AutoSize/Preview (All Scenes·Prefabs)")]
    static void Preview() => Run(false);

    [MenuItem("Tools/UI/Text AutoSize/Apply (All Scenes·Prefabs)")]
    static void Apply() => Run(true);

    static bool IsProcessedPrefabPath(string path) =>
        !string.IsNullOrEmpty(path) && !path.Contains("/Candidates/") && PREFAB_FOLDERS.Any(f => path.StartsWith(f + "/"));

    public static void Run(bool apply)
    {
        var log = new StringBuilder();
        int changed = 0, skipped = 0;
        var unsavedScenes = new List<string>();

        // 1) 프리팹
        string[] guids = AssetDatabase.FindAssets("t:Prefab", PREFAB_FOLDERS);
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!IsProcessedPrefabPath(path))
                continue;
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<TextMeshProUGUI>(true) == null)
                continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int c = ProcessRoot(root, path, log, ref skipped, apply, true);
                changed += c;
                if (apply && c > 0)
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // 2) 빌드 씬
        foreach (EditorBuildSettingsScene bs in EditorBuildSettings.scenes)
        {
            if (!bs.enabled || !File.Exists(bs.path))
                continue;
            Scene scene = SceneManager.GetSceneByPath(bs.path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            bool wasDirty = wasOpen && scene.isDirty;
            if (!wasOpen)
                scene = EditorSceneManager.OpenScene(bs.path, OpenSceneMode.Additive);
            int c = 0;
            foreach (GameObject go in scene.GetRootGameObjects())
                c += ProcessRoot(go, bs.path, log, ref skipped, apply, false);
            changed += c;
            if (apply && c > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (wasDirty)
                    unsavedScenes.Add(bs.path);
                else
                    EditorSceneManager.SaveScene(scene);
            }
            if (!wasOpen)
                EditorSceneManager.CloseScene(scene, true);
        }

        if (apply)
            AssetDatabase.SaveAssets();
        string head = $"[TextAutoSize] {(apply ? "적용" : "미리보기")}: 바꿈 {changed} · 여러 줄이라 건너뜀 {skipped}";
        if (unsavedScenes.Count > 0)
            head += $"\n저장 안 한 변경이 있던 씬 = 적용만 하고 저장 안 함: {string.Join(", ", unsavedScenes)}";
        File.WriteAllText(LOG_PATH, head + "\n\n" + log);
        Debug.Log(head + $"\n자세한 목록: {LOG_PATH}");
    }

    static int ProcessRoot(GameObject root, string owner, StringBuilder log, ref int skipped, bool apply, bool isPrefab)
    {
        int changed = 0;
        foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            // 다른 프리팹 안의 글씨 = 그 프리팹에서 처리 (덮어쓰기 안 만듦)
            if (PrefabUtility.IsPartOfPrefabInstance(t))
            {
                string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t);
                if (IsProcessedPrefabPath(src))
                    continue;
            }
            string p = PathOf(t.transform);
            string reason = MultiLineReason(t);
            if (reason != null)
            {
                skipped++;
                log.AppendLine($"건너뜀  {owner} :: {p}  ({reason})");
                continue;
            }
            float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
            if (max <= 0f)
                continue;
            float min = Mathf.Min(MIN_SIZE, max);
            bool same = t.enableAutoSizing && Mathf.Approximately(t.fontSizeMax, max) && Mathf.Approximately(t.fontSizeMin, min)
                && t.textWrappingMode == TextWrappingModes.NoWrap;
            if (same)
                continue;
            changed++;
            log.AppendLine($"바꿈    {owner} :: {p}  (max {max}, min {min})");
            if (!apply)
                continue;
            if (!isPrefab)
                Undo.RecordObject(t, "Text AutoSize");
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            EditorUtility.SetDirty(t);
            if (!isPrefab && PrefabUtility.IsPartOfPrefabInstance(t))
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        return changed;
    }

    // 여러 줄로 보여야 하는 글씨면 이유, 아니면 null
    static string MultiLineReason(TextMeshProUGUI t)
    {
        string lower = t.name.ToLowerInvariant();
        foreach (string w in MULTI_LINE_NAME_WORDS)
            if (lower.Contains(w))
                return $"이름 {w}";
        if (MULTI_LINE_EXACT_NAMES.Contains(t.name))
            return "안내·오류 문장";
        if (t.GetComponentInParent<TMP_InputField>(true) != null)
            return "입력칸";
        string text = t.text ?? "";
        if (text.Contains("\n") || text.Contains("\\n") || text.Contains("<br"))
            return "글씨에 줄바꿈";
        if (t.GetComponent<ContentSizeFitter>() != null)
            return "ContentSizeFitter";
        float size = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
        Rect rect = ((RectTransform)t.transform).rect;
        if (t.textWrappingMode == TextWrappingModes.NoWrap || size <= 0f || rect.height < size * MULTI_LINE_HEIGHT_RATIO)
            return null;
        // 글씨 여러 줄이 들어갈 큰 칸 = 문단용 (튜토리얼 말풍선 등)
        if (rect.height >= size * PARAGRAPH_HEIGHT_RATIO)
            return $"큰 칸 높이 {rect.height:0}";
        // 2줄은 들어가는 칸 + 지금 글씨가 실제로 두 줄 이상으로 넘어감 = 여러 줄 글씨 (버튼 글씨 같은 한 줄은 적용)
        if (!string.IsNullOrEmpty(text) && rect.width > 1f)
        {
            float oldSize = t.fontSize;
            bool oldAuto = t.enableAutoSizing;
            t.enableAutoSizing = false;
            t.fontSize = size;
            float textH = t.GetPreferredValues(text, rect.width, 0f).y;
            float lineH = t.GetPreferredValues("가", rect.width, 0f).y;
            t.fontSize = oldSize;
            t.enableAutoSizing = oldAuto;
            if (lineH > 0f && textH > lineH * 1.5f)
                return $"지금 글씨가 여러 줄 (높이 {rect.height:0})";
        }
        return null;
    }

    static string PathOf(Transform tr)
    {
        string p = tr.name;
        while (tr.parent != null)
        {
            tr = tr.parent;
            p = tr.name + "/" + p;
        }
        return p;
    }
}
