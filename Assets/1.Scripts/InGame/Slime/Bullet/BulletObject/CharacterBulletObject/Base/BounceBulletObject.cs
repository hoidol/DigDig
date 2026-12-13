using UnityEngine;

// (2026-12-12 사용자) 플릭(Bounce) 탄 처리:
//   1. 미니언 타겟 설정대로 고른 적에게 날아가 그 적을 때림 (노린 적 직접 타격, LockTarget) → 튀는 횟수 1 소모
//   2. 맞은 적 자리 기준 skipRange(1.5) 안에서, 이미 맞은 적을 뺀 가장 가까운 적을 찾음 (방향 상관없음). 없으면 미니언에게 돌아옴
//   3. 그 적에게 포물선으로 튀어 때림 → 1 소모. 남은 횟수가 있으면 2를 반복, 다 쓰면 돌아옴
//   → 총 타격 수 = 튀는 횟수(BounceMinionData.bounceCounts, 첫 타격 포함)
// - 공중에 뜬 동안엔 아무도 안 맞음 (도착한 그 적만 맞음, 충돌 판정 없음)
// - 쫓던 적이 죽으면 근처(retargetRange)의 살아 있는 안 맞은 적으로 바꿈, 없으면 공중에서 바로 돌아옴
// - 처음부터 대상 없이 직진하던 탄은 straightMaxDistance만큼 가면 돌아옴
// - 돌아와도 바로 다시 던지지 않음 = 공격 속도대로
// (이전 2026-12-10~12: 물수제비 = 날아가던 방향 앞쪽 부채꼴 안, 튈 때마다 짧아지는 거리, 첫 타격은 횟수에 안 셈)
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
    [Tooltip("(2026-12-12 사용자) 맞은 적 기준 이 거리 안의 가장 가까운 안 맞은 적에게 튐 (방향 상관없음)")]
    [SerializeField] float skipRange = 1.5f;
    [Tooltip("튀는 포물선 높이 (튀는 거리 비율)")]
    [SerializeField] float skipArcRatio = 0.3f;
    [Tooltip("바닥에 착지할 때 이 반경 안의 안 맞은 적은 맞음")]
    [SerializeField] float groundHitRadius = 0.35f; // (2026-12-12) 안 씀 (바닥 착지 충돌 판정 삭제)
    [Tooltip("바닥 착지 물결 고리 크기 (BounceHit)")]
    [SerializeField] float groundRippleScale = 0.9f;
    [Tooltip("쫓던 적이 죽었을 때 이 거리 안의 다른 적으로 대상 바꿈")]
    [SerializeField] float retargetRange = 1.8f;
    [Tooltip("(2026-12-12 사용자) 대상 없이 직진할 때 이 거리를 가도 아무도 안 맞으면 미니언에게 돌아옴")]
    [SerializeField] float straightMaxDistance = 6f;

    [Header("회수 (미니언에게 돌아옴)")]
    [Tooltip("돌아오는 이동 속도")]
    [SerializeField] float returnSpeed = 10f;
    [Tooltip("돌아오는 포물선 높이 (거리 비율)")]
    [SerializeField] float returnArcRatio = 0.15f;

    [Header("그림")]
    [Tooltip("회전·포물선으로 띄울 그림 (비우면 첫 SpriteRenderer)")]
    [SerializeField] Transform spinVisual;
    [Tooltip("초당 회전 각도 (음수 = 시계 방향)")]
    [SerializeField] float spinDegreesPerSecond = -720f;

    const float FIRST_TARGET_DISTANCE = 30f; // 처음 대상을 찾는 거리 (발사 방향)
    const float FIRST_TARGET_RADIUS = 0.3f;

    IHittable target;          // 착지할 적 (null = 바닥)
    bool hasLanding;           // 착지점을 향해 이동 중 (false = 대상 없이 직진)
    Vector2 landPoint;
    Vector2 hopStart;
    float hopStartHeight;      // 튀기 시작할 때 그림 높이 (공중에서 대상이 바뀌어도 그림이 안 튐)
    float hopArcRatio;
    float speed;

    bool returning;            // 미니언에게 돌아오는 중 (아무도 안 맞음)
    float straightTravel;      // 대상 없이 직진한 거리
    float arcHeight;

    bool visualCached;
    Vector3 visualBaseLocalPos;
    Vector3 visualBaseLocalScale;

    // (2026-12-12 사용자) 이동 속도 배율 (페블 = 진화하면 3배: 던지기·튀기·돌아오기 모두, BounceMinion.GetBullet). 풀 재사용이라 매번 정함
    float speedMul = 1f;
    float HomingSpeed => homingSpeed * speedMul;
    float SkipSpeed => skipSpeed * speedMul;
    float ReturnSpeed => returnSpeed * speedMul;
    public void SetSpeedMul(float mul)
    {
        speedMul = Mathf.Max(0.01f, mul);
        moveSpeed = HomingSpeed;
    }

    // (2026-12-12 사용자) 그림 크기 배율 (페블 = 진화하면 1.2, BounceMinion.GetBullet). 풀 재사용이라 매번 정함
    public void SetVisualScale(float mul)
    {
        if (spinVisual != null)
            spinVisual.localScale = visualBaseLocalScale * mul;
    }

    public override void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        base.SetBullet(bullet, allyUnit);
        target = null;
        hasLanding = false;
        returning = false;
        straightTravel = 0f;
        speedMul = 1f;
        moveSpeed = homingSpeed; // 대상이 없을 때 직진·충돌 판정도 같은 속도
        if (spinVisual == null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>(true);
            spinVisual = sr != null ? sr.transform : transform;
        }
        if (!visualCached)
        {
            visualBaseLocalPos = spinVisual.localPosition;
            visualBaseLocalScale = spinVisual.localScale;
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
            BeginHop(first, first.Transform.position, HomingSpeed, throwArcRatio);
    }

    // (2026-12-12 사용자) 노린 적 직접 타격: 첫 던지기 = 미니언이 노린 그 적 (발사 방향 첫 적 X). 맞을 때는 언제나 착지한 그 적만 (충돌 판정 없음)
    public override void LockTarget(IHittable t)
    {
        if (!IsAlive(t))
            return;
        lockTarget = null; // 이동은 물수제비 방식(BeginHop)으로 직접 함
        BeginHop(t, t.Transform.position, HomingSpeed, throwArcRatio);
    }

    // 발사 방향 첫 적 (LockTarget이 없을 때만 = 노린 적 없이 쏜 경우)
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
            BeginHop(next, next.Transform.position, SkipSpeed, skipArcRatio);
    }

    // SkipBehavior가 부름 (true = 탄을 남김). hit = 방금 맞은 적 (chainHitSet에 이미 들어감)
    //   맞은 수(chainCount + 1)가 튀는 횟수에 닿으면 돌아옴 / 맞은 적 기준 skipRange 안 가장 가까운 안 맞은 적에게 튐 / 없으면 돌아옴
    public bool TrySkip(SkipBehavior skip, IHittable hit)
    {
        if (chainCount + 1 >= skip.Count)
        {
            BeginReturn(false);
            return true;
        }
        Vector2 from = hit != null && hit.Transform != null ? (Vector2)hit.Transform.position : (Vector2)transform.position;
        IHittable next = FindNearest(from, skipRange);
        if (next == null)
        {
            BeginReturn(false);
            return true;
        }
        chainCount++;
        BeginHop(next, next.Transform.position, SkipSpeed, skipArcRatio);
        return true;
    }

    void BeginHop(IHittable landTarget, Vector2 point, float hopSpeed, float arcRatio)
    {
        target = landTarget;
        landPoint = point;
        hopStart = transform.position;
        hopStartHeight = arcHeight;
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

        if (returning)
        {
            UpdateReturn();
            return;
        }

        if (!hasLanding)
        {
            // 대상 없음 (처음부터 못 찾음): 그대로 직진 (2026-12-12 사용자: 충돌로 맞히지 않음) → straightMaxDistance 가면 돌아옴
            transform.position += direction * moveSpeed * Time.deltaTime;
            straightTravel += moveSpeed * Time.deltaTime;
            if (gameObject.activeSelf && !hasLanding && !returning && straightTravel >= straightMaxDistance)
                BeginReturn(false); // 아무도 못 맞힘 → 돌아옴 (2026-12-12)
            return;
        }

        if (target != null)
        {
            if (IsAlive(target))
                landPoint = target.Transform.position;
            else
            {
                // 쫓던 적이 죽음 → 근처 다른 적으로 바꿈, 없으면 공중에서 바로 돌아옴 (2026-12-12 사용자: 빈 자리에서 멈춘 듯 보이지 않게)
                IHittable next = FindNearest(landPoint, retargetRange);
                if (next != null)
                    BeginHop(next, next.Transform.position, speed, hopArcRatio);
                else
                {
                    BeginReturn(false);
                    return;
                }
            }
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
        SetArcOffset(hopStartHeight * (1f - f) + 4f * hopArcRatio * total * f * (1f - f));
    }

    // 미니언 쪽으로 돌아감 (미니언이 움직여도 따라감)
    void BeginReturn(bool rethrow)
    {
        Transform home = allyUnit != null ? allyUnit.Transform : null;
        if (home == null || !home.gameObject.activeInHierarchy)
        {
            Release();
            return;
        }
        returning = true;
        hasLanding = false;
        target = null;
        hopStart = transform.position;
        hopStartHeight = arcHeight;
        float dist = ((Vector2)home.position - hopStart).magnitude;
        lifetimeTimer = Mathf.Max(lifetimeTimer, dist / Mathf.Max(0.1f, ReturnSpeed) + 1f);
    }

    void UpdateReturn()
    {
        Transform home = allyUnit != null ? allyUnit.Transform : null;
        if (home == null || !home.gameObject.activeInHierarchy)
        {
            Release();
            return;
        }
        Vector2 pos = transform.position;
        Vector2 to = (Vector2)home.position - pos;
        float step = ReturnSpeed * Time.deltaTime;
        if (to.sqrMagnitude <= step * step)
        {
            SetArcOffset(0f);
            Release();
            return;
        }
        direction = to.normalized;
        pos += (Vector2)direction * step;
        transform.position = pos;
        float done = (pos - hopStart).magnitude;
        float total = done + ((Vector2)home.position - pos).magnitude;
        float f = total > 0.0001f ? done / total : 1f;
        SetArcOffset(hopStartHeight * (1f - f) + 4f * returnArcRatio * total * f * (1f - f));
    }

    // 살아 있는 안 맞은 적 중 가장 가까운 적
    IHittable FindNearest(Vector2 from, float range)
    {
        Collider2D[] cols = Physics2D.OverlapCircleAll(from, range, hitLayerMask);
        IHittable best = null;
        float bestDist = float.MaxValue;
        foreach (Collider2D col in cols)
        {
            IHittable h = col.GetComponent<IHittable>();
            if (!IsAlive(h) || chainHitSet.Contains(h))
                continue;
            float d = ((Vector2)h.Transform.position - from).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = h;
            }
        }
        return best;
    }

    void Land()
    {
        hasLanding = false;
        IHittable hit = target;
        target = null;

        if (hit != null && chainHitSet.Contains(hit))
            hit = null; // (2026-12-12 사용자) 바닥 아래 적을 충돌로 줍지 않음 (이전 FindGroundHit)
        if (hit == null)
        {
            LandOnGround();
            return;
        }
        ApplyHit(hit, default); // SkipBehavior가 다음 튀기를 정함 (없으면 Release)
        if (gameObject.activeSelf && !hasLanding && !returning)
            Release(); // 다른 behavior가 탄을 남겼지만 갈 곳이 없음
    }

    // 아무도 없는 바닥에 착지 (쫓던 적이 죽고 근처에 다른 적도 없음): 물결 고리 + 미니언에게 돌아가 바로 다시 던짐
    void LandOnGround()
    {
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.BounceHit, transform.position, groundRippleScale);
        BeginReturn(true);
    }

    void SetArcOffset(float height)
    {
        arcHeight = height;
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
