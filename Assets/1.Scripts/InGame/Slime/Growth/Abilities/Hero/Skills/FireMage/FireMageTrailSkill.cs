using UnityEngine;

// (2026-12-10 사용자) FireMage 1단계: 불길 수치 프리팹 (3.Prefabs/Hero/Skill/FireMage/). FireMageHero.fireTrailSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class FireMageTrailSkill : HeroSkillConfig
{
    [Tooltip("(2026-12-11 사용자) 끝점에 도착한 뒤 깔린 불길이 유지되는 시간 (시트 Skill1Value {0})")]
    public float zoneDuration = 2f;
    [Tooltip("(2026-12-11 사용자) 불길 머리가 경로를 거꾸로 올라가는 시간 = 이동 거리 (trailSpeed × 이 값, 입구가 더 가까우면 입구까지)")]
    public float trailMoveTime = 0.75f; // (2026-12-12 사용자) 속도 2배·거리 그대로 (8 × 0.75 = 4 × 1.5 = 6)
    [Tooltip("불길 화상 초당 피해 = 슬라임 공격력 × 이 값 (시트 Skill1Value {1})")]
    public float zoneBurnDpsMul = 0.5f;
    [Tooltip("불길 안 적 이동속도 배율 (0.7 = 30% 감소)")]
    public float zoneInsideSlowRate = 0.4f; // (2026-12-24 시트) 60% 감소 (이전 50%)
    [Tooltip("불길을 벗어난 뒤 감속이 남는 시간 (닿을 때마다 갱신)")]
    public float zoneSlowLinger = 0.6f;
    [Tooltip("(2026-12-10) 불길이 경로를 올라가는 속도")]
    public float trailSpeed = 8f; // (2026-12-12 사용자) 4 → 8
    [Tooltip("불길 반경 (깔린 불길에서 이 거리 안 적이 화상·감속)")]
    public float trailRadius = 0.75f;
    [Tooltip("같은 적에게 다시 화상을 거는 간격")]
    public float trailHitInterval = 0.5f;
    [Tooltip("적 고르기: 누른 곳에서 이 반경 안 가장 가까운 적")]
    public float selectRadius = 1.5f;
    [Tooltip("(2026-12-10) 불길 그림 프리팹 (파티클이 월드 공간 = 지나간 자리에 불꽃이 남음). 만들기 = 메뉴 Tools/Hero/Create Dragon Slayer · Fire Mage Skill Effects (EffectMaker)")]
    public GameObject trailEffectPrefab;
    [Tooltip("(2026-12-11) 지나간 자리 바닥 불 이펙트 (반경 1 기준 → trailRadius × groundScaleMul 배로 늘림, 마그미 마그마 길과 같은 그림)")]
    public GameObject zoneEffectPrefab;
    [Tooltip("(2026-12-11) 바닥 불을 까는 간격 (작을수록 촘촘)")]
    public float groundSpacing = 0.6f;
    [Tooltip("(2026-12-11) 바닥 불 크기 배율 (1 = 불길 반경과 같게)")]
    public float groundScaleMul = 1f;
    [Tooltip("(2026-12-22 사용자) 불길이 고른 적에게 붙는 순간 효과 (비면 예전 임시 SmallExplosion). 후보 = Tools/Hero/Create Fire Mage Fx Candidates → Use Fire Mage Ignite Fx/N")]
    public GameObject igniteFxPrefab;
}
