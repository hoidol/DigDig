using UnityEngine;


[CreateAssetMenu(fileName = "Bounce", menuName = "MinionData/C/Bounce")]
public class BounceMinionData : MinionData
{
    // (2026-12-12 사용자) 물수제비 튀는 횟수 = 머지 레벨별 (2026-12-15부터 MinionData.csv Values {0}, BounceMinion.GetBullet). 이전 2026-12-10: 3 고정
    public int[] bounceCounts = { 3, 3, 4, 4, 5 };
    // (2026-12-15 사용자 시트) 플릭 = 제어형: 튕기며 맞은 적마다 슬로우 (첫 타격 슬로우가 가장 강하고 튕길 때마다 약해짐), 첫 타격 스플래시 피해 삭제
    [Tooltip("(2026-12-15 사용자) 튕길 때마다 피해 감소 비율 (머지 레벨별, MinionData.csv Values {2}, 0.15 = 매번 15%씩 줄어듦, 곱해서 누적)")]
    public float[] damageDecayPerHits = { 0.15f, 0.14f, 0.13f, 0.12f, 0.10f };
    [Tooltip("(2026-12-15 사용자) 첫 타격 슬로우 (느려지는 양, 0.3 = 30% 느려짐). 설명의 \"첫 타격 슬로우 30%\"와 같아야 함")]
    public float firstHitSlow = 0.3f;
    [Tooltip("(2026-12-15 사용자) 튕길 때마다 슬로우 감소 (%p, 머지 레벨별, MinionData.csv Values {3}). 0.1 → 30% · 20% · 10% …")]
    public float[] slowDecayPerHits = { 0.1f, 0.09f, 0.08f, 0.07f, 0.06f };
    [Tooltip("(2026-12-15 사용자) 슬로우 시간(초, 머지 레벨별, MinionData.csv Values {1})")]
    public float[] slowDurations = { 3f, 3f, 4f, 4f, 5f };

    // hitIndex번째 타격(0 = 첫 타격)의 느려지는 양
    public float GetSlowAmount(int mergeLv, int hitIndex) =>
        Mathf.Max(0f, firstHitSlow - slowDecayPerHits.GetByMergeLevel(mergeLv) * hitIndex);

    // (2026-12-11 사용자 시트) 기본 스킬: BaseSkillCoolTime(20)초마다 다음에 던지는 돌이 맞히는 적 모두 skillStunDurations초 스턴 (엘리트·보스 절반)
    public const float DEFAULT_SKILL_COOLTIME = 20f;
    public float[] skillStunDurations = { 1f, 1f, 1.5f, 1.5f, 2f };
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);
    public override void ApplySkillSheet(float[][] v) => skillStunDurations = SkillLevels(v, 0, skillStunDurations); // {0} 스턴 시간

    // (2026-12-15 사용자 시트) Values = {0} 튕기는 횟수 · {1} 슬로우 시간(초) · {2} 튕길 때마다 피해 감소 · {3} 튕길 때마다 슬로우 감소 (모두 레벨별)
    public override void ApplyValuesSheet(float[][] v)
    {
        bounceCounts = SkillLevelsInt(v, 0, bounceCounts);
        slowDurations = SkillLevels(v, 1, slowDurations);
        damageDecayPerHits = SkillLevels(v, 2, damageDecayPerHits);
        slowDecayPerHits = SkillLevels(v, 3, slowDecayPerHits);
    }
}
