using UnityEngine;

// (2026-12-10 사용자) OrcGuardian 1단계: 방패 벽 수치 프리팹 (3.Prefabs/Hero/Skill/OrcGuardian/). OrcGuardianHero.wallSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class OrcGuardianWallSkill : HeroSkillConfig
{
    public float wallDuration = 5f;
    public float wallDamageMul = 2f;
    public float wallRadius = 0.7f;
    [Tooltip("엘리트·보스 이동속도 배율 (0.5 = 50% 감소)")]
    public float wallBigEnemySlow = 0.5f;
    [Tooltip("(2026-12-12 사용자) 한 번에 막는 최대 적 수 (시트 Skill1Value {3}이 우선)")]
    public int wallMaxBlock = 8;
    [Tooltip("(2026-12-07) 누른 곳 내려찍기 범위 피해 반경")]
    public float slamRadius = 1.5f;
    public float slamDamageMul = 3f;

    [Header("(2026-12-12 사용자) 내려찍기 그림: 용사가 위에서 떨어져 내려찍음 → 착지 순간 범위 피해 + 흙먼지 + 쇼크웨이브")]
    [Tooltip("떨어지기 시작하는 높이 (월드)")] public float dropHeight = 4f;
    [Tooltip("떨어지는 시간(초). 이 시간 뒤에 내려찍기 피해")] public float dropTime = 0.22f;
    [Tooltip("가속 정도: 위치 = 높이 × (1 - k^값), 클수록 처음엔 천천히·땅 가까이서 확 빨라짐 (2026-12-12 사용자 6)")] public float dropPower = 6f;
    [Tooltip("착지 때 용사가 납작해졌다 출렁이는 시간(초)")] public float dropSquashTime = 0.3f;
    [Tooltip("착지 때 납작해지는 정도 (0.3 = 가로 +30%·세로 -30%)")] public float dropSquash = 0.3f;
    [Tooltip("착지 때 흙먼지 덩어리(공용 스플래시) 크기 = 내려찍기 반경 × 이 값 (0 = 없음)")] public float dropSplashScale = 0.8f;
    [Tooltip("착지 때 튀는 흙먼지 색")] public Color dropDustColor = new Color(0.62f, 0.48f, 0.32f, 0.85f);
    [Tooltip("착지 때 흙먼지 덩어리 수")] public int dropDustCount = 10;

    [Header("(2026-12-22 사용자) 효과 (비면 없음). 후보 = Tools/Hero/Create Guardian Shield Fx Candidates (EffectMaker)")]
    [Tooltip("방패 벽이 서 있는 동안 용사에 붙는 효과 (몸 가운데 기준, 벽이 끝나거나 돌진으로 바뀌면 사라짐). Use Guardian Wall Fx/N")]
    public GameObject wallFxPrefab;
    [Tooltip("적이 방패 벽에 새로 막히는 순간 그 적 자리 효과 (한 번). Use Guardian Block Fx/N")]
    public GameObject blockFxPrefab;
}
