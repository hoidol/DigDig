using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 미니언 제거 버튼(SellMinionButton) 안에 환불량 "[주사위 코인 그림] +N"을 실제 오브젝트로 만들고 연결 (CLAUDE.md "UI 작성 규칙")
// "제거" 글씨(Text (TMP))는 위쪽으로 작게, 아래쪽에 RefundPanel(가로 줄: DiceIcon + RefundText). 이미 RefundPanel이 있으면 지우고 새로
// 주사위 그림 = 하단 DiceCoinPanel의 그림. 만든 뒤 모양·위치는 씬에서 직접 수정, 씬 저장은 직접
public static class SellRefundBuilder
{
    [MenuItem("Tools/InGame/Add Refund To SellMinionButton")]
    public static void Build()
    {
        var button = Object.FindFirstObjectByType<SellMinionButton>(FindObjectsInactive.Include);
        if (button == null)
        {
            Debug.LogWarning("[SellRefundBuilder] SellMinionButton 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(button.gameObject, "Add Refund To SellMinionButton");
        var old = button.transform.Find("RefundPanel");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        // "제거" 글씨: 위쪽 55%, 작게
        TMPro.TMP_Text label = null;
        foreach (Transform c in button.transform)
            if (c.GetComponent<TMPro.TMP_Text>() != null) { label = c.GetComponent<TMPro.TMP_Text>(); break; }
        if (label != null)
        {
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0.45f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.offsetMin = new Vector2(6f, 0f);
            lrt.offsetMax = new Vector2(-6f, -10f);
            label.enableAutoSizing = true;
            label.fontSizeMax = 28f;
            label.fontSizeMin = 14f;
            label.alignment = TMPro.TextAlignmentOptions.Center;
        }

        // 환불 줄: 아래쪽 45%
        var panel = new GameObject("RefundPanel", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(panel, "RefundPanel");
        var prt = (RectTransform)panel.transform;
        prt.SetParent(button.transform, false);
        prt.anchorMin = new Vector2(0f, 0f);
        prt.anchorMax = new Vector2(1f, 0.45f);
        prt.offsetMin = new Vector2(6f, 12f);
        prt.offsetMax = new Vector2(-6f, 0f);
        var layout = panel.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 4f;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var icon = new GameObject("DiceIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        icon.transform.SetParent(prt, false);
        ((RectTransform)icon.transform).sizeDelta = new Vector2(38f, 38f);
        var img = icon.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        var dicePanel = Object.FindFirstObjectByType<DiceCoinPanel>(FindObjectsInactive.Include);
        Image diceImg = null;
        if (dicePanel != null)
            foreach (var i in dicePanel.GetComponentsInChildren<Image>(true))
                if (i.gameObject != dicePanel.gameObject && i.sprite != null) { diceImg = i; break; }
        if (diceImg != null)
            img.sprite = diceImg.sprite;
        else
            Debug.LogWarning("[SellRefundBuilder] DiceCoinPanel 그림을 못 찾음 → DiceIcon 그림을 직접 넣을 것");

        var textGo = new GameObject("RefundText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        textGo.transform.SetParent(prt, false);
        ((RectTransform)textGo.transform).sizeDelta = new Vector2(56f, 44f);
        var text = textGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (label != null)
        {
            text.font = label.font;
            text.fontSharedMaterial = label.fontSharedMaterial;
            text.color = label.color;
        }
        text.text = "+1";
        text.enableAutoSizing = true;
        text.fontSizeMax = 34f;
        text.fontSizeMin = 14f;
        text.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;

        Undo.RecordObject(button, "Connect Refund");
        button.refundPanel = panel;
        button.refundText = text;
        EditorUtility.SetDirty(button);
        EditorSceneManager.MarkSceneDirty(button.gameObject.scene);
        Selection.activeGameObject = panel;
        Debug.Log("[SellRefundBuilder] SellMinionButton/RefundPanel 만듦 (씬 저장은 직접)");
    }
}
