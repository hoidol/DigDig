using System.Collections.Generic;
using UnityEngine;

// 전디 → 전도니 (2026-12-02): 피뢰침(LightningRod) rodCount(2, 2026-12-03 사용자 1 → 2)개를 세우고 전디와 피뢰침마다 번개 선으로 연결
// 선에 닿은 적 = tickInterval(1, 2026-12-10 초당)초마다 공격력 × lineDamageMul 피해 (감속 없음, 2026-12-02 삭제)
// 피뢰침은 드래그로 옮김 (쏘나 깃발처럼, 전디 공격 범위 안으로 제한)
// (2026-12-03 사용자) 자동 자리 = 번개 선이 적 경로를 가장 많이 덮는 곳 (PlaceBest: 공격 범위 안 후보마다 선 근처 경로 점 수, 2번째 피뢰침은 1번째가 덮은 점 빼고)
//   전디가 다른 칸으로 옮겨지면 다시 계산 (손으로 옮긴 자리는 그 칸에 있는 동안 유지)
// 피뢰침 프리팹 = MinionEvolutionSetting.lightning.rodPrefab (그림·번개 닿는 Point는 프리팹에서)
// 수치 = MinionData.csv EvolutionValues(선 피해·간격) → MinionEvolutionSetting.lightning
// (이전 2026-11-26: 필드의 다른 전디와 연결 + 감속)
// (2026-12-12 사용자) 피뢰침끼리도 번개 선으로 연결 (1번↔2번…, 같은 피해 판정) + 선이 켜져 있는 동안 잔잔한 지지직 루프 (SFXType.LightningRodLoop)
public class LightningEvolution : MinionEvolution
{
    LightningEvolutionConfig Cfg => Config<LightningEvolutionConfig>();
    readonly List<LineRenderer> lines = new List<LineRenderer>();
    readonly List<LightningRod> rods = new List<LightningRod>();
    readonly HashSet<IHittable> hitThisTick = new HashSet<IHittable>();
    readonly List<(Vector2 from, Vector2 to)> segments = new List<(Vector2, Vector2)>(); // 번개 선 = 전디→피뢰침마다 + 피뢰침끼리 (2026-12-12)
    bool needsPlacement = true;
    Tile placedTile; // 자동 자리를 계산한 칸 (칸이 바뀌면 다시 계산)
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
        segments.Clear();
        if (show)
        {
            Vector2 origin = minion.transform.position;
            foreach (LightningRod rod in rods)
                segments.Add((origin, rod.PointPos));
            for (int i = 0; i + 1 < rods.Count; i++) // (2026-12-12 사용자) 피뢰침끼리 (2개면 선 1개)
                segments.Add((rods[i].PointPos, rods[i + 1].PointPos));
        }
        EnsureLines(segments.Count, cfg);
        bool playing = GameManager.Instance == null || GameManager.Instance.isPlaying;
        SetCrackle(show && playing);
        if (!show)
            return;
        for (int i = 0; i < segments.Count; i++)
            DrawBolt(lines[i], segments[i].from, segments[i].to, cfg);

        if (!playing)
            return;
        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f)
            return;
        tickTimer = Mathf.Max(0.05f, cfg.tickInterval);
        hitThisTick.Clear();
        float damage = minion.AttackPower * cfg.lineDamageMul;
        foreach ((Vector2 from, Vector2 to) in segments)
        {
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
                    EnemyHitFx.PlayYellowHit(e.Transform.position, EnemyHitFx.INDIRECT_SCALE); // 맞은 적 노란 적중 (2026-12-09)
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
            rod.Init(minion, rods.Count); // 꽂은 자리(Anchor)·공격 범위 제한·브레이크타임 드래그 = MinionDragHandle
            rod.Anchor = minion.transform.position;
            rod.gameObject.SetActive(false);
            rods.Add(rod);
            needsPlacement = true;
        }
        if (tile != null && tile != placedTile && !minion.IsBeingDragged)
            needsPlacement = true;
        if (needsPlacement)
        {
            if (tile == null)
                return false;
            // (2026-12-04) 머지·카드 합성 결과면 놓인 칸 미니언의 피뢰침 자리를 이어받음 (모두 있으면 자동 계산 안 함)
            bool allInherited = true;
            foreach (LightningRod rod in rods)
                allInherited &= minion.HasInheritedAnchor(rod.Index);
            if (!allInherited && !PlaceBest(cfg))
                PlaceDefault(tile);
            foreach (LightningRod rod in rods)
                rod.Place(minion.TakeInheritedAnchor(rod.Index, out Vector2 inherited) ? inherited : rod.Anchor);
            placedTile = tile;
            needsPlacement = false;
        }
        foreach (LightningRod rod in rods)
            if (!rod.gameObject.activeSelf)
                rod.gameObject.SetActive(true);
        return true;
    }

    // (2026-12-03) 번개 선(전디 → 피뢰침)이 적 경로를 가장 많이 덮는 자리. 경로 점이 하나도 안 닿으면 false (→ PlaceDefault)
    const float ROUTE_SAMPLE_STEP = 0.15f;
    const float ENEMY_HALF_WIDTH = 0.3f; // 적 몸 반폭 (선 판정 폭에 더함)
    bool PlaceBest(LightningEvolutionConfig cfg)
    {
        if (EnemyFieldController.Instance == null)
            return false;
        Vector2 center = minion.transform.position;
        float range = minion.AttackRange;
        var points = new List<Vector2>();
        var seen = new HashSet<Vector2Int>();
        foreach (List<Vector2> route in EnemyFieldController.Instance.GetRoutes())
            for (int i = 0; i + 1 < route.Count; i++)
            {
                Vector2 a = route[i], b = route[i + 1];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / ROUTE_SAMPLE_STEP));
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                    if (Vector2.Distance(p, center) > range + 0.5f)
                        continue; // 선이 닿을 수 없는 점
                    if (seen.Add(Vector2Int.RoundToInt(p / (ROUTE_SAMPLE_STEP * 0.9f)))) // 합쳐진 경로 중복 제거
                        points.Add(p);
                }
            }
        if (points.Count == 0)
            return false;
        float hitDist = cfg.lineWidth * 0.5f + ENEMY_HALF_WIDTH;
        var covered = new bool[points.Count];
        bool any = false;
        for (int r = 0; r < rods.Count; r++)
        {
            int bestScore = -1;
            Vector2 best = center + Vector2.up * range;
            for (int deg = 0; deg < 360; deg += 5)
            {
                Vector2 dir = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
                foreach (float k in new[] { 1f, 0.75f, 0.5f })
                {
                    Vector2 end = center + dir * range * k;
                    int score = 0;
                    for (int i = 0; i < points.Count; i++)
                        if (!covered[i] && DistToSegment(points[i], center, end) <= hitDist)
                            score++;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = end;
                    }
                }
            }
            rods[r].Anchor = best;
            if (bestScore > 0)
                any = true;
            for (int i = 0; i < points.Count; i++)
                if (DistToSegment(points[i], center, best) <= hitDist)
                    covered[i] = true;
        }
        return any;
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
        return Vector2.Distance(p, a + ab * t);
    }

    // 예비 자리 (경로가 안 닿을 때): 내 칸 묶음 적 경로에서 가장 가까운 지점 쪽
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
            rods[i].Anchor = center + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * range;
        }
    }

    // 꽂은 자리를 기억하고 보이는 위치는 매 프레임 공격 범위 안으로 (쏘나 깃발과 같은 규칙)
    void UpdateRods()
    {
        Vector2 center = minion.transform.position;
        for (int i = 0; i < rods.Count; i++)
        {
            LightningRod rod = rods[i];
            rod.UpdatePosition();
            rod.SetRangeRadius(minion.AttackRange, center);
        }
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

    // (2026-12-12 사용자) 번개 선 지지직 루프 (노바가 여럿이어도 소리는 하나, SoundManager.SetLoop owner = 이 컴포넌트)
    bool crackleOn;
    void SetCrackle(bool on)
    {
        if (crackleOn == on)
            return;
        crackleOn = on;
        SoundManager.SetLoop(SFXType.LightningRodLoop, this, on);
    }

    // 미니언이 꺼지면(풀 반납) 피뢰침도 숨김, 다시 켜지면 Update에서 켬
    void OnDisable()
    {
        SetCrackle(false);
        foreach (LightningRod rod in rods)
            if (rod != null)
                rod.gameObject.SetActive(false);
    }

    public override void OnUnequip()
    {
        SetCrackle(false);
        foreach (LineRenderer lr in lines)
            if (lr != null)
                Destroy(lr.gameObject);
        lines.Clear();
        foreach (LightningRod rod in rods)
            if (rod != null)
                Destroy(rod.gameObject);
        rods.Clear();
    }

    void OnDestroy() => OnUnequip();
}
