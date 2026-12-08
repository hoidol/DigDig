using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

// (2026-12-02) MinionData.csv EvolutionValues · EvolutionSkillValues · EvolutionCooltime → Resources/MinionEvolutionSetting (MinionData 임포트 때 자동)
// - (2026-12-08) EvolutionValues = 패시브 설명(EvolutionMinionDesc) {0}{1}… 순서, EvolutionSkillValues = 스킬 설명(EvolutionSkillDesc) {0}{1}… 순서
//   쉼표로 구분 (종마다 어느 수치인지는 EvolutionConfig.ApplySheet)
//   값 규칙: 피해 배율 = 배율(0.7 = 70%), 확률 = % 숫자(20 = 20%), 시간 = 초. 빈 칸·빈 자리 = 에셋 값 유지
// - EvolutionCooltime = 발동 스킬 쿨타임(초), 비우면 에셋 값 유지 (발동 스킬이 없는 종은 무시)
// 에셋 인스펙터에서 고친 같은 수치는 다음 임포트 때 CSV 값으로 덮임 (CSV에 없는 수치 = 범위·속도·색 등은 인스펙터에서)
public static class MinionEvolutionSettingSync
{
    const string ASSET_PATH = "Assets/Resources/" + MinionEvolutionSetting.RESOURCE_PATH + ".asset";

    public static void SyncFromCsv()
    {
        TableReader table = TableReader.Load("MinionData.csv");
        if (table == null || !table.HasColumn("Key") || (!table.HasColumn("EvolutionValues") && !table.HasColumn("EvolutionSkillValues") && !table.HasColumn("EvolutionCooltime")))
            return;
        var setting = AssetDatabase.LoadAssetAtPath<MinionEvolutionSetting>(ASSET_PATH);
        if (setting == null)
        {
            Debug.LogWarning("[MinionEvolutionSettingSync] Resources/MinionEvolutionSetting 없음 (메뉴 Tools/Data/Create MinionEvolutionSetting)");
            return;
        }
        string before = EditorJsonUtility.ToJson(setting);
        var applied = new List<string>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            EvolutionConfig config = string.IsNullOrEmpty(key) ? null : setting.Get(key);
            if (config == null)
                continue;
            float[] values = ParseValues(table.HasColumn("EvolutionValues") ? row.Get("EvolutionValues") : "");
            float[] skillValues = ParseValues(table.HasColumn("EvolutionSkillValues") ? row.Get("EvolutionSkillValues") : "");
            float cooltime = table.HasColumn("EvolutionCooltime") && TryParse(row.Get("EvolutionCooltime"), out float c) ? c : 0f;
            if (values.Length == 0 && skillValues.Length == 0 && cooltime <= 0f)
                continue;
            config.ApplySheet(values, skillValues, cooltime);
            applied.Add(key);
        }
        if (EditorJsonUtility.ToJson(setting) == before)
            return;
        EditorUtility.SetDirty(setting);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionEvolutionSettingSync] 진화 수치 반영 = {string.Join(", ", applied)}");
    }

    // "0.7,3,2" → {0.7, 3, 2}. 빈 자리("0.7,,2")는 NaN = 그 수치 유지
    public static float[] ParseValues(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new float[0];
        string[] parts = text.Split(',');
        var result = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (TryParse(parts[i], out float v))
                result[i] = v;
            else
            {
                result[i] = float.NaN;
                if (!string.IsNullOrWhiteSpace(parts[i]))
                    Debug.LogWarning($"[MinionEvolutionSettingSync] EvolutionValues '{text}' {i}번째 '{parts[i]}' 숫자 아님");
            }
        }
        return result;
    }

    static bool TryParse(string s, out float v)
        => float.TryParse((s ?? "").Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}
