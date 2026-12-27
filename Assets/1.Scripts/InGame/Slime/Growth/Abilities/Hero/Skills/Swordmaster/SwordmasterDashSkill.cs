using UnityEngine;

// (2026-12-10 사용자) Swordmaster 1단계: 검기 질주 수치 프리팹 (3.Prefabs/Hero/Skill/Swordmaster/). SwordmasterHero.dashSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class SwordmasterDashSkill : HeroSkillConfig
{
    public float dashDuration = 1.5f; // (2026-12-12 사용자) 속도 1.5배 → 시간 ÷ 1.5 (시트 4/7 → 2.7/4.7) → 사용자 시트 2/3.5 → 0.7/0.9 → (2026-12-16 사용자 시트) 1.5/1.8
    public float dashDamageMul = 1.5f;
    public float dashSpeed = 15.8f; // (2026-12-08 사용자) 4.5 → 9 (2배) → (2026-12-12 사용자) 1.5배 = 13.5 → 1.8배 = 24.3 → (2026-12-16 사용자) 너무 빠름, 65% = 15.8
    public float dashRadius = 0.7f;
    public float dashHitInterval = 0.5f;
    [Tooltip("닿은 적에게 출혈을 걸 확률 (0.5 = 50%)")]
    public float dashBleedChance = 1f; // (2026-12-12 사용자 시트) 확률 없이 닿은 적 모두 출혈
    [Tooltip("(2026-12-12 사용자 시트) 닿은 적 슬로우 시간 (시트 Skill1Value {2})")]
    public float dashSlowDuration = 1.5f;
    [Tooltip("(2026-12-12 사용자 시트) 슬로우 중 이동속도 배율 (0.5 = 50% 감소)")]
    public float dashSlowRate = 0.4f; // (2026-12-24 시트) 60% 슬로우
    [Tooltip("(2026-12-08) 검기 질주 출혈 시간 (시트 Skill1Value {3}, 2026-12-12 이전 {2})")]
    public float dashBleedDuration = 5f;
    [Tooltip("(2026-12-08) 검기 질주 출혈 초당 피해 = 슬라임 공격력 × 이 값 (시트 Skill1Value {4}, 2026-12-12 이전 {3}, 0.1 = 10%)")]
    public float dashBleedDamageMul = 0.1f;
    [Tooltip("(2026-12-08) 닿을 때 칼 휘두르기 그림 시간 (기본 공격 0.18초의 3배 빠르게)")]
    public float dashSlashTime = 0.06f;
    public float dashSlashRadius = 0.9f;
    [Tooltip("적 고르기: 누른 곳에서 이 거리 안의 가장 가까운 적")]
    public float selectRadius = 1.5f;

    [Header("(2026-12-12 사용자) 벨 때 효과")]
    [Tooltip("칼자국 일섬: 적을 가로지르는 선 길이·굵기·시간 (각도는 매번 랜덤)")]
    public float slashMarkLength = 1.1f;
    public float slashMarkWidth = 0.14f;
    public float slashMarkTime = 0.18f;
    public Color slashMarkColor = new Color(0.55f, 0.9f, 1f, 1f);
    [Tooltip("맞은 적 흰 번쩍임 밝기 (평소 피격 0.45) · 사라지는 시간 (평소 0.1)")]
    public float hitFlashBrighten = 0.85f;
    public float hitFlashTime = 0.14f;
    [Tooltip("한 번 질주할 때 첫 타만 히트스톱 (적·용사 모두 이 시간 멈춤)")]
    public float firstHitStop = 0.06f;

    [Header("(2026-12-12 사용자) 달릴 때 효과")]
    [Tooltip("검기 꼬리: 지나간 자리에 남는 띠 굵기·남는 시간")]
    public float trailWidth = 0.45f;
    public float trailTime = 0.22f;
    [Tooltip("질주가 끝난 뒤 꼬리 띠가 서서히 사라지는 시간")]
    public float trailFadeTime = 0.4f;
    [Tooltip("잔상: 남기는 간격·사라지는 시간·처음 진하기 (기본 0.05 · 0.2 · 0.45)")]
    public float afterimageInterval = 0.03f;
    public float afterimageLife = 0.25f;
    public float afterimageAlpha = 0.65f;
    [Tooltip("출발 섬광 + 바닥 충격파 반경")]
    public float startBurstRadius = 1.2f;

    [Header("(2026-12-22 사용자) 효과 추가")]
    [Tooltip("검기 질주가 끝나는 자리 이펙트 (납도, 비우면 없음). 후보 = 3.Prefabs/Effect/Swordmaster/DashEnd_*, 메뉴 Tools/Hero/Use Swordmaster Dash End Fx/N")]
    public GameObject dashEndFxPrefab;
}
