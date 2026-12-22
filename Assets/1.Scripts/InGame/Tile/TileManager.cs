using System.Collections.Generic;
using UnityEngine;

public class TileManager : MonoSingleton<TileManager>
{
    public TileGroup[] tileGroups;
    public Tile[] tiles;
    readonly List<Tile> emptyTiles = new();
    List<Tile> usingTiles = new List<Tile>();
    public Sprite baseTile;  // 사용 가능한 타일 이미지 (없으면 타일에 원래 지정된 이미지)
    public Sprite breakTile; // 막힌 타일 이미지

    void Awake()
    {
        // 스테이지 맵 하나만 켜고 그 맵의 타일만 씀 (Stage가 없으면 하위 전부)
        Transform mapRoot = ActiveStage != null ? ActiveStage.transform : transform;
        tileGroups = mapRoot.GetComponentsInChildren<TileGroup>();
        tiles = mapRoot.GetComponentsInChildren<Tile>();
        tileSpacing = -1f;
        usingTiles.AddRange(tiles);
        tileLayer = LayerMask.GetMask("Tile");
        AssignTileIndices();
        BlockRandomTiles(GameSetting.BLOCKED_TILE_COUNT);
    }

    #region 스테이지 맵 (2026-11-24)
    // 맵 = 프리팹 Resources/StageMap/Stage{mapIndex} (Stage 컴포넌트). 게임 시작 때 지금 스테이지(UserDataManager.stageOrder) 맵을 불러와 이 아래에 생성
    // 프리팹이 없으면 0번. 씬에 Stage를 직접 놓아 두면(디자인 확인용) 불러오지 않고 그걸 씀
    public const string STAGE_MAP_PATH = "StageMap/Stage";
    [Tooltip("테스트용: 0 이상이면 실행 때 이 맵으로 (스테이지 order와 무관)")]
    public int testMapIndex = -1;
    public const string FORCE_MAP_INDEX_TEST_KEY = "TileManager.ForceMapIndex"; // 자동 테스트용 에디터 SessionState (플레이 진입 전에 설정)
    Stage activeStage;

    public Stage ActiveStage
    {
        get
        {
            if (activeStage == null && Application.isPlaying)
                LoadStage();
            return activeStage;
        }
    }

    public static int GetWantedMapIndex(int testMapIndex)
    {
        int forced = -1;
#if UNITY_EDITOR
        forced = UnityEditor.SessionState.GetInt(FORCE_MAP_INDEX_TEST_KEY, -1);
#endif
        if (forced >= 0)
            return forced;
        if (testMapIndex >= 0)
            return testMapIndex;
        return StageManager.TestStageOrder >= 0 ? StageManager.TestStageOrder : UserDataManager.stageOrder;
    }

    public static Stage LoadStagePrefab(int mapIndex)
    {
        return Resources.Load<Stage>(STAGE_MAP_PATH + mapIndex) ?? Resources.Load<Stage>(STAGE_MAP_PATH + 0);
    }

    void LoadStage()
    {
        Stage inScene = GetComponentInChildren<Stage>(false);
        if (inScene != null)
            activeStage = inScene;
        else
        {
            Stage prefab = LoadStagePrefab(GetWantedMapIndex(testMapIndex));
            if (prefab == null)
            {
                Debug.LogError($"TileManager: 스테이지 맵 프리팹 없음 (Resources/{STAGE_MAP_PATH}N)");
                return;
            }
            activeStage = Instantiate(prefab, transform);
            activeStage.name = prefab.name;
        }
        if (EnemyFieldController.Instance != null)
            EnemyFieldController.Instance.ResetRoutes();
    }

    // 편집 모드용: 씬에 켜져 있는 Stage (없으면 null)
    public static Stage FindShownStage()
    {
        TileManager manager = FindFirstObjectByType<TileManager>(FindObjectsInactive.Include);
        return manager != null ? manager.GetComponentInChildren<Stage>(false) : null;
    }
    #endregion

    // 전체 타일 격자 좌표 (TileGroup 3*3이 2*2로 놓여 전체 6*6)
    readonly Dictionary<Vector2Int, Tile> tileByIndex = new();

    // (2026-11-24) Tile.index = 씬에 저장된 값(Stage 컴포넌트 버튼으로 위치 기준 자동 설정 또는 인스펙터에서 직접 입력)
    // 저장된 값이 겹치면(설정 전 = 전부 (0,0) 등) 경고 후 위치로 계산 (AssignIndicesByPosition)
    // Awake·GameManager(레이아웃 강제 계산 후) 두 번 호출됨
    public void AssignTileIndices()
    {
        if (HasDuplicateIndex(tiles))
        {
            Debug.LogWarning("TileManager: Tile.index가 겹침 → 위치로 계산. Stage 컴포넌트의 'Tile Index 자동 설정' 버튼으로 저장해 두세요");
            AssignIndicesByPosition(tiles);
        }

        tileByIndex.Clear();
        foreach (Tile tile in tiles)
        {
            tile.tileGroup = tile.GetComponentInParent<TileGroup>();
            if (!tileByIndex.TryAdd(tile.index, tile))
                Debug.LogWarning($"TileManager 같은 index 타일 중복 {tile.index} {tile.name}");
        }
    }

    public static bool HasDuplicateIndex(IList<Tile> tiles)
    {
        var set = new HashSet<Vector2Int>();
        foreach (Tile tile in tiles)
            if (tile != null && !set.Add(tile.index))
                return true;
        return false;
    }

    // 위치로 Tile.index 지정: 왼쪽→오른쪽 x 0부터, 맨 윗줄 y 0부터 아래로 증가
    // TileGroup 사이 간격이 달라도 열/행 순서로만 매기므로 그룹 경계를 넘어 이어짐 (2,0) 옆은 (3,0)
    public static void AssignIndicesByPosition(IList<Tile> tiles)
    {
        List<float> xs = new List<float>();
        List<float> ys = new List<float>();
        foreach (Tile tile in tiles)
        {
            AddDistinct(xs, tile.transform.position.x);
            AddDistinct(ys, tile.transform.position.y);
        }
        xs.Sort();
        ys.Sort((a, b) => b.CompareTo(a)); // 위쪽(y 큰 값)이 0

        foreach (Tile tile in tiles)
            tile.index = new Vector2Int(FindIndex(xs, tile.transform.position.x), FindIndex(ys, tile.transform.position.y));
    }

    const float INDEX_EPSILON = 0.05f; // 같은 열/행으로 볼 위치 오차
    static void AddDistinct(List<float> list, float v)
    {
        if (FindIndex(list, v) < 0)
            list.Add(v);
    }
    static int FindIndex(List<float> list, float v)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (Mathf.Abs(list[i] - v) < INDEX_EPSILON)
                return i;
        }
        return -1;
    }

    public Tile GetTile(Vector2Int index)
    {
        return tileByIndex.TryGetValue(index, out Tile tile) ? tile : null;
    }

    // center 기준으로 offsets(index 단위) 위치에 있는 사용 가능한(막히지 않은) 타일들
    public List<Tile> GetTilesAround(Tile center, Vector2Int[] offsets)
    {
        List<Tile> result = new List<Tile>();
        if (center == null)
            return result;

        foreach (Vector2Int offset in offsets)
        {
            Tile tile = GetTile(center.index + offset);
            if (tile != null && !tile.isBlocked)
                result.Add(tile);
        }
        return result;
    }

    // 게임 시작 시 랜덤 타일 count개를 사용 불가로 막음 (중복 없이)
    // (2026-12-13 사용자) 멀티 = 방 공용 시드 → 같은 방 유저 모두 같은 위치 (판마다는 다름, RoomBlockedIndices)
    void BlockRandomTiles(int count)
    {
        List<Vector2Int> room = RoomBlockedIndices(tiles, count);
        if (room != null)
        {
            foreach (Vector2Int index in room)
            {
                Tile tile = System.Array.Find(tiles, t => t.index == index);
                tile.Block();
                usingTiles.Remove(tile);
            }
            return;
        }
        List<Tile> candidates = new List<Tile>(tiles);
        count = Mathf.Min(count, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = Random.Range(0, candidates.Count);
            candidates[idx].Block();
            usingTiles.Remove(candidates[idx]);
            candidates.RemoveAt(idx);
        }
    }

    // 멀티 방 공용 막힌 칸 (멀티가 아니면 null). 후보 = 칸 번호 순 (기기마다 같게) → 보기 화면(MultiSpectateWorld)도 같은 결과
    public static List<Vector2Int> RoomBlockedIndices(IList<Tile> tiles, int count)
    {
        int? seed = MultiGame.RoomSeed("BlockedTiles");
        if (!seed.HasValue || tiles == null)
            return null;
        var candidates = new List<Vector2Int>();
        foreach (Tile t in tiles)
            if (t != null)
                candidates.Add(t.index);
        candidates.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        var rng = new System.Random(seed.Value);
        var result = new List<Vector2Int>();
        count = Mathf.Min(count, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.Next(candidates.Count);
            result.Add(candidates[idx]);
            candidates.RemoveAt(idx);
        }
        return result;
    }
    public bool HasBlockedTile => usingTiles.Count < tiles.Length;

    // 지정한 막힌 타일 해제 (개척 타일: 누른 칸). 막힌 칸이 아니면 false
    public bool UnblockTile(Tile tile)
    {
        if (tile == null || !tile.isBlocked)
            return false;
        tile.Unblock();
        if (!usingTiles.Contains(tile))
            usingTiles.Add(tile);
        return true;
    }

    // (2026-12-11 사용자) 튜토리얼 막힌 칸 = 이동·배치에 영향 없는 고정 자리 (랜덤 대신)
    public static readonly Vector2Int[] TUTORIAL_BLOCKED_TILES = { new Vector2Int(5, 1), new Vector2Int(0, 4), new Vector2Int(5, 5) };

    // 막힌 칸을 전부 풀고 indices만 막음 (그 칸에 유닛·룬이 있으면 그 칸은 건너뜀)
    public void SetBlockedTiles(ICollection<Vector2Int> indices)
    {
        foreach (Tile tile in tiles)
            if (tile.isBlocked && !indices.Contains(tile.index))
                UnblockTile(tile);
        foreach (Vector2Int index in indices)
        {
            Tile tile = GetTile(index);
            if (tile == null || tile.isBlocked)
                continue;
            if (tile.tileObject != null || tile.tileRune != null)
            {
                Debug.LogWarning($"[TileManager] 고정 막힌 칸 {index}에 유닛·룬이 있어 막지 않음");
                continue;
            }
            tile.Block();
            usingTiles.Remove(tile);
        }
    }

    // 튜토리얼이 지정한 칸(indices)이 막혀 있으면 풀고, 대신 다른 빈 칸을 하나씩 막아 막힌 칸 수를 유지
    public void EnsureUsable(ICollection<Vector2Int> indices)
    {
        foreach (Vector2Int index in indices)
        {
            Tile tile = GetTile(index);
            if (tile == null || !UnblockTile(tile))
                continue;

            List<Tile> candidates = new List<Tile>();
            foreach (Tile t in tiles)
            {
                if (t.IsEmpty && !indices.Contains(t.index))
                    candidates.Add(t);
            }
            if (candidates.Count == 0)
                continue;

            Tile blockTile = candidates[Random.Range(0, candidates.Count)];
            blockTile.Block();
            usingTiles.Remove(blockTile);
        }
    }

    // 막힌 타일 중 랜덤 하나 해제 (개척자의 곡괭이 권능). 해제할 게 없으면 false
    public bool UnblockRandomTile()
    {
        List<Tile> blocked = new List<Tile>();
        foreach (Tile tile in tiles)
        {
            if (tile.isBlocked)
                blocked.Add(tile);
        }
        if (blocked.Count == 0)
            return false;

        return UnblockTile(blocked[Random.Range(0, blocked.Count)]);
    }

    void Start()
    {

    }

    #region 보너스 칸 표시 (2026-12-21 사용자: 레이를 끌 때 가운데 칸 표시)
    // 미니언(필드)이나 카드를 끄는 동안 그 종의 MinionData.IsBonusTile 칸을 이 색으로 물들임 (알파 = 섞는 정도)
    [Tooltip("드래그 중 보너스 칸(레이 = 가운데 칸) 강조 색. 알파 = 원래 색과 섞는 정도")]
    public Color bonusTileColor = new Color(0.6f, 1f, 0.5f, 0.6f); // (2026-12-22 사용자) 노랑 → 연녹색

    // 가운데 칸 = TileGroup(3*3) 4개 각각의 가운데 = (1,1)(4,1)(1,4)(4,4)
    public static bool IsCenterTile(Vector2Int index) => index.x % 3 == 1 && index.y % 3 == 1;

    void OnEnable()
    {
        GameEventBus.Subscribe<DragStartEvent>(OnMinionDragStart);
        GameEventBus.Subscribe<DragEndEvent>(OnMinionDragEnd);
    }

    void OnDisable()
    {
        GameEventBus.Unsubscribe<DragStartEvent>(OnMinionDragStart);
        GameEventBus.Unsubscribe<DragEndEvent>(OnMinionDragEnd);
    }

    void OnMinionDragStart(DragStartEvent e)
    {
        if (e.tileObject is Minion minion)
            ShowBonusTiles(MinionData.GetMinionData(minion.key));
    }

    void OnMinionDragEnd(DragEndEvent e) => HideBonusTiles();

    public void ShowBonusTiles(MinionData data)
    {
        if (data == null || tiles == null)
            return;
        foreach (Tile tile in tiles)
            if (tile != null)
                tile.SetHighlight(!tile.isBlocked && data.IsBonusTile(tile), bonusTileColor);
    }

    public void HideBonusTiles()
    {
        if (tiles == null)
            return;
        foreach (Tile tile in tiles)
            if (tile != null)
                tile.SetHighlight(false, bonusTileColor);
    }
    #endregion
    // 배치 가능한(비어있는) 타일 중 랜덤 하나 반환, 없으면 null
    public Tile GetRandomEmptyTile()
    {
        emptyTiles.Clear();
        foreach (Tile tile in tiles)
        {
            if (tile.IsEmpty)
                emptyTiles.Add(tile);
        }

        if (emptyTiles.Count == 0)
            return null;

        return emptyTiles[Random.Range(0, emptyTiles.Count)];
    }

    // 아이템이 없는 타일 중 랜덤 하나 반환, 없으면 null
    // 위에 슬라임/캐릭터가 있어도 설치 가능 (설치 즉시 효과 적용)
    public Tile GetRandomTileForRune()
    {
        emptyTiles.Clear();
        foreach (Tile tile in usingTiles)
        {
            if (tile.CanAddTileRune)
                emptyTiles.Add(tile);
        }

        if (emptyTiles.Count == 0)
            return null;

        return emptyTiles[Random.Range(0, emptyTiles.Count)];
    }


    LayerMask tileLayer;
    public Tile GetNearestTile(Vector2 pos)
    {
        Collider2D col = Physics2D.OverlapPoint(pos, tileLayer);
        if (col != null && col.TryGetComponent<Tile>(out Tile t))
        {
            return t;
        }
        return null;
    }

    // (2026-12-06) 드래그 판정용: 칸 중심끼리의 가장 짧은 거리 (맵마다 다름, 처음 쓸 때 계산)
    float tileSpacing = -1f;
    public float TileSpacing
    {
        get
        {
            if (tileSpacing > 0f)
                return tileSpacing;
            float min = float.MaxValue;
            if (tiles != null)
                for (int i = 0; i < tiles.Length; i++)
                    for (int j = i + 1; j < tiles.Length; j++)
                    {
                        if (tiles[i] == null || tiles[j] == null)
                            continue;
                        float d = Vector2.Distance(tiles[i].transform.position, tiles[j].transform.position);
                        if (d > 0.01f && d < min)
                            min = d;
                    }
            tileSpacing = min < float.MaxValue ? min : 1.5f;
            return tileSpacing;
        }
    }

    // (2026-12-06) 칸 중심이 pos에서 maxDistance 안인 가장 가까운 칸 (없으면 null). 칸 콜라이더 사이 틈에 놓아도 잡히게
    public Tile GetClosestTileWithin(Vector2 pos, float maxDistance)
    {
        Tile best = null;
        float bestSqr = maxDistance * maxDistance;
        if (tiles == null)
            return null;
        foreach (Tile tile in tiles)
        {
            if (tile == null || !tile.gameObject.activeInHierarchy)
                continue;
            float sqr = ((Vector2)tile.transform.position - pos).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = tile;
            }
        }
        return best;
    }

    // (2026-12-06) 드래그한 오브젝트의 콜라이더와 겹치는 칸 중 오브젝트 중심과 가장 가까운 칸 (없으면 null)
    readonly List<Collider2D> overlapBuffer = new List<Collider2D>();
    public Tile GetTileOverlapping(Collider2D col, Vector2 center)
    {
        if (col == null || !col.enabled)
            return null;
        overlapBuffer.Clear();
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = tileLayer, useTriggers = true };
        col.Overlap(filter, overlapBuffer);
        Tile best = null;
        float bestSqr = float.MaxValue;
        foreach (Collider2D c in overlapBuffer)
        {
            if (c == null || !c.TryGetComponent(out Tile t))
                continue;
            float sqr = ((Vector2)t.transform.position - center).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = t;
            }
        }
        return best;
    }

    public Tile GetTile(ITileObject tileObject)
    {
        foreach (Tile tile in tiles)
        {
            if (tile.tileObject == tileObject)
                return tile;
        }
        return null;
    }

    public void RemoveTileObject(ITileObject tileObject)
    {
        Tile tile = GetTile(tileObject);
        if (tile != null)
            tile.Clear();
    }
}
