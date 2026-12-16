using System.Collections;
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

    public static GameObject GetElitePrefab(DefenceType type, int waveIdx)
        => LoadPath(GetElitePrefabPath(type, waveIdx)) ?? Pick(GetEliteEntries(type), waveIdx);

    // (2026-12-16 사용자) 보급 적 그림 = 하나 (Resources/Enemy/Supply/SupplyBody, 바꾸려면 이 프리팹을 교체)
    public const string SUPPLY_PREFAB_PATH = "Enemy/Supply/SupplyBody";
    static GameObject supplyPrefab;
    public static GameObject GetSupplyPrefab() => supplyPrefab != null ? supplyPrefab : supplyPrefab = Resources.Load<GameObject>(SUPPLY_PREFAB_PATH);

    // 보스 그림 목록 (스테이지 order 순, Entry.startWave = 스테이지 order)
    public static List<Entry> GetBossEntries() => bossCache ??= Load(BOSS_RESOURCE_DIR);

    // 스테이지 order(0부터)의 보스 그림
    public static GameObject GetBossPrefab(int stageOrder)
        => LoadPath(GetBossPrefabPath(stageOrder)) ?? Pick(GetBossEntries(), stageOrder);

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
    public static GameObject GetPrefab(DefenceType type, int waveIdx)
        => LoadPath(GetPrefabPath(type, waveIdx)) ?? Pick(GetEntries(type), waveIdx);

    #region (2026-12-15) 웨이브 끝 버벅임 수정: 그림 1개만 읽기 (EnemyBodySkinIndex)
    // 원인 = 다음 wave 준비(EnemyFieldController.PrepareForWave)가 클리어 프레임에 그 방어 타입 폴더를 통째로 Resources.LoadAll
    //   (그림 6~11개 + 스프라이트·애니메이션 수백 개, 에디터에서도 한 프레임 30~70ms)
    // → 경로 목록(EnemyBodySkinIndex)에서 그 wave 그림 경로만 고르고, 브레이크타임에 PreloadRoutine(LoadAsync)으로 미리 읽음
    // 목록이 없거나 그 폴더가 목록에 없으면 null → 예전 방식(LoadAll 목록에서 Pick)으로 대신함
    // GetEntries·GetEliteEntries·GetBossEntries(폴더 전체)는 테스트·테스트 도구 전용으로 남김
    public const string INDEX_PATH = "Enemy/EnemyBodySkinIndex";

    struct PathEntry
    {
        public int startWave;
        public string path;
    }

    static EnemyBodySkinIndex index;
    static bool indexLoaded;
    static readonly Dictionary<string, List<PathEntry>> pathCache = new();
    static readonly Dictionary<string, GameObject> prefabCache = new();
    static readonly Dictionary<DefenceType, string> normalDirs = new();
    static readonly Dictionary<DefenceType, string> eliteDirs = new();

    static EnemyBodySkinIndex Index
    {
        get
        {
            if (!indexLoaded)
            {
                indexLoaded = true;
                index = Resources.Load<EnemyBodySkinIndex>(INDEX_PATH);
                if (index == null)
                    Debug.LogWarning($"[EnemyBodySkin] Resources/{INDEX_PATH} 없음 → 폴더 전체 LoadAll로 대신함 (메뉴 Tools/Enemy/Rebuild Enemy Body Skin Index)");
            }
            return index;
        }
    }

    // 그 wave에 쓸 그림의 Resources 경로 (목록에 폴더가 없으면 null)
    public static string GetPrefabPath(DefenceType type, int waveIdx) => PickPath(Dir(normalDirs, RESOURCE_DIR, type), waveIdx);
    public static string GetElitePrefabPath(DefenceType type, int waveIdx) => PickPath(Dir(eliteDirs, ELITE_RESOURCE_DIR, type), waveIdx);
    public static string GetBossPrefabPath(int stageOrder) => PickPath(BOSS_RESOURCE_DIR, stageOrder);

    // 폴더 문자열을 방어 타입마다 한 번만 만듦 (적이 나올 때마다 문자열을 새로 만들지 않게)
    static string Dir(Dictionary<DefenceType, string> dirs, string prefix, DefenceType type)
    {
        if (!dirs.TryGetValue(type, out string dir))
            dirs[type] = dir = prefix + type;
        return dir;
    }

    static string PickPath(string dir, int waveIdx)
    {
        List<PathEntry> list = GetPaths(dir);
        if (list == null || list.Count == 0)
            return null;
        string result = list[0].path;
        foreach (PathEntry e in list)
        {
            if (e.startWave > waveIdx)
                break;
            result = e.path;
        }
        return result;
    }

    static List<PathEntry> GetPaths(string dir)
    {
        if (pathCache.TryGetValue(dir, out var list))
            return list;
        EnemyBodySkinIndex.Folder folder = Index != null ? Index.Find(dir) : null;
        if (folder != null)
        {
            list = new List<PathEntry>();
            foreach (string path in folder.paths)
            {
                string name = path.Substring(path.LastIndexOf('/') + 1);
                if (TryParseStartWave(name, out int start))
                    list.Add(new PathEntry { startWave = start, path = path });
            }
            list.Sort((a, b) => a.startWave.CompareTo(b.startWave));
        }
        pathCache[dir] = list; // 목록에 없는 폴더 = null로 기억 (매번 찾지 않음)
        return list;
    }

    // 미리 읽어 둔 그림, 없으면 지금 바로 읽음 (브레이크타임에 못 읽은 경우만). 못 찾으면 null
    static GameObject LoadPath(string path)
    {
        if (path == null)
            return null;
        if (prefabCache.TryGetValue(path, out GameObject go) && go != null)
            return go;
        go = Resources.Load<GameObject>(path);
        if (go == null)
            Debug.LogWarning($"[EnemyBodySkin] 목록의 그림이 없음 → 폴더 전체로 대신함: {path} (메뉴 Tools/Enemy/Rebuild Enemy Body Skin Index)");
        else
            prefabCache[path] = go;
        return go;
    }

    // 브레이크타임에 다음 wave 그림을 여러 프레임에 걸쳐 읽음 (EnemyFieldController.PrepareCo). 이미 읽었거나 경로가 없으면 바로 끝
    public static IEnumerator PreloadRoutine(string path)
    {
        if (path == null || (prefabCache.TryGetValue(path, out GameObject cached) && cached != null))
            yield break;
        ResourceRequest req = Resources.LoadAsync<GameObject>(path);
        yield return req;
        if (req.asset is GameObject go)
            prefabCache[path] = go;
    }
    #endregion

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
