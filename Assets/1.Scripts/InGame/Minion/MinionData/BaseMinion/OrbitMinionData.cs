using UnityEngine;


[CreateAssetMenu(fileName = "Orbit", menuName = "MinionData/C/Orbit")]
public class OrbitMinionData : MinionData
{
    public int[] orbitCount = { 1, 2, 3, 4, 5 };

    public float orbitRotationSpeed = 120;
    // (2026-11-30) 안 씀: 회전 반경 = MinionData.csv AttackRange
    public float radius = 2;

    // (2026-12-11 사용자 시트) 기본 스킬: BaseSkillCoolTime(20)초마다 skillDurations초 동안 회전체 하나가 맞은 적을 SKILL_SLOW_AMOUNT(50%) 느리게 (맞을 때마다 SKILL_SLOW_HIT_DURATION초)
    public const float DEFAULT_SKILL_COOLTIME = 20f;
    public const float SKILL_SLOW_AMOUNT = 0.5f;
    public const float SKILL_SLOW_HIT_DURATION = 1f;
    public float[] skillDurations = { 2f, 2f, 3f, 3f, 4f };
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);
    public override void ApplySkillSheet(float[][] v) => skillDurations = SkillLevels(v, 0, skillDurations); // {0} 지속 시간

    // (2026-12-03) 설명 {0} = 회전체 수
    public override void ApplyValuesSheet(float[][] v) => orbitCount = SkillLevelsInt(v, 0, orbitCount); // (2026-12-07) {0} 회전체 수

}