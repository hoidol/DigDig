using UnityEngine;


// (2026-12-02 사용자) 처럴 = 빛의 저격수: 넓은 사거리·빠른 공속(수치 = MinionData.csv), 사거리 안 엘리트·보스를 먼저 노림,
// 엘리트·보스를 맞히면 치명타 확률 × bigEnemyCritChanceMul (기본 치명타 확률 = CSV CritChance)
// (이전: 엘리트·보스 피해 배율 1.5~4배 + 일반 적 확률 스턴 → 삭제)
[CreateAssetMenu(fileName = "Ray", menuName = "MinionData/C/Ray")]
public class RayMinionData : MinionData
{
    public float[] bigEnemyCritChanceMuls = { 3f, 3f, 4f, 4f, 5f }; // (2026-12-07) 시트 Values {0} 강적 치명타 확률 배율 (머지 레벨별)

    public float[] critSplashRatios = { 0.3f, 0.3f, 0.4f, 0.4f, 0.5f }; // (2026-12-08 사용자) 시트 Values {1} 강적 치명타 때 주변 폭발 피해 비율 (머지 레벨별)

    // (2026-12-21 사용자) 가운데 칸(TileManager.IsCenterTile)에 있으면 피해 × 이 값. 시트 Values {2} (머지 레벨별, 진화해도 같음)
    //   (이전: 멀리 있는 적일수록 피해 증가 RayDistanceForce → 적이 사거리 원을 지나가서 칸 차이가 거의 없어 삭제)
    public float[] centerTileDamageMuls = { 1.2f, 1.2f, 1.2f, 1.2f, 1.2f }; // (2026-12-21 사용자) 1.5 → 1.2 (너무 좋음)

    public override void ApplyValuesSheet(float[][] v)
    {
        bigEnemyCritChanceMuls = SkillLevels(v, 0, bigEnemyCritChanceMuls);
        critSplashRatios = SkillLevels(v, 1, critSplashRatios);
        centerTileDamageMuls = SkillLevels(v, 2, centerTileDamageMuls);
    }

    public override bool IsBonusTile(Tile tile) => tile != null && TileManager.IsCenterTile(tile.index);
}
