using UnityEngine;


[CreateAssetMenu(fileName = "Flame", menuName = "MinionData/C/Flame")]
public class FlameMinionData : MinionData
{
    public float[] burnDurations = { 4f, 4f, 5f, 5f, 6f }; // (2026-12-07) 시트 Values {0} 화상 시간 (머지 레벨별)
    // (2026-12-01) 화상 초당 피해 = 현재 공격력 × 이 비율, 올림 (이전: 머지 레벨별 고정값 2/3/4/5/6)
    public float burnDpsRatio = 0.25f; // (2026-12-07) 0.5초마다 공격력 × 이 비율 (시트 Values {1})
    // (2026-12-05 사용자) 기본 스킬(쿨타임마다 주변 모든 적 화상) 수치 = 시트 BaseSkillValues: {0} 화상 시간(머지 레벨별) · {1} 초당 피해 비율(공격력 ×)
    public float[] skillBurnDurations = { 2f, 2.5f, 3f, 3.5f, 4f };
    public float skillBurnDpsRatio = 0.3f;

    public override void ApplySkillSheet(float[][] v)
    {
        skillBurnDurations = SkillLevels(v, 0, skillBurnDurations);
        skillBurnDpsRatio = SkillAt(v, 1, skillBurnDpsRatio);
    }

    // (2026-12-07) 시트 Values = {0} 화상 시간(레벨별) · {1} 0.5초당 피해 비율
    public override void ApplyValuesSheet(float[][] v)
    {
        burnDurations = SkillLevels(v, 0, burnDurations);
        burnDpsRatio = SkillAt(v, 1, burnDpsRatio);
    }
}
