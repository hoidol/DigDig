using System.Collections.Generic;
using System.Linq;

// (2026-12-05 사용자) 미니언 캐릭터 특징 = MinionData.csv Roles 열, "Multi|DoT|DPS"처럼 | 로 구분 (적힌 순서 = 표시 순서)
// (2026-12-11 사용자) 이름(Multi·DoT…)과 화면 글씨·기준은 코드 enum 대신 시트 Json/MinionRoleData.csv 에서 정함 → MinionRoleTable
// 화면 = 로비 미니언 관리 화면 칸의 작은 글씨 (MinionEntryPanel.roleText ← MinionData.RoleDisplay)
public static class MinionRoles
{
    public const string SEPARATOR = " · ";

    // CSV "Multi|DoT|DPS" → 목록 (적힌 순서 유지, 중복 제거). MinionRoleData.csv에 없는 이름은 error에 담음(목록엔 그대로 둠)
    public static List<string> Parse(string raw, out string error)
    {
        error = null;
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(raw))
            return result;
        var bad = new List<string>();
        foreach (string part in raw.Split('|', ','))
        {
            string name = part.Trim();
            if (name.Length == 0 || result.Any(r => string.Equals(r, name, System.StringComparison.OrdinalIgnoreCase)))
                continue;
            MinionRoleTable.Row row = MinionRoleTable.Find(name);
            if (row == null)
                bad.Add(name);
            result.Add(row != null ? row.key : name);
        }
        if (bad.Count > 0)
            error = string.Join(", ", bad);
        return result;
    }

    // 시트에 없는 이름은 그대로 보여 줌
    public static string GetName(string roleKey)
    {
        MinionRoleTable.Row row = MinionRoleTable.Find(roleKey);
        return row != null ? row.Get(TranslateManager.GetLanguageType()) : roleKey;
    }

    // 화면 글씨 "공격형 · 단일" / "방해형 · 슬로우" (2026-12-15 사용자: 분류 · 방식/효과 두 칸으로 간결하게)
    public static string GetText(IEnumerable<string> roles) =>
        roles == null ? "" : string.Join(SEPARATOR, roles.Select(GetName));
}
