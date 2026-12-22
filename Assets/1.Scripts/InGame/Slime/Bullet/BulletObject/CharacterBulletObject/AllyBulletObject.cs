using UnityEngine;

using System.Collections.Generic;
using System.Linq;


public class AllyBulletObject : BulletObject
{
    public string key;

    protected List<IBulletBehavior> behaviors = new List<IBulletBehavior>();
    protected List<IBulletForce> forces = new List<IBulletForce>();
    [SerializeField] public AllyUnitDamageData allyUnitDamageData;
    public IAllyUnit allyUnit;
    public AllyUnitDamageData DamageData => allyUnitDamageData;

    // 발사 정보 (연발 등에서 같은 탄을 다시 쏠 때 사용)
    public BulletSpec spec;
    public Vector2 shootPos;
    public Vector2 shootDir;
    public float shootDamage;
    public bool isSplitShard; // 분열의 파편으로 쪼개진 탄 (다시 쪼개지지 않음)

    // 바운드 연쇄 (BounceBehavior): 맞은 적 목록·연쇄 횟수·쫓아가는 다음 적
    public readonly HashSet<IHittable> chainHitSet = new HashSet<IHittable>();
    public int chainCount;
    protected IHittable chainTarget;

    // (2026-11-26) 화면 끝 반사 (뾰족이 진화 PierceEvolution): 남은 횟수만큼 화면 끝에서 튕김, 관통 횟수 소모 옵션
    public int screenBounceLeft;
    public bool screenBounceConsumesPierce;

    public virtual void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        this.allyUnit = allyUnit;
        spec = bullet;
        isSplitShard = false; // 풀링 재사용
        chainHitSet.Clear();
        chainCount = 0;
        chainTarget = null;
        lockTarget = null;
        lockPoint = default;
        screenBounceLeft = 0;
        screenBounceConsumesPierce = false;
        AllyBulletSpec allyBulletSpec = bullet as AllyBulletSpec;
        transform.localScale = Vector3.one;

        if (allyUnitDamageData == null)
        {
            allyUnitDamageData = new AllyUnitDamageData();
        }
        allyUnitDamageData.Init(allyUnit); // 풀링 재사용 시 이전 타일 효과 초기화

        damage = allyBulletSpec.damage;
        allyUnitDamageData.damage = damage;
        allyUnitDamageData.attackType = allyUnit.AttackType;
        if (bullet.mustCrit)
            allyUnitDamageData.critChance = 100f; // 확정 치명타 (사냥꾼 저격탄 등)

        ClearBehaviors();
        ClearBulletForce();


        for (int i = 0; i < bullet.bulletBehaviors.Count; i++)
        {
            AddBehavior(bullet.bulletBehaviors[i]);
        }

        for (int i = 0; i < bullet.bulletForces.Count; i++)
        {
            AddBulletForce(bullet.bulletForces[i]);
        }
    }

    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage);
        shootPos = transform.position;
        shootDir = dir;
        shootDamage = damage;
        if (TryGetComponent(out BulletLightVisual lightVisual)) // (2026-12-11) 빛 탄: 방향 맞추고 풀 재사용 꼬리 지움
            lightVisual.OnShoot();
    }

    public override IHittable Hit(RaycastHit2D hit2D)
    {
        IHittable hit = hit2D.collider.GetComponent<IHittable>();
        if (hit == null)
            return null;

        if (preTarget == hit)
            return null;
        if (chainHitSet.Contains(hit)) // 연쇄 중 이미 맞은 적은 지나감
            return null;

        ApplyHit(hit, hit2D);
        return hit;
    }

    // 피해 + 적중 효과(behaviors). 끝나면 Release할지 판단 (BounceBulletObject는 레이캐스트 없이 도착한 대상에 직접 부름)
    protected void ApplyHit(IHittable hit, RaycastHit2D hit2D)
    {
        preTarget = hit;

        float finalDamage = damage * damageMultiplier;

        for (int i = 0; i < forces.Count; i++)
        {
            finalDamage += forces[i].GetMultiDamage(this, hit, hit2D, direction);
        }
        if (finalDamage < 1f)
            finalDamage = 1f;

        allyUnit.AccumulateDamage(finalDamage);
        allyUnitDamageData.damage = finalDamage;
        hit.TakeDamage(allyUnitDamageData);

        bool shouldRelease = true;
        foreach (var b in behaviors)
        {
            shouldRelease = b.OnHit(this, hit, hit2D, direction); //입사 벡터, 법선 벡터, 전달 필요 
            if (!shouldRelease)
                break;
        }

        if (shouldRelease)
        {
            Release();
        }
    }


    public virtual void SetChainTarget(IHittable target)
    {
        chainTarget = target;
        direction = ((Vector2)(target.Transform.position - transform.position)).normalized;
        transform.right = direction;
    }

    // ── (2026-12-12 사용자) 노린 적 직접 타격 (레이·플릭 = Minion.UseLockedHit): 충돌 판정 없이 그 적의 몸(HitPosition)으로 날아가 도착하면 그 적만 맞음
    //    가는 길의 다른 적은 지나감. 노린 적이 도중에 죽거나 사라지면 마지막 자리까지 가서 아무도 안 맞히고 사라짐
    //    맞힌 뒤 탄이 남으면(연쇄·관통 룬 등) 평소처럼 충돌 판정으로 이어감
    protected IHittable lockTarget;
    Vector2 lockPoint;
    public IHittable LockedTarget => lockTarget;
    public virtual void LockTarget(IHittable target)
    {
        lockTarget = IsLockAlive(target) ? target : null;
        if (lockTarget != null)
            lockPoint = Enemy.GetHitPosition(lockTarget);
    }

    static bool IsLockAlive(IHittable h)
    {
        if (h == null || (h is Object o && o == null))
            return false;
        return h.Transform != null && h.Transform.gameObject.activeInHierarchy && h.CurHp > 0;
    }

    public override void Update()
    {
        if (lockTarget == null && lockPoint == default)
        {
            base.Update();
            return;
        }
        lifetimeTimer -= Time.deltaTime;
        if (lifetimeTimer <= 0)
        {
            Release();
            return;
        }
        bool alive = IsLockAlive(lockTarget);
        if (alive)
            lockPoint = Enemy.GetHitPosition(lockTarget);
        Vector2 pos = transform.position;
        Vector2 to = lockPoint - pos;
        float step = moveSpeed * Time.deltaTime;
        if (to.sqrMagnitude > step * step)
        {
            direction = to.normalized;
            transform.right = direction;
            transform.position = pos + (Vector2)direction * step;
            return;
        }
        transform.position = lockPoint;
        IHittable target = lockTarget;
        lockTarget = null;
        lockPoint = default;
        if (!alive)
        {
            Release(); // 노린 적이 사라짐 → 아무도 안 맞힘
            return;
        }
        ApplyHit(target, default); // 남으면(연쇄·관통) 다음 프레임부터 평소 이동·충돌
    }

    // 연쇄 대상이 있으면 매 프레임 그 적 쪽으로 방향을 맞춤 (대상이 죽거나 사라지면 그대로 직진)
    public override void Move()
    {
        if (chainTarget != null)
        {
            if (chainTarget.CurHp <= 0 || !chainTarget.Transform.gameObject.activeInHierarchy)
            {
                chainTarget = null;
            }
            else
            {
                Vector2 toTarget = chainTarget.Transform.position - transform.position;
                if (toTarget != Vector2.zero)
                {
                    direction = toTarget.normalized;
                    transform.right = direction;
                }
            }
        }
        base.Move();
        if (screenBounceLeft > 0)
            TryScreenBounce();
    }

    // 화면 밖으로 나가려 하면 방향을 뒤집어 화면 안으로 (관통탄이면 관통 횟수 1 소모 → 다 쓰면 사라짐)
    void TryScreenBounce()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic)
            return;
        Vector3 c = cam.transform.position;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Vector3 p = transform.position;
        bool bounced = false;
        Vector2 normal = Vector2.zero; // 화면 안쪽
        if ((p.x < c.x - halfW && direction.x < 0f) || (p.x > c.x + halfW && direction.x > 0f))
        {
            normal.x = direction.x > 0f ? -1f : 1f;
            direction.x = -direction.x;
            bounced = true;
        }
        if ((p.y < c.y - halfH && direction.y < 0f) || (p.y > c.y + halfH && direction.y > 0f))
        {
            normal.y = direction.y > 0f ? -1f : 1f;
            direction.y = -direction.y;
            bounced = true;
        }
        if (!bounced)
            return;
        screenBounceLeft--;
        transform.right = direction;
        if (EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.LanceBounce)) // (2026-12-22 사용자) 랜스 전용, 화면 끝 자리에 안쪽을 보게
        {
            Vector2 edge = new Vector2(Mathf.Clamp(p.x, c.x - halfW, c.x + halfW), Mathf.Clamp(p.y, c.y - halfH, c.y + halfH));
            EffectManager.Instance.PlayDir(EffectType.LanceBounce, edge, normal.normalized);
        }
        else if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.CommonWave, transform.position, PierceEvolution.SCREEN_BOUNCE_FX_SCALE, PierceEvolution.FX_COLOR); // (2026-12-09 사용자) 깨두 화면 끝 반사 = 파동형 공용 하늘색
        preTarget = null; // 돌아오면서 같은 적도 다시 맞을 수 있게
        if (screenBounceConsumesPierce)
            foreach (var b in behaviors)
                if (b is PierceBehavior pierce && pierce.ConsumeOne())
                {
                    Release();
                    return;
                }
    }

    // 연쇄 중엔 이미 맞은 적에 가려 다음 적을 못 찾지 않도록, 맞은 적을 건너뛰고 첫 적중 대상
    public override RaycastHit2D GetRaycastHit2D()
    {
        if (chainHitSet.Count == 0)
            return base.GetRaycastHit2D();

        RaycastHit2D[] hits = Physics2D.CircleCastAll(transform.position, bulletRadius, direction, moveSpeed * Time.deltaTime, hitLayerMask);
        foreach (RaycastHit2D h in hits)
        {
            IHittable hittable = h.collider.GetComponent<IHittable>();
            if (hittable != null && !chainHitSet.Contains(hittable))
                return h;
        }
        return default;
    }

    public void AddBehavior(IBulletBehavior b)
    {
        behaviors.Add(b);
        behaviors = behaviors.OrderBy(e => e.ApplyOrder).ToList();
    }
    public void ClearBehaviors() => behaviors.Clear();
    public void AddBulletForce(IBulletForce b)
    {
        forces.Add(b);

    }
    public void RemoveBulletForce(IBulletForce b)
    {
        forces.Remove(b);
    }
    public void ClearBulletForce() => forces.Clear();



    public override void Bounce(RaycastHit2D hit2D)
    {
        Vector2 dir = Vector2.Reflect(direction, hit2D.normal);
        if (dir != Vector2.zero)
            direction = dir;

        transform.right = direction;
    }
    public override void Release()
    {
        base.Release();
        BulletSpawner.Instance.ReturnPlayerBulletObject(key, this);
    }
}

