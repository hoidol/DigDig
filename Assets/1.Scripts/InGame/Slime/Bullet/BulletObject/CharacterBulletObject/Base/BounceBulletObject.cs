using UnityEngine;

// (2026-12-10 사용자) 기니(Bounce) 탄 = 물수제비: 첫 적에게 던진 돌이 맞은 뒤 날아가던 방향 그대로 앞으로 통통 튐 (SkipBehavior, 3번).
// - 한 번 튈 때마다 거리가 짧아짐(skipDistance × skipShrink^n), 그림은 포물선으로 떴다가 내려앉음 (spinVisual 위로 띄움)
// - 착지할 자리 = 앞쪽 부채꼴(skipConeAngle) 안에서 예정 착지점과 가장 가까운 안 맞은 적, 없으면 바닥 (바닥에도 착지 = 1번 소모, 물결 고리)
// - 공중에 뜬 동안엔 아무도 안 맞음 (착지할 때만 타격), 쫓던 적이 죽으면 그 자리 바닥에 착지
// (이전 2026-12-05: 맞은 적 주변 가장 가까운 적을 쫓아가는 연쇄 → 전디(Lightning)와 겹쳐서 변경)
public class BounceBulletObject : AllyBulletObject
{
    [Header("첫 던지기")]
    [Tooltip("첫 대상까지 이동 속도 (느리게 = 공격이 잘 보임)")]
    [SerializeField] float homingSpeed = 7f;
    [Tooltip("첫 던지기 포물선 높이 (거리 비율)")]
    [SerializeField] float throwArcRatio = 0.12f;

    [Header("물수제비 (튀기)")]
    [Tooltip("튀는 이동 속도")]
    [SerializeField] float skipSpeed = 6f;
    [Tooltip("첫 번째로 튀는 거리")]
    [SerializeField] float skipDistance = 1.8f;
    [Tooltip("튈 때마다 거리 배율 (0.8 = 20%씩 짧아짐)")]
    [SerializeField] float skipShrink = 0.8f;
    [Tooltip("튀는 포물선 높이 (튀는 거리 비율)")]
    [SerializeField] float skipArcRatio = 0.3f;
    [Tooltip("앞쪽 이 각도(±도) 안의 적에게 착지할 수 있음")]
    [SerializeField] float skipConeAngle = 40f;
    [Tooltip("적을 찾는 거리 = 튀는 거리 × 이 값")]
    [SerializeField] float skipSearchMul = 1.3f;
    [Tooltip("바닥에 착지할 때 이 반경 안의 안 맞은 적은 맞음")]
    [SerializeField] float groundHitRadius = 0.35f;
    [Tooltip("바닥 착지 물결 고리 크기 (BounceHit)")]
    [SerializeField] float groundRippleScale = 0.9f;

    [Header("그림")]
    [Tooltip("회전·포물선으로 띄울 그림 (비우면 첫 SpriteRenderer)")]
    [SerializeField] Transform spinVisual;
    [Tooltip("초당 회전 각도 (음수 = 시계 방향)")]
    [SerializeField] float spinDegreesPerSecond = -720f;

    const float FIRST_TARGET_DISTANCE = 30f; // 처음 대상을 찾는 거리 (발사 방향)
    const float FIRST_TARGET_RADIUS = 0.3f;
    const float MIN_SKIP_DISTANCE = 0.2f;

    IHittable target;          // 착지할 적 (null = 바닥)
    bool hasLanding;           // 착지점을 향해 이동 중 (false = 대상 없이 직진)
    Vector2 landPoint;
    Vector2 hopStart;
    float hopArcRatio;
    float speed;

    bool visualCached;
    Vector3 visualBaseLocalPos;

    public override void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        base.SetBullet(bullet, allyUnit);
        target = null;
        hasLanding = false;
        moveSpeed = homingSpeed; // 대상이 없을 때 직진·충돌 판정도 같은 속도
        if (spinVisual == null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>(true);
            spinVisual = sr != null ? sr.transform : transform;
        }
        if (!visualCached)
        {
            visualBaseLocalPos = spinVisual.localPosition;
            visualCached = true;
        }
        SetArcOffset(0f);
    }

    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage);
        transform.rotation = Quaternion.identity;
        if (spinVisual != null && spinVisual != transform)
            spinVisual.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        SetArcOffset(0f);

        IHittable first = FindFirstTarget(dir);
        if (first != null)
            BeginHop(first, first.Transform.position, homingSpeed, throwArcRatio);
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

    // 물수제비 방식에선 BounceBehavior(거울 룬 등) 연쇄 대상도 "그 적에게 착지"로 처리
    public override void SetChainTarget(IHittable next)
    {
        if (IsAlive(next))
            BeginHop(next, next.Transform.position, skipSpeed, skipArcRatio);
    }

    // SkipBehavior가 부름: 남은 횟수가 있으면 앞으로 한 번 튐 (true = 튐)
    public bool TrySkip(SkipBehavior skip)
    {
        if (chainCount >= skip.Count)
            return false;
        chainCount++;

        Vector2 from = transform.position;
        Vector2 dir = direction.sqrMagnitude > 0.0001f ? (Vector2)direction.normalized : shootDir.normalized;
        if (dir == Vector2.zero)
            dir = Vector2.right;
        float dist = skipDistance * Mathf.Pow(skipShrink, chainCount - 1);
        Vector2 ideal = from + dir * dist;

        IHittable next = FindSkipTarget(from, dir, dist, ideal);
        BeginHop(next, next != null ? (Vector2)next.Transform.position : ideal, skipSpeed, skipArcRatio);
        return true;
    }

    // 앞쪽 부채꼴 안에서 예정 착지점과 가장 가까운 안 맞은 적
    IHittable FindSkipTarget(Vector2 from, Vector2 dir, float dist, Vector2 ideal)
    {
        Collider2D[] cols = Physics2D.OverlapCircleAll(from, dist * skipSearchMul, hitLayerMask);
        IHittable best = null;
        float bestScore = float.MaxValue;
        foreach (Collider2D col in cols)
        {
            IHittable h = col.GetComponent<IHittable>();
            if (!IsAlive(h) || chainHitSet.Contains(h))
                continue;
            Vector2 p = h.Transform.position;
            Vector2 to = p - from;
            if (to.magnitude < MIN_SKIP_DISTANCE || Vector2.Angle(dir, to) > skipConeAngle)
                continue;
            float score = (p - ideal).sqrMagnitude;
            if (score < bestScore)
            {
                bestScore = score;
                best = h;
            }
        }
        return best;
    }

    void BeginHop(IHittable landTarget, Vector2 point, float hopSpeed, float arcRatio)
    {
        target = landTarget;
        landPoint = point;
        hopStart = transform.position;
        hopArcRatio = arcRatio;
        speed = hopSpeed;
        hasLanding = true;
        Vector2 to = point - hopStart;
        if (to.sqrMagnitude > 0.0001f)
            direction = to.normalized;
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

        if (!hasLanding)
        {
            // 대상 없음 (처음부터 못 찾음): 그대로 직진하며 닿는 적을 맞힘 → 맞으면 SkipBehavior가 튀기 시작
            transform.position += direction * moveSpeed * Time.deltaTime;
            CheckHit();
            return;
        }

        if (target != null)
        {
            if (IsAlive(target))
                landPoint = target.Transform.position;
            else
                target = null; // 쫓던 적이 죽음 → 마지막 자리 바닥에 착지
        }

        Vector2 pos = transform.position;
        Vector2 to = landPoint - pos;
        float step = speed * Time.deltaTime;
        if (to.sqrMagnitude <= step * step)
        {
            transform.position = landPoint;
            SetArcOffset(0f);
            Land();
            return;
        }
        direction = to.normalized;
        pos += (Vector2)direction * step;
        transform.position = pos;

        // 포물선: 지나온 거리 / (지나온 + 남은 거리)
        float done = (pos - hopStart).magnitude;
        float total = done + (landPoint - pos).magnitude;
        float f = total > 0.0001f ? done / total : 1f;
        SetArcOffset(4f * hopArcRatio * total * f * (1f - f));
    }

    void Land()
    {
        hasLanding = false;
        IHittable hit = target;
        target = null;

        if (hit == null || chainHitSet.Contains(hit))
            hit = FindGroundHit(); // 바닥 착지: 바로 아래 안 맞은 적이 있으면 그 적
        if (hit == null)
        {
            LandOnGround();
            return;
        }
        ApplyHit(hit, default); // SkipBehavior가 다음 튀기를 정함 (없으면 Release)
        if (gameObject.activeSelf && !hasLanding)
            Release(); // 다른 behavior가 탄을 남겼지만 갈 곳이 없음
    }

    IHittable FindGroundHit()
    {
        Collider2D[] cols = Physics2D.OverlapCircleAll(transform.position, groundHitRadius, hitLayerMask);
        foreach (Collider2D col in cols)
        {
            IHittable h = col.GetComponent<IHittable>();
            if (IsAlive(h) && !chainHitSet.Contains(h))
                return h;
        }
        return null;
    }

    // 아무도 없는 바닥에 착지: 물결 고리 + 1번 소모하고 계속 튐
    void LandOnGround()
    {
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.BounceHit, transform.position, groundRippleScale);
        SkipBehavior skip = FindSkip();
        if (skip == null || !TrySkip(skip))
            Release();
    }

    SkipBehavior FindSkip()
    {
        foreach (IBulletBehavior b in behaviors)
            if (b is SkipBehavior skip)
                return skip;
        return null;
    }

    void SetArcOffset(float height)
    {
        if (spinVisual == null || spinVisual == transform)
            return;
        spinVisual.localPosition = visualBaseLocalPos + Vector3.up * height;
    }

    static bool IsAlive(IHittable h)
    {
        if (h == null || (h is Object o && o == null)) // 파괴된 적 (Unity null)
            return false;
        Transform t = h.Transform;
        return t != null && t.gameObject.activeInHierarchy && h.CurHp > 0;
    }
}
