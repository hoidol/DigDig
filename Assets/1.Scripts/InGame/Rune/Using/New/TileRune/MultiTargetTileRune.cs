using UnityEngine;

// 다중 타겟: 공격마다 chancePercent% 확률로 탄 +addShootCount (Minion.ShootCount에 더해짐, 탄마다 서로 다른 타겟)
// (2026-12-09 사용자 시트) 항상 → 50% 확률 (ShotModifier.RollBonusShootCount가 공격마다 판정)
public class MultiTargetTileRune  : TileRune //타일 위에 설치되는 아이템
{
    public int addShootCount = 1;
    [Range(0f, 100f)] public float chancePercent = 50f;

    protected override void ApplyLevelValue(float v)
    {
        addShootCount = Mathf.RoundToInt(v);
    }

    public override void OnEnter(ITileObject tileObject)
    {
        if (tileObject is IShotModifiable m)
        {
            m.ShotModifier.chanceShootCount += addShootCount;
            m.ShotModifier.chanceShootPercent = chancePercent;
        }
    }

    public override void OnExit(ITileObject tileObject)
    {
        if (tileObject is IShotModifiable m)
            m.ShotModifier.chanceShootCount -= addShootCount;
    }
}
