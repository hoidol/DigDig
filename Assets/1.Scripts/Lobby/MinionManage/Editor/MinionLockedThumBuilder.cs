using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 미니언 관리 화면 칸: 잠김 표시(UnownObject = lockedObject) 아래에 미니언 그림 Thum(검은색) 추가 → lockedThumImage 연결
//   그림 자리·크기 = OwnedObject/Thum 복사, 자물쇠 아이콘보다 뒤(첫 자식). 구매 표시 BuyableObject는 삭제 (구매는 상점에서)
public static class MinionLockedThumBuilder
{
    [MenuItem("Tools/Lobby/Add Locked Thum To Minion Entries")]
    public static void Build()
    {
        var entries = Object.FindObjectsByType<Lobby.MinionEntryPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (entries.Length == 0)
        {
            Debug.LogWarning("[MinionLockedThumBuilder] MinionEntryPanel이 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        int made = 0, removed = 0;
        foreach (var entry in entries)
        {
            Transform buyable = entry.transform.Find("BuyableObject");
            if (buyable != null)
            {
                Undo.DestroyObjectImmediate(buyable.gameObject);
                removed++;
            }
            if (entry.lockedObject == null)
                continue;
            Transform locked = entry.lockedObject.transform;
            Transform thum = locked.Find("Thum");
            if (thum == null)
            {
                Image src = entry.minionPanel != null ? entry.minionPanel.thumImge : null;
                GameObject go = src != null ? Object.Instantiate(src.gameObject, locked) : new GameObject("Thum", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(go, "Add Locked Thum");
                go.name = "Thum";
                go.transform.SetParent(locked, false);
                if (src != null)
                {
                    var rt = (RectTransform)go.transform;
                    var srcRt = (RectTransform)src.transform;
                    rt.anchorMin = srcRt.anchorMin;
                    rt.anchorMax = srcRt.anchorMax;
                    rt.pivot = srcRt.pivot;
                    rt.sizeDelta = srcRt.sizeDelta;
                    rt.position = srcRt.position; // 원본이 다른 부모(ThumBg) 아래여도 같은 자리
                }
                foreach (Transform child in go.transform)
                    Undo.DestroyObjectImmediate(child.gameObject);
                go.transform.SetAsFirstSibling();
                thum = go.transform;
                made++;
            }
            var img = thum.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            Undo.RecordObject(entry, "Connect Locked Thum");
            entry.lockedThumImage = img;
            EditorUtility.SetDirty(entry);
            EditorSceneManager.MarkSceneDirty(entry.gameObject.scene);
        }
        Debug.Log($"[MinionLockedThumBuilder] 칸 {entries.Length}개: 잠김 Thum 새로 {made}, BuyableObject 삭제 {removed} — 씬 저장은 직접");
    }
}
