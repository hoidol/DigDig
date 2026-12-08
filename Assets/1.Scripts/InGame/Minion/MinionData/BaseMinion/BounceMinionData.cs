using UnityEngine;


[CreateAssetMenu(fileName = "Bounce", menuName = "MinionData/C/Bounce")]
public class BounceMinionData : MinionData
{
    public int[] bounces = { 3, 3, 4, 4, 5 };


    // (2026-12-03) 설명 {0} = 튕기는 횟수, {1} = 튕길 때마다 남는 피해 % (BounceMinion bounceBulletSpec.multi 0.7)
    public override void ApplyValuesSheet(float[][] v) => bounces = SkillLevelsInt(v, 0, bounces); // (2026-12-07) {0} 튕기는 횟수
    // {1} = 튕길 때마다 남는 피해 % (Values에 없음 → 코드 값 70)
    public override string GetBaseDescription(int mergeLv = 0)
        => string.Format(TranslateManager.GetTextOr("Minion.Bounce.Desc", desc), bounces.GetByMergeLevel(mergeLv), 70);
}