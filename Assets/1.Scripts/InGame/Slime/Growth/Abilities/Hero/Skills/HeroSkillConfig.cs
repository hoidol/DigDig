using UnityEngine;

// (2026-12-10 사용자) 용사 스킬 수치 프리팹의 공용 부모. 스킬마다 하위 클래스 하나 = 프리팹 하나 (3.Prefabs/Hero/Skill/{용사 key}/{번호}_{스킬}.prefab)
//   용사 클래스(…Hero)는 이 프리팹을 참조만 하고 수치를 읽음 → 수치는 스킬 프리팹 인스펙터에서 조절
//   피해량·지속 시간처럼 HeroData.csv Skill{N}Value에 있는 값은 시트가 우선 (프리팹 값 = 시트에 없을 때 기본값)
//   만들기·다시 연결 = 메뉴 Tools/Hero/Create Hero Skill Prefabs (있는 프리팹은 덮어쓰지 않음)
public abstract class HeroSkillConfig : MonoBehaviour
{
    [Tooltip("메모 (게임에서 안 씀)")]
    [TextArea] public string note;
}
