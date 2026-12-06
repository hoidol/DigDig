using UnityEngine;


[CreateAssetMenu(fileName = "Flame", menuName = "MinionData/C/Flame")]
public class FlameMinionData : MinionData
{
    public float burnDuration = 4;
    // (2026-12-01) 화상 초당 피해 = 현재 공격력 × 이 비율, 올림 (이전: 머지 레벨별 고정값 2/3/4/5/6)
    public float burnDpsRatio = 0.3f;
    // (2026-12-05 사용자) 기본 스킬(쿨타임마다 주변 모든 적 화상) 수치 = 시트 BaseSkillValues: {0} 화상 시간(머지 레벨별) · {1} 초당 피해 비율(공격력 ×)
    public float[] skillBurnDurations = { 2f, 2.5f, 3f, 3.5f, 4f };
    public float skillBurnDpsRatio = 0.3f;

    public override void ApplySkillSheet(float[][] v)
    {
        skillBurnDurations = SkillLevels(v, 0, skillBurnDurations);
        skillBurnDpsRatio = SkillAt(v, 1, skillBurnDpsRatio);
    }

    public override string GetBaseDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Flame.Desc"), burnDuration, Mathf.RoundToInt(burnDpsRatio * 100));
    }
}
