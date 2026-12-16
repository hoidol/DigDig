using System;
using System.Collections.Generic;
using System.Linq;

// 슬라임 유형 태그 (MinionData.csv Tags 열, "Shooter|Status"처럼 | 로 구분).
// 장비가 "장착 슬라임 구성"에 반응하는 기준 (CLAUDE.md "장비").
// 형태는 슬라임마다 정확히 하나, 특성은 0개 이상. 태그는 기본 효과 기준 (부가 효과는 안 셈)
[Flags]
public enum MinionTag
{
    None = 0,

    // 형태: 공격 방식 (하나만)
    Shooter = 1 << 0,   // 발사: 탄을 쏘는 게 주 공격
    Zone = 1 << 1,      // 장판: 경로나 지정 위치에 피해 (지뢰·지옥불·박격포·낙뢰 등)
    Orbit = 1 << 2,     // 회전: 회전체로 공격
    Support = 1 << 3,   // 버프: 십자 버프
    Special = 1 << 4,   // 특수: 공격보다 고유 효과가 핵심
    Melee = 1 << 5,     // (2026-12-15 사용자) 근접: 탄 없이 가까운 적을 직접 공격 (테어, 근거리 용사)

    // 특성 (Heavy = 강적)
    Status = 1 << 8,      // 상태이상을 기본으로 검
    Chance = 1 << 9,      // 성공/실패 확률 판정이 핵심
    KillTrigger = 1 << 10, // 주변 처치에 반응
    Heavy = 1 << 11,      // 강적: 엘리트·보스 대응용 강타
    Transform = 1 << 12,  // 종·머지 레벨을 바꿈

    // (2026-12-15 사용자) 효과 특성: 장착 미니언이 가진 효과에 맞춰 상점 아이템 진열 (ItemData.csv MinionTags). 비트는 맨 뒤에만 추가
    Burn = 1 << 13,       // 화상
    Frost = 1 << 14,      // 냉기
    Bleed = 1 << 15,      // 출혈
    Lightning = 1 << 16,  // 번개
    Explosion = 1 << 17,  // 폭발 (범위 터짐)
    Slow = 1 << 18,       // 둔화 (이동속도 감소)
    Bind = 1 << 19,       // 속박
    Stun = 1 << 20,       // 스턴·빙결
    Electric = 1 << 21,   // (2026-12-16 사용자) 전기 속성 공격 (번개 = 전기). 플래시·크랙
}

public static class MinionTags
{
    public const MinionTag FORM_MASK = MinionTag.Shooter | MinionTag.Zone | MinionTag.Orbit | MinionTag.Support | MinionTag.Special | MinionTag.Melee;
    public const MinionTag TRAIT_MASK = MinionTag.Status | MinionTag.Chance | MinionTag.KillTrigger | MinionTag.Heavy | MinionTag.Transform;
    // (2026-12-15 사용자) 효과 태그 (아이템·Ability 조건용, 종 수 제한 없음)
    public const MinionTag EFFECT_MASK = MinionTag.Burn | MinionTag.Frost | MinionTag.Bleed | MinionTag.Lightning | MinionTag.Explosion | MinionTag.Slow | MinionTag.Bind | MinionTag.Stun | MinionTag.Electric;

    // (2026-12-15 사용자) 용사 기본 공격 형태 → 형태 태그 (Projectile·Hitscan = 발사, Melee = 근접, Orbit = 회전)
    public static MinionTag FromHeroForm(HeroAttackForm form)
    {
        switch (form)
        {
            case HeroAttackForm.Melee: return MinionTag.Melee;
            case HeroAttackForm.Orbit: return MinionTag.Orbit;
            default: return MinionTag.Shooter;
        }
    }

    // tags에 condition 중 하나라도 있으면 true (condition None = 조건 없음 → true)
    public static bool HasAny(MinionTag tags, MinionTag condition) => condition == MinionTag.None || (tags & condition) != MinionTag.None;

    // CSV 칸을 "|" 또는 "/" 구분으로 읽음
    public static MinionTag ParseAny(string raw, out string error) => Parse(raw?.Replace('/', '|'), out error);

    // (2026-12-15 사용자) 지금 장착한 미니언들의 태그 합 (상점 아이템 진열 조건)
    public static MinionTag EquippedUnion()
    {
        MinionTag result = MinionTag.None;
        var minions = UserDataManager.Instance != null ? UserDataManager.Instance.userMinionManager.userMinionData.equiptedMinions : null;
        if (minions == null || MinionManager.Instance == null)
            return result;
        foreach (UserMinion m in minions)
        {
            MinionData d = m != null ? MinionManager.Instance.GetMinionData(m.key) : null;
            if (d != null)
                result |= d.tags;
        }
        return result;
    }

    public static IEnumerable<MinionTag> Forms => Split(FORM_MASK);
    public static IEnumerable<MinionTag> Traits => Split(TRAIT_MASK);
    public static IEnumerable<MinionTag> Effects => Split(EFFECT_MASK);

    public static MinionTag GetForm(MinionTag tags) => tags & FORM_MASK;

    // 형태가 정확히 하나인지
    public static bool HasSingleForm(MinionTag tags) => Split(GetForm(tags)).Count() == 1;

    // tag의 비트가 모두 있으면 true (tag가 여러 개면 전부)
    public static bool Has(MinionTag tags, MinionTag tag) => tag != MinionTag.None && (tags & tag) == tag;

    // 장착 슬라임 중 tag에 해당하는 종 수 (로비 "N종 해당", 장비 조건)
    public static int CountMatching(IEnumerable<MinionTag> minionTags, MinionTag tag) => minionTags.Count(t => Has(t, tag));

    // 낱개 플래그로 분리
    public static IEnumerable<MinionTag> Split(MinionTag tags)
    {
        foreach (MinionTag t in Enum.GetValues(typeof(MinionTag)))
        {
            if (t != MinionTag.None && (tags & t) == t)
                yield return t;
        }
    }

    // CSV "Shooter|Status" → 플래그. 모르는 이름은 error에 담고 무시
    public static MinionTag Parse(string raw, out string error)
    {
        error = null;
        MinionTag result = MinionTag.None;
        if (string.IsNullOrWhiteSpace(raw))
            return result;
        foreach (string part in raw.Split('|'))
        {
            string name = part.Trim();
            if (name.Length == 0)
                continue;
            if (Enum.TryParse(name, out MinionTag tag) && Enum.IsDefined(typeof(MinionTag), tag))
                result |= tag;
            else
                error = (error == null ? "" : error + ", ") + name;
        }
        return result;
    }

    public static string ToCsv(MinionTag tags) => string.Join("|", Split(tags));
}
