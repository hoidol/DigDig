using UnityEngine;

// (2026-12-10 사용자) Knight 2단계: 칼날 회오리 수치 프리팹 (3.Prefabs/Hero/Skill/Knight/). KnightHero.spinSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class KnightSpinSkill : HeroSkillConfig
{
    public float spinDuration = 5f;
    public float spinRadius = 2.7f; // (2026-12-02) 2 → 3 (1.5배), (2026-12-06 사용자) 3 → 2.7 (90%)
    public float spinDamageMul = 1f;
    public float spinHitInterval = 0.5f; // 같은 적 피해 간격(초) (2026-12-12 사용자) 1초로 바꿨다가 다시 0.5 (시트 설명 "0.5초당", Skill2Value 피해 2/2.5)
    public float spinSlowTime = 3f;
    [Tooltip("둔화 = 이동속도 × 이 값 (0.5 = 50% 감소, 중첩 없음, 발밑 둔화 표시)")]
    public float spinSlowRate = 0.4f; // (2026-12-12 사용자) 이동속도 × 0.4 = 60% 감소
    public float spinRotateSpeed = 2250f; // 도/초 (그림만, 피해와 무관) (2026-12-12 사용자) 900 → 2250 (2.5배)
    public Sprite swordSprite;
    [Header("칼 그림 (HeroSpinBlade)")]
    [Tooltip("도는 칼 수 (같은 간격)")] public int bladeCount = 2;
    [Tooltip("칼 자리 = 반경 × 이 값")] public float bladeDistanceRatio = 0.6f;
    [Tooltip("칼 크기 = 반경 × 이 값")] public float bladeSizeRatio = 0.9f;
    public Color ringColor = new Color(1f, 0.95f, 0.75f, 0.45f);
}
