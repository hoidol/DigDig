using UnityEngine;


[CreateAssetMenu(fileName = "Pierce", menuName = "MinionData/C/Pierce")]
public class PierceMinionData : MinionData
{
    public int[] pierceCount = { 3, 3, 4, 4, 5 };
    [Tooltip("(2026-12-10 사용자) 튕길·연쇄·관통할 때마다 피해 감소 비율 (0.2 = 매번 20%씩 줄어듦, 곱해서 누적)")]
    public float damageDecayPerHit = 0.3f;

    // (2026-12-11 사용자 시트) 맞은 적 BLEED_CHANCE(30%) 확률로 출혈: bleedDurations초 동안 초당 공격력 × bleedRatios (머지 레벨별)
    public const float BLEED_CHANCE = 0.3f;
    public float[] bleedDurations = { 3f, 3f, 4f, 4f, 5f };
    [Tooltip("(2026-12-11) 출혈 초당 피해 = 공격력 × 이 값 (0.2 = 20%)")] public float[] bleedRatios = { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f };

    // (2026-12-07) {0} 관통 수 / (2026-12-11) {1} 출혈 시간 · {2} 출혈 초당 피해 비율
    public override void ApplyValuesSheet(float[][] v)
    {
        pierceCount = SkillLevelsInt(v, 0, pierceCount);
        bleedDurations = SkillLevels(v, 1, bleedDurations);
        bleedRatios = SkillLevels(v, 2, bleedRatios);
    }

    // (2026-12-10 사용자) 설명 {1} = 피해 감소 % (코드 damageDecayPerHit 기준) — (2026-12-11) 설명이 {1}을 출혈 시간으로 쓰면 Values가 먼저 채움
    public override string GetBaseDescription(int mergeLv = 0) => FillDecayPercent(base.GetBaseDescription(mergeLv), damageDecayPerHit);

}