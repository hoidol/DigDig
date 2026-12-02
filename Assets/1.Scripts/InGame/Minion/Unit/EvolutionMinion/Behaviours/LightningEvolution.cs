using System.Collections.Generic;
using UnityEngine;

// 전디 → 전도니 (2026-12-02): 피뢰침(LightningRod) rodCount(1, 이전 2)개를 세우고 전디와 피뢰침마다 번개 선으로 연결
// 선에 닿은 적 = tickInterval초마다 공격력 × lineDamageMul 피해 (감속 없음, 2026-12-02 삭제)
// 피뢰침은 드래그로 옮김 (쏘나 깃발처럼, 전디 공격 범위 안으로 제한). 처음 자리 = 내 칸 묶음 적 경로 쪽 정면 공격 범위 끝 (선이 경로를 가로지름)
// 피뢰침 프리팹 = MinionEvolutionSetting.lightning.rodPrefab (그림·번개 닿는 Point는 프리팹에서)
// 수치 = MinionData.csv EvolutionValues(선 피해·간격) → MinionEvolutionSetting.lightning
// (이전 2026-11-26: 필드의 다른 전디와 연결 + 감속)
public class LightningEvolution : MinionEvolution
{
    LightningEvolutionConfig Cfg => Config<LightningEvolutionConfig>();
    readonly List<LineRenderer> lines = new List<LineRenderer>();
    readonly List<LightningRod> rods = new List<LightningRod>();
    readonly List<Vector2> anchors = new List<Vector2>(); // 플레이어가 꽂은 자리 (보이는 위치 = 공격 범위 안으로 제한)
    readonly HashSet<IHittable> hitThisTick = new HashSet<IHittable>();
    bool needsPlacement = true;
    bool warnedNoPrefab;
    float tickTimer;
    const int LINE_POINTS = 8;
    const int MAX_SPARKS_PER_TICK = 4; // 적이 많을 때 이펙트가 쌓이지 않게

    public IReadOnlyList<LightningRod> Rods => rods; // 테스트

    public override void OnEquip(Minion owner)
    {
        base.OnEquip(owner);
        needsPlacement = true;
    }

    void Update()
    {
        LightningEvolutionConfig cfg = Cfg;
        if (cfg == null || minion == null)
            return;
        Tile tile = TileManager.Instance != null ? TileManager.Instance.GetTile(minion) : null;
        if (!EnsureRods(cfg, tile))
            return;
        UpdateRods();

        bool show = !minion.IsBeingDragged && tile != null;
        EnsureLines(show ? rods.Count : 0, cfg);
        if (!show)
            return;
        Vector2 from = minion.transform.position;
        for (int i = 0; i < rods.Count; i++)
            DrawBolt(lines[i], from, rods[i].PointPos, cfg);

        if (GameManager.Instance != null && !GameManager.Instance.isPlaying)
            return;
        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f)
            return;
        tickTimer = Mathf.Max(0.05f, cfg.tickInterval);
        hitThisTick.Clear();
        float damage = minion.AttackPower * cfg.lineDamageMul;
        foreach (LightningRod rod in rods)
        {
            Vector2 to = rod.PointPos;
            Vector2 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.01f)
                continue;
            foreach (RaycastHit2D h in Physics2D.CircleCastAll(from, cfg.lineWidth * 0.5f, d / dist, dist, minion.targetLayerMask))
            {
                if (!h.collider.TryGetComponent(out IHittable e) || !hitThisTick.Add(e))
                    continue;
                DealDamage(minion, e, damage, AttackType.Magic);
                if (hitThisTick.Count <= MAX_SPARKS_PER_TICK && EffectManager.Instance != null)
                    EffectManager.Instance.Play(EffectType.Hit, e.Transform.position); // 맞은 적 스파크
            }
        }
    }

    // 피뢰침 만들기 + 처음 자리 (타일에 올라간 뒤). 프리팹이 없으면 경고만 (코드로 만들지 않음)
    bool EnsureRods(LightningEvolutionConfig cfg, Tile tile)
    {
        if (cfg.rodPrefab == null)
        {
            if (!warnedNoPrefab)
                Debug.LogWarning("[LightningEvolution] 피뢰침 프리팹 없음 → MinionEvolutionSetting.lightning.rodPrefab (메뉴 Tools/Minion/Create LightningRod Prefab)");
            warnedNoPrefab = true;
            return false;
        }
        int count = Mathf.Max(1, cfg.rodCount);
        while (rods.Count < count)
        {
            LightningRod rod = Instantiate(cfg.rodPrefab); // 월드에 따로 (미니언을 옮겨도 꽂은 자리 유지, 범위 밖이면 당겨짐)
            rod.name = cfg.rodPrefab.name;
            rod.Init(minion, ClampToRange);
            rod.gameObject.SetActive(false);
            rods.Add(rod);
            anchors.Add(minion.transform.position);
            needsPlacement = true;
        }
        if (needsPlacement)
        {
            if (tile == null)
                return false;
            PlaceDefault(tile);
            needsPlacement = false;
        }
        foreach (LightningRod rod in rods)
            if (!rod.gameObject.activeSelf)
                rod.gameObject.SetActive(true);
        return true;
    }

    // 처음 자리: 내 칸 묶음 적 경로에서 가장 가까운 지점 쪽
    //   1개 (2026-12-02 사용자) = 그 방향 정면, 공격 범위 끝 → 경로가 범위 안이면 번개 선이 경로를 가로질러 교차
    //   여러 개 = 그 방향 양옆으로 벌려 공격 범위 0.8
    void PlaceDefault(Tile tile)
    {
        Vector2 center = minion.transform.position;
        TileGroup group = tile.tileGroup;
        Vector2 toward = group != null && group.enemyRoots != null && group.enemyRoots.Length > 0
            ? PathLoop.GetNearestPoint(group.enemyRoots, center) - center
            : Vector2.up;
        if (toward.sqrMagnitude < 0.0001f)
            toward = Vector2.up;
        float baseAngle = Vector2.SignedAngle(Vector2.right, toward);
        int n = rods.Count;
        float range = minion.AttackRange * (n == 1 ? 1f : 0.8f);
        const float SPREAD = 70f; // 양옆 벌림 각도 (2개면 ±35°)
        for (int i = 0; i < n; i++)
        {
            float a = baseAngle + (n == 1 ? 0f : -SPREAD * 0.5f + SPREAD * i / (n - 1));
            anchors[i] = center + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * range;
        }
    }

    // 꽂은 자리를 기억하고 보이는 위치는 매 프레임 공격 범위 안으로 (쏘나 깃발과 같은 규칙)
    void UpdateRods()
    {
        Vector2 center = minion.transform.position;
        for (int i = 0; i < rods.Count; i++)
        {
            LightningRod rod = rods[i];
            if (rod.IsDragging)
                anchors[i] = rod.transform.position;
            rod.transform.position = ClampToRange(anchors[i]);
            rod.SetRangeRadius(minion.AttackRange, center);
        }
    }

    Vector2 ClampToRange(Vector2 pos)
    {
        Vector2 center = minion != null ? (Vector2)minion.transform.position : pos;
        Vector2 offset = pos - center;
        float range = minion != null ? minion.AttackRange : 0f;
        if (offset.magnitude > range)
            offset = offset.normalized * range;
        return center + offset;
    }

    void EnsureLines(int count, LightningEvolutionConfig cfg)
    {
        while (lines.Count < count)
        {
            LineRenderer lr = HeroSkillVisual.CreateLine("LightningLink", cfg.lineColor, 0.1f, false, transform);
            lr.positionCount = LINE_POINTS;
            lines.Add(lr);
        }
        for (int i = 0; i < lines.Count; i++)
            if (lines[i] != null && lines[i].gameObject.activeSelf != (i < count))
                lines[i].gameObject.SetActive(i < count);
    }

    // 지글지글한 번개 선 (가운데 점들을 매 프레임 조금씩 흔듦)
    static void DrawBolt(LineRenderer lr, Vector2 from, Vector2 to, LightningEvolutionConfig cfg)
    {
        Vector2 d = to - from;
        Vector2 side = d.sqrMagnitude > 0.0001f ? new Vector2(-d.y, d.x).normalized : Vector2.zero;
        lr.startColor = lr.endColor = cfg.lineColor;
        lr.startWidth = lr.endWidth = Mathf.Max(0.06f, cfg.lineWidth * 0.4f);
        for (int i = 0; i < LINE_POINTS; i++)
        {
            float t = i / (float)(LINE_POINTS - 1);
            float jitter = i == 0 || i == LINE_POINTS - 1 ? 0f : Random.Range(-0.12f, 0.12f);
            lr.SetPosition(i, Vector2.Lerp(from, to, t) + side * jitter);
        }
    }

    // 미니언이 꺼지면(풀 반납) 피뢰침도 숨김, 다시 켜지면 Update에서 켬
    void OnDisable()
    {
        foreach (LightningRod rod in rods)
            if (rod != null)
                rod.gameObject.SetActive(false);
    }

    public override void OnUnequip()
    {
        foreach (LineRenderer lr in lines)
            if (lr != null)
                Destroy(lr.gameObject);
        lines.Clear();
        foreach (LightningRod rod in rods)
            if (rod != null)
                Destroy(rod.gameObject);
        rods.Clear();
        anchors.Clear();
    }

    void OnDestroy() => OnUnequip();
}
