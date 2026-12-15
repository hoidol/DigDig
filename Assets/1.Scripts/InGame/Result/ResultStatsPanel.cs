using System.Collections.Generic;
using TMPro;
using UnityEngine;

// (2026-11-27) 결과 화면 게임 기록: 통계 칸(이름 : 값) + 피해 순위(장착 미니언 + 슬라임, 진화·용사 스킬 피해 포함)
// 씬 = InGame ResultCanvas/Panel/Bg 하위 ResultStats·ResultDamage (메뉴 Tools/InGame/Add Result Stats To ResultCanvas)
// 줄은 씬의 템플릿 1개(statRowTemplate·damageRowTemplate)를 데이터 수만큼 복사 → 템플릿 모양을 고치면 전부 바뀜. 템플릿이 비어 있으면 경고만
public class ResultStatsPanel : MonoBehaviour
{
    public ResultStatRow statRowTemplate;
    public Transform statContainer;
    public DamageMeterSystemPanel damageRowTemplate;
    public Transform damageContainer;

    readonly List<ResultStatRow> statRows = new List<ResultStatRow>();
    readonly List<DamageMeterSystemPanel> damageRows = new List<DamageMeterSystemPanel>();

    public void Show()
    {
        ShowStats(GetStats());
        ShowDamages(DamageMeterSystem.GetEntries());
    }

    // (2026-11-28) 최고 기록·용사 이름 칸 삭제 (사용자 요청)
    public static List<(string label, string value)> GetStats()
    {
        int merge = MinionFieldController.Instance != null ? MinionFieldController.Instance.mergeCount : 0;
        return new List<(string, string)>
        {
            (T("Result_Stat_PlayTime"), GameResultStats.FormatTime(GameResultStats.PlayTime)),
            (T("Result_Stat_Kill"), GameResultStats.KillCount.ToString("N0")),
            (T("Result_Stat_StrongKill"), (GameResultStats.EliteKillCount + GameResultStats.BossKillCount).ToString("N0")), // (2026-12-01) 엘리트·보스 합계 숫자만
            (T("Result_Stat_Leak"), GameResultStats.LeakCount.ToString("N0")),
            (T("Result_Stat_Card"), GameResultStats.PlacedCardCount.ToString("N0")),
            (T("Result_Stat_Merge"), $"{merge:N0} · {GameResultStats.EvolveCount:N0}"),
        };
    }

    static string T(string key) => TranslateManager.GetText(key);

    void ShowStats(List<(string label, string value)> stats)
    {
        if (statRowTemplate == null)
        {
            Debug.LogWarning("[ResultStatsPanel] statRowTemplate 없음 — 메뉴 Tools/InGame/Add Result Stats To ResultCanvas");
            return;
        }
        Fill(statRows, statRowTemplate, statContainer, stats.Count);
        for (int i = 0; i < stats.Count; i++)
            statRows[i].Set(stats[i].label, stats[i].value);
    }

    void ShowDamages(List<DamageMeterSystem.Entry> entries)
    {
        if (damageRowTemplate == null)
        {
            Debug.LogWarning("[ResultStatsPanel] damageRowTemplate 없음 — 메뉴 Tools/InGame/Add Result Stats To ResultCanvas");
            return;
        }
        Fill(damageRows, damageRowTemplate, damageContainer, entries.Count);
        double max = entries.Count > 0 ? entries[0].damage : 0;
        double total = DamageMeterSystem.AllDamage;
        int mvp = GetMvpIndex(entries);
        for (int i = 0; i < entries.Count; i++)
        {
            damageRows[i].SetData(entries[i], max, total);
            damageRows[i].SetMvp(i == mvp);
        }
    }

    // (2026-12-14 사용자) MVP = 피해가 가장 큰 미니언 (슬라임 줄 제외, 피해 0이면 없음). entries는 피해 큰 순 → 첫 미니언. 없으면 -1
    public static int GetMvpIndex(List<DamageMeterSystem.Entry> entries)
    {
        for (int i = 0; i < entries.Count; i++)
            if (!entries[i].isSlime)
                return entries[i].damage > 0 ? i : -1;
        return -1;
    }

    // 템플릿(꺼 둠)을 count개만큼 복사해 켬, 남는 복사본은 끔
    // (2026-11-28) 씬에 미리 복사해 둔 줄(예 StatRow_Template (1))도 줄로 씀 → 남으면 숨김
    static void Fill<T>(List<T> rows, T template, Transform container, int count) where T : Component
    {
        template.gameObject.SetActive(false);
        Transform parent = container != null ? container : template.transform.parent;
        foreach (Transform child in parent)
        {
            T placed = child.GetComponent<T>();
            if (placed != null && placed != template && !rows.Contains(placed))
                rows.Add(placed);
        }
        while (rows.Count < count)
            rows.Add(Instantiate(template, parent));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < count);
            rows[i].transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1 + i);
        }
    }
}
