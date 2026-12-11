using UnityEngine;
using UnityEngine.Serialization;

// (2026-12-10 사용자) DragonSlayer 2단계: 드래곤 슬래시 수치 프리팹 (3.Prefabs/Hero/Skill/DragonSlayer/). DragonSlayerHero.slashSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class DragonSlayerSlashSkill : HeroSkillConfig
{
    public float slashDamageMul = 10f;
    [Tooltip("(2026-12-11 사용자 시트) 화상 걸린 적 스턴 시간 (시트 Skill2Value {1}, 엘리트·보스는 절반). 이전: 70% 슬로우")]
    [FormerlySerializedAs("slashSlowTime")] public float slashStunTime = 3f;
    [Tooltip("휘두르기 반경 = 슬라임 공격 범위 × 이 값")]
    public float slashRangeMul = 1.5f;
    public float slashAngle = 360f; // (2026-12-01 사용자) 360°
}
