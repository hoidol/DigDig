using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-08) 미니언 제거 환불 삭제 → 제거 버튼(SellMinionButton) 안 환불 칸(RefundPanel)을 지우고
// "제거" 글씨(버튼 안 첫 TMP 글씨)를 버튼 전체 가운데로 되돌림. 만든 뒤 모양은 씬에서 직접 수정, 씬 저장은 직접
public static class SellRefundBuilder
{
    [MenuItem("Tools/InGame/Remove Refund From SellMinionButton")]
    public static void Build()
    {
        var button = Object.FindFirstObjectByType<SellMinionButton>(FindObjectsInactive.Include);
        if (button == null)
        {
            Debug.LogWarning("[SellRefundBuilder] SellMinionButton 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(button.gameObject, "Remove Refund From SellMinionButton");
        var old = button.transform.Find("RefundPanel");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        TMPro.TMP_Text label = null;
        foreach (Transform c in button.transform)
            if (c.GetComponent<TMPro.TMP_Text>() != null) { label = c.GetComponent<TMPro.TMP_Text>(); break; }
        if (label != null)
        {
            Undo.RecordObject(label.rectTransform, "Label Rect");
            Undo.RecordObject(label, "Label");
            var lrt = label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(8f, 6f);
            lrt.offsetMax = new Vector2(-8f, -6f);
            label.enableAutoSizing = true;
            label.fontSizeMax = 36f;
            label.fontSizeMin = 14f;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            EditorUtility.SetDirty(label);
        }
        else
            Debug.LogWarning("[SellRefundBuilder] 버튼 안 \"제거\" 글씨(TMP)를 못 찾음");

        EditorSceneManager.MarkSceneDirty(button.gameObject.scene);
        Selection.activeGameObject = button.gameObject;
        Debug.Log("[SellRefundBuilder] SellMinionButton 환불 칸 삭제, \"제거\" 글씨 가운데로 (씬 저장은 직접)");
    }
}
