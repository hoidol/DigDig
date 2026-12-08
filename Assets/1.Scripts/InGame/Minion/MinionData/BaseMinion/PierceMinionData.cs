using UnityEngine;


[CreateAssetMenu(fileName = "Pierce", menuName = "MinionData/C/Pierce")]
public class PierceMinionData : MinionData
{
    public int[] pierceCount = { 3, 3, 4, 4, 5 };

    public override void ApplyValuesSheet(float[][] v) => pierceCount = SkillLevelsInt(v, 0, pierceCount); // (2026-12-07) {0} 관통 수

}