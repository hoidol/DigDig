using UnityEngine;


[CreateAssetMenu(fileName = "Flame", menuName = "MinionData/C/Flame")]
public class FlameMinionData : MinionData
{
    public float burnDuration = 4;
    // (2026-12-01) 화상 초당 피해 = 현재 공격력 × 이 비율, 올림 (이전: 머지 레벨별 고정값 2/3/4/5/6)
    public float burnDpsRatio = 0.3f;

    public override string GetDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Flame.Desc"), burnDuration, Mathf.RoundToInt(burnDpsRatio * 100));
    }
}
