using UnityEngine;

// (2026-12-10 사용자) DragonSlayer 1단계: 비검 수치 프리팹 (3.Prefabs/Hero/Skill/DragonSlayer/). DragonSlayerHero.flyingSwordSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class DragonSlayerFlyingSwordSkill : HeroSkillConfig
{
    public float flyingSwordDuration = 3f;
    public float flyingSwordDamageMul = 1.5f;
    [Tooltip("(2026-12-12 사용자 시트) 비검에 맞은 적 화상: 초당 피해 = 슬라임 공격력 × 이 값 (시트 Skill1Value {2})")]
    public float flyingSwordBurnDpsMul = 0.1f;
    [Tooltip("(2026-12-12 사용자 시트) 비검 화상 지속 시간 (초)")]
    public float flyingSwordBurnDuration = 3f;
    [Tooltip("처치하면 에너지 1개 충전 시간의 이 비율만큼 즉시 충전 (0.8 = 80%)")]
    public float flyingSwordEnergyRefund = 0.8f;
    [Tooltip("(2026-12-10) 비검 그림 프리팹 (FlyingSwordSpiral). 만들기 = 메뉴 Tools/Hero/Create Dragon Slayer · Fire Mage Skill Effects (EffectMaker)")]
    public FlyingSwordSpiral flyingSwordPrefab;
    [Tooltip("비검 최대 반경 = 슬라임 공격 범위 × 이 값 (여기 닿으면 그 반경으로 계속 돎, 벌어지는 속도는 비검 프리팹 spreadSpeed)")]
    public float swordEndRadiusMul = 1.6f;
    [Tooltip("(2026-12-12 사용자) 지속 시간의 이 비율 안에 최대 반경까지 벌어짐 (0.5 = 절반 시간에 최대 → 나머지는 최대 반경으로 돎). 비검 프리팹 spreadSpeed보다 느리면 이 값 기준으로 빨라짐. (2026-12-17 사용자) 빠르게 퍼지고 회전 유지 0.5 → 0.15")]
    public float swordSpreadTimeRatio = 0.15f;
    [Tooltip("칼 하나가 적을 맞히는 반경")]
    public float swordHitRadius = 0.45f;
    [Tooltip("같은 적을 다시 맞히는 간격 (초). (2026-12-14 사용자 시트) \"0.5초당\" = 0.5")]
    public float swordHitInterval = 0.5f;
    [Header("회전 끝 → 칼날이 바라보는 방향으로 관통 (2026-12-17 사용자, 이전: 체력 가장 높은 적에게)")]
    [Tooltip("(2026-12-17) 날아가는 거리 = 슬라임 공격 범위 × 이 값 (날아가는 속도 = 비검 프리팹 launchSpeed)")]
    public float launchDistanceMul = 4f;
    [Tooltip("날아가는 칼에 맞은 적 피해 = 슬라임 공격력 × 이 값 (1 = 100%). 칼마다 같은 적은 1번")]
    public float launchDamageMul = 1f;
    [Tooltip("날아가는 칼이 적을 맞히는 반경 (빠르게 나니 지나간 선분 기준)")]
    public float launchHitRadius = 0.45f;
    [Tooltip("(2026-12-12 사용자) 부딪히는 소리(OrbitHit)가 이 시간(실제 초) 안에 겹치면 건너뜀. 0 = 부딪힐 때마다 소리 (2026-12-12 사용자)")]
    public float swordHitSfxGap = 0f;
    [Tooltip("(2026-12-12 사용자) 부딪히는 소리 볼륨 (OrbitHit 기본 볼륨 0.15는 회전체용으로 작아서 비검은 따로 정함)")]
    public float swordHitSfxVolume = 1f;
    [Tooltip("(2026-12-22 사용자) 회전이 끝나 날아가는 비검마다 붙는 효과 (칼끝 = +x, 비우면 없음). 후보 = 3.Prefabs/Effect/DragonSlayer/Fly_*, 메뉴 Tools/Hero/Use Dragon Flying Sword Fx/N")]
    public GameObject launchFxPrefab;
}
