using UnityEngine;

// (2026-12-10 사용자) Gunslinger 1단계: 짜릿한 속사 수치 프리팹 (3.Prefabs/Hero/Skill/Gunslinger/). GunslingerHero.rapidSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class GunslingerRapidSkill : HeroSkillConfig
{
    public float rapidDuration = 6f;
    [Tooltip("공속 증가 비율 (0.3 = +30%)")]
    public float rapidAttackSpeed = 0.3f;
}
