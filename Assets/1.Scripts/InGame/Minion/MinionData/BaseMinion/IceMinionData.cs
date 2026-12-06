using UnityEngine;


[CreateAssetMenu(fileName = "Ice", menuName = "MinionData/C/Ice")]
public class IceMinionData : MinionData
{

    public float[] durations = { 3f, 4f, 5f, 6f, 7f };
    // 빙결 이동속도 배율 (머지 레벨별): 30%, 40%, 50%, 60%, 70% 감속. 중첩 없이 가장 강한 값 유지 (ChillEffect)
    public float[] slowRate = { 0.6f, 0.5f, 0.4f, 0.3f, 0.2f };//40%,50%,60%,70%,80% 감속

    // (2026-12-05 사용자) 스킬: SkillCoolTime(시트)초마다 사거리 안 서로 다른 적 최대 skillTargetCount기에게 빙결탄 1발씩, 맞은 적 빙결(스턴) skillStunDurations초
    public int[] skillTargetCounts = { 3, 3, 3, 3, 3 }; // (2026-12-05) 스킬 대상 적 수 (머지 레벨별)
    public float[] skillStunDurations = { 1f, 1.25f, 1.5f, 1.75f, 2f }; // 머지 레벨별 (엘리트·보스는 절반)

    public const float DEFAULT_SKILL_COOLTIME = 10f; // 시트 SkillCoolTime이 비었을 때
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);

    // (2026-12-05) 시트 SkillValues = 대상 수(레벨별) · 스턴 시간(레벨별), 쿨타임 = SkillCoolTime 열
    public override void ApplySkillSheet(float[][] v)
    {
        skillTargetCounts = SkillLevelsInt(v, 0, skillTargetCounts);
        skillStunDurations = SkillLevels(v, 1, skillStunDurations);
    }

    public override string GetBaseDescription(int mergeLv = 0)
    {
        // {2} 쿨타임 · {3} 대상 수 · {4} 빙결(스턴) 시간
        return string.Format(TranslateManager.GetText("Minion.Ice.Desc"), durations.GetByMergeLevel(mergeLv), UnityEngine.Mathf.RoundToInt((1f - slowRate.GetByMergeLevel(mergeLv)) * 100f),
            SkillCooltime.ToString("0.##"), skillTargetCounts.GetByMergeLevel(mergeLv), skillStunDurations.GetByMergeLevel(mergeLv).ToString("0.##"));
    }

}