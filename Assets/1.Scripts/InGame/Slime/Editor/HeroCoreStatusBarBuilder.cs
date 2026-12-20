using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UiKit;

// (2026-12-16 사용자) wave 중 HUD 아이템 줄(HeroCoreStatusBar)을 열린(활성) 씬의 BottomGameCanvas/Panel 아래(HeroSkillHud 바로 뒤)에 만듦 (이미 있으면 지우고 다시)
//   HeroSkillHud 안에 두면 HUD 자동 정렬이 위치를 바꿈 → 밖에 두고 화면 아래 기준 자리 (HUD가 꺼지면 칸 숨김 = HeroCoreStatusBar.followHeroSkillHud)
//   모양 = UI Picker 후보 3(작은 칩 + 아래 막대, 2026-12-16 사용자 결정). 다른 모양은 UI Picker "wave 중 아이템 발동 줄"에서 [씬에 적용]
//   모양·위치·크기는 씬에서 직접 수정
public static class HeroCoreStatusBarBuilder
{
    [MenuItem("Tools/Hero/Add Item Status Bar To Scene")]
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
        Transform panel = hud.transform.parent;
        foreach (Transform old in new[] { panel.Find("ItemStatusBar"), hud.transform.Find("ItemStatusBar") }) // 예전 자리(HUD 안)도 정리
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);

        RectTransform bar = Node(panel, "ItemStatusBar");
        bar.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1); // HUD 위에 그림
        HeroCoreStatusBarCandidates.BuildDefault(bar, HeroCoreStatusBarCandidates.YFor(hud.gameObject.scene.name)); // 3번 칩, 멀티 = 카드 창 위
        Undo.RegisterCreatedObjectUndo(bar.gameObject, "Add Item Status Bar");
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Selection.activeGameObject = bar.gameObject;
        Debug.Log($"[ItemStatusBarBuilder] {hud.gameObject.scene.name}: Panel/ItemStatusBar 만듦 (씬 저장은 직접)");
    }
}
