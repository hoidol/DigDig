using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-11-28) 미니언 관리 화면 PresetButtons(사용자 UI) 연결: 형제 순서대로 presetIdx 0,1,2…, 번호 글씨(TMP) 연결,
// 투명한 버튼 바탕(bgImage)은 연결 해제(선택 표시는 글씨 색), 선택 글씨 색 = 지금 1번 글씨에 칠해 둔 주황
public static class MinionPresetButtonBuilder
{
    [MenuItem("Tools/Lobby/Connect Minion Preset Buttons")]
    public static void Connect()
    {
        var buttons = Object.FindObjectsByType<Lobby.MinionPresetButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (buttons.Length == 0)
        {
            Debug.LogWarning("[MinionPresetButtonBuilder] MinionPresetButton이 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        System.Array.Sort(buttons, (a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
        string log = "";
        for (int i = 0; i < buttons.Length; i++)
        {
            var b = buttons[i];
            Undo.RecordObject(b, "Connect Preset Buttons");
            b.presetIdx = i;
            b.bgImage = null;
            b.numberText = null;
            b.numberTmp = b.GetComponentInChildren<TMPro.TMP_Text>(true);
            EditorUtility.SetDirty(b);
            log += $"{b.name}={i} ";
            EditorSceneManager.MarkSceneDirty(b.gameObject.scene);
        }
        Debug.Log($"[MinionPresetButtonBuilder] {log}(씬 저장은 직접)");
    }
}
