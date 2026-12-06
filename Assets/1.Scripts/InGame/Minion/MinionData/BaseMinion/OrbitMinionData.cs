using UnityEngine;


[CreateAssetMenu(fileName = "Orbit", menuName = "MinionData/C/Orbit")]
public class OrbitMinionData : MinionData
{
    public int[] orbitCount = { 1, 2, 3, 4, 5 };

    public float orbitRotationSpeed = 120;
    // (2026-11-30) 안 씀: 회전 반경 = MinionData.csv AttackRange
    public float radius = 2;

    // (2026-12-03) 설명 {0} = 회전체 수
    public override string GetBaseDescription(int mergeLv = 0)
        => string.Format(TranslateManager.GetTextOr("Minion.Orbit.Desc", desc), orbitCount.GetByMergeLevel(mergeLv));

}