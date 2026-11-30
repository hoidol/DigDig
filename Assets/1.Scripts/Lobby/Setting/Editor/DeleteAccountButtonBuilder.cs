using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-30) 설정 창 [계정 삭제] 버튼: SettingCanvas/Panel/Bg/LoginStatePanel/DeleteAccountButton
// 모양 = Privacy 글씨(Text_Privacy (1)) 복사 + 붉은 밑줄 글씨, 자리 = Player ID 줄 아래. 이후 위치·모양은 씬에서 직접 수정
public static class DeleteAccountButtonBuilder
{
    const string NAME = "DeleteAccountButton";

    [MenuItem("Tools/Lobby/Add Delete Account Button To SettingCanvas")]
    public static void Build()
    {
        var setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        if (setting == null || setting.loginStatePanel == null)
        {
            Debug.LogWarning("[DeleteAccountButtonBuilder] SettingCanvas(LoginStatePanel 연결)가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Transform panel = setting.loginStatePanel.transform;
        Transform old = panel.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject); // 다시 실행 = 새로

        Transform source = panel.parent.Find("Text_Privacy (1)");
        GameObject go;
        if (source != null)
        {
            go = Object.Instantiate(source.gameObject, panel);
        }
        else
        {
            go = new GameObject(NAME, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(panel, false);
        }
        go.name = NAME;
        Undo.RegisterCreatedObjectUndo(go, "Add Delete Account Button");

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(360f, 46f);
        rt.anchoredPosition = new Vector2(0f, -138f); // Player ID 줄(y -85) 아래
        rt.localScale = Vector3.one;

        TMP_Text text = go.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = "계정 삭제";
            text.color = new Color32(0xE0, 0x6A, 0x5E, 0xFF);
            text.fontStyle |= FontStyles.Underline;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = true;
        }

        var tt = go.GetComponentInChildren<TranslateText>(true);
        if (tt == null && text != null)
            tt = text.gameObject.AddComponent<TranslateText>();
        if (tt != null)
        {
            tt.text = text;
            tt.key = "Setting_DeleteAccount";
            tt.formatArg = "";
        }

        // 복사한 글씨에 붙어 있던 버튼 동작은 지우고 새로
        foreach (var b in go.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(b);
        var button = go.AddComponent<Button>();
        button.targetGraphic = text;
        button.transition = Selectable.Transition.ColorTint;

        Undo.RecordObject(setting, "Connect Delete Account Button");
        setting.deleteAccountButton = button;
        EditorUtility.SetDirty(setting);
        EditorSceneManager.MarkSceneDirty(setting.gameObject.scene);
        Debug.Log("[DeleteAccountButtonBuilder] LoginStatePanel/DeleteAccountButton 생성·연결");
    }
}
