using UnityEngine;

// (2026-12-10 사용자) FireMage 2단계: 화염 폭발 수치 프리팹 (3.Prefabs/Hero/Skill/FireMage/). FireMageHero.explodeSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class FireMageExplodeSkill : HeroSkillConfig
{
    public float explodeDamageMul = 3f;
    public float explodeStun = 3f;
    [Tooltip("폭발 범위 = 슬라임 공격 범위 × 이 값")]
    public float explodeRangeMul = 1.5f; // (2026-12-12 사용자) 2 → 1.5

    [Header("(2026-12-22 사용자) 효과 (비면 예전 임시 이펙트). 후보 = Tools/Hero/Create Fire Mage Fx Candidates (EffectMaker)")]
    [Tooltip("화상 걸린 적이 터질 때 그 적 자리 효과 (적마다 한 번). Use Fire Mage Explode Fx/N")]
    public GameObject explodeFxPrefab;
    [Tooltip("터지는 효과 기본 크기")]
    public float explodeFxScale = 1f;
    [Tooltip("화상 중첩 1개 늘 때마다 크기 + 이 비율 (0.2 = 2중첩 1.2배, 3중첩 1.4배)")]
    public float explodeFxStackScale = 0.2f;
    [Tooltip("화염 폭발을 쓰는 순간 용사(슬라임) 자리 효과 (폭발 범위에 맞춰 크기). Use Fire Mage Cast Fx/N")]
    public GameObject castFxPrefab;
    [Tooltip("시전 효과를 만든 기준 반경 (크기 = 폭발 범위 / 이 값)")]
    public float castFxDesignRadius = 3f;
}
