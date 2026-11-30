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
            go.transform.localScale = src.transform.lossyScale;
        }
        owner.BeginAway();
        ActiveCount++;
        return a;
    }

    // (2026-11-30) 처음 닿은 적의 경로로 갈아탐 (한 번만). 지금 위치에서 그 경로의 가장 가까운 구간부터 같은 방향으로
    public void LockToEnemyRoute(Enemy e)
    {
        if (RouteLocked || e == null || e.route == null || e.route.Length < 2)
            return;
        RouteLocked = true;
        var points = new List<Vector2>();
        foreach (Transform t in e.route)
            if (t != null)
                points.Add(t.position);
        if (points.Count < 2)
            return;
        Vector2 pos = transform.position;
        float best = float.MaxValue;
        int seg = 0;
        for (int i = 0; i < points.Count - 1; i++)
        {
            float d = (ClosestOnSegment(points[i], points[i + 1], pos) - pos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                seg = i;
            }
        }
        route = points;
        targetIdx = dir < 0 ? seg : seg + 1;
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
        Move(speed * dt);
        if (ending)
            return;
        onTick?.Invoke(transform.position);
    }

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
                    sr.flipX = target.x < pos.x;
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
