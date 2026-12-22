using UnityEngine;

// (2026-12-10 사용자) Necromancer 1단계: 망령 소환 수치 프리팹 (3.Prefabs/Hero/Skill/Necromancer/). NecromancerHero.ghostSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class NecromancerGhostSkill : HeroSkillConfig
{
    [Tooltip("(2026-12-08) 망령 프리팹 (3.Prefabs/Hero/Skill/Necromancer/1_Ghost_Fx), 비우면 슬라임 그림을 보라색으로")]
    public HeroGhost ghostPrefab;
    public float ghostDuration = 10f;
    public float ghostDamageMul = 2f;
    public float ghostSlowTime = 3f;
    [Tooltip("(2026-12-05) 이동속도 배율 (0.7 = 30% 감소)")]
    public float ghostSlowMul = 0.5f; // (2026-12-12 사용자 시트) 50% 감소 (이전 40%)
    public float ghostSpeed = 2.5f;
    public float ghostRadius = 0.6f;
    public float hitInterval = 0.5f;
    [Tooltip("(2026-12-22 사용자) 망령에 붙어 같이 다니는 이펙트 (망령 그림 기준 크기, 비우면 그림만). 후보 = 3.Prefabs/Effect/NecroGhost/Ghost_*, 메뉴 Tools/Hero/Use Necromancer Ghost Fx/N")]
    public GameObject ghostFxPrefab;
    [Tooltip("(2026-12-22 사용자) 망령 몸 머티리얼 (셰이더 Slime/SpriteSpirit = 일렁이며 불꽃처럼 흩날리는 영혼, 비우면 기본). 후보 = 3.Prefabs/Effect/NecroGhost/Spirit_*.mat, 메뉴 Tools/Hero/Use Necromancer Ghost Shader/N")]
    public Material ghostMaterial;
}
