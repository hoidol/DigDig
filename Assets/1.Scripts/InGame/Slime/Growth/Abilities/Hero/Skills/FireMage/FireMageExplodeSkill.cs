using UnityEngine;

// (2026-12-10 사용자) FireMage 2단계: 화염 폭발 수치 프리팹 (3.Prefabs/Hero/Skill/FireMage/). FireMageHero.explodeSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class FireMageExplodeSkill : HeroSkillConfig
{
    public float explodeDamageMul = 3f;
    public float explodeStun = 3f;
    [Tooltip("폭발 범위 = 슬라임 공격 범위 × 이 값")]
    public float explodeRangeMul = 1.5f; // (2026-12-12 사용자) 2 → 1.5
}
