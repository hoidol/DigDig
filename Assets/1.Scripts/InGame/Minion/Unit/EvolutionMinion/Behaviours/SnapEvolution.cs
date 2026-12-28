using System.Collections.Generic;
using UnityEngine;

// 잎새목 (2026-12-02) 발동 스킬(자동, 쿨타임 40초): (2026-12-17 사용자) 미니언 타겟이 있는 경로 지점(타겟 없으면 미니언과 가장 가까운 경로) 위에 duration(15)초 동안 덩굴
// 덩굴 = 그 경로를 따라 가장 가까운 지점 양쪽으로 vineLength/2씩 (경로 끝에서 잘림), 판정 폭 vineWidth
// 0.25초마다 덩굴에 닿은 적(보스 포함) 전부 속박(RootEffect) 갱신 → 벗어나면 lingerTime초 뒤 풀림
// 경로가 하나도 없으면 발동 안 함(찬 채로 대기). 수치 = MinionEvolutionSetting.snap
// 그림·범위 (2026-12-12 사용자) = 프리팹 SnapEvolutionConfig.areaPrefab(3.Prefabs/Minion/Parts/SnapVine)을 덩굴 가운데에 복사, 없으면 (2026-12-08) InGame 씬 템플릿 SnapVine(PathSkillArea key "SnapVine")을 덩굴 가운데에 복사, 길 방향 Hor/Ver의 BoxCollider2D = 범위
//   (메뉴 Tools/Minion/Add Snap Vine Area To InGame Scene, 넝쿨 그림은 씬에서) / 템플릿이 없으면 예전 초록 선 + 선 폭 판정
public class SnapEvolution : ActiveSkillEvolution
{
    const float TICK_INTERVAL = 0.25f;

    SnapEvolutionConfig Cfg => Config<SnapEvolutionConfig>();
    public const float CAST_FX_SCALE = 1f; // (2026-12-09 사용자) 스킬 발동 = 파동형 공용 초록 (EffectMaker 후보 0.6보다 크게), 미니언 몸통에서

    public const float FLING_FX_DESIGN_LENGTH = 4f; // (2026-12-22 사용자) FlingSprout·FlingField 이펙트 크기 1 = 덩굴 길이 4

    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 플링 전용 이펙트 (없으면 공용 파동 초록)
    protected override void PlayCastEffect()
    {
        if (EffectManager.Instance == null || minion == null)
            return;
        if (Has(EffectType.FlingCast))
            EffectManager.Instance.Play(EffectType.FlingCast, minion.BodyCenter);
        else
            EffectManager.Instance.Play(EffectType.CommonWave, minion.BodyCenter, CAST_FX_SCALE, SkillColor);
    }
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 40f;
    protected override float Duration => Cfg != null ? Cfg.duration : 15f;
    protected override bool UseSkillAura => true; // (2026-12-28 사용자) 발동 중 표시가 따로 없음 → 잔잔한 오로라
    protected override Color SkillColor => new Color(0.45f, 0.9f, 0.35f);

    readonly List<Vector2> vine = new List<Vector2>();
    LineRenderer line, innerLine;
    PathSkillArea area;
    FxEffect fieldFx; // (2026-12-22 사용자) 덩굴이 있는 동안 계속 (FlingField)
    public const string AREA_KEY = "SnapVine";
    float tickTimer;

    public IReadOnlyList<Vector2> VinePoints => vine; // 테스트용

    protected override bool TryStart()
    {
        if (!BuildVine(SkillAnchor(minion), Cfg != null ? Cfg.vineLength : 4f, vine))
            return false;
        CreateVisual();
        PlayVineFx();
        tickTimer = 0f;
        Tick();
        return true;
    }

    protected override void RunTick(float dt)
    {
        tickTimer -= dt;
        if (tickTimer <= 0f)
            Tick();
        // 끝나기 직전 흐려짐 + 살짝 출렁임
        if (line != null)
        {
            Color c = Cfg != null ? Cfg.vineColor : SkillColor;
            float fade = runTimer < 0.6f ? runTimer / 0.6f : 0.85f + 0.15f * Mathf.Sin(Time.time * 3f);
            HeroSkillVisual.SetAlpha(line, c, fade);
            HeroSkillVisual.SetAlpha(innerLine, new Color(0.7f, 1f, 0.5f, c.a), fade * 0.8f);
        }
    }

    protected override void End()
    {
        if (fieldFx != null && fieldFx.gameObject.activeInHierarchy)
            fieldFx.Stop();
        fieldFx = null;
        if (area != null)
            Destroy(area.gameObject);
        area = null;
        if (line != null)
            Destroy(line.gameObject);
        if (innerLine != null)
            Destroy(innerLine.gameObject);
        line = innerLine = null;
        vine.Clear();
    }

    protected override void OnDestroy() { base.OnDestroy(); End(); } // (2026-12-11) base = 진화 스킬 루프 소리 끔

    void Tick()
    {
        tickTimer = TICK_INTERVAL;
        SnapEvolutionConfig cfg = Cfg;
        if (cfg == null || minion == null || vine.Count < 2 || EnemyFieldController.Instance == null)
            return;
        float half = cfg.vineWidth * 0.5f;
        float dps = Mathf.Ceil(minion.AttackPower * cfg.dpsRatio);
        foreach (Enemy e in EnemyFieldController.Instance.GetTargetEnemies())
        {
            if (e == null)
                continue;
            if (area != null && area.Box != null ? !PathSkillArea.Overlaps(area.Box, e) : DistanceToPolyline(e.transform.position, vine) > half)
                continue;
            ApplyStatus(e, new RootEffect(cfg.lingerTime + TICK_INTERVAL, cfg.rootSlowRate, dps, minion));
        }
    }

    // (2026-12-22 사용자) 덩굴이 생기는 순간(FlingSprout) + 있는 동안 계속(FlingField): 덩굴 가운데, +x = 길 방향 (넝쿨 그림이 가로/세로면 그 방향), 길이 4 = 크기 1
    void PlayVineFx()
    {
        bool sprout = Has(EffectType.FlingSprout), field = Has(EffectType.FlingField);
        if (!sprout && !field)
            return;
        float len = Length(vine);
        Vector2 mid = PointAt(vine, len * 0.5f, out Vector2 dir);
        if (area != null)
            dir = Mathf.Abs(dir.y) > Mathf.Abs(dir.x) ? Vector2.up : Vector2.right;
        float scale = Mathf.Max(0.3f, len / FLING_FX_DESIGN_LENGTH);
        if (sprout)
            EffectManager.Instance.PlayDir(EffectType.FlingSprout, mid, dir, scale);
        if (field && EffectManager.Instance.GetEffect(EffectType.FlingField) is FxEffect fx)
        {
            fx.transform.localScale = Vector3.one * scale;
            fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            fx.PlayFor(mid, 0f); // 0 = Stop까지 (End)
            fieldFx = fx;
        }
    }

    void CreateVisual()
    {
        // 씬 템플릿이 있으면 그걸로 (덩굴 가운데, 길 방향 가로/세로)
        Vector2 mid = PointAt(vine, Length(vine) * 0.5f, out Vector2 dir);
        bool vertical = Mathf.Abs(dir.y) > Mathf.Abs(dir.x);
        area = PathSkillArea.Spawn(Cfg != null ? Cfg.areaPrefab : null, mid, vertical) // (2026-12-12 사용자) 프리팹 우선
            ?? PathSkillArea.Spawn(AREA_KEY, mid, vertical);
        if (area != null)
            return;
        Color c = Cfg != null ? Cfg.vineColor : SkillColor;
        float width = Cfg != null ? Cfg.vineWidth : 0.8f;
        line = HeroSkillVisual.CreateLine("SnapEvolution", c, width);
        innerLine = HeroSkillVisual.CreateLine("VineEvolutionInner", new Color(0.7f, 1f, 0.5f, c.a), width * 0.3f);
        foreach (LineRenderer lr in new[] { line, innerLine })
        {
            lr.sortingLayerName = "UnderDefault"; // 적 발밑 (적보다 뒤)
            lr.positionCount = vine.Count;
            for (int i = 0; i < vine.Count; i++)
                lr.SetPosition(i, vine[i]);
        }
        innerLine.sortingOrder = line.sortingOrder + 1;
    }

    static float Length(List<Vector2> pts)
    {
        float t = 0f;
        for (int i = 0; i + 1 < pts.Count; i++)
            t += Vector2.Distance(pts[i], pts[i + 1]);
        return t;
    }

    // 선을 따라 distance 지점 + 그 구간 방향
    public static Vector2 PointAt(List<Vector2> pts, float distance, out Vector2 dir)
    {
        dir = pts.Count > 1 ? (pts[1] - pts[0]).normalized : Vector2.right;
        float along = 0f;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            float len = Vector2.Distance(pts[i], pts[i + 1]);
            if (len <= 0f)
                continue;
            dir = (pts[i + 1] - pts[i]) / len;
            if (along + len >= distance)
                return Vector2.Lerp(pts[i], pts[i + 1], (distance - along) / len);
            along += len;
        }
        return pts.Count > 0 ? pts[pts.Count - 1] : Vector2.zero;
    }

    // (2026-12-17 사용자) 경로 스킬(플링 덩굴·슬래그 마그마 길) 설치 기준 = 미니언의 타겟(사거리 안, 미니언 타겟 방식대로) 위치
    //   → 그 적이 있는 경로 지점을 가운데로 설치. 타겟이 없으면 예전처럼 미니언 위치에서 가장 가까운 경로
    public static Vector2 SkillAnchor(Minion m)
    {
        if (m == null)
            return Vector2.zero;
        Transform t = m.FindTarget();
        if (t == null && m.targetTr != null && m.targetTr.gameObject.activeInHierarchy)
            t = m.targetTr;
        return t != null ? (Vector2)t.position : (Vector2)m.transform.position;
    }

    // 모든 적 경로 중 from과 가장 가까운 지점을 찾아, 그 경로를 따라 양쪽 length/2씩 자른 선 (경로가 없으면 false)
    public static bool BuildVine(Vector2 from, float length, List<Vector2> result)
    {
        result.Clear();
        if (!FindNearestOnRoutes(from, out List<Vector2> bestRoute, out float bestAlong))
            return false;
        return CutRoute(bestRoute, bestAlong - length * 0.5f, bestAlong + length * 0.5f, result);
    }

    // 모든 적 경로 중 from과 가장 가까운 지점 → 그 경로(출발 → 도착 점 목록)와 출발부터 그 지점까지 거리 (경로가 없으면 false)
    //   (2026-12-17) 시즈(RobEvolution) 폭격도 씀
    public static bool FindNearestOnRoutes(Vector2 from, out List<Vector2> bestRoute, out float bestAlong)
    {
        bestRoute = null;
        bestAlong = 0f;
        EnemyFieldController field = EnemyFieldController.Instance;
        if (field == null)
            return false;
        List<List<Vector2>> routes = field.GetRoutes();
        float bestDist = float.MaxValue;
        foreach (List<Vector2> route in routes)
        {
            float along = 0f;
            for (int i = 0; i + 1 < route.Count; i++)
            {
                Vector2 a = route[i], b = route[i + 1];
                float segLen = Vector2.Distance(a, b);
                float t = segLen > 0f ? Mathf.Clamp01(Vector2.Dot(from - a, b - a) / (segLen * segLen)) : 0f;
                float d = Vector2.Distance(from, a + (b - a) * t);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestRoute = route;
                    bestAlong = along + segLen * t;
                }
                along += segLen;
            }
        }
        return bestRoute != null;
    }

    // 경로에서 start~end 거리 구간만 잘라 result에 (경로 길이 밖은 잘림)
    public static bool CutRoute(List<Vector2> route, float start, float end, List<Vector2> result)
    {
        result.Clear();
        float along = 0f;
        for (int i = 0; i + 1 < route.Count; i++)
        {
            Vector2 a = route[i], b = route[i + 1];
            float segLen = Vector2.Distance(a, b);
            float s0 = along, s1 = along + segLen;
            along = s1;
            if (segLen <= 0f || s1 < start || s0 > end)
                continue;
            if (result.Count == 0)
                result.Add(Vector2.Lerp(a, b, Mathf.Clamp01((start - s0) / segLen)));
            if (s1 <= end)
                result.Add(b);
            else
            {
                result.Add(Vector2.Lerp(a, b, Mathf.Clamp01((end - s0) / segLen)));
                break;
            }
        }
        return result.Count >= 2;
    }

    public static float DistanceToPolyline(Vector2 p, IReadOnlyList<Vector2> points)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < points.Count; i++)
        {
            Vector2 a = points[i], b = points[i + 1];
            Vector2 ab = b - a;
            float sq = ab.sqrMagnitude;
            float t = sq > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / sq) : 0f;
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }
}
