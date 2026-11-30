using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-11-30) 랭킹 = 멀티 점수 하나로 바뀜 → Lobby 씬 RankingCanvas 정리
//   - 난이도 드롭다운 삭제 (난이도 구분 없음)
//   - 머리글 "WAVE" 글씨 → 번역 key Ranking_Score ("점수")
public static class RankingMultiScoreBuilder
{
    [MenuItem("Tools/Lobby/Setup Ranking For Multi Score")]
    public static void Setup()
    {
        RankingCanvas canvas = Object.FindFirstObjectByType<RankingCanvas>(FindObjectsInactive.Include);
        if (canvas == null)
        {
            Debug.LogWarning("[RankingMultiScoreBuilder] 열린 씬에 RankingCanvas가 없음 (Lobby 씬을 열고 실행)");
            return;
        }

        int removed = 0;
        foreach (TMP_Dropdown dropdown in canvas.GetComponentsInChildren<TMP_Dropdown>(true))
        {
            Undo.DestroyObjectImmediate(dropdown.gameObject);
            removed++;
        }

        int headers = 0;
        foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.text.Trim() != "WAVE")
                continue;
            // 줄 프리팹 안 글씨는 제외 (머리글만)
            if (text.GetComponentInParent<RankingPanel>(true) != null)
                continue;
            TranslateText tt = text.GetComponent<TranslateText>();
            if (tt == null)
                tt = Undo.AddComponent<TranslateText>(text.gameObject);
            Undo.RecordObject(tt, "Ranking Score Header");
            tt.text = text;
            tt.key = "Ranking_Score";
            Undo.RecordObject(text, "Ranking Score Header");
            text.text = "점수";
            EditorUtility.SetDirty(text);
            EditorUtility.SetDirty(tt);
            headers++;
        }

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Debug.Log($"[RankingMultiScoreBuilder] 드롭다운 {removed}개 삭제, 머리글 {headers}개 → Ranking_Score");
    }
}
