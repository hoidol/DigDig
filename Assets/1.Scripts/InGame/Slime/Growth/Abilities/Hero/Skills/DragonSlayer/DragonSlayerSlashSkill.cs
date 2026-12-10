using UnityEngine;

// (2026-12-10 사용자) DragonSlayer 2단계: 드래곤 슬래시 수치 프리팹 (3.Prefabs/Hero/Skill/DragonSlayer/). DragonSlayerHero.slashSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class DragonSlayerSlashSkill : HeroSkillConfig
{
    public float slashDamageMul = 10f;
    [Tooltip("(2026-12-05) 화상 걸린 적 슬로우 시간 (시트 Skill2Value {1})")]
    public float slashSlowTime = 3f;
    [Tooltip("화상 걸린 적 이동속도 배율 (0.3 = 70% 감소)")]
    public float slashSlowRate = 0.3f; // (2026-12-08 시트) 50 → 70% 슬로우
    [Tooltip("휘두르기 반경 = 슬라임 공격 범위 × 이 값")]
    public float slashRangeMul = 1.5f;
    public float slashAngle = 360f; // (2026-12-01 사용자) 360°
}
