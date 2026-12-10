using UnityEngine;

// (2026-12-10 사용자) Necromancer 2단계: 저주 수치 프리팹 (3.Prefabs/Hero/Skill/Necromancer/). NecromancerHero.curseSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class NecromancerCurseSkill : HeroSkillConfig
{
    public float curseDuration = 5f;
    public float curseDamageBonus = 0.5f;
    public float curseStun = 3f;
}
