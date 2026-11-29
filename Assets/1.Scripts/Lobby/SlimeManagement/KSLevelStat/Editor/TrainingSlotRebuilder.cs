using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-28) 수련 칸을 사용자가 다시 만든 TrainingSlotPanel_T1_1 모양으로 통일
// T1_1: 아이콘(BgPanel/Thum (1)) · DescText · UpgradeButton(라벨 CountText "1/5") · LockPanel/LockText
// 1) T1_1 연결: UpgradeButton에 Button(바탕 Bg) 추가·연결, 칸 루트 클릭·아이콘 클릭 연결 제거 (찍기는 UpgradeButton만)
// 2) 나머지 칸은 T1_1을 복사해 같은 자리(부모·순서·위치·크기·이름)로 바꾸고 LevelStatContainer.slotPanels도 새 칸으로
public static class TrainingSlotRebuilder
{
    [MenuItem("Tools/Lobby/Rebuild Training Slots From T1_1")]
    public static void Rebuild()
    {
        var container = Object.FindFirstObjectByType<LevelStatContainer>(FindObjectsInactive.Include);
        LevelStatSlotPanel tpl = container != null ? container.slotPanels.FirstOrDefault(p => p != null && p.name == "TrainingSlotPanel_T1_1") : null;
        if (tpl == null)
        {
            Debug.LogWarning("[TrainingSlotRebuilder] LevelStatContainer 또는 TrainingSlotPanel_T1_1 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(tpl.gameObject, "Training Slots");
        Undo.RecordObject(container, "Training Slots");
        SetupTemplate(tpl);

        int replaced = 0;
        for (int i = 0; i < container.slotPanels.Length; i++)
        {
            LevelStatSlotPanel old = container.slotPanels[i];
            if (old == null || old == tpl)
                continue;
            var oldRt = (RectTransform)old.transform;
            GameObject go = Object.Instantiate(tpl.gameObject, oldRt.parent);
            Undo.RegisterCreatedObjectUndo(go, "Training Slots");
            go.name = old.name;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = oldRt.anchorMin;
            rt.anchorMax = oldRt.anchorMax;
            rt.pivot = oldRt.pivot;
            rt.anchoredPosition = oldRt.anchoredPosition;
            rt.sizeDelta = oldRt.sizeDelta;
            rt.localScale = oldRt.localScale;
            rt.SetSiblingIndex(oldRt.GetSiblingIndex());
            go.SetActive(old.gameObject.activeSelf);
            container.slotPanels[i] = go.GetComponent<LevelStatSlotPanel>();
            Undo.DestroyObjectImmediate(old.gameObject);
            replaced++;
        }
        EditorUtility.SetDirty(container);
        EditorSceneManager.MarkSceneDirty(container.gameObject.scene);
        Debug.Log($"[TrainingSlotRebuilder] T1_1 연결 + {replaced}칸 교체 (씬 저장은 직접)");
    }

    static void SetupTemplate(LevelStatSlotPanel p)
    {
        Transform t = p.transform;
        // 칸 루트 클릭 → 찍기 연결 제거 (UpgradeButton만 찍음)
        if (t.TryGetComponent(out Button rootButton))
            ClearClick(rootButton);
        Transform thum = t.Find("BgPanel/Thum (1)");
        if (thum != null && thum.TryGetComponent(out Button thumButton))
            ClearClick(thumButton); // 이전 OnClickedDetailInfo(대상 없음)
        p.iconImage = thum != null ? thum.GetComponent<Image>() : null;
        p.descText = t.Find("DescText")?.GetComponent<TMPro.TMP_Text>();
        p.titleText = null;
        p.pointText = null;
        p.totalValueText = null;
        p.highlightObject = null;
        p.selectedPanel = null;
        p.countText = t.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(x => x.name == "CountText");
        p.lockPanel = t.Find("LockPanel")?.gameObject;
        p.lockText = t.Find("LockPanel/LockText")?.GetComponent<TMPro.TMP_Text>();

        Transform up = t.Find("UpgradeButton");
        if (up != null)
        {
            Button b = up.GetComponent<Button>();
            if (b == null)
                b = Undo.AddComponent<Button>(up.gameObject);
            Image bg = up.Find("Bg")?.GetComponent<Image>();
            if (bg != null)
            {
                b.targetGraphic = bg;
                bg.raycastTarget = true;
            }
            ClearClick(b); // 코드(LevelStatSlotPanel)에서 연결
            p.upgradeButton = b;
        }
        EditorUtility.SetDirty(p);
    }

    static void ClearClick(Button b)
    {
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(b.onClick, i);
    }
}
