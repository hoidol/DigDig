using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// (2026-12-28 사용자) 미니언 갈래: 슬라임 Lv.4·8 레벨업에서는 미니언 기본 스탯 강화 카드 대신
//   ① 갈래를 정할 미니언 고르기(장착 미니언 중 아직 갈래가 없는 종) → ② 그 미니언의 갈래 A / B 중 하나 고르기
// 한 종은 한 판에 갈래 하나만 (다른 쪽은 그 판에서 못 고름). 효과 = 그 종 전체(필드 + 이후 소환분) 스탯 조합
// 카드 내용 = Json/MinionBranchData.csv (사용자가 직접 수정): Key(미니언) · Branch(A/B) · Name(번역 없을 때 글씨) · Stats
//   Stats = "AttackSpeed:30;AttackPower:-15" — 공격력·공속 = % 곱하기, 사거리 = 화면 값 더하기, 나머지(치명타·강적 피해·공격 시 확률 등) = 더하기
//   이름 번역 key = MinionBranch.{Key}.{Branch}, 설명은 Stats로 자동 ("공속 +30%, 공격력 -15%")
public static class MinionBranchSystem
{
    public static readonly int[] BRANCH_LEVELS = { 4, 8 };
    public static readonly string[] BRANCH_IDS = { "A", "B" };
    static readonly StatType[] MULTIPLY_STATS = { StatType.AttackPower, StatType.AttackSpeed };

    // 종 key → 고른 갈래 (0 = A, 1 = B). 한 판 동안 유지 (GameManager.StartGame에서 Clear, 이어하기는 GameSnapshot)
    static readonly Dictionary<string, int> chosen = new Dictionary<string, int>();

    public static void Clear() => chosen.Clear();
    public static bool IsBranchLevel(int slimeLevel) => System.Array.IndexOf(BRANCH_LEVELS, slimeLevel) >= 0;
    public static bool HasBranch(string key) => key != null && chosen.ContainsKey(key);
    public static int GetBranch(string key) => key != null && chosen.TryGetValue(key, out int b) ? b : -1;
    public static IReadOnlyDictionary<string, int> All => chosen;

    public static void Restore(IEnumerable<(string key, int branch)> saved)
    {
        chosen.Clear();
        foreach (var s in saved)
            if (!string.IsNullOrEmpty(s.key) && s.branch >= 0)
                chosen[s.key] = s.branch;
    }

    // 고르기 → 그 종 필드 미니언 스탯 다시 계산
    public static void Choose(string key, int branch)
    {
        if (string.IsNullOrEmpty(key) || branch < 0 || HasBranch(key))
            return;
        chosen[key] = branch;
        if (MinionFieldController.Instance != null)
            foreach (Minion m in MinionFieldController.Instance.activeminions)
                if (m != null && m.minionData != null && m.minionData.key == key)
                    m.UpdateMinion();
    }

    // 갈래를 정할 수 있는 종 = 장착 미니언 중 갈래 데이터가 있고 아직 안 고른 종
    public static List<string> GetSelectableMinions(IList<string> equippedKeys)
    {
        var list = new List<string>();
        if (equippedKeys == null)
            return list;
        foreach (string key in equippedKeys)
            if (!string.IsNullOrEmpty(key) && !list.Contains(key) && !HasBranch(key) && GetData(key, 0) != null && GetData(key, 1) != null)
                list.Add(key);
        return list;
    }

    public static MinionBranchData GetData(string key, int branch)
    {
        MinionBranchDataTable table = MinionBranchDataTable.Instance;
        if (table == null || string.IsNullOrEmpty(key) || branch < 0 || branch >= BRANCH_IDS.Length)
            return null;
        foreach (MinionBranchData d in table.datas)
            if (d.minionKey == key && d.branch == BRANCH_IDS[branch])
                return d;
        return null;
    }

    // Minion.UpdateMinion (미니언 강화 카드 다음, 버프 전)
    public static void Apply(Minion minion, Dictionary<StatType, float> statDic)
    {
        if (chosen.Count == 0 || minion == null || minion.minionData == null)
            return;
        MinionBranchData d = GetData(minion.minionData.key, GetBranch(minion.minionData.key));
        if (d == null)
            return;
        foreach (MinionBranchData.StatMod mod in d.stats)
        {
            statDic.TryGetValue(mod.stat, out float cur);
            float v = mod.stat == StatType.AttackRange ? StatData.RangeFromDisplay(mod.value) : mod.value;
            statDic[mod.stat] = IsMultiply(mod.stat) ? cur * Mathf.Max(0f, 1f + v / 100f) : cur + v;
        }
    }

    public static bool IsMultiply(StatType stat) => System.Array.IndexOf(MULTIPLY_STATS, stat) >= 0;

    // "공속 +30%, 공격력 -15%" (줄마다 하나)
    public static string GetDescription(MinionBranchData d)
    {
        if (d == null)
            return "";
        var lines = new List<string>();
        foreach (MinionBranchData.StatMod mod in d.stats)
        {
            string sign = mod.value >= 0 ? "+" : "";
            string unit = mod.stat == StatType.AttackRange ? "" : "%";
            string color = mod.value >= 0 ? "#7CFF6B" : "#FF8A80";
            lines.Add($"{GetStatName(mod.stat)} <color={color}>{sign}{mod.value.ToString("0.#", CultureInfo.InvariantCulture)}{unit}</color>");
        }
        return string.Join("\n", lines);
    }

    public static string GetStatName(StatType stat)
    {
        string key = $"MinionBranch.Stat.{stat}";
        if (TranslateManager.HasKey(key))
            return TranslateManager.GetText(key);
        return TranslateManager.GetTextOr($"MinionEnhance.{stat}", stat.ToString());
    }

    // "AttackSpeed:30;AttackPower:-15" → 목록 (잘못된 칸은 경고 후 무시)
    public static List<MinionBranchData.StatMod> ParseStats(string text, string logKey)
    {
        var list = new List<MinionBranchData.StatMod>();
        if (string.IsNullOrWhiteSpace(text))
            return list;
        foreach (string part in text.Split(';'))
        {
            if (string.IsNullOrWhiteSpace(part))
                continue;
            string[] kv = part.Split(':');
            if (kv.Length == 2 && System.Enum.TryParse(kv[0].Trim(), out StatType stat)
                && float.TryParse(kv[1].Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                list.Add(new MinionBranchData.StatMod { stat = stat, value = v });
            else
                Debug.LogWarning($"[MinionBranchSystem] {logKey} Stats 칸 읽기 실패: '{part}' (예: AttackSpeed:30)");
        }
        return list;
    }
}

[System.Serializable]
public class MinionBranchData
{
    [System.Serializable]
    public struct StatMod { public StatType stat; public float value; }

    public string minionKey;
    public string branch; // "A" / "B"
    public string rawName;
    public List<StatMod> stats = new List<StatMod>();
    public string Name => TranslateManager.GetTextOr($"MinionBranch.{minionKey}.{branch}", rawName);
}
