using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 결과 화면 피해 순위 줄 썸네일에 작은 MVP 마크 (왕관 + "MVP" 글씨), 꺼 둔 채로 만들고 DamageMeterSystemPanel.mvpMark에 연결
// 대상 = ResultStatsPanel.damageRowTemplate와 같은 부모 아래 줄 전부(템플릿 + 씬에 미리 복사해 둔 줄). 이미 있으면 지우고 새로. 씬 저장은 직접
// 모양(크기·위치·색)은 씬에서 템플릿 DamageRow_Template/…/MvpMark를 직접 수정 → 실행 중 복사본에도 그대로
public static class ResultMvpMarkBuilder
{
    const string MARK = "MvpMark";
    static readonly Color GOLD = new Color(1f, 0.82f, 0.25f, 1f);

    [MenuItem("Tools/InGame/Add MVP Mark To Result Damage Row")]
    public static void Build()
    {
        ResultStatsPanel panel = Object.FindFirstObjectByType<ResultStatsPanel>(FindObjectsInactive.Include);
        if (panel == null || panel.damageRowTemplate == null)
        {
            Debug.LogWarning("[ResultMvpMarkBuilder] ResultStatsPanel.damageRowTemplate 없음 → InGame 씬을 열고 Tools/InGame/Add Result Stats To ResultCanvas 먼저");
            return;
        }
        Transform parent = panel.damageContainer != null ? panel.damageContainer : panel.damageRowTemplate.transform.parent;
        int count = 0;
        foreach (DamageMeterSystemPanel row in parent.GetComponentsInChildren<DamageMeterSystemPanel>(true))
        {
            if (row.transform.parent != parent)
                continue;
            AddMark(row);
            count++;
        }
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        Debug.Log($"[ResultMvpMarkBuilder] MVP 마크 {count}줄 추가 (씬 저장은 직접)");
    }

    static void AddMark(DamageMeterSystemPanel row)
    {
        Transform host = row.thumImage != null ? row.thumImage.transform : row.transform;
        Transform old = host.Find(MARK);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        RectTransform mark = UiKit.Node(host, MARK);
        Undo.RegisterCreatedObjectUndo(mark.gameObject, "MVP mark");
        mark.Stretch(); // 썸네일 크기 그대로 (자식이 썸네일 모서리 기준)

        // 왕관: 썸네일 왼쪽 위 모서리에 살짝 기울여
        Image crown = UiKit.Img(mark, "Crown", "Economy_Crown_01_Gold");
        crown.preserveAspect = true;
        crown.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(4f, -2f), new Vector2(34f, 34f));
        crown.rectTransform.localEulerAngles = new Vector3(0f, 0f, 22f);

        // "MVP" 글씨: 썸네일 아래쪽에 걸치게 (테두리 글씨)
        TextMeshProUGUI label = UiKit.Label(mark, "MvpText", "MVP", 20f, GOLD, TextAlignmentOptions.Center, true);
        label.fontStyle = FontStyles.Bold;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(60f, 24f));
        label.Key("Result_MVP");

        Undo.RecordObject(row, "MVP mark");
        row.mvpMark = mark.gameObject;
        EditorUtility.SetDirty(row);
        mark.gameObject.SetActive(false);
    }
}
