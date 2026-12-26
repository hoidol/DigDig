using UnityEngine;

// (2026-12-10 사용자) Ranger 1단계: 화살비 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger/). RangerHero.arrowRainSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class RangerArrowRainSkill : HeroSkillConfig
{
    public float rainDuration = 5f;
    public float rainRadius = 1.5f;
    public float rainDamageMul = 5f;
    public float rainTickInterval = 1f;
    [Tooltip("(2026-12-11 사용자) 화살비 안 적 이동속도 배율 (0.5 = 50% 감소)")]
    public float rainSlowRate = 0.4f; // (2026-12-24 시트) 이동속도 60% 감소
    [Tooltip("(2026-12-11) 화살비를 벗어난 뒤 감속이 남는 시간 (안에 있는 동안 계속 갱신)")]
    public float rainSlowLinger = 0.6f;
    [Header("화살 그림 (HeroArrowRain)")]
    [Tooltip("화살이 떨어지는 간격(초, 작을수록 많이)")] public float arrowSpawnInterval = 0.05f;
    [Tooltip("화살 하나가 떨어지는 시간(초)")] public float arrowFallTime = 0.18f;
    public Color ringColor = new Color(0.45f, 1f, 0.55f, 0.6f);
    [Tooltip("(2026-12-22 사용자) 떨어지는 화살 이펙트 프리팹 (+x = 앞, 자식 \"Impact\" = 땅에 닿을 때 켜짐). 비우면 화살 그림. 후보 = 3.Prefabs/Effect/RangerArrow/Rain_*, 메뉴 Tools/Hero/Use Ranger Rain Arrow Fx/N")]
    public GameObject fallArrowFxPrefab;
    [Tooltip("(2026-12-22 사용자) 떨어지는 화살 이펙트 여러 개 → 화살마다 랜덤 (비어 있지 않으면 fallArrowFxPrefab 대신). 메뉴 Tools/Hero/Use Ranger Rain Arrow Fx/7+8 Mix")]
    public GameObject[] fallArrowFxPrefabs;

    // 화살 하나에 쓸 이펙트 (여러 개면 랜덤, 없으면 null = 화살 그림)
    public GameObject PickFallArrowFx()
    {
        if (fallArrowFxPrefabs != null && fallArrowFxPrefabs.Length > 0)
        {
            GameObject g = fallArrowFxPrefabs[Random.Range(0, fallArrowFxPrefabs.Length)];
            if (g != null)
                return g;
        }
        return fallArrowFxPrefab;
    }
    [Tooltip("(2026-12-22) 떨어지는 화살 이펙트 크기")] public float fallArrowFxScale = 1f;
}
