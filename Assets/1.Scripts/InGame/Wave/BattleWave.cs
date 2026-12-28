using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

public abstract class BattleWave : Wave
{

    public override void StartWave(int wIdx, DefenceType dType)
    {
        base.StartWave(wIdx, dType);

        StageData stageData = GameManager.Instance.stageData;
        float hp = stageData.enemyHp + (stageData.enemyHp * (1f + stageData.addHpRatioPerWave) * (float)waveIdx);
        // float hp = stageData.enemyHp + stageData.enemyHp * ((1 + stageData.addHpRatioPerWave) * wIdx); //10,23,36,49
        // float hp = stageData.enemyHp * (1 + stageData.addHpRatioPerWave * waveIdx);//13,16,19,22

        // 체력 비교 (Normal_0: enemyHp 10, addHpRatioPerWave 0.3, multiHpPerWave 1.1),
        // 최종 = 식 × multiHpPerWave^wave
        // A = stageData.enemyHp + (stageData.enemyHp * (1f + stageData.addHpRatioPerWave) * (float)wave);
        // B = stageData.enemyHp + stageData.enemyHp * ((1 + stageData.addHpRatioPerWave) * wave);
        // C = stageData.enemyHp * (1 + stageData.addHpRatioPerWave * wave);
        // wave |      A |      B |      C
        //   0  |   10.0 |   10.0 |   10.0
        //   1  |   25.3 |   25.3 |   14.3
        //   2  |   43.6 |   43.6 |   19.4
        //   3  |   65.2 |   65.2 |   25.3
        //   4  |   90.8 |   90.8 |   32.2
        //   5  |  120.8 |  120.8 |   40.3
        //   6  |  155.9 |  155.9 |   49.6
        //   7  |  196.8 |  196.8 |   60.4
        //   8  |  244.4 |  244.4 |   72.9
        //   9  |  299.5 |  299.5 |   87.2
        //  10  |  363.1 |  363.1 |  103.7
        //  15  |  856.3 |  856.3 |  229.7
        //  19  | 1571.8 | 1571.8 |  409.8

        hp = hp * Mathf.Pow(stageData.multiHpPerWave, waveIdx);
        Debug.Log($"BattleWave StartWave {wIdx} 최종 체력 {hp} addHpRatioPerWave {stageData.addHpRatioPerWave} multiHpPerWave {stageData.multiHpPerWave}");

        cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        SpawnLoop(cts.Token).Forget();
    }


    CancellationTokenSource cts;

    // 시작 즉시 1마리, 이후 ENEMY_SPAWN_INTERVAL마다 1마리, 총 WAVE_ENEMY_COUNT마리 소환하면 끝
    // (wave 시간이 먼저 끝나면 EndWave에서 남은 소환 취소)
    // (2026-12-19 사용자) 보급 적 삭제 (이전 2026-12-16: 보급 wave 3·6·9… 맨 마지막에 보급 적 1기)
    async UniTaskVoid SpawnLoop(CancellationToken token)
    {
        int baseCount = WaveEnemyCount; // (2026-12-13 사용자) 멀티 = MULTI_WAVE_ENEMY_COUNT(18)마리, 싱글 = WAVE_ENEMY_COUNT
        // (2026-12-28 사용자) 적 특성 떼거리·거대: 마리 수 배율, 소환 간격은 반대로 → 소환이 끝나는 시간은 그대로
        float countMul = EnemyTraitPlan.GetWaveCountMul(waveIdx);
        int count = Mathf.Max(1, Mathf.RoundToInt(baseCount * countMul));
        float interval = count > 1 ? (baseCount - 1) * GameSetting.ENEMY_SPAWN_INTERVAL / (count - 1) : GameSetting.ENEMY_SPAWN_INTERVAL;
        for (int i = 0; i < count; i++)
        {
            Spawn(EnemyType.Normal);

            if (i == count - 1)
                break; // 마지막 소환 뒤에는 기다리지 않음
            if (await Wait(token, interval))
                return;
        }
        EndSpawnEnemy();
    }

    // 취소됐으면 true
    protected static async UniTask<bool> Wait(CancellationToken token) => await Wait(token, GameSetting.ENEMY_SPAWN_INTERVAL);

    protected static async UniTask<bool> Wait(CancellationToken token, float seconds) =>
        await UniTask.Delay(TimeSpan.FromSeconds(seconds), cancellationToken: token).SuppressCancellationThrow();

    // 한 wave의 소환이 끝나는 시점(초): 첫 마리 즉시 + (총 수 - 1) × 간격
    public static float SpawnDuration => (WaveEnemyCount - 1) * GameSetting.ENEMY_SPAWN_INTERVAL;

    // (2026-12-14) 상점 아이템 저주받은 인형: 웨이브마다 적 추가
    public static int WaveEnemyCount => MultiGame.WaveEnemyCount + ItemSupply.ExtraEnemyCount;

    public void Spawn(EnemyType type) => SpawnEnemy(type, waveIdx, waveDefenceType);

    // 경로를 번갈아 쓰는 일반 적 소환 (BossWave 마지막 보스 wave에서도 사용)
    public static Enemy SpawnEnemy(EnemyType type, int waveIdx, DefenceType waveDefenceType)
    {
        Enemy enemyPrefab = GameManager.Instance.stageData.GetEnemyPrefab(type, waveDefenceType);
        // Debug.Log($"PhaseEnemySpawnPattern Spawn type {type}, GameManager.Instance.phaseDefenceType {waveDefenceType}");
        Enemy enemy = EnemyFieldController.Instance.Instantiate(enemyPrefab);
        EnemyFieldController field = EnemyFieldController.Instance;
        // 일반 적: 경로(갈래)를 번갈아 씀 (스테이지마다 출발 위치·길이 다를 수 있음, 도착은 같음)
        Transform[] route = field.NextNormalRoute();
        enemy.Spawn(route[0].position, waveIdx);
        enemy.SetRoute(route);
        return enemy;
    }

    public virtual void EndSpawnEnemy()
    {
        isSpawnEnd = true;
    }


    // 타이머 종료(또는 스킵) → 스폰 중지 → 휴식으로. 필드에 남은 적은 그대로 진행
    public override void EndWave()
    {
        base.EndWave();
        cts?.Cancel();
        cts?.Dispose();
        cts = null;

    }


}
