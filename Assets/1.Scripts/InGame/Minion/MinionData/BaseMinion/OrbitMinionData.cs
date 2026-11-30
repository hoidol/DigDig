using UnityEngine;


[CreateAssetMenu(fileName = "Orbit", menuName = "MinionData/C/Orbit")]
public class OrbitMinionData : MinionData
{
    public int[] orbitCount = { 1, 2, 3, 4, 5 };

    public float orbitRotationSpeed = 120;
    // (2026-11-30) 안 씀: 회전 반경 = MinionData.csv AttackRange
    public float radius = 2;

}