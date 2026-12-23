using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-23 사용자) 왼쪽 하단 아주 작은 버전 글씨(VersionLabel) = 열린 씬의 TitleCanvas(Title) · SettingCanvas(Lobby)에 추가
//   다시 실행하면 지우고 새로. 글꼴은 그 캔버스 안 글씨의 것을 따름. 이후 위치·크기·색은 씬에서 직접 수정
public static class VersionLabelBuilder
{
    const string NAME = "VersionLabel";
    const float FONT_SIZE = 20f;
    static readonly Vector2 OFFSET = new Vector2(24f, 16f);
    static readonly Color COLOR = new Color(1f, 1f, 1f, 0.45f);

    [MenuItem("Tools/UI/Add Version Label To Open Scene")]
    public static void Build()
    {
        int added = 0;
        var setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        if (setting != null && Add(setting.transform))
            added++;
        var title = Object.FindFirstObjectByType<TitleManager>(FindObjectsInactive.Include);
        if (title != null)
        {
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.isRootCanvas && c.name == "TitleCanvas" && Add(c.transform))
                    added++;
            }
        }
        if (added == 0)
            Debug.LogWarning("[VersionLabelBuilder] TitleCanvas(Title 씬) · SettingCanvas(Lobby 씬)가 열린 씬에 없음");
    }

    static bool Add(Transform parent)
    {
        Transform old = parent.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        var go = new GameObject(NAME, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Version Label");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.SetAsLastSibling();

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = OFFSET;
        rt.sizeDelta = new Vector2(600f, 30f);

        var text = go.AddComponent<TextMeshProUGUI>();
        TMP_Text src = parent.GetComponentInChildren<TMP_Text>(true);
        if (src != null && src != text)
        {
            text.font = src.font;
            text.fontSharedMaterial = src.font != null ? src.font.material : src.fontSharedMaterial;
        }
        text.fontSize = FONT_SIZE;
        text.color = COLOR;
        text.alignment = TextAlignmentOptions.BottomLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = $"v{PlayerSettings.bundleVersion} | Data -";

        var label = go.AddComponent<VersionLabel>();
        label.text = text;

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[VersionLabelBuilder] {parent.name}/{NAME} 추가");
        return true;
    }
}
