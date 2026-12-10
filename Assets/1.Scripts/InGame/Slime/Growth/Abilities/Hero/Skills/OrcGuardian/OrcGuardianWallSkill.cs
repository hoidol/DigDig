using UnityEngine;

// (2026-12-10 사용자) OrcGuardian 1단계: 방패 벽 수치 프리팹 (3.Prefabs/Hero/Skill/OrcGuardian/). OrcGuardianHero.wallSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class OrcGuardianWallSkill : HeroSkillConfig
{
    public float wallDuration = 5f;
    public float wallDamageMul = 2f;
    public float wallRadius = 0.7f;
    [Tooltip("엘리트·보스 이동속도 배율 (0.5 = 50% 감소)")]
    public float wallBigEnemySlow = 0.5f;
    [Tooltip("(2026-12-07) 누른 곳 내려찍기 범위 피해 반경")]
    public float slamRadius = 1.5f;
    public float slamDamageMul = 3f;
}
