using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-20 사용자) 열린 씬의 WaveTimerPanel에 wave 종류 아이콘 연결: 일반 = UI_Play_Skull_01, 엘리트(보스) = UI_Play_Skull_04 (2.Sprites/Icons)
// 아이콘 Image = WaveTimerPanel(또는 timeRoot) 아래 이름에 "Icon"이 들어간 Image (이미 연결돼 있으면 그대로)
public static class WaveTimerIconBuilder
{
    const string NORMAL = "Assets/2.Sprites/Icons/UI_Play_Skull_01.png";
    const string ELITE = "Assets/2.Sprites/Icons/UI_Play_Skull_04.png";

    [MenuItem("Tools/InGame/Set Wave Timer Icons")]
    public static void Apply()
    {
        var normal = AssetDatabase.LoadAssetAtPath<Sprite>(NORMAL);
        var elite = AssetDatabase.LoadAssetAtPath<Sprite>(ELITE);
        if (normal == null || elite == null)
        {
            Debug.LogWarning("[WaveTimerIconBuilder] 아이콘 그림 없음: " + NORMAL + " / " + ELITE);
            return;
        }
        var panels = Object.FindObjectsByType<WaveTimerPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (panels.Length == 0)
        {
            Debug.LogWarning("[WaveTimerIconBuilder] 열린 씬에 WaveTimerPanel 없음");
            return;
        }
        foreach (var p in panels)
        {
            Undo.RecordObject(p, "Wave Timer Icons");
            if (p.icon == null)
                p.icon = FindIcon(p.timeRoot != null ? p.timeRoot.transform : p.transform) ?? FindIcon(p.transform);
            p.normalIcon = normal;
            p.eliteIcon = elite;
            if (p.icon != null)
            {
                Undo.RecordObject(p.icon, "Wave Timer Icons");
                p.icon.sprite = normal;
                EditorUtility.SetDirty(p.icon);
            }
            else
                Debug.LogWarning($"[WaveTimerIconBuilder] {p.name}: 이름에 Icon이 들어간 Image를 못 찾음 → WaveTimerPanel.icon 직접 연결 필요", p);
            EditorUtility.SetDirty(p);
            EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
            Debug.Log($"[WaveTimerIconBuilder] {p.gameObject.scene.name}/{p.name} icon = {(p.icon != null ? p.icon.name : "없음")}");
        }
    }

    static Image FindIcon(Transform root)
    {
        foreach (var img in root.GetComponentsInChildren<Image>(true))
            if (img.name.Contains("Icon"))
                return img;
        return null;
    }
}
