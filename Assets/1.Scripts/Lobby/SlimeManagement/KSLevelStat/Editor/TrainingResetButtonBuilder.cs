using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 수련 탭 TrainingResetButton(사용자가 씬에 추가) → LevelStatContainer.OnClickedReset (확인 팝업 후 초기화)
//   버튼 글씨 = 번역 Training_Reset, TrainingText = 번역 Training_Desc
public static class TrainingResetButtonBuilder
{
    [MenuItem("Tools/Lobby/Connect Training Reset Button")]
    public static void Run()
    {
        LevelStatContainer container = Resources.FindObjectsOfTypeAll<LevelStatContainer>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        Transform root = container != null ? container.transform : null;
        Transform btnTr = root != null ? root.Find("TrainingResetButton") : null;
        if (btnTr == null)
        {
            Debug.LogWarning("[TrainingReset] TrainingContainer/TrainingResetButton 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(btnTr.gameObject, "Training Reset");
        Button b = btnTr.GetComponent<Button>() ?? Undo.AddComponent<Button>(btnTr.gameObject);
        Graphic target = btnTr.GetComponent<Graphic>() ?? btnTr.GetComponentsInChildren<Image>(true).FirstOrDefault();
        if (target != null)
        {
            b.targetGraphic = target;
            target.raycastTarget = true;
        }
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(b.onClick, i);
        UnityEventTools.AddVoidPersistentListener(b.onClick, container.OnClickedReset);
        EditorUtility.SetDirty(b);

        SetKey(btnTr.GetComponentInChildren<TMP_Text>(true), "Training_Reset", "초기화");
        SetKey(root.Find("TrainingText")?.GetComponent<TMP_Text>(), "Training_Desc", null);
        EditorSceneManager.MarkSceneDirty(container.gameObject.scene);
        Debug.Log($"[TrainingReset] 연결 완료 (누르는 그림 = {(target != null ? target.name : "없음")})");
    }

    static void SetKey(TMP_Text text, string key, string kr)
    {
        if (text == null)
            return;
        TranslateText tt = text.GetComponent<TranslateText>() ?? Undo.AddComponent<TranslateText>(text.gameObject);
        tt.key = key;
        tt.formatArg = null;
        if (kr != null)
            text.text = kr;
        EditorUtility.SetDirty(tt);
        EditorUtility.SetDirty(text);
    }
}
