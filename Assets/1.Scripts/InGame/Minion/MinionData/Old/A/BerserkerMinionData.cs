using UnityEngine;


// 할키(버서커): 근접 공격. (2026-12-08 사용자) 공격 범위 안에서 적이 죽을 때마다 광분력 +1 → RageMax(시트 BaseSkillCoolTime = 필요 처치 수, 15)가 차면 광분
//   (이전: 처치마다 공속 중첩·쿨타임 15초 → 삭제)
[CreateAssetMenu(fileName = "Berserker", menuName = "MinionData/A/Berserker")]
public class BerserkerMinionData : MinionData
{
    // (2026-12-08 사용자 시트) 기본 스킬: 광분력이 차면 공격 범위 안 모든 적에게 BLEED_DURATION초 출혈, 총 피해 = 공격력 × bleedRatios (시트 BaseSkillValues {0}, 머지 레벨별)
    public float[] bleedRatios = { 1.5f, 2f, 2.5f, 3f, 3.5f };
    public const float BLEED_DURATION = 3f;
    [Tooltip("(2026-12-08 사용자 시트) 기본 공격 한 번에 동시에 때리는 적 수 (설명 글씨 2기)")] public int baseTargets = 2;
    public const int DEFAULT_RAGE_MAX = 15;
    // 광분 발동에 필요한 처치 수 = 시트 BaseSkillCoolTime (시간 아님)
    public int RageMax => Mathf.Max(1, Mathf.RoundToInt(GetSkillCooltime(DEFAULT_RAGE_MAX)));
    protected override bool SkillCooltimeIsTime => false; // 설명 머리말에 "쿨타임 N초" 안 씀

    public override void ApplySkillSheet(float[][] v)
    {
        bleedRatios = SkillLevels(v, 0, bleedRatios);
    }

    // 설명 {0} = 광분력 최대 (번역 Minion.Berserker.Desc)
    public override string GetBaseDescription(int mergeLv = 0)
        => string.Format(TranslateManager.GetTextOr("Minion.Berserker.Desc", desc), RageMax);
}
