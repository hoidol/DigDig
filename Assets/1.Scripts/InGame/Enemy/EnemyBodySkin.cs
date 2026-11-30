using System.Collections.Generic;
using UnityEngine;

// (2026-11-30) 일반 적 몸 그림 = wave마다 교체. 그림 프리팹 = Resources/Enemy/Normal/{방어 타입}/{시작 waveIdx}_{이름}
// 예) Normal: 0_Skeleton_Soldier = waveIdx 0~4, 5_Wolf_Gray = 5~9, 10_HornRabbit_Demon = 10~14 … (다음 번호 전까지, 마지막은 끝까지)
// 적 프리팹(NormalEnemy·ArmoredEnemy 등)의 Root/EnemyBody 아래에 그림 프리팹을 만들어 씀. 적마다 한 번 만든 그림은 꺼 두고 재사용 (풀링)
// 그림 프리팹의 위치·크기·좌우(스케일 x 부호)는 프리팹 값 그대로 → 크기·방향은 Resources 프리팹에서 고침
// 애니메이션: Layer Lab 컨트롤러마다 시작 상태가 다름(Skeleton = Walk, 대부분 Idle) → 교체 직후 Enemy가 Walk를 직접 재생 (컨트롤러는 안 고침)
// (2026-11-30) 보스 = Resources/Enemy/Boss/{스테이지 order}_{이름} (order 0부터 = 스테이지 1). 그 스테이지 번호가 없으면 번호가 그보다 작은 것 중 가장 큰 것
public static class EnemyBodySkin
{
    public const string RESOURCE_DIR = "Enemy/Normal/";
    // (2026-11-30) 엘리트 = Resources/Enemy/Elite/{방어 타입}/{시작 waveIdx}_{이름} (일반 적과 같은 규칙: 0 = waveIdx 0~19, 20 = 20~39 …)
    public const string ELITE_RESOURCE_DIR = "Enemy/Elite/";
    public const string BOSS_RESOURCE_DIR = "Enemy/Boss";

    public struct Entry
    {
        public int startWave;
        public GameObject prefab;
    }

    static readonly Dictionary<DefenceType, List<Entry>> cache = new();
    static readonly Dictionary<DefenceType, List<Entry>> eliteCache = new();
    static List<Entry> bossCache;

    // 그 방어 타입의 그림 목록 (시작 wave 순). 폴더가 없으면 빈 목록
    public static List<Entry> GetEntries(DefenceType type)
    {
        if (cache.TryGetValue(type, out var list))
            return list;
        list = Load(RESOURCE_DIR + type);
        cache[type] = list;
        return list;
    }

    // 엘리트 그림 목록 (방어 타입별, 시작 wave 순)
    public static List<Entry> GetEliteEntries(DefenceType type)
    {
        if (eliteCache.TryGetValue(type, out var list))
            return list;
        list = Load(ELITE_RESOURCE_DIR + type);
        eliteCache[type] = list;
        return list;
    }

    public static GameObject GetElitePrefab(DefenceType type, int waveIdx) => Pick(GetEliteEntries(type), waveIdx);

    // 보스 그림 목록 (스테이지 order 순, Entry.startWave = 스테이지 order)
    public static List<Entry> GetBossEntries() => bossCache ??= Load(BOSS_RESOURCE_DIR);

    // 스테이지 order(0부터)의 보스 그림
    public static GameObject GetBossPrefab(int stageOrder) => Pick(GetBossEntries(), stageOrder);

    static List<Entry> Load(string dir)
    {
        var list = new List<Entry>();
        foreach (GameObject go in Resources.LoadAll<GameObject>(dir))
        {
            if (TryParseStartWave(go.name, out int start))
                list.Add(new Entry { startWave = start, prefab = go });
            else
                Debug.LogWarning($"[EnemyBodySkin] 이름이 '번호_이름'이 아님 → 건너뜀: {dir}/{go.name}");
        }
        list.Sort((a, b) => a.startWave.CompareTo(b.startWave));
        return list;
    }

    // "5_Wolf_Gray" → 5
    public static bool TryParseStartWave(string name, out int start)
    {
        start = 0;
        int idx = name.IndexOf('_');
        return idx > 0 && int.TryParse(name.Substring(0, idx), out start) && start >= 0;
    }

    // waveIdx(0부터)에 쓸 그림 = 시작 wave가 waveIdx 이하인 것 중 가장 늦은 것 (없으면 첫 번째)
    public static GameObject GetPrefab(DefenceType type, int waveIdx) => Pick(GetEntries(type), waveIdx);

    public static GameObject Pick(List<Entry> list, int waveIdx)
    {
        if (list == null || list.Count == 0)
            return null;
        GameObject result = list[0].prefab;
        foreach (Entry e in list)
        {
            if (e.startWave > waveIdx)
                break;
            result = e.prefab;
        }
        return result;
    }
}
