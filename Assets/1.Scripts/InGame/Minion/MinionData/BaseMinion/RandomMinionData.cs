using UnityEngine;


// 데미지 범위가 넓은 슬라임: AttackPower에 중간값만 넣고 attackPowerRandomRatio(예: 0.67)로 최소~최대 결정
[CreateAssetMenu(fileName ="Random",menuName = "MinionData/C/Random")]
public class RandomMinionData : MinionData
{
    // (2026-12-05) 스킬 = skillDuration초 동안 공속 × skillAttackSpeedMul. 쿨타임 = BaseSkillCoolTime 열
    //   시트 BaseSkillValues = {0} 지속 · {1} 공속 증가 비율 (설명 "{1}% 증가" → 1 = +100% = 공속 ×2, 2026-12-20 사용자: 기본 +100% · 진화 +150%)
    public float skillDuration = 4f;
    public float skillAttackSpeedMul = 2f;

    public override void ApplySkillSheet(float[][] v)
    {
        skillDuration = SkillAt(v, 0, skillDuration);
        float inc = SkillAt(v, 1, float.NaN);
        if (!float.IsNaN(inc))
            skillAttackSpeedMul = 1f + inc;
    }
    public override string GetBaseDescription(int mergeLv =0)
    {
        float mid = GetMinionStat(StatType.AttackPower).GetValue<float>(mergeLv);
        return string.Format(TranslateManager.GetText("Minion.Random.Desc"),
            Mathf.RoundToInt(mid * (1f - attackPowerRandomRatio)),
            Mathf.RoundToInt(mid * (1f + attackPowerRandomRatio)));
    }
}
