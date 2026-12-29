using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

public class MinionFieldController : MonoSingleton<MinionFieldController>
{
    readonly Dictionary<string, Stack<Minion>> pool = new(); // 적 종류 별 풀링

    // [field: SerializeField] public int ActiveMinionCount { get; private set; }

    public readonly HashSet<Minion> activeminions = new();
    // (2026-11-25) 값이 바뀌면 MinionMaxCountChangedEvent → 최대 미니언 수 UI 갱신 (용사 2단계 해방·아이템 등)
    int _minionMaxCount;
    public int minionMaxCount
    {
        get => _minionMaxCount;
        set
        {
            if (_minionMaxCount == value)
                return;
            _minionMaxCount = value;
            GameEventBus.Publish(new MinionMaxCountChangedEvent());
        }
    }
    public int CountedMinionCount => Slime.Instance.minionInventory.curMinions.Count; // 최대 수 판정에 쓰는 슬라임 수
    public int mergeCount;
    public int reinforceCount;
    // public int mergeCoinGetCounter;

    public Minion Instantiate(string key)
    {
        MinionData data = MinionManager.Instance.minionDataDic[key];

        if (!pool.ContainsKey(data.prefab.key))
            pool[data.prefab.key] = new Stack<Minion>();

        Minion minion = pool[data.prefab.key].Count > 0
            ? pool[data.prefab.key].Pop()
            : Instantiate(data.prefab);


        minion.gameObject.SetActive(true);
        activeminions.Add(minion);
        // ActiveMinionCount++;
        return minion;
    }

    public Minion LevelUp(Minion s)
    {
        string key = s.key;
        int level = s.mergeLevel;
        Slime.Instance.RemoveMinion(s);
        Minion minion = Slime.Instance.AddMinion(key, level + 1);
        return minion;
    }

    // public void Release(Minion minion)
    // {
    //     if (!pool.ContainsKey(minion.key))
    //         pool[minion.key] = new Stack<Minion>();

    //     activeminions.Remove(minion);
    //     if (TileManager.Instance != null)
    //         TileManager.Instance.RemoveTileObject(minion);
    //     minion.gameObject.SetActive(false);
    //     pool[minion.key].Push(minion);
    //     // ActiveMinionCount = Mathf.Max(0, ActiveMinionCount - 1);
    // }

    public async UniTask<(bool, string, int)> Merge(Minion minion1, Minion minion2)
    {

        // 희생 슬라임은 끌어온 쪽이든 놓인 쪽이든 희생 규칙(상대 종으로 +1)으로 합성
        if (minion2 is SacrificeMinion && minion1 is not SacrificeMinion)
            return await minion2.Merge(minion1);
        return await minion1.Merge(minion2);
    }

    // 필드의 슬라임 제거 (조커 변신 실패 등). 선택 중이던 타일이면 선택 해제
    public void RemoveFieldMinion(Minion minion)
    {
        Tile tile = TileManager.Instance.GetTile(minion);
        bool wasSelected = tile != null && tile == selectedTile;
        if (ReferenceEquals(dragObject, minion))
            dragObject = null;

        TileManager.Instance.RemoveTileObject(minion);
        Slime.Instance.RemoveMinion(minion);
        if (wasSelected)
            SelectTile(null);
        SlimeManageCanvas.Instance?.UpdateCanvas(); // (2026-11-28) 씬에서 지워도 됨
    }

    // 필드의 슬라임을 다른 슬라임으로 교체 (같은 타일). 성장·조커 변신 등
    // 선택 중이던 타일이면 새 슬라임이 선택됨
    public Minion ReplaceMinion(Minion old, string key, int lv)
    {
        Tile tile = TileManager.Instance.GetTile(old);
        bool wasSelected = tile != null && tile == selectedTile;
        if (ReferenceEquals(dragObject, old))
            dragObject = null;

        var handleAnchors = old.CaptureHandleAnchors(); // (2026-12-04) 깃발·피뢰침 자리 (풀 재사용 전에 기억)
        var keepGears = MinionGearSystem.Capture(old); // (2026-12-29) 장비도 풀 재사용 전에 기억
        TileManager.Instance.RemoveTileObject(old);
        Slime.Instance.RemoveMinion(old);
        Minion minion = Slime.Instance.AddMinion(key, lv);
        if (tile != null)
            tile.SetTileObject(minion);
        if (minion != null)
            minion.InheritHandleAnchors(handleAnchors); // 그 칸에 있던 미니언의 깃발·피뢰침 자리 이어받기
        if (minion != null)
            minion.CopyUnitOptionsFrom(old); // 그 칸에 있던 미니언 설정 유지 (카드 합성·성장·변신)
        if (minion != null)
            MinionGearSystem.AddGears(minion, keepGears); // (2026-12-29 사용자) 그 칸 미니언의 장비를 받음
        if (wasSelected)
            SelectTile(tile);
        SlimeManageCanvas.Instance?.UpdateCanvas(); // (2026-11-28) 씬에서 지워도 됨
        return minion;
    }

    public LayerMask minionLayer;
    // (2026-12-06 사용자) 드래그 판정 완화: 콜라이더로 못 찾으면 칸 중심 거리로 (칸 간격 × 비율 안이면 그 칸)
    [Tooltip("놓을 때: 드래그한 유닛 중심에서 칸 중심까지 이 거리(칸 간격 × 비율) 안이면 그 칸에 놓음")]
    public float dropSnapRatio = 0.7f;
    [Tooltip("잡을 때: 유닛 콜라이더 밖이어도 누른 곳에서 가장 가까운 칸 중심이 이 거리(칸 간격 × 비율) 안이면 그 칸 유닛을 잡음")]
    public float pickSnapRatio = 0.6f;
    public LayerMask characterLayer;
    // public float tileSnapDistance = 1f; // 드롭 위치에서 이 거리 이내의 타일로 이동

    // public bool IsMerging { get; private set; }

    ITileObject dragObject; // 드래그 중인 타일 오브젝트 (슬라임 or 캐릭터)
    public bool IsDragging => dragObject != null || dragHandle != null; // 유닛·손잡이(깃발) 드래그 중
    Vector3 originPos;
    Vector3 offset;

    void Awake()
    {
        // 로비 업그레이드·장비는 GameManager에서 슬라임 스탯(MaxMinionCount)으로 더함 (여기서 또 더하면 두 번 적용됨)
        minionMaxCount = GameSetting.MINION_MIN_EXIST_COUNT;

        if (minionLayer == 0)
            minionLayer = LayerMask.GetMask("Minion");
        if (characterLayer == 0)
            characterLayer = LayerMask.GetMask("Character");

        GameEventBus.Subscribe<TileObjectChangedEvent>(e => RefreshSelectedTile(e.tile));
        GameEventBus.Subscribe<TileRuneChangedEvent>(e => RefreshSelectedTile(e.tile));
    }

    // 튜토리얼: 있으면 조건을 통과한 유닛만 드래그할 수 있고(그 외 터치는 선택도 안 함), 조건을 통과한 칸에만 놓을 수 있다
    public System.Func<ITileObject, bool> dragFilter;
    public System.Func<ITileObject, Tile, bool> dropFilter;

    // (2026-11-25) 있으면 위치 선택 모드: 필드를 누른 월드 위치를 한 번 전달하고 끝남 (용사 위치 지정 스킬, HeroSkillHud). 드래그·선택·카메라 이동 없음
    System.Action<Vector2> positionPickCallback;
    public bool IsPickingPosition => positionPickCallback != null;
    public void BeginPositionPick(System.Action<Vector2> callback)
    {
        panCandidate = false;
        panning = false;
        positionPickCallback = callback;
    }
    public void CancelPositionPick() => positionPickCallback = null;

    public System.Action<Tile> tilePickCallback; // 있으면 타일 선택 모드: 드래그/선택 대신 누른 타일을 전달 (SelectRuneCanvas)

    // 카메라 드래그 (빈 곳 드래그, 맵이 화면보다 클 때만 실제로 움직임: CameraManager)
    const float PAN_START_PIXELS = 15f; // 이만큼 움직여야 드래그로 봄 (짧은 터치 = 칸 선택)
    bool panCandidate;
    bool panning;
    Vector2 panStartScreen;
    Vector3 panStartCamera;
    public bool IsPanning => panning;

    void Update()
    {
        if (positionPickCallback != null)
        {
            if (Input.GetMouseButtonDown(0) && !IsPointerOverUI())
            {
                var cb = positionPickCallback;
                positionPickCallback = null;
                cb(GetMouseWorldPos());
            }
            return;
        }
        if (tilePickCallback != null)
        {
            if (Input.GetMouseButtonDown(0) && !IsPointerOverUI())
            {
                Tile tile = TileManager.Instance.GetNearestTile(GetMouseWorldPos());
                if (tile != null)
                    tilePickCallback(tile);
            }
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            // UI 위를 클릭한 경우 드래그 시작하지 않음
            if (IsPointerOverUI())
                return;

            if (dragFilter == null && TryBeginHandleDrag())
                return;
            BeginDrag();
            // (2026-11-24) 유닛·손잡이를 잡지 않았으면 화면 드래그 = 카메라 이동 후보 (튜토리얼 중엔 없음)
            if (dragObject == null && dragHandle == null && dragFilter == null && CameraManager.Instance != null)
            {
                panCandidate = true;
                panning = false;
                panStartScreen = Input.mousePosition;
                panStartCamera = CameraManager.Instance.CameraPosition;
            }
        }
        else if (panCandidate && Input.GetMouseButton(0))
        {
            Vector2 delta = (Vector2)Input.mousePosition - panStartScreen;
            if (!panning && delta.magnitude >= PAN_START_PIXELS)
                panning = true;
            if (panning)
                CameraManager.Instance.PanTo(panStartCamera - (Vector3)(delta * CameraManager.Instance.WorldPerPixel));
        }
        else if (panCandidate && Input.GetMouseButtonUp(0))
        {
            panCandidate = false;
            panning = false;
        }
        else if (dragHandle != null && (!dragHandle.CanDragNow || !dragHandle.gameObject.activeInHierarchy))
        {
            dragHandle.EndHandleDrag(); // (2026-12-04) 드래그 중 wave 시작 등 → 그 자리에 놓음
            dragHandle = null;
        }
        else if (dragHandle != null && Input.GetMouseButton(0))
        {
            dragHandle.DragTo(GetMouseWorldPos() + handleOffset);
        }
        else if (dragHandle != null && Input.GetMouseButtonUp(0))
        {
            dragHandle.EndHandleDrag();
            dragHandle = null;
        }
        else if (dragObject != null && Input.GetMouseButton(0))
        {
            dragObject.Transform.position = GetMouseWorldPos() + offset;
        }
        else if (dragObject != null && Input.GetMouseButtonUp(0))
        {
            EndDrag();
        }

    }



    IAllyUnit targetUnit; // 현재 선택된 아군 (슬라임 or 캐릭터)
    public Tile SelectedTile => selectedTile;
    Tile selectedTile; // 정보를 보여주는 타일 (빈 타일 포함). 위에 유닛이 있으면 그 유닛이 targetUnit
    // 클릭한 타일을 선택하고, 위에 슬라임 or 캐릭터가 있으면 드래그 시작
    void BeginDrag()
    {
        Vector3 mousePos = GetMouseWorldPos();
        ITileObject tileObject = FindMinion(mousePos, null);
        if (tileObject == null && IsCharacterAt(mousePos))
            tileObject = Slime.Instance;
        if (tileObject == null) // (2026-12-06) 콜라이더 밖 = 누른 곳과 가장 가까운 칸의 유닛 (칸 사이 틈·유닛 그림 가장자리)
            tileObject = FindTileObjectNear(mousePos);

        if (dragFilter != null && (tileObject == null || !dragFilter(tileObject)))
            return;

        // (2026-12-02) 용사 스킬 중(기사 칼날 회오리)엔 슬라임을 잡지 않음 → 선택만
        if (tileObject is Slime && HeroSlimeAbility.IsSlimeMoveBlocked())
        {
            SelectTile(TileManager.Instance.GetTile(tileObject));
            return;
        }

        // (2026-11-20) 유닛이 아닌 곳에서 일반 적을 누르면 wave 적 정보 다시 보기
        // (2026-12-08) 엘리트·보스도 → 그 적 방어 타입 + 강적 안내
        Enemy clickedEnemy = tileObject == null && dragFilter == null ? GetClickedEnemyAt(mousePos) : null;
        if (clickedEnemy != null && WaveEnemyInfoPanel.Instance != null)
            WaveEnemyInfoPanel.Instance.ShowByEnemyClick(clickedEnemy);

        // 유닛을 눌렀으면 유닛이 서 있는 타일, 아니면 누른 위치의 타일 (타일 밖이면 null → 선택 해제)
        Tile tile = tileObject != null ? TileManager.Instance.GetTile(tileObject) : null;
        SelectTile(tile ?? TileManager.Instance.GetNearestTile(mousePos));

        if (tileObject == null)
            return;

        // (2026-12-11 사용자) wave 중엔 미니언을 아예 못 잡음 → (2026-12-19 사용자) 지금은 항상 잡을 수 있음 (IsMinionDragBlockedNow = false)
        //   (2026-12-23) 싱글 wave 중엔 다시 못 잡음 (선택·정보 보기는 됨)
        //   튜토리얼(dragFilter)이 허락한 대상은 예외
        if (tileObject is Minion && dragFilter == null && IsMinionDragBlockedNow)
            return;

        tileObject.StartDrag();
        GameEventBus.Publish(new DragStartEvent(tileObject));
        dragObject = tileObject;
        originPos = tileObject.Transform.position;
        offset = originPos - mousePos;
        offset.z = 0;
    }

    const float ENEMY_CLICK_RADIUS = 0.3f; // 적이 작고 움직여서 살짝 넓게 판정

    // 누른 곳의 적 (일반·엘리트·보스). 여럿이면 엘리트·보스 먼저
    static Enemy GetClickedEnemyAt(Vector2 pos)
    {
        Enemy found = null;
        foreach (Collider2D col in Physics2D.OverlapCircleAll(pos, ENEMY_CLICK_RADIUS))
        {
            Enemy enemy = col.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.IsDying)
                continue;
            if (enemy.IsEliteOrBoss)
                return enemy;
            found ??= enemy;
        }
        return found;
    }

    DragHandle dragHandle; // 드래그 중인 손잡이 (폭격 슬라임 깃발 등)
    Vector3 handleOffset;

    // 손잡이 드래그: 선택된 유닛의 손잡이는 유닛보다 우선, 다른 손잡이는 유닛이 없는 자리에서만 잡힘
    // 잡으면 손잡이 주인 유닛의 타일을 선택 (범위 표시)
    bool TryBeginHandleDrag()
    {
        Vector3 mousePos = GetMouseWorldPos();
        DragHandle handle = DragHandle.FindAt(mousePos, targetUnit);
        if (handle == null || handle.Owner == null)
            return false;
        // (2026-12-08) 잡는 콜라이더 안을 눌렀으면 유닛보다 우선, 콜라이더가 없는(반지름) 손잡이만 유닛이 있으면 양보
        if (handle.Owner != targetUnit && !handle.IsDirectHit(mousePos) && (FindMinion(mousePos, null) != null || IsCharacterAt(mousePos)))
            return false;

        if (handle.Owner != targetUnit && handle.Owner is ITileObject ownerObject)
            SelectTile(TileManager.Instance.GetTile(ownerObject));

        dragHandle = handle;
        handleOffset = handle.transform.position - mousePos;
        handleOffset.z = 0;
        handle.BeginHandleDrag();
        return true;
    }

    // 슬라임끼리 놓으면 머지 시도(머지가 안 되면 두 슬라임 자리 교체), 슬라임 ↔ 슬라임은 자리 교체, 빈 타일이면 이동, 그 외엔 원위치
    void EndDrag()
    {
        ITileObject source = dragObject;
        dragObject = null;

        // 드래그 중 오브젝트가 사라진 경우
        if (source == null || source.Transform == null || !source.Transform.gameObject.activeInHierarchy)
        {
            if (source != null)
                GameEventBus.Publish(new DragEndEvent(source, null));
            SelectTile(null);
            return;
        }

        DropAt(source, GetMouseWorldPos(), originPos);
    }

    float TileSpacing => TileManager.Instance != null ? TileManager.Instance.TileSpacing : 1.5f;

    // (2026-12-06) 잡기: 누른 곳 칸(콜라이더) → 없으면 칸 간격 × pickSnapRatio 안 가장 가까운 칸, 그 칸의 유닛 (미니언·슬라임만)
    ITileObject FindTileObjectNear(Vector2 pos)
    {
        TileManager tm = TileManager.Instance;
        if (tm == null)
            return null;
        Tile tile = tm.GetNearestTile(pos) ?? tm.GetClosestTileWithin(pos, TileSpacing * pickSnapRatio);
        if (tile == null)
            return null;
        if (tile.tileObject is Minion m && m.gameObject.activeInHierarchy)
            return m;
        if (tile.tileObject is Slime slime && slime == Slime.Instance)
            return slime;
        return null;
    }

    // (2026-12-06 사용자) 놓을 칸 = ① 손가락 위치의 칸(콜라이더) ② 드래그한 유닛 중심의 칸(콜라이더)
    //   ③ 드래그한 유닛 콜라이더와 겹치는 칸 중 중심이 가장 가까운 칸 ④ 유닛 중심에서 칸 간격 × dropSnapRatio 안 가장 가까운 칸
    Tile ResolveDropTile(ITileObject source, Vector2 pointerPos)
    {
        TileManager tm = TileManager.Instance;
        if (tm == null)
            return null;
        Vector2 center = source != null && source.Transform != null ? (Vector2)source.Transform.position : pointerPos;
        Tile tile = tm.GetNearestTile(pointerPos) ?? tm.GetNearestTile(center);
        if (tile == null)
            tile = tm.GetTileOverlapping(GetDragCollider(source), center);
        if (tile == null)
            tile = tm.GetClosestTileWithin(center, TileSpacing * dropSnapRatio);
        return tile;
    }

    Collider2D GetDragCollider(ITileObject source)
    {
        if (source is Minion m)
            return m.GetComponent<Collider2D>();
        if (source is Slime slime)
            foreach (Collider2D c in slime.GetComponentsInChildren<Collider2D>())
                if (c.enabled && ((1 << c.gameObject.layer) & characterLayer) != 0)
                    return c;
        return null;
    }

    // (2026-12-20) 마우스 없이 유닛을 칸에 끌어다 놓기 (AI 플레이어·테스트): 손가락으로 끈 것과 같은 규칙 (같은 미니언이면 합성, 아니면 이동·자리 교체)
    public void DropOnTile(ITileObject source, Tile tile)
    {
        if (source == null || source.Transform == null || tile == null)
            return;
        DropAt(source, tile.transform.position, source.Transform.position);
    }

    // 드래그한 오브젝트를 dropPos에 놓음 (테스트에서 마우스 없이 호출)
    void DropAt(ITileObject source, Vector3 dropPos, Vector3 originPos)
    {
        Tile tile = ResolveDropTile(source, dropPos); // (2026-12-06) 콜라이더 + 거리로 놓을 칸 판정
        bool canDrop = dropFilter == null || dropFilter(source, tile); // false면 원위치

        if (canDrop && source is Minion sourceMinion)
        {
            // 머지 대상 = 놓을 칸의 미니언, 칸을 못 찾았으면 손가락 위치의 미니언 콜라이더
            Minion target = tile != null ? tile.tileObject as Minion : FindMinion(dropPos, sourceMinion);
            if (target == sourceMinion || (target != null && !target.gameObject.activeInHierarchy))
                target = null;
            if (target != null)
            {
                source.EndDrag(null);
                GameEventBus.Publish(new DragEndEvent(source, null));
                Merge(sourceMinion, target, originPos).Forget();
                return;
            }
        }

        // 슬라임 ↔ 슬라임: 머지 대상이 아니므로 자리 교체 (카드 소환 모드에선 미니언이 움직이므로 안 함)
        if (canDrop && !IsMinionPositionLockedNow && tile != null && tile.tileObject != null && tile.tileObject != source
            && (source is Slime || tile.tileObject is Slime)
            && !HeroSlimeAbility.IsSlimeMoveBlocked()
            && SwapTileObjects(source, tile.tileObject))
        {
            GameEventBus.Publish(new DragEndEvent(source, tile));
            SelectTile(TileManager.Instance.GetTile(source));
            return;
        }

        // 카드 소환 모드: wave 중 미니언은 빈 칸으로 이동 불가(머지만), 슬라임은 이동 가능. (2026-11-29) 브레이크타임엔 무료로 이동
        if (canDrop && tile != null && tile.IsEmpty && !(IsMinionPositionLockedNow && source is Minion))
        {
            TileManager.Instance.RemoveTileObject(source);
            tile.SetTileObject(source);
            SoundManager.Play(SFXType.DragDrop);
        }
        else
        {
            source.Transform.position = originPos;
        }
        source.EndDrag(tile);
        GameEventBus.Publish(new DragEndEvent(source, tile));
        SelectTile(TileManager.Instance.GetTile(source)); // 선택은 옮긴 유닛을 따라감 (원위치면 원래 타일)
    }

    // (2026-11-19) 카드 소환 모드: 한 번 놓은 미니언은 자리 고정. 드래그는 머지용으로만 (빈 칸 이동·자리 교체 없음)
    public static bool LockMinionPosition => GameSetting.USE_WAVE_MINION_OFFER;

    // (2026-11-29) 브레이크타임엔 자리 고정을 풂 = 미니언을 빈 칸으로 옮기거나 다른 미니언·슬라임과 자리 교체 (코인 없음). wave 중엔 고정
    //   (이전 2026-11-26: 브레이크타임 빈 칸 이동 = 주사위 코인 2개 + 확인 팝업)
    // (2026-12-11 사용자) wave 중 미니언 드래그 금지 (머지 포함). 브레이크타임·게임 시작 전엔 가능
    // (2026-12-13 사용자) 멀티 = 브레이크타임이 없어서 미니언 드래그(머지·이동·교체) 항상 가능
    // (2026-12-19 사용자) 싱글도 멀티처럼 wave 중에 미니언 드래그(이동·자리 교체·머지) 항상 가능 → 둘 다 false
    //   다시 막으려면 이전 식: Drag = 게임 시작 && !isBreakTime && !멀티, Position = LockMinionPosition && !isBreakTime && !멀티
    // (2026-12-23 사용자) 싱글은 wave 중 미니언 드래그 금지(이동·자리 교체·머지 모두) → 배치를 브레이크타임에 정하게. 멀티는 그대로 항상 가능
    public static bool IsMinionDragBlockedNow => IsSingleWaveRunning;
    public static bool IsMinionPositionLockedNow => LockMinionPosition && IsSingleWaveRunning;
    static bool IsSingleWaveRunning => GameManager.Instance != null && GameManager.Instance.IsGameStarted && !GameManager.Instance.isBreakTime && !MultiGame.IsRuleActive;

    Minion FindMinion(Vector2 pos, Minion exclude)
    {
        Minion closest = null;
        float minDist = float.MaxValue;
        foreach (Collider2D col in Physics2D.OverlapPointAll(pos, minionLayer))
        {
            Minion minion = col.GetComponent<Minion>();
            if (minion == null || minion == exclude)
                continue;

            float dist = ((Vector2)minion.transform.position - pos).sqrMagnitude;
            if (dist < minDist)
            {
                minDist = dist;
                closest = minion;
            }
        }
        return closest;
    }

    // 두 슬라임의 타일을 맞바꾼다. 타일 아이템 효과는 SetTileObject가 OnExit/OnEnter로 옮김
    // 둘 다 옮겨 놓은 것과 같이 EndDrag(새 타일) 처리 → 지옥불 위치 등 타일 기준 상태 갱신
    public static bool SwapMinions(Minion a, Minion b) => SwapTileObjects(a, b);

    // 두 타일 오브젝트(슬라임·슬라임)의 타일을 맞바꾼다. 슬라임 ↔ 슬라임 교체에도 사용
    public static bool SwapTileObjects(ITileObject a, ITileObject b)
    {
        if (a == null || b == null || a == b)
            return false;
        Tile tileA = TileManager.Instance.GetTile(a);
        Tile tileB = TileManager.Instance.GetTile(b);
        if (tileA == null || tileB == null)
            return false;

        tileA.Clear();
        tileB.Clear();
        tileA.SetTileObject(b);
        tileB.SetTileObject(a);
        a.EndDrag(tileB);
        b.EndDrag(tileA);
        SoundManager.Play(SFXType.MinionSwap);
        return true;
    }

    // (2026-12-06) 합성 알림 한 곳 (필드 합성·카드 합성): 이벤트 + 최대 머지 레벨(표시 Lv.5)이 되면 그 종 기록 (UserMinionManager.AddMaxMergeCount)
    public static void PublishMerged(Minion merged)
    {
        if (merged != null && merged.mergeLevel >= MinionData.MAX_MERGE_LEVEL)
        {
            UserDataManager.Instance?.userMinionManager?.AddMaxMergeCount(merged.key);
            // (2026-12-07) 같은 미니언 Lv.5가 이걸로 필드에 정확히 2기가 됨 → 업적 "편애" 기록 (3기째부터는 안 셈)
            if (CountMaxLevelOnField(merged.key) == 2)
                UserDataManager.Instance?.userMinionManager?.AddDoubleMaxMergeCount(merged.key);
        }
        GameEventBus.Publish(new MergedMinionEvent { merged = merged });
    }

    // 필드(칸 위)에 있는 그 종의 최대 머지 레벨 미니언 수
    static int CountMaxLevelOnField(string key)
    {
        if (Slime.Instance == null || Slime.Instance.minionInventory == null)
            return 0;
        int count = 0;
        foreach (Minion m in Slime.Instance.minionInventory.curMinions)
        {
            if (m != null && m.gameObject.activeInHierarchy && m.key == key && m.mergeLevel >= MinionData.MAX_MERGE_LEVEL
                && TileManager.Instance != null && TileManager.Instance.GetTile(m) != null)
                count++;
        }
        return count;
    }

    async UniTaskVoid Merge(Minion source, Minion target, Vector3 sourceOriginPos)
    {

        var (result, mergeResultKey, lv) = await Merge(source, target);
        if (!result)
        {
            // 머지가 안 되는 슬라임끼리면 자리 교체 (둘 중 하나라도 타일 밖이면 원위치, 카드 소환 모드는 항상 원위치)
            if (IsMinionPositionLockedNow || !SwapMinions(source, target))
                source.transform.position = sourceOriginPos;
            SelectTile(TileManager.Instance.GetTile(source)); // 선택은 옮긴 슬라임을 따라감
            return;
        }

        // 머지 결과는 타겟 슬라임이 있던 타일에 배치
        Tile tile = TileManager.Instance.GetTile(target);
        var handleAnchors = target.CaptureHandleAnchors(); // (2026-12-04) 놓인 칸 미니언의 깃발·피뢰침 자리 (풀 재사용 전에 기억)
        var keepGears = MinionGearSystem.Capture(target, source); // (2026-12-29) 두 미니언 장비 (풀 재사용 전에 기억)
        TileManager.Instance.RemoveTileObject(source);
        TileManager.Instance.RemoveTileObject(target);
        // 희생 합성(한쪽만 희생)은 전용 소리
        SoundManager.Play((source is SacrificeMinion) != (target is SacrificeMinion) ? SFXType.SacrificeMerge : SFXType.MinionMerge);

        Slime.Instance.RemoveMinion(source);
        Slime.Instance.RemoveMinion(target);
        Minion merged = Slime.Instance.AddMinion(mergeResultKey, lv);
        if (tile != null)
            tile.SetTileObject(merged);
        if (merged != null)
            merged.InheritHandleAnchors(handleAnchors); // 드래그한 쪽이 아니라 놓인 칸(target) 미니언 기준
        if (merged != null)
            merged.CopyUnitOptionsFrom(target); // 드래그한 쪽이 아니라 놓인 칸(target) 미니언의 설정 유지
        if (merged != null)
            MinionGearSystem.AddGears(merged, keepGears); // (2026-12-29 사용자) 두 미니언 장비를 모두 받음
        if (merged != null)
            merged.PlayMergeHop(); // 떨어지는 등장 대신 제자리에서 살짝 뛰었다 착지
        if (EffectManager.Instance != null && merged != null)
            EffectManager.Instance.Play(EffectType.Merge, merged.transform.position); // 머지 이펙트 (Resources/Effect/MergedEffect)
        mergeCount++;
        // Character.Instance.AddMergeCoin(1);
        PublishMerged(merged);
        SelectTile(tile); // 합성 결과 슬라임 선택
        SlimeManageCanvas.Instance?.UpdateCanvas(); // (2026-11-28) 씬에서 지워도 됨
    }

    bool IsCharacterAt(Vector2 pos)
    {
        if (Slime.Instance == null)
            return false;

        foreach (Collider2D col in Physics2D.OverlapPointAll(pos, characterLayer))
        {
            if (col.GetComponentInParent<Slime>() == Slime.Instance)
                return true;
        }
        return false;
    }

    // 타일 선택 (null이면 해제). 위에 아군 유닛이 있으면 그 유닛도 타겟으로 지정
    // 같은 타일을 다시 선택해도 이벤트를 다시 보내 정보 UI가 갱신되게 함
    // (2026-12-29) 코드에서 칸 선택 (장비를 끼운 미니언을 골라 정보 창에 장비가 보이게)
    public void Select(Tile tile) => SelectTile(tile);

    void SelectTile(Tile tile)
    {
        selectedTile = tile;
        if (tile == null)
        {
            ReleaseTarget();
            GameEventBus.Publish(new TileDeselectedEvent());
            return;
        }

        if (tile.tileObject is IAllyUnit unit)
            SetTarget(unit);
        else
            ReleaseTarget();
        GameEventBus.Publish(new TileSelectedEvent(tile));
    }

    public void DeselectTile()
    {
        SelectTile(null);
    }

    // 선택된 타일의 내용이 바뀌면 (빈 타일에 소환, 아이템 설치 등) 정보 갱신
    void RefreshSelectedTile(Tile tile)
    {
        if (tile != null && tile == selectedTile)
            SelectTile(tile);
    }

    void SetTarget(IAllyUnit unit)
    {
        if (targetUnit == unit)
            return;

        ReleaseTarget();
        targetUnit = unit;
        // AllySettingPanel.Instance.SetMinion(targetUnit);
        targetUnit.StartTarget();
        GameEventBus.Publish(new SetTargetEvent(targetUnit));
    }

    void ReleaseTarget()
    {
        if (targetUnit == null)
            return;

        IAllyUnit releasedUnit = targetUnit;
        targetUnit.EndTarget();
        targetUnit = null;
        // AllySettingPanel.Instance.SetMinion(null);
        GameEventBus.Publish(new ReleaseTargetEvent(releasedUnit));
    }


    public bool IsPointerOverUI() // (2026-12-16) (이전) 보급품 상자도 씀
    {
        if (EventSystem.current == null)
            return false;

        // IsPointerOverGameObject(fingerId)는 터치 시작 프레임에 EventSystem이 아직 갱신 전이라 false가 나옴 (모바일)
        // → UI를 눌러도 드래그/선택 해제가 먼저 돌아 패널이 꺼지고 버튼 onClick이 안 불림
        // 그래서 현재 포인터 위치로 직접 UI 레이캐스트
        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = Input.touchCount > 0 ? Input.GetTouch(0).position : (Vector2)Input.mousePosition
        };

        raycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, raycastResults);
        return raycastResults.Count > 0;
    }

    readonly List<RaycastResult> raycastResults = new();

    string GetHierarchyPath(Transform tr)
    {
        string path = tr.name;
        while (tr.parent != null)
        {
            tr = tr.parent;
            path = tr.name + "/" + path;
        }
        return path;
    }

    Vector3 GetMouseWorldPos()
    {
        Vector3 pos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        pos.z = 0;
        return pos;
    }


}

// 슬라임 or 캐릭터 드래그 시작
public class DragStartEvent
{
    public ITileObject tileObject;
    public DragStartEvent(ITileObject tileObject) { this.tileObject = tileObject; }
}

// 슬라임 or 캐릭터 드래그 종료
public class DragEndEvent
{
    public ITileObject tileObject;
    public Tile tile; // 놓은 위치에서 가장 가까운 타일. 머지했거나 드래그 중 사라졌으면 null
    public DragEndEvent(ITileObject tileObject, Tile tile) { this.tileObject = tileObject; this.tile = tile; }
}

// 슬라임 or 캐릭터 선택됨
public class SetTargetEvent
{
    public IAllyUnit unit;
    public SetTargetEvent(IAllyUnit unit) { this.unit = unit; }
}

// 슬라임 or 캐릭터 선택 해제됨
public class ReleaseTargetEvent
{
    public IAllyUnit unit; // 해제된 대상
    public ReleaseTargetEvent(IAllyUnit unit) { this.unit = unit; }
}

public class MergedMinionEvent
{
    public Minion merged; // (2026-12-06) 합성 결과 미니언
}

// 타일 선택됨 (빈 타일 포함). 위 유닛은 tile.tileObject, 아이템은 tile.tileItem
public class TileSelectedEvent
{
    public Tile tile;
    public TileSelectedEvent(Tile tile) { this.tile = tile; }
}

// 타일 선택 해제됨
public class TileDeselectedEvent
{
}

// (2026-11-25) 필드 최대 미니언 수가 바뀜 (MinionCountInfoPanel 갱신)
public class MinionMaxCountChangedEvent { }

// (2026-11-25) 레벨업 창을 모두 닫음 (밀린 레벨업 없음) → 하단 정보 UI 갱신
public class LevelUpCanvasClosedEvent { }
