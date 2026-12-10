using UnityEngine;

// (2026-12-10 사용자) Swordmaster 1단계: 검기 질주 수치 프리팹 (3.Prefabs/Hero/Skill/Swordmaster/). SwordmasterHero.dashSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class SwordmasterDashSkill : HeroSkillConfig
{
    public float dashDuration = 3f;
    public float dashDamageMul = 1.5f;
    public float dashSpeed = 9f; // (2026-12-08 사용자) 4.5 → 9 (2배)
    public float dashRadius = 0.7f;
    public float dashHitInterval = 0.5f;
    [Tooltip("닿은 적에게 출혈을 걸 확률 (0.5 = 50%)")]
    public float dashBleedChance = 0.5f;
    [Tooltip("(2026-12-08) 검기 질주 출혈 시간 (시트 Skill1Value {2})")]
    public float dashBleedDuration = 5f;
    [Tooltip("(2026-12-08) 검기 질주 출혈 0.5초마다 피해 = 슬라임 공격력 × 이 값 (시트 Skill1Value {3}, 0.1 = 10%)")]
    public float dashBleedDamageMul = 0.1f;
    [Tooltip("(2026-12-08) 닿을 때 칼 휘두르기 그림 시간 (기본 공격 0.18초의 3배 빠르게)")]
    public float dashSlashTime = 0.06f;
    public float dashSlashRadius = 0.9f;
    [Tooltip("적 고르기: 누른 곳에서 이 거리 안의 가장 가까운 적")]
    public float selectRadius = 1.5f;
}
