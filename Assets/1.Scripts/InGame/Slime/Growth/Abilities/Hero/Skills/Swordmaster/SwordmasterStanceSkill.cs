using UnityEngine;

// (2026-12-10 사용자) Swordmaster 2단계: 검성의 자세 수치 프리팹 (3.Prefabs/Hero/Skill/Swordmaster/). SwordmasterHero.stanceSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class SwordmasterStanceSkill : HeroSkillConfig
{
    public float stanceDuration = 3f; // (2026-12-12 사용자 시트 1.5/2.5) → (2026-12-16 사용자 시트 3/4)
    public float stanceRangeAdd = 0.5f;
    [Tooltip("(2026-12-12 사용자 시트) 자세 중 출혈 걸린 적을 때리면 이 확률로 스턴")]
    public float stanceStunChance = 0.4f; // (2026-12-24 시트) 40%
    [Tooltip("(2026-12-12 사용자 시트) 자세 동안 공격 속도 증가 (시트 Skill2Value {2}, 0.5 = +50%)")]
    public float stanceAttackSpeedAdd = 0.5f;
    [Tooltip("(2026-12-12 사용자 시트) 스턴 시간 (시트 Skill2Value {3}, 이전 {2}, 엘리트·보스 절반)")]
    public float stanceStunTime = 2f;

    [Header("(2026-12-12 사용자) 자세 중 기본 공격 휘두르기")]
    [Tooltip("늘어난 범위(공격 범위 +{1}) 부분 호 색 (평소 휘두르기 색에서 살짝 금색 쪽)")]
    public Color stanceSwingColor = new Color(1f, 0.85f, 0.45f, 0.85f);
    [Tooltip("늘어난 범위 호 굵기 = 늘어난 범위 × 이 값")]
    public float stanceSwingWidthMul = 0.7f;

    [Header("(2026-12-12 사용자) 발도 효과 (자세를 켤 때)")]
    [Tooltip("발도 색 (자세 중 치명타 노란 빛과 맞춤)")]
    public Color drawColor = new Color(1f, 0.85f, 0.35f, 1f);
    [Tooltip("첫 일섬(가로) 길이 = 공격 범위 × 이 값 · 굵기 · 시간")]
    public float drawSlashLengthMul = 2.2f;
    public float drawSlashWidth = 0.28f;
    public float drawSlashTime = 0.35f;
    [Tooltip("두 번째 교차 일섬이 나오는 시간 · 기울기(도)")]
    public float drawSecondDelay = 0.07f;
    public float drawSecondAngle = -28f;
    [Tooltip("방사형 검광 줄 수 (0 = 없음) · 길이 = 공격 범위 × 이 값")]
    public int drawRayCount = 10;
    public float drawRayLengthMul = 0.55f;
    [Tooltip("검광이 퍼지기 시작하는 시간")]
    public float drawRayDelay = 0.1f;

    [Header("(2026-12-22 사용자) 효과 추가")]
    [Tooltip("자세 동안 제일검을 따라다니는 이펙트 (끝나면 사라짐, 비우면 없음). 후보 = 3.Prefabs/Effect/Swordmaster/Stance_*, 메뉴 Tools/Hero/Use Swordmaster Stance Aura/N")]
    public GameObject stanceAuraFxPrefab;
    [Tooltip("자세 중 출혈 적을 때려 확정 치명타가 터질 때 그 적 자리 이펙트 (비우면 없음). 후보 = 3.Prefabs/Effect/Swordmaster/Crit_*, 메뉴 Tools/Hero/Use Swordmaster Crit Fx/N")]
    public GameObject stanceCritFxPrefab;
}
