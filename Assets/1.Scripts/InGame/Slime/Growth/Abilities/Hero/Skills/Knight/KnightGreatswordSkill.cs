using UnityEngine;

// (2026-12-10 사용자) Knight 1단계: 심판의 대검 수치 프리팹 (3.Prefabs/Hero/Skill/Knight/). KnightHero.greatswordSkill가 이 프리팹을 참조해 값을 읽음
// 피해량·지속 시간처럼 HeroData.csv Skill1Value에 있는 값은 시트가 우선 (여기 값은 시트에 없을 때 쓰는 기본값)
public class KnightGreatswordSkill : HeroSkillConfig
{
    [Tooltip("(2026-12-08) 심판의 대검 그림 (2.Sprites/Hero/Weapon/Knight_Sword, 칼끝이 오른쪽). 비우면 swordSprite")]
    public Sprite greatswordSprite;
    public float greatswordRadius = 1.5f;
    public float greatswordDamageMul = 20f;
    public float greatswordStun = 5f;
    public float greatswordFallTime = 0.3f;
    [Header("대검 떨어지는 그림 (HeroGreatSwordDrop)")]
    [Tooltip("떨어지기 시작하는 높이")] public float fallHeight = 12f;
    [Tooltip("가속 정도 (위치 = 높이 × (1 - k^값), 클수록 처음엔 천천히·땅 가까이서 빠르게)")] public float fallPower = 2.6f;
    [Tooltip("꽂힌 뒤 흐려지며 사라지는 시간(초)")] public float stayTime = 0.5f;
    public Color warnColor = new Color(1f, 0.35f, 0.25f, 0.8f);
    public Color areaColor = new Color(0.55f, 0.8f, 1f, 0.6f);
}
