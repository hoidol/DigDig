using UnityEngine;

// (2026-12-10 사용자) Knight 1단계: 심판의 대검 수치 프리팹 (3.Prefabs/Hero/Skill/Knight/). KnightHero.greatswordSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class KnightGreatswordSkill : HeroSkillConfig
{
    [Tooltip("(2026-12-08) 심판의 대검 그림 (2.Sprites/Hero/Weapon/Knight_Sword, 칼끝이 오른쪽). 비우면 swordSprite")]
    public Sprite greatswordSprite;
    [Tooltip("(2026-12-15 사용자) 1.5 → 1.725 (+15%)")]
    public float greatswordRadius = 1.725f;
    [Tooltip("(2026-12-15 사용자) 1단계 스킬 강화 카드를 고르면 범위 × 이 값 (1.25 = +25%)")]
    public float enhancedRadiusMul = 1.25f;
    [Header("(2026-12-15 사용자) 대검이 꽂혀 있는 동안 범위 안 적 슬로우")]
    [Tooltip("이동속도 배율 (0.6 = 40% 슬로우)")] public float areaSlowRate = 0.6f;
    [Tooltip("범위를 나가도 남는 슬로우 시간(초)")] public float areaSlowLinger = 0.3f;
    [Tooltip("범위 안 적을 다시 확인하는 간격(초)")] public float areaSlowTick = 0.15f;
    public float greatswordDamageMul = 20f;
    public float greatswordStun = 5f;
    public float greatswordFallTime = 0.3f;
    [Header("대검 떨어지는 그림 (HeroGreatSwordDrop)")]
    [Tooltip("(2026-12-20 사용자) 대검 연출 프리팹 (3.Prefabs/Hero/Skill/Knight/GreatswordDrop): 늘어남·박힘·흔들림·땅 갈라짐·착탄 이펙트 설정. 비우면 코드 기본 모양")]
    public HeroGreatSwordDrop dropPrefab;
    [Tooltip("떨어지기 시작하는 높이")] public float fallHeight = 12f;
    [Tooltip("가속 정도 (위치 = 높이 × (1 - k^값), 클수록 처음엔 천천히·땅 가까이서 빠르게)")] public float fallPower = 2.6f;
    [Tooltip("(2026-12-13 사용 안 함: 꽂혀 있는 시간 = 스턴 시간) 스턴 시간을 모를 때만 쓰는 남는 시간(초)")] public float stayTime = 0.5f;
    public Color warnColor = new Color(1f, 0.35f, 0.25f, 0.8f);
    public Color areaColor = new Color(0.55f, 0.8f, 1f, 0.6f);
    [Header("(2026-12-22 사용자) 착탄 강화 이펙트")]
    [Tooltip("대검이 꽂힐 때 착탄 자리에 한 번 재생 (기존 착탄 이펙트에 더해짐, 크기 = 반경 ÷ 1.725). 후보 = 3.Prefabs/Effect/KnightSkill/Greatsword_*, 메뉴 Tools/Hero/Use Knight Greatsword Fx/N")]
    public GameObject impactFxPrefab;
    [Tooltip("착탄 이펙트를 지우는 시간(초)")] public float impactFxLife = 2f;
}
