using UnityEngine;

// (2026-12-10 사용자) Ranger 1단계: 화살비 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger/). RangerHero.arrowRainSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class RangerArrowRainSkill : HeroSkillConfig
{
    public float rainDuration = 5f;
    public float rainRadius = 1.5f;
    public float rainDamageMul = 5f;
    public float rainTickInterval = 1f;
    [Header("화살 그림 (HeroArrowRain)")]
    [Tooltip("화살이 떨어지는 간격(초, 작을수록 많이)")] public float arrowSpawnInterval = 0.05f;
    [Tooltip("화살 하나가 떨어지는 시간(초)")] public float arrowFallTime = 0.18f;
    public Color ringColor = new Color(0.45f, 1f, 0.55f, 0.6f);
}
