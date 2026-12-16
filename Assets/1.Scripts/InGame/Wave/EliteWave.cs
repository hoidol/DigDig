using UnityEngine;

public class EliteWave : BattleWave
{

    public override void StartWave(int wIdx, DefenceType dType)
    {
        base.StartWave(wIdx, dType);
        // (2026-11-30) 엘리트 = wave 방어 타입 (프리팹 {타입}EliteEnemy, 없으면 Normal). 보스·보너스 엘리트는 그대로 Normal
        // (2026-12-16 사용자) 보급 wave와 겹쳐도 엘리트는 시작 때 바로, 보급 적은 맨 마지막 (BattleWave.SpawnLoop)
        Enemy enemyPrefab = GameManager.Instance.stageData.GetEnemyPrefab(EnemyType.Elite, dType);
        Enemy enemy = EnemyFieldController.Instance.Instantiate(enemyPrefab);
        enemy?.Spawn(EnemyFieldController.Instance.GetSpawnPosition(), wIdx);
        // (2026-12-08 사용자) 엘리트 첫 등장 튜토리얼 (완료 전이면 엘리트 wave마다 시도)
        if (enemy != null && TutorialManager.Instance != null)
            TutorialManager.Instance.TryBegin(TutorialType.Elite);
    }
}
