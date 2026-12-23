using UnityEngine;

// (2026-12-10 사용자) Ranger 2단계: 매의 눈 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger/). RangerHero.hawkEyeSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
// (2026-12-16 사용자, 최신) 매의 눈 = 즉시 발동. 공격 범위 × eyeRangeMul(1.5) 안 적(최대 eyeMaxTargets 10기)마다 관통 화살(관통 +1) 1발씩
//   시트 Skill2Value = {0} 화살 피해 배율 · {1} 스턴 확률 · {2} 스턴 시간
//   (이전 2026-12-15: 누른 방향으로 부채꼴 5발 × 발사 횟수 → 조준·횟수·부채꼴 값 삭제)
// (2026-12-17 사용자, 최신) 매의 눈 = 발동 순간 공격 범위 × eyeRangeMul 안 적 전부를 목록에 담아 가까운 순으로 차례차례
//   적마다 화살 eyeShotsPerTarget(2)발 (eyeShotGap 0.1초 간격), 다음 적으로 넘어가는 간격 = 슬라임 공격 간격 ÷ eyeAttackSpeedMul(2)
//   화살 = 그 적을 따라가 그 적만 맞힘 (관통 없음), 화살마다 슬라임 공격력 × {0}, 적마다 1번 {1} 확률로 {2}초 스턴
//   (이전 2026-12-16: 범위 안 최대 10기에게 관통 화살 1발씩 동시에 → eyeMaxTargets·eyePierce·eyeArrowOvershoot는 안 씀)
// (2026-12-17 사용자, 같은 날 다시 - 최신) 차례차례 말고 한꺼번에: 범위 안 가까운 적 최대 eyeMaxTargets(12)기에게 동시에 1발씩 → eyeShotGap초 뒤 한 번 더. eyeAttackSpeedMul은 안 씀
public class RangerHawkEyeSkill : HeroSkillConfig
{
    [Header("(2026-12-17) 범위 안 적 전부에게 한꺼번에 2발씩")]
    [Tooltip("적마다 쏘는 화살 수")] public int eyeShotsPerTarget = 2;
    [Tooltip("한꺼번에 쏘는 1발째와 2발째 사이 간격(초)")] public float eyeShotGap = 0.5f; // (2026-12-17 사용자) 0.1 → 0.5
    [Tooltip("(이전 차례차례 방식, 안 씀) 다음 적으로 넘어가는 간격 = 슬라임 공격 간격 ÷ 이 값")] public float eyeAttackSpeedMul = 2f;
    [Header("(2026-12-16) 범위 안 적에게 관통 화살 (eyeMaxTargets·eyePierce·eyeArrowOvershoot = 이전 방식, 안 씀)")]
    [Tooltip("시트에 없을 때 화살 피해 배율 (슬라임 공격력 ×)")] public float eyeArrowDamageMul = 1.5f;
    [Tooltip("노리는 범위 = 슬라임 공격 범위 × 이 값")] public float eyeRangeMul = 1.5f;
    [Tooltip("(2026-12-17 사용자) 시트에 없을 때 타겟 최대 수 (범위 안 가까운 적부터). 시트 Skill2Value {3} = 12/16 (강화 16)")] public int eyeMaxTargets = 12;
    [Tooltip("관통 수 (1 = 2명까지 맞힘)")] public int eyePierce = 1;
    [Tooltip("화살 속도")] public float eyeArrowSpeed = 14f;
    [Tooltip("화살이 타겟을 지나 더 날아가는 거리 (관통용)")] public float eyeArrowOvershoot = 2f;
    [Tooltip("화살이 적에 닿는 반경")] public float eyeArrowHitRadius = 0.35f;
    [Tooltip("화살 그림 크기 (그림 = RangerHero.arrowSprite)")] public float eyeArrowScale = 1f;
    [Header("스턴 확률·시간 = 시트 없을 때 기본값 / 지속 시간·타겟 수·슬로우·오라 = 이전 지속형 매의 눈 값 (안 씀)")]
    public float eyeDuration = 4f;
    [Tooltip("(이전, 안 씀) 매의 눈 동안 한 번에 노리는 적 수")] public int eyeTargetCount = 3;
    [Tooltip("화살에 맞은 적 스턴 확률 (시트 Skill2Value {1})")] public float eyeStunChance = 0.3f;
    [Tooltip("스턴 시간 (시트 Skill2Value {2}, 엘리트·보스 절반)")] public float eyeStunDuration = 2f;
    [Tooltip("(2026-12-12 사용자 시트로 안 씀) 화살에 맞은 적 둔화 시간(초)")] public float eyeSlowDuration = 3f;
    [Tooltip("(2026-12-12 사용자 시트로 안 씀) 둔화 느려지는 양 (0.5 = 50%)")] public float eyeSlowAmount = 0.5f;
    [Tooltip("매의 눈 동안 레인저 자리에서 퍼지는 고리 간격(초)")] public float eyePulseInterval = 0.5f;
    [Tooltip("(2026-12-08) 매의 눈 이펙트 색 (초록빛)")] public Color eyeColor = new Color(0.35f, 1f, 0.45f, 1f);
    [Tooltip("매의 눈 동안 레인저 주변 오라 반경")] public float eyeAuraRadius = 0.75f;
    [Tooltip("매의 눈 화살에 맞은 적 초록 스플래시 그림 반경")] public float eyeHitSplashRadius = 0.6f;
    [Tooltip("(2026-12-08 시트) 매의 눈 화살에 맞은 적 주변 스플래시 피해 범위 (맞은 적은 제외)")] public float eyeSplashRadius = 1f;
    [Tooltip("스플래시 피해 배율 (2026-12-12 사용자 시트에서 빠짐 → 0 = 피해 없음, 초록 그림만)")] public float eyeSplashDamageMul = 0f;
    [Tooltip("(2026-12-08) 매의 눈 동안 레인저를 따라다니는 이펙트 프리팹 (비우면 코드 선 오라). 후보 = 3.Prefabs/Effect/RangerEye/Aura_*, 메뉴 Tools/Hero/Use Ranger Eye Aura/N")]
    public GameObject eyeAuraPrefab;
    [Tooltip("(2026-12-08) 매의 눈 화살에 맞은 적 이펙트 프리팹 (비우면 코드 초록 빛·고리). 후보 = 3.Prefabs/Effect/RangerEye/Hit_*, 메뉴 Tools/Hero/Use Ranger Eye Hit/N")]
    public GameObject eyeHitPrefab;
    [Tooltip("(2026-12-22 사용자) 매의 눈 화살 이펙트 프리팹 (+x = 앞, 자식 \"Impact\" = 맞을 때 켜짐 → 있으면 eyeHitPrefab 대신). 비우면 화살 그림만. 후보 = 3.Prefabs/Effect/RangerArrow/Eye_*, 메뉴 Tools/Hero/Use Ranger Eye Arrow Fx/N")]
    public GameObject eyeArrowFxPrefab;

    [Header("(2026-12-24 사용자) 맞은 적이 잘 보이게")]
    [Tooltip("맞은 적 흰 번쩍임 밝기 (0~1, 0 = 안 함)")] public float eyeHitFlashBrighten = 0.9f;
    [Tooltip("번쩍임이 사라지는 시간(초)")] public float eyeHitFlashTime = 0.16f;
    [Tooltip("맞은 적 몸이 찌그러지는 양 배율 (용사 공용 HIT_PUNCH × 이 값, 0 = 안 함)")] public float eyeHitPunchMul = 1.2f;
    [Tooltip("화살 Impact 크기 배율 (화살 이펙트 프리팹이 있을 때)")] public float eyeImpactScale = 1.6f;
    [Tooltip("Impact와 함께 터지는 초록 빛 크기 (0 = 안 함)")] public float eyeHitGlowScale = 1.3f;
}
