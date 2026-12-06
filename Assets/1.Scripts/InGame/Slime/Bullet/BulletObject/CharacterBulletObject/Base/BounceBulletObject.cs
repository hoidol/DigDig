using UnityEngine;

// (2026-12-05 사용자) 기니(Bounce) 탄 = 공격이 눈에 보이게 느리게 날아감 + 대상 Transform 위치로 정확히 이동 (레이캐스트 X, 다른 적은 지나침)
// 도착하면 피해 → BounceBehavior가 다음 대상을 정함(SetChainTarget). 이동 중 대상이 사라지거나 죽으면 바운스 1 소모 후
// 지금 위치에서 가장 가까운 (안 맞은) 적으로, 남은 바운스가 없거나 적이 없으면 사라짐.
// 그림은 진행 방향으로 돌리지 않고 계속 회전만 (그림 교체 예정 → spinVisual 회전만 줌)
public class BounceBulletObject : AllyBulletObject
{
    [Header("바운스 탄 (대상 추적)")]
    [Tooltip("이동 속도 (느리게 = 공격이 잘 보임)")]
    [SerializeField] float homingSpeed = 7f;
    [Tooltip("대상을 잃었을 때 다음 적을 찾는 범위")]
    [SerializeField] float retargetRange = 6f;
    [Tooltip("회전시킬 그림 (비우면 첫 SpriteRenderer)")]
    [SerializeField] Transform spinVisual;
    [Tooltip("초당 회전 각도 (음수 = 시계 방향)")]
    [SerializeField] float spinDegreesPerSecond = -720f;

    const float FIRST_TARGET_DISTANCE = 30f; // 처음 대상을 찾는 거리 (발사 방향)
    const float FIRST_TARGET_RADIUS = 0.3f;

    IHittable target;

    public override void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        base.SetBullet(bullet, allyUnit);
        target = null;
        moveSpeed = homingSpeed; // 대상이 없을 때 직진·충돌 판정도 같은 속도
        if (spinVisual == null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>(true);
            spinVisual = sr != null ? sr.transform : transform;
        }
    }

    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage);
        transform.rotation = Quaternion.identity;
        if (spinVisual != null && spinVisual != transform)
            spinVisual.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        target = FindFirstTarget(dir);
    }

    // 발사 방향 첫 적 (Minion.Fire가 타겟 쪽으로 쏨)
    IHittable FindFirstTarget(Vector2 dir)
    {
        RaycastHit2D[] hits = Physics2D.CircleCastAll(transform.position, FIRST_TARGET_RADIUS, dir, FIRST_TARGET_DISTANCE, hitLayerMask);
        foreach (RaycastHit2D h in hits)
        {
            IHittable hittable = h.collider.GetComponent<IHittable>();
            if (IsAlive(hittable) && !chainHitSet.Contains(hittable))
                return hittable;
        }
        return null;
    }

    // BounceBehavior가 다음 대상을 정할 때 (방향 회전 없이 대상만 바꿈)
    public override void SetChainTarget(IHittable next)
    {
        target = next;
    }

    public override void Update()
    {
        lifetimeTimer -= Time.deltaTime;
        if (lifetimeTimer <= 0)
        {
            Release();
            return;
        }

        if (spinVisual != null)
            spinVisual.Rotate(0f, 0f, spinDegreesPerSecond * Time.deltaTime, Space.Self);

        if (target != null && !IsAlive(target))
        {
            OnTargetLost();
            if (!gameObject.activeSelf)
                return;
        }

        if (target == null)
        {
            // 대상 없음 (처음부터 못 찾음 등): 그대로 직진하며 닿는 적을 맞힘
            transform.position += direction * moveSpeed * Time.deltaTime;
            CheckHit();
            return;
        }

        Vector2 pos = transform.position;
        Vector2 to = (Vector2)target.Transform.position - pos;
        float step = homingSpeed * Time.deltaTime;
        if (to.sqrMagnitude <= step * step)
        {
            transform.position = target.Transform.position;
            Arrive();
            return;
        }
        direction = to.normalized;
        transform.position = pos + (Vector2)direction * step;
    }

    void Arrive()
    {
        IHittable hit = target;
        target = null; // BounceBehavior가 다음 대상을 넣음 (없으면 Release)
        if (chainHitSet.Contains(hit))
            return;
        ApplyHit(hit, default);
        // 연쇄도 Release도 안 됐으면(다른 behavior가 탄을 남김) 마지막 방향으로 직진
    }

    // 이동 중 대상을 잃음 → 바운스 1 소모 후 가장 가까운 적으로
    void OnTargetLost()
    {
        target = null;
        BounceBehavior bounce = FindBounce();
        if (bounce == null || chainCount >= bounce.Count)
        {
            Release();
            return;
        }
        chainCount++;
        IHittable next = BounceBehavior.FindNextTarget(this, transform.position, retargetRange);
        if (next == null)
        {
            Release();
            return;
        }
        target = next;
    }

    BounceBehavior FindBounce()
    {
        foreach (IBulletBehavior b in behaviors)
            if (b is BounceBehavior bounce)
                return bounce;
        return null;
    }

    static bool IsAlive(IHittable h)
    {
        if (h == null || (h is Object o && o == null)) // 파괴된 적 (Unity null)
            return false;
        Transform t = h.Transform;
        return t != null && t.gameObject.activeInHierarchy && h.CurHp > 0;
    }
}
