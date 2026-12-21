using UnityEngine;

[CreateAssetMenu(fileName = "SlimeData", menuName = "SlimeData", order = 0)]
public class SlimeData : ScriptableObject
{
    // public string key;
    public SlimeName slimeName;

    public SlimeStat[] slimeStats = new SlimeStat[(int)StatType.Count];
    public string defaultBullets;
    public Sprite thum;
    public string Title => TranslateManager.GetText(slimeName.ToString());
    // (2026-12-05) 설명 = SlimeData.csv Desc 열 (번역 key {slimeName}_desc가 있으면 번역 우선). 슬라임을 누르면 유닛 정보 설명 칸에 보임 (용사 고르기 전)
    [TextArea] public string desc;
    public string Desc => TranslateManager.GetTextOr($"{slimeName}_desc", desc);
    public SlimeStat GetSlimeStat(StatType type)
    {
        for (int i = 0; i < slimeStats.Length; i++)
        {
            if (slimeStats[i].statType == type)
            {
                return slimeStats[i];
            }
        }
        return null;
    }


#if UNITY_EDITOR
    // Json/SlimeData.csv 에서 key == slimeName 인 행을 읽는다.
    // 스탯 컬럼명은 StatType 이름과 같다. (StatType에 스탯을 추가하면 같은 이름의 컬럼만 추가하면 됨)
    // 컬럼이 없거나 비어 있는 스탯은 기존 값을 유지한다.
    public void LoadData()
    {
        TableReader table = TableReader.Load("SlimeData.csv");
        if (table == null) return;

        TableReader.Row row = table.Find("Key", slimeName.ToString());
        if (row == null)
        {
            Debug.LogWarning($"[SlimeData] CSV에서 '{slimeName}' 를 찾지 못함");
            return;
        }

        var stats = new SlimeStat[(int)StatType.Count];
        for (int i = 0; i < stats.Length; i++)
        {
            StatType statType = (StatType)i;
            stats[i] = new SlimeStat { statType = statType, value = GetSlimeStat(statType)?.value ?? 0 };

            if (row.TryGetFloat(statType.ToString(), out float value))
                stats[i].value = statType == StatType.AttackRange ? StatData.BaseRangeFromDisplay(value, $"SlimeData {slimeName}") : value; // (2026-12-21) 사거리 = 화면 값
            else if (!table.HasColumn(statType.ToString()))
                Debug.LogWarning($"[SlimeData] {slimeName} '{statType}' 컬럼 없음 (기존 값 유지)");
        }
        slimeStats = stats;

        // 오타 등으로 StatType과 매칭되지 않는 컬럼은 무시되므로 경고
        foreach (string header in table.headers)
        {
            if (string.IsNullOrEmpty(header)
                || string.Equals(header, "Key", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(header, "DefaultBullets", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(header, "Desc", System.StringComparison.OrdinalIgnoreCase)) continue;
            if (!System.Enum.TryParse(header, true, out StatType _))
                Debug.LogWarning($"[SlimeData] '{header}' 컬럼은 StatType에 없어서 무시됨");
        }

        if (table.HasColumn("Desc"))
            desc = row.Get("Desc");

        if (table.HasColumn("DefaultBullets"))
            defaultBullets = row.Get("DefaultBullets");

        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[SlimeData] {slimeName} LoadData 완료");
    }

    public void Edit()
    {
        for (int i = 0; i < slimeStats.Length; i++)
        {
            slimeStats[i].statType = (StatType)i;
        }
    }
#endif
}