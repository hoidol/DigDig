using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-22 사용자) 상점 패키지 탭(첫 화면) 맨 아래 = 에너지 줄(매일) 아래에 [구매 복원] 글씨 버튼 (심플: 밑줄 글씨 한 줄)
//   Package_Scroll/Contents/RestorePurchasesRow(RestorePurchasesButton, iOS·에디터만 보임)/Text
//   글씨 모양 = EnergyRow 칸의 Text_Desc 복사. 다시 실행하면 지우고 새로. 이후 모양은 씬에서 직접 수정
public static class RestorePurchasesButtonBuilder
{
    const string ROW_NAME = "RestorePurchasesRow";
    const float ROW_H = 110f;

    [MenuItem("Tools/Lobby/Add Restore Purchases Button To Shop")]
    public static void Build()
    {
        ShopCanvas shop = Object.FindFirstObjectByType<ShopCanvas>(FindObjectsInactive.Include);
        Transform contents = shop != null
            ? shop.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Package_Scroll")?.Find("Contents")
            : null;
        if (contents == null)
        {
            Debug.LogWarning("[RestorePurchasesButtonBuilder] ShopCanvas/…/Package_Scroll/Contents가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Transform old = contents.Find(ROW_NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        Transform energyRow = contents.Find("EnergyRow");
        TMP_Text srcText = (energyRow != null ? energyRow : contents).GetComponentsInChildren<TMP_Text>(true)
            .FirstOrDefault(t => t.name == "Text_Desc") ?? contents.GetComponentInChildren<TMP_Text>(true);
        float width = energyRow != null ? ((RectTransform)energyRow).sizeDelta.x : 1120f;

        var row = new GameObject(ROW_NAME, typeof(RectTransform), typeof(LayoutElement), typeof(RestorePurchasesButton));
        Undo.RegisterCreatedObjectUndo(row, "Restore Purchases Button");
        var rowRt = (RectTransform)row.transform;
        rowRt.SetParent(contents, false);
        rowRt.SetAsLastSibling(); // 에너지 줄(매일) 아래
        rowRt.sizeDelta = new Vector2(width, ROW_H);
        var le = row.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = ROW_H;
        le.preferredWidth = width;

        TMP_Text text;
        if (srcText != null)
        {
            text = Object.Instantiate(srcText, rowRt);
            foreach (TranslateText old2 in text.GetComponents<TranslateText>())
                Object.DestroyImmediate(old2);
        }
        else
            text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        text.name = "Text";
        text.gameObject.SetActive(true);
        var tRt = text.rectTransform;
        tRt.SetParent(rowRt, false);
        tRt.anchorMin = tRt.anchorMax = tRt.pivot = new Vector2(0.5f, 0.5f);
        tRt.anchoredPosition = Vector2.zero;
        tRt.sizeDelta = new Vector2(420f, 70f);
        tRt.localScale = Vector3.one;
        text.text = "구매 복원";
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = false;
        text.fontSize = 36f;
        text.fontStyle |= FontStyles.Underline;
        text.color = new Color(1f, 1f, 1f, 0.8f);
        text.raycastTarget = true;
        var tt = text.gameObject.AddComponent<TranslateText>();
        tt.text = text;
        tt.key = "Restore_Button";
        tt.formatArg = "";

        var button = text.gameObject.AddComponent<Button>();
        button.targetGraphic = text;
        button.transition = Selectable.Transition.ColorTint;
        row.GetComponent<RestorePurchasesButton>().button = button;

        EditorUtility.SetDirty(row);
        EditorSceneManager.MarkSceneDirty(shop.gameObject.scene);
        Debug.Log("[RestorePurchasesButtonBuilder] 상점 패키지 탭 맨 아래 [구매 복원] 추가");
    }
}
