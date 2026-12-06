using UnityEngine;


// (2026-12-02 사용자) 처럴 = 빛의 저격수: 넓은 사거리·빠른 공속(수치 = MinionData.csv), 사거리 안 엘리트·보스를 먼저 노림,
// 엘리트·보스를 맞히면 치명타 확률 × bigEnemyCritChanceMul (기본 치명타 확률 = CSV CritChance)
// (이전: 엘리트·보스 피해 배율 1.5~4배 + 일반 적 확률 스턴 → 삭제)
[CreateAssetMenu(fileName = "Iron", menuName = "MinionData/C/Iron")]
public class IronMinionData : MinionData
{
    public float bigEnemyCritChanceMul = 4f; // (2026-12-03 사용자) 2 → 3 → 4 (기본 10% → 강적 40%)

    public override string GetBaseDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Iron.Desc"), bigEnemyCritChanceMul);
    }
}
