using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-05) 로비 미니언 관리 화면 칸(MinionEntryPanel)마다 캐릭터 특징 작은 글씨(RoleText)를 만들어 roleText에 연결
// 칸 위쪽 가장자리, 상태(보유·잠김)와 상관없이 보임. 이미 있으면 연결만. 모양·위치는 씬에서 직접 수정
public static class MinionRoleTextBuilder
{
    const string NAME = "RoleText";

    [MenuItem("Tools/Lobby/Add Minion Role Text To Entries")]
    public static void Build()
    {
        var entries = Object.FindObjectsByType<Lobby.MinionEntryPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (entries.Length == 0)
        {
            Debug.LogWarning("[MinionRoleTextBuilder] MinionEntryPanel이 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        int made = 0;
        foreach (var entry in entries)
        {
            Transform existing = entry.transform.Find(NAME);
            TMP_Text text = existing != null ? existing.GetComponent<TMP_Text>() : null;
            if (text == null)
            {
                TMP_Text fontSource = entry.unlockLevelText != null ? entry.unlockLevelText : entry.GetComponentInChildren<TMP_Text>(true);
                var go = new GameObject(NAME, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Add RoleText");
                go.transform.SetParent(entry.transform, false);
                go.transform.SetAsLastSibling();
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -4f);
                rt.sizeDelta = new Vector2(-16f, 24f);
                text = go.AddComponent<TextMeshProUGUI>();
                if (fontSource != null)
                {
                    text.font = fontSource.font;
                    text.fontSharedMaterial = fontSource.fontSharedMaterial;
                }
                text.fontSize = 20f;
                text.enableAutoSizing = true;
                text.fontSizeMin = 12f;
                text.fontSizeMax = 20f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(1f, 0.92f, 0.7f, 0.95f);
                text.raycastTarget = false;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.text = "다중 공격형 · 딜러형";
                made++;
            }
            Undo.RecordObject(entry, "Connect RoleText");
            entry.roleText = text;
            EditorUtility.SetDirty(entry);
            EditorSceneManager.MarkSceneDirty(entry.gameObject.scene);
        }
        Debug.Log($"[MinionRoleTextBuilder] 칸 {entries.Length}개 연결 (새로 만듦 {made}) — 씬 저장은 직접");
    }
}
