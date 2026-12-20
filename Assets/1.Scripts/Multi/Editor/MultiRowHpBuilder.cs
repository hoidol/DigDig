using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) MultiGameUI 참가자 줄 템플릿: WAVE 글씨·진행 막대(WaveText·WaveBar)를 끄고 연결 해제,
//   그 자리에 체력 글씨(HpText = WaveText 복사, "HP 100%") + 체력 막대(HpBar)를 WaveBar 자리로 내리고 굵게
//   다시 실행해도 됨(이미 HpText가 있으면 연결만). 모양은 씬에서 직접 고치면 됨. 씬 저장은 직접(또는 CLI scene save)
public static class MultiRowHpBuilder
{
    const float HP_BAR_HEIGHT = 10f;

    [MenuItem("Tools/Multi/Player Rows Show Hp Instead Of Wave")]
    public static void Build()
    {
        MultiPlayersPanel panel = Object.FindFirstObjectByType<MultiPlayersPanel>(FindObjectsInactive.Include);
        MultiStatusRow row = panel != null ? panel.rowTemplate : null;
        if (row == null)
        {
            Debug.LogWarning("[MultiRowHp] MultiGameUI 씬을 열고 실행 (MultiPlayersPanel.rowTemplate 필요)");
            return;
        }
        if (row.hpFill == null)
        {
            Debug.LogWarning("[MultiRowHp] 체력 막대 없음 → 먼저 Tools/Multi/Add Hp And Out Mark To Player Rows");
            return;
        }
        Undo.RecordObject(row, "Row hp");

        Transform waveTextTr = row.waveText != null ? row.waveText.transform : row.transform.Find("WaveText");
        Transform waveBar = row.waveFill != null ? row.waveFill.transform.parent : row.transform.Find("WaveBar");
        RectTransform hpBar = (RectTransform)row.hpFill.transform.parent;

        // 체력 글씨 = WaveText 자리
        TMP_Text hpText = row.transform.Find("HpText")?.GetComponent<TMP_Text>();
        if (hpText == null && waveTextTr != null)
        {
            GameObject go = Object.Instantiate(waveTextTr.gameObject, waveTextTr.parent);
            go.name = "HpText";
            go.transform.SetSiblingIndex(waveTextTr.GetSiblingIndex() + 1);
            go.SetActive(true);
            foreach (var tt in go.GetComponents<TranslateText>())
                Object.DestroyImmediate(tt);
            Undo.RegisterCreatedObjectUndo(go, "Row hp text");
            hpText = go.GetComponent<TMP_Text>();
            hpText.text = "HP 100%";
            hpText.color = new Color(0.36f, 0.86f, 0.38f);
        }
        row.hpText = hpText;

        // 체력 막대 = WaveBar 자리로, 굵게 (아래쪽 끝 맞춤)
        if (waveBar != null)
        {
            var wrt = (RectTransform)waveBar;
            Undo.RecordObject(hpBar, "Row hp bar");
            float bottom = wrt.anchoredPosition.y - wrt.pivot.y * wrt.sizeDelta.y;
            hpBar.sizeDelta = new Vector2(hpBar.sizeDelta.x, HP_BAR_HEIGHT);
            hpBar.anchoredPosition = new Vector2(wrt.anchoredPosition.x, bottom + hpBar.pivot.y * HP_BAR_HEIGHT);
            Undo.RecordObject(waveBar.gameObject, "Row hp");
            waveBar.gameObject.SetActive(false);
        }
        if (waveTextTr != null)
        {
            Undo.RecordObject(waveTextTr.gameObject, "Row hp");
            waveTextTr.gameObject.SetActive(false);
        }
        row.waveText = null;
        row.waveFill = null;
        row.colorHpByAmount = true;

        EditorUtility.SetDirty(row);
        EditorSceneManager.MarkSceneDirty(row.gameObject.scene);
        Debug.Log("[MultiRowHp] 참가자 줄: WAVE 끔 → HP 글씨·막대 (씬 저장 필요)");
    }
}
