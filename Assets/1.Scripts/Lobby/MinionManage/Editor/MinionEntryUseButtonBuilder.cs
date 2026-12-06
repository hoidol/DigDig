using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 미니언 관리 화면 칸의 [사용하기](OwnedObject/UseButton, 사용자 UI)·[사용중](OwnedObject/Using) 연결
// UseButton에 Button이 없으면 붙임 (눌림 색 대상 = 하위 Button_01_Blue/Bg 등 첫 Image)
public static class MinionEntryUseButtonBuilder
{
    [MenuItem("Tools/Lobby/Connect Minion Entry Use Button")]
    public static void Connect()
    {
        var entries = Object.FindObjectsByType<Lobby.MinionEntryPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int connected = 0;
        foreach (var entry in entries)
        {
            Transform use = Find(entry.transform, "UseButton");
            if (use == null)
            {
                Debug.LogWarning($"[MinionEntryUseButtonBuilder] {entry.name}: UseButton 없음");
                continue;
            }
            var button = use.GetComponent<Button>();
            if (button == null)
            {
                button = Undo.AddComponent<Button>(use.gameObject);
                button.targetGraphic = use.GetComponentInChildren<Image>(true);
            }
            Undo.RecordObject(entry, "Connect Use Button");
            entry.useButton = button;
            Transform usingTr = use.parent != null ? use.parent.Find("Using") : null;
            if (usingTr != null)
                entry.usingObject = usingTr.gameObject;
            EditorUtility.SetDirty(entry);
            EditorSceneManager.MarkSceneDirty(entry.gameObject.scene);
            connected++;
        }
        Debug.Log($"[MinionEntryUseButtonBuilder] 칸 {connected}/{entries.Length}개 연결 — 씬 저장은 직접");
    }

    static Transform Find(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }
}
