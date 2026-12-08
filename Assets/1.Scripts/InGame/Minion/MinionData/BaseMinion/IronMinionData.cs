using UnityEngine;


// (2026-12-02 사용자) 처럴 = 빛의 저격수: 넓은 사거리·빠른 공속(수치 = MinionData.csv), 사거리 안 엘리트·보스를 먼저 노림,
// 엘리트·보스를 맞히면 치명타 확률 × bigEnemyCritChanceMul (기본 치명타 확률 = CSV CritChance)
// (이전: 엘리트·보스 피해 배율 1.5~4배 + 일반 적 확률 스턴 → 삭제)
[CreateAssetMenu(fileName = "Iron", menuName = "MinionData/C/Iron")]
public class IronMinionData : MinionData
{
    public float[] bigEnemyCritChanceMuls = { 3f, 3f, 4f, 4f, 5f }; // (2026-12-07) 시트 Values {0} 강적 치명타 확률 배율 (머지 레벨별)

    public float[] critSplashRatios = { 0.3f, 0.3f, 0.4f, 0.4f, 0.5f }; // (2026-12-08 사용자) 시트 Values {1} 강적 치명타 때 주변 폭발 피해 비율 (머지 레벨별)

    public override void ApplyValuesSheet(float[][] v)
    {
        bigEnemyCritChanceMuls = SkillLevels(v, 0, bigEnemyCritChanceMuls);
        critSplashRatios = SkillLevels(v, 1, critSplashRatios);
    }
}
