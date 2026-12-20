using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-20 사용자) 스탯 변화 화면(StatChangeScreen) 스탯 줄 = 모두 Auto Size, 최대 45 · 최소 10
//   정예 버프 줄도 같은 줄 템플릿을 복사해 같은 자리·같은 크기로 (LevelUpCanvas.ShowStatCompare) → 따로 있던 EliteBuffDesc 글씨는 꺼 둠
//   열린 씬의 모든 LevelUpCanvas에 적용 (InGame·MultiGame). 씬 저장은 직접
public static class LevelUpStatRowsAutoSizeBuilder
{
    const float MIN = 10f, MAX = 45f;

    [MenuItem("Tools/InGame/LevelUp Stat Rows Auto Size")]
    public static void Apply()
    {
        int n = 0;
        foreach (var canvas in Object.FindObjectsByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (RectTransform column in new[] { canvas.preStatColumn, canvas.curStatColumn })
            {
                if (column == null)
                    continue;
                foreach (Transform child in column)
                {
                    if (!child.TryGetComponent(out TMPro.TMP_Text t))
                        continue;
                    Undo.RecordObject(t, "Stat rows auto size");
                    t.enableAutoSizing = true;
                    t.fontSizeMin = MIN;
                    t.fontSizeMax = MAX;
                    EditorUtility.SetDirty(t);
                    n++;
                }
            }
            if (canvas.eliteBuffDescText != null && canvas.eliteBuffDescText.gameObject.activeSelf)
            {
                Undo.RecordObject(canvas.eliteBuffDescText.gameObject, "Stat rows auto size");
                canvas.eliteBuffDescText.gameObject.SetActive(false);
            }
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        }
        Debug.Log($"[LevelUpStatRowsAutoSize] 스탯 줄 {n}개 Auto Size {MIN}~{MAX} (씬 저장은 직접)");
    }
}
