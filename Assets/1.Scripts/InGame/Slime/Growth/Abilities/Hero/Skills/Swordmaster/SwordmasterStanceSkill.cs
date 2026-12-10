using UnityEngine;

// (2026-12-10 사용자) Swordmaster 2단계: 검성의 자세 수치 프리팹 (3.Prefabs/Hero/Skill/Swordmaster/). SwordmasterHero.stanceSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class SwordmasterStanceSkill : HeroSkillConfig
{
    public float stanceDuration = 5f;
    public float stanceRangeAdd = 0.5f;
}
