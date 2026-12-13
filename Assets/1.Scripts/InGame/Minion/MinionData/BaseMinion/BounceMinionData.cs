using UnityEngine;


[CreateAssetMenu(fileName = "Bounce", menuName = "MinionData/C/Bounce")]
public class BounceMinionData : MinionData
{
    // (2026-12-12 사용자) 물수제비 튀는 횟수 = 머지 레벨별 (코드 값, BounceMinion.GetBullet). 이전 2026-12-10: 3 고정
    public int[] bounceCounts = { 3, 3, 4, 4, 5 };
    [Tooltip("(2026-12-10 사용자) 튕길·연쇄·관통할 때마다 피해 감소 비율 (0.2 = 매번 20%씩 줄어듦, 곱해서 누적)")]
    public float damageDecayPerHit = 0.1f;

    // (2026-12-10 사용자) 첫 타격 스플래시: 첫 타격 자리 반경 안 "다른" 적에게 공격력 × 배율 (첫 타격 받은 적은 기본 피해만)
    [Tooltip("(2026-12-10 사용자) 첫 타격 스플래시 피해 = 공격력 × 값 (머지 레벨별, MinionData.csv Values {0})")]
    public float[] firstHitSplashMuls = { 0.5f, 0.5f, 0.6f, 0.6f, 0.7f };
    [Tooltip("(2026-12-10 사용자) 첫 타격 스플래시 반경 (좁게)")]
    public float firstHitSplashRadius = 0.7f;

    // (2026-12-11 사용자 시트) 기본 스킬: BaseSkillCoolTime(20)초마다 다음에 던지는 돌이 맞히는 적 모두 skillStunDurations초 스턴 (엘리트·보스 절반)
    public const float DEFAULT_SKILL_COOLTIME = 20f;
    public float[] skillStunDurations = { 1f, 1f, 1.5f, 1.5f, 2f };
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);
    public override void ApplySkillSheet(float[][] v) => skillStunDurations = SkillLevels(v, 0, skillStunDurations); // {0} 스턴 시간

    // 설명 {0}% = 첫 타격 스플래시 배율 (Values, 머지 레벨별). {1} = 피해 감소 %(코드 damageDecayPerHit, 설명에 있으면)
    public override void ApplyValuesSheet(float[][] v) => firstHitSplashMuls = SkillLevels(v, 0, firstHitSplashMuls);
    public override string GetBaseDescription(int mergeLv = 0) => FillDecayPercent(base.GetBaseDescription(mergeLv), damageDecayPerHit);
}
