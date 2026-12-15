using UnityEngine;

// (2026-12-10 사용자) Ranger 2단계: 매의 눈 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger/). RangerHero.hawkEyeSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
// (2026-12-15 사용자) 매의 눈 다시 = 누른 방향(레인저 → 누른 곳)으로 부채꼴 관통 화살을 발사 횟수만큼 (횟수 = 누르는 횟수)
//   시트 Skill2Value = {0} 화살 피해 배율 · {1} 발사 횟수 · {2} 스턴 확률 · {3} 스턴 시간. 아래 "부채꼴 관통 화살" 값은 프리팹
public class RangerHawkEyeSkill : HeroSkillConfig
{
    [Header("(2026-12-15) 부채꼴 관통 화살")]
    [Tooltip("시트에 없을 때 화살 피해 배율 (슬라임 공격력 ×)")] public float eyeArrowDamageMul = 1f;
    [Tooltip("시트에 없을 때 발사 횟수 (= 누르는 횟수)")] public int eyeShots = 3;
    [Tooltip("한 번에 부채꼴로 나가는 화살 수")] public int eyeArrowCount = 5;
    [Tooltip("부채꼴 전체 각도(도)")] public float eyeFanAngle = 40f;
    [Tooltip("관통 수 (2 = 3명까지 맞힘)")] public int eyePierce = 2;
    [Tooltip("화살 속도")] public float eyeArrowSpeed = 14f;
    [Tooltip("화살이 날아가는 거리")] public float eyeArrowRange = 9f;
    [Tooltip("화살이 적에 닿는 반경")] public float eyeArrowHitRadius = 0.35f;
    [Tooltip("화살 그림 크기 (그림 = RangerHero.arrowSprite)")] public float eyeArrowScale = 1f;
    [Tooltip("조준을 취소했을 때 남은 횟수를 마지막 방향으로 쏘는 간격(초)")] public float eyeAutoShotInterval = 0.15f;
    [Header("(2026-12-15) 스턴 확률·시간 = 시트 없을 때 기본값 / 지속 시간·타겟 수·슬로우·오라 = 이전 지속형 매의 눈 값 (안 씀)")]
    public float eyeDuration = 4f;
    [Tooltip("매의 눈 동안 한 번에 노리는 적 수 (기본 공격 다중 타겟을 이 수로)")] public int eyeTargetCount = 3;
    [Tooltip("(2026-12-12 사용자 시트) 화살에 맞은 적 스턴 확률")] public float eyeStunChance = 0.2f;
    [Tooltip("(2026-12-12 사용자 시트) 스턴 시간 (시트 Skill2Value {1}, 엘리트·보스 절반)")] public float eyeStunDuration = 2f;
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
}
