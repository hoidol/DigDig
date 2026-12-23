using UnityEngine;

// (2026-12-10 사용자) Knight 2단계: 칼날 회오리 수치 프리팹 (3.Prefabs/Hero/Skill/Knight/). KnightHero.spinSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class KnightSpinSkill : HeroSkillConfig
{
    public float spinDuration = 5f;
    public float spinRadius = 2.7f; // (2026-12-02) 2 → 3 (1.5배), (2026-12-06 사용자) 3 → 2.7 (90%)
    public float spinDamageMul = 1f;
    public float spinHitInterval = 1f; // 같은 적 피해 간격(초) (2026-12-12 사용자) 1초로 바꿨다가 다시 0.5 → (2026-12-23 사용자 시트 "초당", Skill2Value 피해 1/1.5) 1초
    public float spinSlowTime = 3f;
    [Tooltip("둔화 = 이동속도 × 이 값 (0.5 = 50% 감소, 중첩 없음, 발밑 둔화 표시)")]
    public float spinSlowRate = 0.35f; // (2026-12-22 사용자) 이동속도 × 0.35 = 65% 감소 (이전 0.4 = 60%)
    public float spinRotateSpeed = 900f; // 도/초 (그림만, 피해와 무관) (2026-12-12 사용자) 900 → 2250 (2.5배) → (2026-12-22 사용자) 너무 빨라 이펙트가 안 보여 다시 900
    public Sprite swordSprite;
    [Header("칼 그림 (HeroSpinBlade)")]
    [Tooltip("도는 칼 수 (같은 간격)")] public int bladeCount = 2;
    [Tooltip("칼 자리 = 반경 × 이 값")] public float bladeDistanceRatio = 0.6f;
    [Tooltip("칼 크기 = 반경 × 이 값")] public float bladeSizeRatio = 0.9f;
    public Color ringColor = new Color(1f, 0.95f, 0.75f, 0.45f);
    [Header("(2026-12-22 사용자) 회오리 강화 이펙트")]
    [Tooltip("회오리 동안 기사를 따라다니는 이펙트 (크기 = 반경 ÷ spinFxDesignRadius). 후보 = 3.Prefabs/Effect/KnightSkill/Spin_*, 메뉴 Tools/Hero/Use Knight Spin Fx/N")]
    public GameObject spinFxPrefab;
    [Tooltip("spinFxPrefab을 맞춘 기준 반경")] public float spinFxDesignRadius = 2.7f;
    [Tooltip("칼날에 맞은 적 이펙트 (비우면 공용 Hit). 후보 = 3.Prefabs/Effect/KnightSkill/SpinHit_*, 메뉴 Tools/Hero/Use Knight Spin Hit Fx/N")]
    public GameObject spinHitFxPrefab;
    [Tooltip("(2026-12-22 사용자) 도는 칼 한 자루마다 붙는 이펙트 (원점 = 칼 피봇(손잡이 쪽), +x = 칼끝 방향, 크기 = 반경 ÷ spinFxDesignRadius). 후보 = 3.Prefabs/Effect/KnightSkill/Blade_*, 메뉴 Tools/Hero/Use Knight Spin Blade Fx/N")]
    public GameObject bladeFxPrefab;
}
