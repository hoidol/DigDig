using UnityEngine;

// (2026-12-10 사용자) OrcGuardian 2단계: 방패 돌진 수치 프리팹 (3.Prefabs/Hero/Skill/OrcGuardian/). OrcGuardianHero.chargeSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class OrcGuardianChargeSkill : HeroSkillConfig
{
    public float chargeDuration = 5f;
    public float chargeDamageMul = 2f;
    [Tooltip("(2026-12-12 사용자) 2배씩 (3 → 6 → 12)")]
    public float chargeSpeed = 12f;
    public float chargeRadius = 0.7f;
    [Tooltip("(2026-12-12 사용자) 끌고 가는 적 1마리마다 속도에서 빼는 비율 (0.09 = 원래 속도의 9%씩 빼기, 이전: 곱). 합이 100%를 넘으면 뒤로 밀림")]
    public float chargeSlowPerPin = 0.09f; // (2026-12-12 사용자 시트) 7% → 9%
    [Tooltip("엘리트에 닿아 있는 동안 속도에서 빼는 비율 (0.4 = 40%)")]
    public float chargeEliteSlow = 0.4f;
    [Tooltip("보스에 닿아 있는 동안 속도에서 빼는 비율 (0.7 = 70%)")]
    public float chargeBossSlow = 0.7f;
    [Tooltip("(2026-12-12 사용자) 빼고 남은 속도가 음수면 그만큼 뒤로(적이 가는 쪽) 밀림. 밀리는 속도 = 돌진 속도 × 넘친 비율 × 이 값 (끄는 적이 많을수록 빨리 밀림)")]
    public float chargePushMul = 1f;
    [Tooltip("(2026-12-12 사용자) 뒤로 밀리는 최대 속도 = 필드에서 가장 빠른 적의 이동 속도 × 이 값 (0.5 = 50%, 적이 없으면 일반 적 2.6 기준)")]
    public float chargePushMaxEnemySpeedRatio = 0.5f;
    [Tooltip("(2026-12-08) 방패 벽이 아닐 때 = 적을 골라 그 적 자리에서 출발. 누른 곳에서 적을 찾는 반경")]
    public float chargeSelectRadius = 1.5f;
    [Tooltip("(2026-12-08) 방패 벽 중 사용 시 막고 있던 적들에게 주는 피해 배율 (시트 Skill2Value {2})")]
    public float chargeWallBurstMul = 2f;
    public float chargeBumpInterval = 0.1f;
    public float chargeBumpWaveRadius = 1.2f;
    [Tooltip("(2026-12-12 사용자) 적에 부딪힐 때마다 그 자리 이펙트 (비면 없음). 후보 = Tools/Hero/Create Guardian Bump Effect Candidates (EffectMaker) → Use Guardian Bump Effect/N")]
    public GameObject bumpEffectPrefab;
    [Tooltip("부딪힘 이펙트 크기 · 남아 있는 시간(초)")]
    public float bumpEffectScale = 1f;
    public float bumpEffectLife = 0.6f;
    [Tooltip("(2026-12-22 사용자) 방패 돌진 동안 용사에 붙는 효과 (몸 가운데 기준, +x = 달리는 방향으로 돌림, 비면 없음). 후보 = Tools/Hero/Create Guardian Shield Fx Candidates → Use Guardian Charge Fx/N")]
    public GameObject chargeFxPrefab;
    public Color dragDustColor = new Color(0.62f, 0.48f, 0.32f, 0.85f);
    public Color dragScrapeColor = new Color(0.35f, 0.25f, 0.16f, 0.8f);
    public float dragFxInterval = 0.06f;   // 자국·먼지 간격(초)
    public float dragDebrisInterval = 0.3f; // 돌 파편 간격(초)
    public float dragScrapeLife = 0.9f;

    [Header("(2026-12-12 사용자) 달리는 동안 뒤로 튀는 흙먼지")]
    [Tooltip("한 번에 뒤로 튀는 흙먼지 수 (dragFxInterval마다)")] public int kickDustCount = 2;
    [Tooltip("흙먼지 크기 (최소·최대)")] public Vector2 kickDustSize = new Vector2(0.16f, 0.28f);
    [Tooltip("뒤로 날아가는 거리")] public float kickDustDistance = 0.45f;
    public float kickDustLife = 0.5f;

    [Header("(2026-12-12 사용자) 돌진이 끝날 때 끝까지 끌린 적")]
    [Tooltip("스턴 시간(초, 엘리트·보스는 안 끌려서 해당 없음)")] public float chargeEndStun = 0.3f;
    [Tooltip("관성으로 그림이 뒤로 밀렸다 앞으로 와서 흔들림: 거리 · 시간")] public float chargeEndSwayDistance = 0.18f;
    public float chargeEndSwayTime = 0.5f;
}
