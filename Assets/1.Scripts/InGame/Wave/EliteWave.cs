using UnityEngine;

public class EliteWave : BattleWave
{

    public override void StartWave(int wIdx, DefenceType dType)
    {
        base.StartWave(wIdx, dType);
        // (2026-11-30) 엘리트 = wave 방어 타입 (프리팹 {타입}EliteEnemy, 없으면 Normal). 보스·보너스 엘리트는 그대로 Normal
        Enemy enemyPrefab = GameManager.Instance.stageData.GetEnemyPrefab(EnemyType.Elite, dType);
        Enemy enemy = EnemyFieldController.Instance.Instantiate(enemyPrefab);
        enemy?.Spawn(EnemyFieldController.Instance.GetSpawnPosition(), wIdx);
    }
}