using UnityEngine;


// 할키(버서커): 근접 공격. (2026-12-11 사용자) 처치 중첩(광분력) 삭제 → 기본 스킬은 시트 BaseSkillCoolTime초마다 발동
//   기본 공격 = 적 baseTargets(2)기씩, 맞을 때마다 BLEED_CHANCE(10%) 확률로 출혈 (시트 Values {0} 시간 · {1} 초당 공격력 비율)
//   (이전 2026-12-08: 공격 범위 안 처치마다 광분력 +1, BaseSkillCoolTime = 필요 처치 수)
[CreateAssetMenu(fileName = "Berserker", menuName = "MinionData/A/Berserker")]
public class BerserkerMinionData : MinionData
{
    // (2026-12-08 사용자 시트) 기본 스킬: 공격 범위 안 모든 적에게 BLEED_DURATION초 출혈, 총 피해 = 공격력 × bleedRatios (시트 BaseSkillValues {0}, 머지 레벨별)
    public float[] bleedRatios = { 1.5f, 2f, 2.5f, 3f, 3.5f };
    public const float BLEED_DURATION = 3f;
    [Tooltip("(2026-12-08 사용자 시트) 기본 공격 한 번에 동시에 때리는 적 수 (설명 글씨 2기)")] public int baseTargets = 2;

    public const float DEFAULT_SKILL_COOLTIME = 20f; // 시트 BaseSkillCoolTime이 비었을 때
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);

    // (2026-12-11 사용자 시트) 기본 공격 확률 출혈: 확률은 설명 글씨 고정 10%, 시간·피해는 Values (머지 레벨별)
    public const float BLEED_CHANCE = 0.1f;
    public float[] hitBleedDurations = { 3f, 3f, 4f, 4f, 5f };
    [Tooltip("(2026-12-11) 확률 출혈 초당 피해 = 공격력 × 이 값 (0.1 = 10%)")] public float[] hitBleedRatios = { 0.1f, 0.1f, 0.15f, 0.15f, 0.2f };

    public override void ApplySkillSheet(float[][] v)
    {
        bleedRatios = SkillLevels(v, 0, bleedRatios);
    }

    // (2026-12-11) 시트 Values = {0} 출혈 시간(레벨별) · {1} 초당 피해 비율(레벨별)
    public override void ApplyValuesSheet(float[][] v)
    {
        hitBleedDurations = SkillLevels(v, 0, hitBleedDurations);
        hitBleedRatios = SkillLevels(v, 1, hitBleedRatios);
    }
}
