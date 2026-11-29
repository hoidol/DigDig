using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-11-28) 미니언 정보 창 [사용중] 표시 연결: MinionInfoCanvas 아래 Buttons/Using (사용자 UI)
public static class MinionInfoUsingBuilder
{
    [MenuItem("Tools/Lobby/Connect Minion Info Using")]
    public static void Connect()
    {
        var info = Object.FindFirstObjectByType<Lobby.MinionInfoCanvas>(FindObjectsInactive.Include);
        if (info == null)
        {
            Debug.LogWarning("[MinionInfoUsingBuilder] MinionInfoCanvas가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Transform buttons = info.equiptButton != null ? info.equiptButton.transform.parent : null;
        Transform use = buttons != null ? buttons.Find("Using") : null;
        if (use == null)
        {
            Debug.LogWarning("[MinionInfoUsingBuilder] EquiptButton 옆 Using 오브젝트가 없음");
            return;
        }
        Undo.RecordObject(info, "Connect Using");
        info.usingObject = use.gameObject;
        EditorUtility.SetDirty(info);
        EditorSceneManager.MarkSceneDirty(info.gameObject.scene);
        Debug.Log("[MinionInfoUsingBuilder] usingObject 연결 (씬 저장은 직접)");
    }
}
