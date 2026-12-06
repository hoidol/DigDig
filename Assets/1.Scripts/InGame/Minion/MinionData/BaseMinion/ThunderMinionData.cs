using UnityEngine;


[CreateAssetMenu(fileName = "Thunder", menuName = "MinionData/C/Thunder")]
public class ThunderMinionData : MinionData
{
    // 머지 레벨별 낙뢰 범위(반지름). 머지할수록 넓어짐
    public float[] strikeRadiuses = { 1f, 1.2f, 1.4f, 1.6f, 1.8f };
    public int[] maxHitCounts = {5,6,7,8,9};

    // (2026-12-05 사용자) 스킬: SkillCoolTime(시트)초마다 공격 범위 안 가까운 적 skillTargetCounts기(머지 레벨별)에게 번개 + skillStunDuration초 스턴 (엘리트·보스 절반)
    public int[] skillTargetCounts = { 2, 2, 3, 3, 5 };
    public float skillStunDuration = 2f;

    public const float DEFAULT_SKILL_COOLTIME = 10f; // 시트 SkillCoolTime이 비었을 때
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);

    // (2026-12-05) 시트 SkillValues = 대상 수(레벨별) · 스턴 시간, 쿨타임 = SkillCoolTime 열
    public override void ApplySkillSheet(float[][] v)
    {
        skillTargetCounts = SkillLevelsInt(v, 0, skillTargetCounts);
        skillStunDuration = SkillAt(v, 1, skillStunDuration);
    }

    public override string GetBaseDescription(int mergeLv = 0)
    {
        // {2} 쿨타임 · {3} 스킬 대상 수 · {4} 스턴 시간
        return string.Format(TranslateManager.GetText("Minion.Thunder.Desc"), strikeRadiuses.GetByMergeLevel(mergeLv), maxHitCounts.GetByMergeLevel(mergeLv),
            SkillCooltime.ToString("0.##"), skillTargetCounts.GetByMergeLevel(mergeLv), skillStunDuration.ToString("0.##"));
    }
}
