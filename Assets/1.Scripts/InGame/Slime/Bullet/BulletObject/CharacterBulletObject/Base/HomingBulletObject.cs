using UnityEngine;

// (2026-12-05 사용자) 노린 적에게 정확히 박히는 탄 (잎새 Vine 씨앗탄): 레이캐스트로 길 위 아무 적에게 맞지 않고
// 노린 적의 Transform 위치로 날아가 그 적만 맞힘 (가는 길의 다른 적은 지나감). 진행 방향으로 그림을 돌림
// 노린 적 = 발사 방향 선에 가장 가까운 적 (Minion.Fire가 타겟 쪽으로 쏨 → 그 타겟)
// 날아가는 중 노린 적이 죽거나 사라지면 지금 위치에서 가장 가까운 적(retargetRange 안)으로, 없으면 사라짐
public class HomingBulletObject : AllyBulletObject
{
    [Header("추적 탄")]
    [Tooltip("이동 속도 (0 = 프리팹 moveSpeed 그대로)")]
    [SerializeField] float homingSpeed = 0f;
    [Tooltip("노린 적을 잃었을 때 다음 적을 찾는 범위 (0 = 다시 찾지 않고 사라짐)")]
    [SerializeField] float retargetRange = 3f;

    const float FIRST_TARGET_DISTANCE = 30f;
    const float FIRST_TARGET_RADIUS = 0.5f;

    IHittable target;

    float Speed => homingSpeed > 0f ? homingSpeed : moveSpeed;

    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage);
        target = FindAimedTarget(dir);
        if (dir != Vector2.zero)
            transform.right = dir;
    }

    // 발사 방향 선 위(가까운 순으로 걸린 적 중) 선에서 가장 가까운 적 = 노린 적
    IHittable FindAimedTarget(Vector2 dir)
    {
        if (dir == Vector2.zero)
            return null;
        Vector2 origin = transform.position;
        RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, FIRST_TARGET_RADIUS, dir, FIRST_TARGET_DISTANCE, hitLayerMask);
        IHittable best = null;
        float bestDist = float.MaxValue;
        foreach (RaycastHit2D h in hits)
        {
            IHittable hittable = h.collider.GetComponent<IHittable>();
            if (!IsAlive(hittable))
                continue;
            Vector2 to = (Vector2)hittable.Transform.position - origin;
            float perp = Mathf.Abs(to.x * dir.y - to.y * dir.x); // 선에서 떨어진 거리
            if (perp < bestDist)
            {
                bestDist = perp;
                best = hittable;
            }
        }
        return best;
    }

    public override void Update()
    {
        lifetimeTimer -= Time.deltaTime;
        if (lifetimeTimer <= 0)
        {
            Release();
            return;
        }

        if (target != null && !IsAlive(target))
        {
            target = retargetRange > 0f ? FindNearest(transform.position, retargetRange) : null;
            if (target == null)
            {
                Release();
                return;
            }
        }

        if (target == null)
        {
            // 처음부터 노린 적이 없음: 예전처럼 직진하며 닿는 적을 맞힘
            transform.position += direction * Speed * Time.deltaTime;
            CheckHit();
            return;
        }

        Vector2 pos = transform.position;
        Vector2 dest = target.Transform.position;
        Vector2 to = dest - pos;
        float step = Speed * Time.deltaTime;
        if (to.sqrMagnitude <= step * step)
        {
            transform.position = dest;
            IHittable hit = target;
            target = null;
            ApplyHit(hit, default);
            return;
        }
        direction = to.normalized;
        transform.right = direction;
        transform.position = pos + (Vector2)direction * step;
    }

    IHittable FindNearest(Vector2 from, float range)
    {
        IHittable best = null;
        float bestSqr = range * range;
        foreach (Collider2D c in Physics2D.OverlapCircleAll(from, range, hitLayerMask))
        {
            IHittable h = c.GetComponent<IHittable>();
            if (!IsAlive(h))
                continue;
            float d = ((Vector2)h.Transform.position - from).sqrMagnitude;
            if (d < bestSqr)
            {
                bestSqr = d;
                best = h;
            }
        }
        return best;
    }

    static bool IsAlive(IHittable h)
    {
        if (h == null || (h is Object o && o == null))
            return false;
        Transform t = h.Transform;
        return t != null && t.gameObject.activeInHierarchy && h.CurHp > 0;
    }
}
