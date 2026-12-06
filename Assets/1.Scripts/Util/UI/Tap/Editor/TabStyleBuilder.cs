using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 탭 버튼 모양 통일: ShopCanvas PackageCategoryButton의 Tab_03(Normal_01 항상 + Focus = 선택된 탭)을
//   상점 탭 버튼·HeroManagementCanvas 탭 버튼(TapButton 전부)에 복사하고 focusObject 연결, 버튼 Image는 투명(누르는 판정만).
//   이미 Tab_03이 있는 버튼은 focusObject 연결만. Tab_03 모양을 고치면 원본(PackageCategoryButton) 고치고 다른 버튼의 Tab_03을 지운 뒤 다시 실행.
public static class TabStyleBuilder
{
    const string SOURCE_NAME = "PackageCategoryButton";
    const string TAB_NAME = "Tab_03";

    [MenuItem("Tools/Lobby/Apply Tab_03 To Tab Buttons")]
    public static void Apply()
    {
        TapButton[] buttons = Resources.FindObjectsOfTypeAll<TapButton>()
            .Where(b => b.gameObject.scene.IsValid()).ToArray();
        TapButton source = buttons.FirstOrDefault(b => b.name == SOURCE_NAME);
        Transform sourceTab = source != null ? source.transform.Find(TAB_NAME) : null;
        if (sourceTab == null)
        {
            Debug.LogWarning($"[TabStyle] {SOURCE_NAME}/{TAB_NAME}을(를) 찾지 못했습니다. Lobby 씬을 열고 실행하세요.");
            return;
        }

        int count = 0;
        foreach (TapButton btn in buttons)
        {
            Transform tab = btn.transform.Find(TAB_NAME);
            if (tab == null)
            {
                GameObject copy = Object.Instantiate(sourceTab.gameObject, btn.transform, false);
                copy.name = TAB_NAME;
                Undo.RegisterCreatedObjectUndo(copy, "Apply Tab_03");
                tab = copy.transform;
                tab.SetSiblingIndex(0); // 글씨 뒤
                RectTransform rt = (RectTransform)tab;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                StretchChild(tab, "Normal_01");
                StretchChild(tab, "Focus");
            }
            Transform focus = tab.Find("Focus");
            Undo.RecordObject(btn, "Apply Tab_03");
            btn.focusObject = focus != null ? focus.gameObject : null;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                Undo.RecordObject(img, "Apply Tab_03");
                img.color = Color.clear;
                img.raycastTarget = true;
            }
            if (focus != null)
                focus.gameObject.SetActive(false);
            EditorUtility.SetDirty(btn);
            EditorSceneManager.MarkSceneDirty(btn.gameObject.scene);
            count++;
        }
        Debug.Log($"[TabStyle] 탭 버튼 {count}개에 Tab_03 적용");
    }

    static void StretchChild(Transform tab, string name)
    {
        RectTransform rt = tab.Find(name) as RectTransform;
        if (rt == null)
            return;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
