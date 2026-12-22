using UnityEngine;

// (2026-12-10 사용자) Gunslinger 1단계: 짜릿한 속사 수치 프리팹 (3.Prefabs/Hero/Skill/Gunslinger/). GunslingerHero.rapidSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class GunslingerRapidSkill : HeroSkillConfig
{
    public float rapidDuration = 6f;
    [Tooltip("공속 증가 비율 (0.3 = +30%)")]
    public float rapidAttackSpeed = 0.3f; // (2026-12-12) 시트 {1}이 탄 피해로 바뀌어 이 값은 프리팹에서만 정함
    [Tooltip("(2026-12-12 사용자 시트) 속사 중 탄 1발 피해 = 슬라임 공격력 × 이 값 (시트 Skill1Value {1})")]
    public float rapidShotDamageMul = 0.6f;

    // (2026-12-12 사용자) 속사 중 총을 쏠 때마다 보안관 쪽에서 작은 쇼크웨이브
    [Header("사격 쇼크웨이브")]
    [Tooltip("최대 반경 (월드)")] public float shotWaveRadius = 1.2f;
    [Tooltip("밀어내는 정도 (화면 높이 비율, 0 = 끔)")] public float shotWaveStrength = 0.01f;
    [Tooltip("퍼지는 시간 (실제 초)")] public float shotWaveTime = 0.25f;

    // (2026-12-21 사용자) 속사 중 사격마다(2발 중 첫 발 = 쏘는 타이밍) 총구 이펙트. 프리팹은 오른쪽(+x)을 향하게 만들고 코드가 적 쪽으로 돌림
    // 후보 = Tools/Hero/Create Gunslinger Fire Effect Candidates (EffectMaker)
    [Header("발사 이펙트")]
    [Tooltip("속사 중 사격마다 총구에 뜨는 이펙트 (오른쪽 방향 기준, 비우면 없음)")] public GameObject rapidFireFxPrefab;
    [Tooltip("이펙트를 지우는 시간 (초)")] public float rapidFireFxLife = 0.4f;
    [Tooltip("(2026-12-22 사용자) 속사 중 발사 레이 (FxBeam 프리팹, 비우면 가는 선). 후보 = 3.Prefabs/Effect/GunslingerRay/Ray_*, 메뉴 Tools/Hero/Use Gunslinger Rapid Ray/N")]
    public GameObject rapidRayFxPrefab;
}
