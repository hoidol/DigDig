using System;
using System.Collections.Generic;
using System.Linq;

// (2026-12-05 사용자) 미니언 캐릭터 특징 = 공격 유형 · 전투 역할 · 특수 전투 유형 (MinionData.csv Roles 열, "Multi|DoT|DPS"처럼 | 로 구분)
// 화면 이름 = 번역 MinionRole.{이름}, 로비 미니언 관리 화면 칸에 작은 글씨로 (MinionEntryPanel.roleText)
// 에셋에 번호로 저장되므로 새 값은 맨 뒤에만 추가 (번호 고정)
public enum MinionRole
{
    // 공격 유형 (Attack Type)
    Single = 0,       // 단일 공격형: 한 명의 적에게 집중 공격
    Multi = 1,        // 다중 공격형: 여러 적을 동시에 공격
    AoE = 2,          // 광역 공격형: 특정 범위에 피해
    Piercing = 3,     // 관통 공격형: 일직선상의 적을 관통
    Chain = 4,        // 연쇄 공격형: 적 사이를 이동하며 연속 공격
    Spread = 5,       // 확산 공격형: 여러 방향으로 탄 발사
    DoT = 6,          // 지속 공격형: 지속적으로 피해
    Summon = 7,       // 소환 공격형: 소환수를 통해 공격
    Counter = 8,      // 반격형: 공격받거나 특정 조건에서 반격

    // 전투 역할 (Combat Role)
    DPS = 20,         // 딜러형
    Sniper = 21,      // 저격형: 사거리·단일 피해 특화
    Support = 22,     // 서포터형
    Buffer = 23,      // 버퍼형
    Debuffer = 24,    // 디버퍼형: 방어력·이동속도 감소
    Healer = 25,      // 힐러형
    Tank = 26,        // 탱커형
    CrowdControl = 27,// 군중제어형: 빙결·기절·속박
    Summoner = 28,    // 소환사형
    Economy = 29,     // 자원형

    // 특수 전투 유형 (Special Mechanic)
    Executioner = 40, // 처형형
    Explosive = 41,   // 폭발형
    Evolution = 42,   // 성장형
    Absorption = 43,  // 흡수형: 적 처치 시 능력 흡수
    Gambler = 44,     // 도박형
    Sacrifice = 45,   // 희생형
    Duplicator = 46,  // 복제형
    Mark = 47,        // 표식형
    Weaken = 48,      // 약화형
}

public static class MinionRoles
{
    public const string SEPARATOR = " · ";

    // CSV "Multi|DoT|DPS" → 목록 (적힌 순서 유지). 모르는 이름은 error에 담고 무시
    public static List<MinionRole> Parse(string raw, out string error)
    {
        error = null;
        var result = new List<MinionRole>();
        if (string.IsNullOrWhiteSpace(raw))
            return result;
        var bad = new List<string>();
        foreach (string part in raw.Split('|', ','))
        {
            string name = part.Trim();
            if (name.Length == 0)
                continue;
            if (Enum.TryParse(name, true, out MinionRole role) && Enum.IsDefined(typeof(MinionRole), role))
            {
                if (!result.Contains(role))
                    result.Add(role);
            }
            else
                bad.Add(name);
        }
        if (bad.Count > 0)
            error = string.Join(", ", bad);
        return result;
    }

    public static string GetName(MinionRole role) => TranslateManager.GetText($"MinionRole.{role}");

    // 화면 글씨 "다중 공격형 · 지속 공격형 · 딜러형"
    public static string GetText(IEnumerable<MinionRole> roles) =>
        roles == null ? "" : string.Join(SEPARATOR, roles.Select(GetName));
}
