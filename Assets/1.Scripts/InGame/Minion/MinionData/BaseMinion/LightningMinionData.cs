using UnityEngine;


[CreateAssetMenu(fileName = "Lightning", menuName = "MinionData/C/Lightning")]
public class LightningMinionData : MinionData
{

    public float searchRadius = 2f;
    public float initSearchRadius = 6f;

    public int[] lightningCounts = { 3, 4, 4, 5, 5 }; // (2026-12-02 사용자) Lv.5 너무 셈 → 3,4,5,6,7에서 줄임


    public override string GetBaseDescription(int level = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Lightning.Desc"), lightningCounts.GetByMergeLevel(level));
    }

}
