using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UiKit;

// (2026-12-16 사용자) wave 중 HUD 아이템 줄(ItemStatusBar)을 열린(활성) 씬의 HeroSkillHud 아래에 만듦 (이미 있으면 지우고 다시)
//   모양 = UI Picker 후보 3(작은 칩 + 아래 막대, 2026-12-16 사용자 결정). 다른 모양은 UI Picker "wave 중 아이템 발동 줄"에서 [씬에 적용]
//   모양·위치·크기는 씬에서 직접 수정
public static class ItemStatusBarBuilder
{
    [MenuItem("Tools/Hero/Add Item Status Bar To HeroSkillHud")]
    public static void Build()
    {
        HeroSkillHud hud = null;
        foreach (HeroSkillHud h in Object.FindObjectsByType<HeroSkillHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (h.gameObject.scene == EditorSceneManager.GetActiveScene())
                hud = h;
        if (hud == null)
        {
            EditorUtility.DisplayDialog("Item Status Bar", "열린(활성) 씬에 HeroSkillHud가 없어요. SingleGameUI 또는 MultiGameUI 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        ClearCache();
        Transform old = hud.transform.Find("ItemStatusBar");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        RectTransform bar = Node(hud.transform, "ItemStatusBar");
        ItemStatusBarCandidates.BuildDefault(bar, ItemStatusBarCandidates.YFor(hud.gameObject.scene.name)); // 3번 칩, 멀티 = 카드 창 위
        Undo.RegisterCreatedObjectUndo(bar.gameObject, "Add Item Status Bar");
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Selection.activeGameObject = bar.gameObject;
        Debug.Log($"[ItemStatusBarBuilder] {hud.gameObject.scene.name}: HeroSkillHud/ItemStatusBar 만듦 (씬 저장은 직접)");
    }
}
