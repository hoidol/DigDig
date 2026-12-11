using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 용사가 스킬 동안 적 경로에 나가 있는 오브젝트 (사용자 확정: 칸의 슬라임은 그대로 = 정예 버프·칸 판정 유지, 그동안 칸 위 몸은 숨김)
//   그림 = 슬라임 몸 스프라이트 + 지금 몸 색 (용사 그림이 생기면 교체)
//   시작 = 슬라임(또는 지정 위치)과 가장 가까운 경로 위 지점(모든 경로 중), speed > 0이면 경로를 따라 달림 (기본 = 거꾸로 = 적이 오는 쪽)
//   (2026-11-30) 처음 닿은 적의 경로로 갈아탐(LockToEnemyRoute, 한 번만) → 갈래가 여럿인 맵에서도 그 적이 온 길을 거꾸로 감
//   (2026-11-30) 경로 끝(거꾸로면 적 경로의 시작 위치)에 닿으면 스킬 종료 (이전: 방향을 바꿔 계속)
//   매 프레임 onTick(위치) → 스킬 처리. duration초 뒤 사라지고 용사는 칸으로 돌아옴 (HeroSlimeAbility.BeginAway/EndAway)
//   쓰는 곳: 제일검 검기 질주 / (예정) 가디언 쉴드 방패 벽·방패 돌진
public class HeroPathAvatar : MonoBehaviour
{
    HeroSlimeAbility owner;
    List<Vector2> route;
    int targetIdx;
    int dir; // -1 = 경로를 거꾸로 (적이 오는 쪽), +1 = 경로 방향
    float timer, speed;
    System.Action<Vector2> onTick;
    SpriteRenderer sr;
    bool ending;
    public bool RouteLocked { get; private set; }
    public static int ActiveCount { get; private set; }
    public Vector2 Position => transform.position;
    public bool FacingRight => sr != null && sr.flipX; // (2026-12-07) 그림은 왼쪽을 봄 → 뒤집혀 있으면 오른쪽
    public float Speed { get => speed; set => speed = Mathf.Max(0f, value); }
    public float Remaining { get => timer; set => timer = value; }
    public System.Action<Vector2> OnTick { get => onTick; set => onTick = value; }
    // 사라지는 순간 (시간 끝·브레이크타임·스킬이 직접 지움). 붙잡은 적 놓기 등을 같은 프레임에
    public System.Action OnEnd { get; set; }

    public static HeroPathAvatar Spawn(HeroSlimeAbility owner, float duration, float speed, System.Action<Vector2> onTick, bool reverse = true)
    {
        Slime slime = owner != null ? owner.Slime : null;
        return slime == null ? null : Spawn(owner, slime.transform.position, duration, speed, onTick, reverse);
    }

    // near = 이 위치와 가장 가까운 경로 위 지점에서 시작 (가디언 방패 벽 = 누른 곳, 제일검 검기 질주 = 고른 적)
    public static HeroPathAvatar Spawn(HeroSlimeAbility owner, Vector2 near, float duration, float speed, System.Action<Vector2> onTick, bool reverse = true)
    {
        Slime slime = owner != null ? owner.Slime : null;
        if (slime == null || !FindNearestOnRoutes(near, out List<Vector2> route, out int segIdx, out Vector2 start))
            return null;
        var go = new GameObject("HeroPathAvatar");
        go.transform.position = start;
        var a = go.AddComponent<HeroPathAvatar>();
        a.owner = owner;
        a.route = route;
        a.dir = reverse ? -1 : 1;
        a.targetIdx = reverse ? segIdx : segIdx + 1; // 구간 segIdx → segIdx+1
        a.timer = duration;
        a.speed = speed;
        a.onTick = onTick;

        SpriteRenderer src = owner.FindBodyRenderer();
        a.sr = go.AddComponent<SpriteRenderer>();
        if (src != null)
        {
            a.sr.sprite = src.sprite;
            a.sr.color = src.color;
            a.sr.sortingLayerID = src.sortingLayerID;
            a.sr.sortingOrder = src.sortingOrder + 10;
            Vector3 s = src.transform.lossyScale;
            go.transform.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), 1f); // (2026-12-03) 크기는 양수, 방향은 flipX로
        }
        owner.BeginAway();
        ActiveCount++;
        return a;
    }

    // (2026-11-30) 처음 닿은 적의 경로로 갈아탐 (한 번만).
    // (2026-12-01) 구간 = 적이 가진 pathIdx 기준 (적은 route[pathIdx-1] → route[pathIdx] 구간 위). 이전: 위치로 가장 가까운 구간을 찾아
    //   경로가 겹치거나 붙어 지나가는 곳(달팽이·합류 지점)에서 엉뚱한 구간을 골라 이상하게 달렸음.
    //   snapToEnemy = 그 적 위치로 옮겨서 출발 (제일검 = 고른 적 자리에서)
    public void LockToEnemyRoute(Enemy e, bool snapToEnemy = false)
    {
        if (RouteLocked || e == null)
            return;
        Transform[] r = e.route ?? (EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null);
        if (r == null || r.Length < 2)
            return;
        var points = new List<Vector2>(r.Length);
        foreach (Transform t in r)
        {
            if (t == null)
                return;
            points.Add(t.position);
        }
        RouteLocked = true;
        LockedRoute = r;
        route = points;
        int next = Mathf.Clamp(e.pathIdx, 0, r.Length - 1); // 적이 향하는 지점
        targetIdx = dir < 0 ? Mathf.Max(next - 1, 0) : next;
        if (snapToEnemy)
            transform.position = (Vector2)e.transform.position;
    }

    // 갈아탄 적 경로 (안 갈아탔으면 null)
    public Transform[] LockedRoute { get; private set; }

    // 지금 위치에서 경로 방향(적이 가는 쪽)으로 다음 지점. 붙잡은 적을 놓을 때 그 적의 pathIdx를 맞추는 데 씀
    public Transform ForwardNextPoint
    {
        get
        {
            if (LockedRoute == null)
                return null;
            int idx = dir < 0 ? targetIdx + 1 : targetIdx;
            return LockedRoute[Mathf.Clamp(idx, 0, LockedRoute.Length - 1)];
        }
    }

    // 모든 경로 중 pos와 가장 가까운 경로 위 지점 (구간 번호 = 그 지점이 있는 구간의 시작 점)
    public static bool FindNearestOnRoutes(Vector2 pos, out List<Vector2> bestRoute, out int bestSeg, out Vector2 bestPoint)
    {
        bestRoute = null;
        bestSeg = 0;
        bestPoint = pos;
        var efc = EnemyFieldController.Instance;
        if (efc == null)
            return false;
        float best = float.MaxValue;
        foreach (List<Vector2> r in efc.GetRoutes())
        {
            if (r == null || r.Count < 2)
                continue;
            for (int i = 0; i < r.Count - 1; i++)
            {
                Vector2 p = ClosestOnSegment(r[i], r[i + 1], pos);
                float d = (p - pos).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestRoute = r;
                    bestSeg = i;
                    bestPoint = p;
                }
            }
        }
        return bestRoute != null;
    }

    static Vector2 ClosestOnSegment(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        float len = ab.sqrMagnitude;
        if (len < 0.0001f)
            return a;
        return a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
    }

    void OnDestroy()
    {
        ActiveCount--;
        System.Action end = OnEnd;
        OnEnd = null;
        end?.Invoke();
        if (owner != null)
            owner.EndAway();
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        float dt = Time.deltaTime;
        timer -= dt;
        if (owner == null || timer <= 0f || GameManager.Instance.isBreakTime)
        {
            Destroy(gameObject);
            return;
        }
        Vector2 before = transform.position;
        Move(speed * dt);
        UpdateAfterimage(before);
        if (ending)
            return;
        onTick?.Invoke(transform.position);
    }

    #region 잔상 (2026-12-11 사용자)
    // 달리는 동안 AFTERIMAGE_INTERVAL초마다 지금 그림을 복사해 남기고 AFTERIMAGE_LIFE초 동안 흐려지며 사라짐. 멈춰 있으면 안 남김
    const float AFTERIMAGE_INTERVAL = 0.05f, AFTERIMAGE_LIFE = 0.2f, AFTERIMAGE_ALPHA = 0.45f;
    bool afterimageOn;
    Color afterimageColor;
    float afterimageTimer;

    // color = 잔상 색 (알파는 AFTERIMAGE_ALPHA로 맞춤). 쓰는 곳: 제일검 검기 질주, 가디언 쉴드 방패 돌진
    public void EnableAfterimage(Color color)
    {
        afterimageOn = true;
        afterimageColor = color;
        afterimageTimer = 0f;
    }

    void UpdateAfterimage(Vector2 before)
    {
        if (!afterimageOn || sr == null || sr.sprite == null)
            return;
        if (((Vector2)transform.position - before).sqrMagnitude < 0.000001f)
            return;
        afterimageTimer -= Time.deltaTime;
        if (afterimageTimer > 0f)
            return;
        afterimageTimer = AFTERIMAGE_INTERVAL;
        var go = new GameObject("HeroAfterimage");
        go.transform.position = transform.position;
        go.transform.localScale = transform.localScale;
        var g = go.AddComponent<SpriteRenderer>();
        g.sprite = sr.sprite;
        g.flipX = sr.flipX;
        g.sortingLayerID = sr.sortingLayerID;
        g.sortingOrder = sr.sortingOrder - 1;
        Color c = afterimageColor;
        HeroSkillVisual.Run(go, AFTERIMAGE_LIFE, t =>
        {
            c.a = AFTERIMAGE_ALPHA * (1f - t) * (1f - t);
            g.color = c;
        });
    }
    #endregion

    void Move(float dist)
    {
        int guard = 0;
        while (dist > 0f && route != null && guard++ < 16)
        {
            Vector2 pos = transform.position;
            Vector2 target = route[targetIdx];
            float d = Vector2.Distance(pos, target);
            if (d > dist)
            {
                transform.position = Vector2.MoveTowards(pos, target, dist);
                if (sr != null && Mathf.Abs(target.x - pos.x) > 0.001f)
                    sr.flipX = target.x > pos.x; // (2026-12-03) 그림은 왼쪽을 봄 → 오른쪽으로 갈 때 뒤집음
                return;
            }
            transform.position = target;
            dist -= d;
            int next = targetIdx + dir;
            if (next < 0 || next >= route.Count)
            {
                // (2026-11-30) 경로 끝(거꾸로 = 적 경로의 시작 위치)에 닿으면 스킬 종료
                ending = true;
                Destroy(gameObject);
                return;
            }
            targetIdx = next;
        }
    }
}
