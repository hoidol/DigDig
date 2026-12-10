using UnityEngine;


[CreateAssetMenu(fileName = "Lightning", menuName = "MinionData/C/Lightning")]
public class LightningMinionData : MinionData
{

    public float searchRadius = 2f;
    public float initSearchRadius = 6f;

    [Tooltip("(2026-12-10 사용자) 튕길·연쇄·관통할 때마다 피해 감소 비율 (0.2 = 매번 20%씩 줄어듦, 곱해서 누적)")]
    public float damageDecayPerHit = 0.3f;
    public int[] lightningCounts = { 3, 3, 4, 4, 5 }; // (2026-12-02 사용자) Lv.5 너무 셈 → 3,4,5,6,7에서 줄임


    public override void ApplyValuesSheet(float[][] v) => lightningCounts = SkillLevelsInt(v, 0, lightningCounts); // (2026-12-07) {0} 연쇄 수

    // (2026-12-10 사용자) 설명 {1} = 피해 감소 % (코드 damageDecayPerHit 기준, Values 열엔 없음)
    public override string GetBaseDescription(int mergeLv = 0) => FillDecayPercent(base.GetBaseDescription(mergeLv), damageDecayPerHit);

}
