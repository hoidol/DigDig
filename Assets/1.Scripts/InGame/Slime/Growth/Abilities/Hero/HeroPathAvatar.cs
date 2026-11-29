using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 용사가 스킬 동안 적 경로에 나가 있는 오브젝트 (사용자 확정: 칸의 슬라임은 그대로 = 정예 버프·칸 판정 유지, 그동안 칸 위 몸은 숨김)
//   그림 = 슬라임 몸 스프라이트 + 지금 몸 색 (용사 그림이 생기면 교체)
//   시작 = 슬라임과 가장 가까운 경로 위 지점(모든 경로 중), speed > 0이면 경로를 따라 달림 (기본 = 거꾸로 = 적이 오는 쪽, 끝에 닿으면 방향을 바꿈)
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
        if (slime == null || !FindNearestOnRoutes(slime.transform.position, out List<Vector2> route, out int segIdx, out Vector2 start))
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
                dir = -dir; // 끝에 닿으면 방향을 바꿈
                next = targetIdx + dir;
            }
            targetIdx = Mathf.Clamp(next, 0, route.Count - 1);
        }
    }
}
