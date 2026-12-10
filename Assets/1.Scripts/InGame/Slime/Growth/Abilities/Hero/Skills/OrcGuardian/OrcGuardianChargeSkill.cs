using UnityEngine;

// (2026-12-10 사용자) OrcGuardian 2단계: 방패 돌진 수치 프리팹 (3.Prefabs/Hero/Skill/OrcGuardian/). OrcGuardianHero.chargeSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class OrcGuardianChargeSkill : HeroSkillConfig
{
    public float chargeDuration = 5f;
    public float chargeDamageMul = 2f;
    public float chargeSpeed = 3f;
    public float chargeRadius = 0.7f;
    [Tooltip("끌고 가는 적 1마리마다 속도 감소 (0.07 = 7%, 곱)")]
    public float chargeSlowPerPin = 0.07f;
    [Tooltip("엘리트에 닿아 있는 동안 속도 감소 (0.4 = 40%)")]
    public float chargeEliteSlow = 0.4f;
    [Tooltip("보스에 닿아 있는 동안 속도 감소 (0.7 = 70%)")]
    public float chargeBossSlow = 0.7f;
    [Tooltip("(2026-12-08) 방패 벽이 아닐 때 = 적을 골라 그 적 자리에서 출발. 누른 곳에서 적을 찾는 반경")]
    public float chargeSelectRadius = 1.5f;
    [Tooltip("(2026-12-08) 방패 벽 중 사용 시 막고 있던 적들에게 주는 피해 배율 (시트 Skill2Value {2})")]
    public float chargeWallBurstMul = 2f;
    public float chargeBumpInterval = 0.1f;
    public float chargeBumpWaveRadius = 1.2f;
    public Color dragDustColor = new Color(0.62f, 0.48f, 0.32f, 0.85f);
    public Color dragScrapeColor = new Color(0.35f, 0.25f, 0.16f, 0.8f);
    public float dragFxInterval = 0.06f;   // 자국·먼지 간격(초)
    public float dragDebrisInterval = 0.3f; // 돌 파편 간격(초)
    public float dragScrapeLife = 0.9f;
}
