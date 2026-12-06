using UnityEngine;


// [A] 버서커: 근접 공격, 공격 사거리(AttackRange) 안에서 적이 죽을 때마다 공속 중첩 (중첩당 attackSpeedPerStacks, 최대 maxStack)
// 마지막 처치 후 stackDuration 동안 처치가 없으면 중첩 전부 사라짐 → 적이 계속 죽는 자리에 둬야 유지
[CreateAssetMenu(fileName = "Berserker", menuName = "MinionData/A/Berserker")]
public class BerserkerMinionData : MinionData
{
    // mergeLv별 중첩당 공속 증가 (0.05 = 5%, 합연산 후 곱)
    public float[] attackSpeedPerStacks = { 0.1f, 0.125f, 0.15f, 0.175f, 0.2f };
    // 최대 중첩 (강화로 늘어남)
    public int maxStack = 10;
    // 마지막 처치 후 중첩 유지 시간(초)
    public float stackDuration = 3f;

    // (2026-12-05 사용자) 기본 스킬 광분: 쿨타임(BaseSkillCoolTime)마다 frenzyDurations초 동안 FRENZY_TICK초 간격으로 공격 범위 안 모든 적에게 공격력 × frenzyDamageRatio
    //   시트 BaseSkillValues = {0} 지속(머지 레벨별) · {1} 피해 비율
    public float[] frenzyDurations = { 2f, 2.5f, 3f, 3.5f, 5f };
    public float frenzyDamageRatio = 0.5f;
    public const float FRENZY_TICK = 0.5f;
    public const float DEFAULT_SKILL_COOLTIME = 15f;
    public float SkillCooltime => GetSkillCooltime(DEFAULT_SKILL_COOLTIME);

    public override void ApplySkillSheet(float[][] v)
    {
        frenzyDurations = SkillLevels(v, 0, frenzyDurations);
        frenzyDamageRatio = SkillAt(v, 1, frenzyDamageRatio);
    }

    public override string GetBaseDescription(int mergeLv = 0)
    {
        int percent = Mathf.RoundToInt(attackSpeedPerStacks.GetByMergeLevel(mergeLv) * 100f);
        return string.Format(TranslateManager.GetText("Minion.Berserker.Desc"), GetBaseStat(StatType.AttackRange)?.GetValue<float>(mergeLv) ?? 0f, percent, maxStack, stackDuration);
    }
}
