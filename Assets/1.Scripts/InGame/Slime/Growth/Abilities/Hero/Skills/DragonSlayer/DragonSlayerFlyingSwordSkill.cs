using UnityEngine;

// (2026-12-10 사용자) DragonSlayer 1단계: 비검 수치 프리팹 (3.Prefabs/Hero/Skill/DragonSlayer/). DragonSlayerHero.flyingSwordSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class DragonSlayerFlyingSwordSkill : HeroSkillConfig
{
    public float flyingSwordDuration = 3f;
    public float flyingSwordDamageMul = 1.5f;
    [Tooltip("처치하면 에너지 1개 충전 시간의 이 비율만큼 즉시 충전 (0.8 = 80%)")]
    public float flyingSwordEnergyRefund = 0.8f;
    [Tooltip("(2026-12-10) 비검 그림 프리팹 (FlyingSwordSpiral). 만들기 = 메뉴 Tools/Hero/Create Dragon Slayer · Fire Mage Skill Effects (EffectMaker)")]
    public FlyingSwordSpiral flyingSwordPrefab;
    [Tooltip("비검 최대 반경 = 슬라임 공격 범위 × 이 값 (여기 닿으면 그 반경으로 계속 돎, 벌어지는 속도는 비검 프리팹 spreadSpeed)")]
    public float swordEndRadiusMul = 1.6f;
    [Tooltip("칼 하나가 적을 맞히는 반경")]
    public float swordHitRadius = 0.45f;
    [Tooltip("같은 적을 다시 맞히는 간격 (초)")]
    public float swordHitInterval = 0.4f;
}
