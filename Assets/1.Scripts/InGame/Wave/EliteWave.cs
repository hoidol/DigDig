using UnityEngine;

public class EliteWave : BattleWave
{
    // (2026-12-28 사용자) 적 특성 쌍둥이 엘리트: 엘리트 여러 마리(체력 배율) — 1마리 = wave 시작, 나머지 = 일반 적 마지막 소환 때
    EnemyTraitData twin;

    public override void StartWave(int wIdx, DefenceType dType)
    {
        twin = EnemyTraitPlan.GetEliteWaveTrait(wIdx);
        base.StartWave(wIdx, dType);
        // (2026-11-30) 엘리트 = wave 방어 타입 (프리팹 {타입}EliteEnemy, 없으면 Normal). 보스·보너스 엘리트는 그대로 Normal
        // (2026-12-16 사용자) 보급 wave와 겹쳐도 엘리트는 시작 때 바로, 보급 적은 맨 마지막 (BattleWave.SpawnLoop)
        Enemy enemy = SpawnElite();
        // (2026-12-08 사용자) 엘리트 첫 등장 튜토리얼 (완료 전이면 엘리트 wave마다 시도)
        if (enemy != null && TutorialManager.Instance != null)
            TutorialManager.Instance.TryBegin(TutorialType.Elite);
    }

    // 일반 적 소환이 끝나는 순간 (마지막 일반 적과 같이) 나머지 엘리트
    public override void EndSpawnEnemy()
    {
        if (twin != null)
            for (int i = 1; i < twin.eliteCount; i++)
                SpawnElite();
        base.EndSpawnEnemy();
    }

    Enemy SpawnElite()
    {
        Enemy enemyPrefab = GameManager.Instance.stageData.GetEnemyPrefab(EnemyType.Elite, waveDefenceType);
        Enemy enemy = EnemyFieldController.Instance.Instantiate(enemyPrefab);
        if (enemy == null)
            return null;
        enemy.Spawn(EnemyFieldController.Instance.GetSpawnPosition(), waveIdx);
        if (twin != null)
            enemy.ScaleHp(twin.eliteHpMul);
        return enemy;
    }
}
