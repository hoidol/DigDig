using UnityEngine;


[CreateAssetMenu(fileName = "Pierce", menuName = "MinionData/C/Pierce")]
public class PierceMinionData : MinionData
{
    public int[] pierceCount = { 3, 3, 4, 4, 5 };
    [Tooltip("(2026-12-10 사용자) 튕길·연쇄·관통할 때마다 피해 감소 비율 (0.2 = 매번 20%씩 줄어듦, 곱해서 누적)")]
    public float damageDecayPerHit = 0.3f;

    public override void ApplyValuesSheet(float[][] v) => pierceCount = SkillLevelsInt(v, 0, pierceCount); // (2026-12-07) {0} 관통 수

    // (2026-12-10 사용자) 설명 {1} = 피해 감소 % (코드 damageDecayPerHit 기준, Values 열엔 없음)
    public override string GetBaseDescription(int mergeLv = 0) => FillDecayPercent(base.GetBaseDescription(mergeLv), damageDecayPerHit);

}