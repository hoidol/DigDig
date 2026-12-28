using System.Collections.Generic;
using UnityEngine;

// (2026-12-28 사용자) 이번 판 적 특성 = StageData.csv Traits 열 (1~2개, 예 "FrostResist/FireWeak")
// - 한 판 내내 그대로 (wave별로 안 바뀜). 로비(BattleCanvas)에 적 그림 + 설명으로 미리 공개 → 덱을 맞춰 짤 수 있음
// - 일반 적 전부에 붙음. 엘리트·보스는 강적에게도 붙는 특성(EnemyTraitData.csv StrongEnemy 열)만
// - 엘리트 wave 전용 특성(쌍둥이 엘리트, EliteWave 열)은 모든 엘리트 wave에 적용 (EliteWave.cs)
public static class EnemyTraitPlan
{
    // 그 스테이지의 특성 (데이터에 없는 특성은 뺌)
    public static List<EnemyTraitType> FromStage(StageData sd)
    {
        var list = new List<EnemyTraitType>();
        if (sd != null && sd.traits != null)
            foreach (EnemyTraitType t in sd.traits)
                if (t != EnemyTraitType.None && EnemyTraitDataTable.Get(t) != null && !list.Contains(t))
                    list.Add(t);
        return list;
    }

    #region 이번 판 (GameManager가 판 시작 때 정함)
    static List<EnemyTraitType> current = new List<EnemyTraitType>();
    public static IReadOnlyList<EnemyTraitType> Current => current;

    public static void BeginGame(StageData sd)
    {
        current = FromStage(sd);
        if (current.Count > 0)
            Debug.Log($"[EnemyTraitPlan] 이번 판 적 특성: {string.Join(", ", current)}");
    }

    // 이 적에게 붙는 특성
    public static List<EnemyTraitType> GetEnemyTraits(Enemy e)
    {
        var result = new List<EnemyTraitType>();
        if (e == null)
            return result;
        bool strong = e.IsEliteOrBoss;
        foreach (EnemyTraitType t in current)
        {
            EnemyTraitData d = EnemyTraitDataTable.Get(t);
            if (d == null || d.eliteWave)
                continue;
            if (!strong || d.strongEnemy)
                result.Add(t);
        }
        return result;
    }

    // 엘리트 wave 전용 특성 (쌍둥이 엘리트): 엘리트 wave이고 이번 판 특성에 있으면 그 데이터, 아니면 null
    public static EnemyTraitData GetEliteWaveTrait(int waveIdx)
    {
        if (GameManager.GetWaveType(waveIdx) != WaveType.Elite)
            return null;
        foreach (EnemyTraitType t in current)
        {
            EnemyTraitData d = EnemyTraitDataTable.Get(t);
            if (d != null && d.eliteWave)
                return d;
        }
        return null;
    }

    // 일반 적 마리 수 배율 (떼거리 ×3 · 거대 ×0.34 등)
    public static float GetWaveCountMul(int waveIdx)
    {
        float mul = 1f;
        foreach (EnemyTraitType t in current)
        {
            EnemyTraitData d = EnemyTraitDataTable.Get(t);
            if (d != null) mul *= d.countMul;
        }
        return Mathf.Max(0.05f, mul);
    }
    #endregion
}
