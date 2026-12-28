using System;
using System.Collections;
using System.Collections.Generic;
using LayerLab.ArtMakerUnity;
using UnityEngine;

public class EnemyFieldController : MonoSingleton<EnemyFieldController>
{
    readonly Dictionary<(EnemyType, DefenceType), Stack<Enemy>> pool = new(); // 적 종류 + 방어 타입 별 풀링 (방어 타입마다 프리팹이 다름)
    public Transform[] paths;
    [field: SerializeField] public int ActiveEnemyCount { get; private set; }

    public readonly HashSet<Enemy> activeEnemies = new();
    // 죽어서 activeEnemies에서는 빠졌지만 Dead 애니메이션 중이라 아직 풀에 안 들어간 적
    readonly HashSet<Enemy> dyingEnemies = new();

    // (2026-11-25) 보스는 풀 밖에서 생성돼 activeEnemies에 없음 (wave 클리어 카운트에서도 빠져 있어야 함) → 대상 찾기용으로만 따로 둠
    readonly HashSet<Boss> activeBosses = new();
    public void RegisterBoss(Boss boss) { if (boss != null) activeBosses.Add(boss); }
    public void UnregisterBoss(Boss boss) { activeBosses.Remove(boss); }
    // (2026-12-21) 살아 있는 보스가 있는지 (로그용)
    public bool HasLiveBoss
    {
        get
        {
            foreach (Boss b in activeBosses)
                if (b != null && b.gameObject.activeInHierarchy && b.CurHp > 0)
                    return true;
            return false;
        }
    }
    // (2026-12-21) 필드에 남은 엘리트(보너스 엘리트 포함) 수 (로그용)
    public int CountActiveElite()
    {
        int n = 0;
        foreach (Enemy e in activeEnemies)
            if (e != null && (e.enemyType == EnemyType.Elite || e.enemyType == EnemyType.BonusElite))
                n++;
        return n;
    }

    // 스킬·범위 공격 대상 = 살아 있는 일반 적(엘리트 포함) + 보스. 반환은 복사본 (맞아 죽어도 안전)
    public List<Enemy> GetTargetEnemies()
    {
        var list = new List<Enemy>(activeEnemies.Count + activeBosses.Count);
        foreach (Enemy e in activeEnemies)
            if (e != null && e.CurHp > 0)
                list.Add(e);
        activeBosses.RemoveWhere(b => b == null);
        foreach (Boss b in activeBosses)
            if (b.gameObject.activeInHierarchy && b.CurHp > 0)
                list.Add(b);
        return list;
    }

    // (2026-12-13 사용자) 멀티 wave 클리어 = 일반 적만 다 잡으면 됨 → 엘리트(보너스 엘리트 포함)를 뺀 살아 있는 적 수
    public int CountActiveNonElite()
    {
        int n = 0;
        foreach (Enemy e in activeEnemies)
            if (e != null && e.enemyType != EnemyType.Elite && e.enemyType != EnemyType.BonusElite)
                n++;
        return n;
    }

    public Transform[] enemySpawnPointTrs; // 일반 적 소환 위치 (순서대로 번갈아: 0, 1, 0, 1 …). 엘리트·보스는 paths[0]
    int normalSpawnCount;

    void Start()
    {
        GameEventBus.Subscribe<EnemyDeadEvent>(EnemyDeadEventListener);
        // 브레이크타임 적 경로 표시: 씬에 붙여 두면(값 조정용) 그걸 쓰고, 없으면 기본값으로 붙임
        if (GetComponent<EnemyPathPreview>() == null)
            gameObject.AddComponent<EnemyPathPreview>();
    }

    public Enemy Instantiate(Enemy prefab)
    {
        // EnemyData data = EnemyManager.enemyDataDic[prefab.enemyType];
        if (prefab == null)
        {
            Debug.Log("EnemySPawner Instantiate() if(prefab == null)");
        }
        var key = (prefab.enemyType, prefab.defenceType);
        if (!pool.ContainsKey(key))
            pool[key] = new Stack<Enemy>();

        Enemy enemy = pool[key].Count > 0
            ? pool[key].Pop()
            : GameObject.Instantiate(prefab);

        // 활성화는 Enemy.Spawn에서 위치를 정한 뒤에 함 → 풀에서 꺼낸 적이 이전 위치에 잠깐 보이지 않게
        activeEnemies.Add(enemy);
        ActiveEnemyCount = activeEnemies.Count;
        return enemy;
    }

    // 이미 회수된 적(EnemyDeadEvent 중복)이나 스포너 밖에서 생성된 적(보스)은 풀/카운트에 반영하지 않음
    // → 같은 적이 풀에 두 번 들어가 카운트가 0이 안 되는 문제 방지
    // 죽은 적은 바로 카운트에서 빼고(dyingEnemies), 비활성화될 때(Enemy.Deactivate → ReturnToPool) 풀에 넣음
    void RemoveActive(Enemy enemy)
    {
        if (!activeEnemies.Remove(enemy))
            return;
        dyingEnemies.Add(enemy);
        ActiveEnemyCount = activeEnemies.Count;
    }

    #region (2026-12-11) 웨이브 시작 버벅임 수정: 브레이크타임에 다음 wave 적을 미리 준비
    // 원인 = wave 첫 프레임에 처음 쓰는 방어 타입이면 그림 폴더 Resources.LoadAll + 적 Instantiate + 몸 그림 Instantiate가 한꺼번에 일어남
    // → 브레이크타임(Next를 누를 때까지 대기)에 프레임마다 조금씩: 그림 목록 로드, 풀 채우기, 풀 안 적에 다음 wave 그림 입히기
    public const int PREPARE_NORMAL_COUNT = 12; // 다음 wave 일반 적을 풀에 최소 이만큼 (모자라면 wave 중 하나씩 새로 만듦)
    const int PREPARE_PER_FRAME = 2; // 한 프레임에 만드는 적/그림 수
    Coroutine prepareCo;

    public void PrepareForWave(int waveIdx)
    {
        StopPrepare();
        if (isActiveAndEnabled)
            prepareCo = StartCoroutine(PrepareCo(waveIdx));
    }

    // wave 시작 때 GameManager가 호출 (준비 중 남은 작업은 버림)
    public void StopPrepare()
    {
        if (prepareCo != null)
            StopCoroutine(prepareCo);
        prepareCo = null;
    }

    IEnumerator PrepareCo(int waveIdx)
    {
        StageData stage = GameManager.Instance != null ? GameManager.Instance.stageData : null;
        if (stage == null)
            yield break;
        WaveType waveType = GameManager.forceBattleWaveForTest ? WaveType.Battle : GameManager.GetWaveType(waveIdx);
        DefenceType def = GameManager.GetWaveDefenceType(waveIdx);

        // (2026-12-15) 웨이브 끝 버벅임 수정: 폴더 전체 LoadAll(클리어 프레임에 한꺼번에) → 그 wave 그림 1개만 LoadAsync (여러 프레임에 나눠 읽음)
        //   경로는 EnemyBodySkinIndex에서 고름. 목록이 없으면 경로가 null → PreloadRoutine은 바로 끝나고 Spawn 때 예전 방식
        yield return null; // 클리어 프레임엔 아무것도 하지 않음
        bool needNormal = waveType != WaveType.Boss || GameManager.IsLastWave(waveIdx); // 보스 wave는 마지막 wave만 일반 적이 같이 나옴

        if (waveType == WaveType.Elite)
        {
            yield return EnemyBodySkin.PreloadRoutine(EnemyBodySkin.GetElitePrefabPath(def, waveIdx));
            yield return PrepareType(stage.GetEnemyPrefab(EnemyType.Elite, def), waveIdx, 1);
        }
        else if (waveType == WaveType.Boss)
            yield return EnemyBodySkin.PreloadRoutine(EnemyBodySkin.GetBossPrefabPath(Enemy.CurrentStageOrder));

        if (needNormal)
        {
            yield return EnemyBodySkin.PreloadRoutine(EnemyBodySkin.GetPrefabPath(def, waveIdx));
            yield return PrepareType(stage.GetEnemyPrefab(EnemyType.Normal, def), waveIdx, PREPARE_NORMAL_COUNT);
        }
        prepareCo = null;
    }

    IEnumerator PrepareType(Enemy prefab, int waveIdx, int minCount)
    {
        if (prefab == null)
            yield break;
        var key = (prefab.enemyType, prefab.defenceType);
        if (!pool.TryGetValue(key, out Stack<Enemy> stack))
            pool[key] = stack = new Stack<Enemy>();

        int work = 0;
        // 풀에 이미 있는 적: 다음 wave 그림으로 (그림이 바뀌는 10 wave마다 새로 만듦)
        foreach (Enemy e in stack.ToArray())
        {
            if (e != null && e.PrepareBodySkin(waveIdx) && ++work % PREPARE_PER_FRAME == 0)
                yield return null;
        }
        // 모자란 만큼 새로 만들어 꺼 둔 채 풀에 넣음 (Awake는 여기서, 위치·활성화는 Spawn에서)
        while (stack.Count < minCount)
        {
            Enemy e = GameObject.Instantiate(prefab);
            e.gameObject.SetActive(false);
            e.PrepareBodySkin(waveIdx);
            stack.Push(e);
            if (++work % PREPARE_PER_FRAME == 0)
                yield return null;
        }
    }
    #endregion

    public void ReturnToPool(Enemy enemy)
    {
        RemoveActive(enemy);
        if (!dyingEnemies.Remove(enemy))
            return;

        var key = (enemy.enemyType, enemy.defenceType);
        if (!pool.ContainsKey(key))
            pool[key] = new Stack<Enemy>();
        pool[key].Push(enemy);
    }

    // 필드의 모든 적(Dead 애니메이션 중 포함)을 처치 이벤트/보상 없이 회수 (부활 시)
    public void ClearAllEnemies()
    {
        foreach (Enemy enemy in new List<Enemy>(activeEnemies))
            enemy.Deactivate();
        foreach (Enemy enemy in new List<Enemy>(dyingEnemies))
            enemy.Deactivate();
    }

    // 테스트 전용: 일반 적 + 보스까지 보상·처치 이벤트 없이 제거
    public void ClearAllForTest()
    {
        ClearAllEnemies();
        foreach (Boss b in new List<Boss>(activeBosses))
        {
            if (b == null)
                continue;
            EnemyWorldCanvas.Instance?.Release(b);
            Destroy(b.gameObject);
        }
        activeBosses.Clear();
    }

    public void EnemyDeadEventListener(EnemyDeadEvent e)
    {
        RemoveActive(e.enemy);
    }

    public int DyingEnemyCount => dyingEnemies.Count;

    #region 경로 (2026-11-24 스테이지 맵마다 경로 여러 개)
    // 경로 = 출발 → 도착 Transform 목록. 출발은 경로마다 다를 수 있고 도착은 모두 같음
    // 실행 중 = TileManager가 고른 스테이지 맵(Stage.routes). Stage에 경로가 없으면 이 컴포넌트의 paths·enemySpawnPointTrs (예전 방식)
    // 일반 적 = 경로를 번갈아 씀, 엘리트·보너스 엘리트·보스 = 주 경로(0번)
    readonly List<Transform[]> routes = new();
    bool routesReady;

    public IReadOnlyList<Transform[]> Routes
    {
        get
        {
            EnsureRoutes();
            return routes;
        }
    }

    public Transform[] MainRoute => Routes.Count > 0 ? routes[0] : paths;

    void EnsureRoutes()
    {
        // 편집 모드(경로 미리보기)는 매번 다시 읽음 (스테이지 켜고 끄기·지점 이동이 바로 반영되게)
        if (routesReady && Application.isPlaying)
            return;
        routesReady = true;
        routes.Clear();

        Stage stage = Application.isPlaying
            ? (routeStageOverride != null ? routeStageOverride : TileManager.Instance != null ? TileManager.Instance.ActiveStage : null)
            : TileManager.FindShownStage();
        if (stage != null && stage.routes != null)
            foreach (StageRoute route in stage.routes)
            {
                Transform[] points = route?.GetValidPoints();
                if (points != null && points.Length >= 2)
                    routes.Add(points);
            }
        if (routes.Count > 0)
            return;

        // 예전 방식: 소환 지점마다 [소환 지점, paths[1] … 끝], 소환 지점이 없으면 paths 그대로
        if (paths == null || paths.Length == 0)
            return;
        bool useSpawnPoints = enemySpawnPointTrs != null && enemySpawnPointTrs.Length > 0 && paths.Length > 1;
        if (useSpawnPoints)
            foreach (Transform spawn in enemySpawnPointTrs)
            {
                if (spawn == null)
                    continue;
                var route = new List<Transform> { spawn };
                for (int i = 1; i < paths.Length; i++)
                    if (paths[i] != null)
                        route.Add(paths[i]);
                routes.Add(route.ToArray());
            }
        if (routes.Count == 0)
            routes.Add(System.Array.FindAll(paths, p => p != null));
    }

    // (2026-12-28 사용자) [마계로 가는 길]: 칸은 원래 맵 그대로, 경로만 마계 맵(Stage4)의 것으로 (null = 원래 맵)
    Stage routeStageOverride;
    public void SetRouteStage(Stage stage)
    {
        routeStageOverride = stage;
        ResetRoutes();
        if (TryGetComponent(out EnemyPathPreview preview))
            preview.Rebuild();
    }

    // 스테이지 맵이 바뀌면 (TileManager) 다시 읽게
    public void ResetRoutes()
    {
        routesReady = false;
        normalSpawnCount = 0;
    }

    public Vector2 PathStartPosition => MainRoute[0].position;

    // 엘리트·보너스 엘리트·보스 소환 위치 = 주 경로 시작
    public Vector2 GetSpawnPosition(float howFar = -1)
    {
        return PathStartPosition;
    }

    // 일반 적 경로: 0, 1, 2, 0, 1 … 번갈아
    public Transform[] NextNormalRoute()
    {
        IReadOnlyList<Transform[]> list = Routes;
        if (list.Count == 0)
            return paths;
        return list[normalSpawnCount++ % list.Count];
    }

    // 경로 위치 목록 (브레이크타임 경로 표시 EnemyPathPreview가 씀)
    public List<List<Vector2>> GetRoutes()
    {
        var result = new List<List<Vector2>>();
        foreach (Transform[] route in Routes)
        {
            var points = new List<Vector2>();
            foreach (Transform t in route)
                points.Add(t.position);
            result.Add(points);
        }
        return result;
    }
    #endregion
}