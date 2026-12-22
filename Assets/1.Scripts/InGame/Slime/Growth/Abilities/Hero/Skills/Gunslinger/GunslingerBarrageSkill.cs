using UnityEngine;

// (2026-12-10 사용자) Gunslinger 2단계: 난사 수치 프리팹 (3.Prefabs/Hero/Skill/Gunslinger/). GunslingerHero.barrageSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill2Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class GunslingerBarrageSkill : HeroSkillConfig
{
    public float barrageExtraRange = 0.5f;
    [Tooltip("(2026-12-05) 타격 수 (시트 Skill2Value {1})")]
    public int barrageHitCount = 3;
    [Tooltip("(2026-12-05) 한 번 타격 피해 = 슬라임 공격력 × 이 값 (0.5 = 50%)")]
    public float barrageHitDamage = 0.5f; // (2026-12-16 사용자 시트) 50% → 70% → (2026-12-21 사용자 시트) 50%
    [Tooltip("(2026-12-05) 타격 간격 (초)")]
    public float barrageHitInterval = 0.5f; // (2026-12-12 사용자) 0.3 → 0.15 → (2026-12-16 사용자 시트) 0.4 → (2026-12-21 사용자 시트) 0.5
    [Tooltip("스턴 확률 (0.5 = 50%)")]
    public float barrageStunChance = 0.5f;
    public float barrageStunTime = 1.5f;

    // (2026-12-21 사용자) 난사 한 번 쏠 때마다(타격마다) 용사 자리에 이펙트. 후보 = Tools/Hero/Create Gunslinger Fire Effect Candidates (EffectMaker)
    [Header("발사 이펙트")]
    [Tooltip("난사 타격마다 용사 자리에 뜨는 이펙트 (비우면 없음)")] public GameObject barrageFireFxPrefab;
    [Tooltip("이펙트를 지우는 시간 (초)")] public float barrageFireFxLife = 0.6f;
    [Tooltip("(2026-12-22 사용자) 난사 발사 레이 (FxBeam 프리팹, 비우면 가는 선). 후보 = 3.Prefabs/Effect/GunslingerRay/Ray_*, 메뉴 Tools/Hero/Use Gunslinger Barrage Ray/N")]
    public GameObject barrageRayFxPrefab;
}
