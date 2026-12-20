using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-20 사용자) 아이템 줄(HeroCoreStatusBar, 씬 이름 ItemStatusBar) 칸 크기 1.3배(width·height, scale 아님) + 왼쪽 여백 + 설명 말풍선 연결
//   열린 씬 전부(SingleGameUI / MultiGameUI, InGame과 같이 열려 있어도 됨)의 아이템 줄. 칸 템플릿(ItemSlot_Template)과 그 안 그림·글씨 크기·위치·글씨 크기를 1.3배
//   이미 키운 칸(가로 > 110)은 다시 키우지 않음. 말풍선이 없으면 Tools/Hero/Add Item Info Tooltip To Scene과 같게 만들어 연결
public static class HeroCoreStatusBarResizeBuilder
{
    const float MUL = 1.3f;
    const float LEFT_MARGIN = 24f;

    [MenuItem("Tools/Hero/Item Status Bar - Size x1.3 + Margin + Tooltip")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[ItemBarResize] 플레이 중에는 씬 수정이 저장되지 않음 → 플레이를 멈추고 실행");
            return;
        }
        var needTooltip = new System.Collections.Generic.HashSet<Scene>();
        int done = 0;
        foreach (var bar in Object.FindObjectsByType<HeroCoreStatusBar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Scene scene = bar.gameObject.scene;
            if (!scene.IsValid() || bar.slotTemplate == null)
                continue;
            var slotRt = (RectTransform)bar.slotTemplate.transform;
            var barRt = (RectTransform)bar.transform;
            if (slotRt.sizeDelta.x <= 110f)
            {
                ScaleTree(slotRt, true);
                Undo.RecordObject(barRt, "Item Bar Size");
                barRt.sizeDelta *= MUL;
                var lg = bar.GetComponent<HorizontalOrVerticalLayoutGroup>();
                if (lg != null)
                {
                    Undo.RecordObject(lg, "Item Bar Size");
                    lg.spacing *= MUL;
                }
            }
            if (barRt.anchorMin.x == 0f && barRt.anchoredPosition.x < LEFT_MARGIN && !bar.breaktimeOnly)
            {
                Undo.RecordObject(barRt, "Item Bar Margin");
                barRt.anchoredPosition = new Vector2(LEFT_MARGIN, barRt.anchoredPosition.y);
            }
            if (bar.tooltip == null)
                needTooltip.Add(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            done++;
            Debug.Log($"[ItemBarResize] {scene.name}/{bar.name}: 칸 {slotRt.sizeDelta}, 줄 위치 {barRt.anchoredPosition}");
        }
        Scene active = EditorSceneManager.GetActiveScene();
        foreach (Scene scene in needTooltip)
        {
            EditorSceneManager.SetActiveScene(scene);
            HeroCoreStatusTooltipBuilder.AddTooltip(); // 말풍선 만들고 그 씬의 모든 줄에 연결 (활성 씬 기준)
        }
        EditorSceneManager.SetActiveScene(active);
        Debug.Log($"[ItemBarResize] 아이템 줄 {done}개 처리, 말풍선 새로 연결 {needTooltip.Count}개 씬 (씬 저장은 직접)");
    }

    // (2026-12-20 사용자) 칸 크기 80%로 줄이기 (지금 크기 기준 ×0.8, 칸 안 그림·글씨·줄 높이·간격도 같이). 누를 때마다 다시 줄어듦 → 한 번만
    [MenuItem("Tools/Hero/Item Status Bar - Size x0.8")]
    public static void Shrink()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[ItemBarResize] 플레이 중에는 씬 수정이 저장되지 않음 → 플레이를 멈추고 실행");
            return;
        }
        int done = 0;
        foreach (var bar in Object.FindObjectsByType<HeroCoreStatusBar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!bar.gameObject.scene.IsValid() || bar.slotTemplate == null)
                continue;
            ScaleBar(bar, 0.8f);
            EditorSceneManager.MarkSceneDirty(bar.gameObject.scene);
            done++;
            Debug.Log($"[ItemBarResize] {bar.gameObject.scene.name}/{bar.name}: 칸 {((RectTransform)bar.slotTemplate.transform).sizeDelta}");
        }
        Debug.Log($"[ItemBarResize] ×0.8 아이템 줄 {done}개 (씬 저장은 직접)");
    }

    static void ScaleBar(HeroCoreStatusBar bar, float mul)
    {
        var barRt = (RectTransform)bar.transform;
        ScaleTree((RectTransform)bar.slotTemplate.transform, true, mul);
        Undo.RecordObject(barRt, "Item Bar Size");
        barRt.sizeDelta *= mul;
        var lg = bar.GetComponent<HorizontalOrVerticalLayoutGroup>();
        if (lg != null)
        {
            Undo.RecordObject(lg, "Item Bar Size");
            lg.spacing *= mul;
        }
    }

    static void ScaleTree(RectTransform rt, bool root, float mul = MUL)
    {
        Undo.RecordObject(rt, "Item Slot Size");
        Vector2 size = rt.sizeDelta;
        // 늘어나는(stretch) 축은 부모를 따라가므로 그대로, 고정 축만 키움
        if (root || rt.anchorMin.x == rt.anchorMax.x) size.x *= mul;
        if (root || rt.anchorMin.y == rt.anchorMax.y) size.y *= mul;
        rt.sizeDelta = size;
        if (!root)
            rt.anchoredPosition *= mul;
        var tmp = rt.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            Undo.RecordObject(tmp, "Item Slot Size");
            tmp.fontSize *= mul;
            tmp.fontSizeMin *= mul;
            tmp.fontSizeMax *= mul;
        }
        foreach (Transform c in rt)
            if (c is RectTransform crt)
                ScaleTree(crt, false, mul);
    }
}
