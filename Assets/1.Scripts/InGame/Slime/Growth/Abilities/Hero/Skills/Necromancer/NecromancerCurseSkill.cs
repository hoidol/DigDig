using UnityEngine;

// (2026-12-10 사용자) Necromancer 2단계: 저주 수치 프리팹 (3.Prefabs/Hero/Skill/Necromancer/). NecromancerHero.curseSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class NecromancerCurseSkill : HeroSkillConfig
{
    public float curseDuration = 5f;
    public float curseDamageBonus = 0.5f;
    public float curseStun = 3f;
    [Tooltip("(2026-12-29 시트) 저주 범위 = 슬라임 공격 범위 × 이 값 (이전 1)")] public float curseRangeMul = 1.5f;

    [Header("이펙트 (2026-12-22 사용자)")]
    [Tooltip("저주 시전 때 슬라임 발밑에 생기는 검은 보라 해골 마법진 (반경 castFxDesignRadius 기준, 저주 범위만큼 키움). 고르기 = Tools/Hero/Use Necromancer Curse Cast Fx/N (후보 3.Prefabs/Effect/Necromancer). 비우면 예전 보라 고리")]
    public GameObject castFxPrefab;
    public float castFxDesignRadius = 3f;
    [Tooltip("저주 걸린 적마다 머리 위에 뜨는 표식. 비우면 Stigma")]
    public GameObject curseMarkFxPrefab;
}
