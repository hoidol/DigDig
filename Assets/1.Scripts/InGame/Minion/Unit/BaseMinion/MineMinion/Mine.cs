using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;

// 지뢰 슬라임이 던지는 지뢰 (탄 아님: BulletSpec/타일 OnFired를 거치지 않음)
// MineMinion 위치에서 포물선으로 날아가 착지 → 적이 TRIGGER_RANGE 안에 들어오면 폭발
// 폭발 범위 / 최대 피해 적 수 / 유지 시간은 MineMinion이 던질 때 넘김. 트리거 범위는 고정
public class Mine : MonoBehaviour
{
    public const float TRIGGER_RANGE = 0.4f;
    const float THROW_DURATION = 0.4f; // 던지는 시간
    const float THROW_HEIGHT = 1f;     // 포물선 최고 높이

    // 지뢰는 던진 슬라임이 사라져도 남으므로 슬라임이 아니라 여기서 풀링
    static readonly Stack<Mine> pool = new Stack<Mine>();

    public IAllyUnit Owner { get; private set; }
    // (2026-12-05) 던진 미니언이 있던 칸: 합성·교체로 그 칸에 새 미니언이 생기면 그 미니언 지뢰로 셈 (설치 개수 상한 유지)
    public Tile OwnerTile { get; set; }
    // 필드에 날아가는 중이거나 깔려 있는 지뢰 전부
    public static readonly HashSet<Mine> Active = new HashSet<Mine>();
    public bool IsArmed { get; private set; }

    float explodeRadius;
    int maxHitCount;
    float lifeTimer;
    float slowTime;          // 폭발에 맞은 적 둔화 시간 (0 = 없음)
    float slowRate = 1f;     // 이동속도 배율 (0.5 = 50% 감소)
    LayerMask hitLayerMask;
    Vector2 landPos;
    public Vector2 LandPos => landPos;
    readonly AllyUnitDamageData damageData = new AllyUnitDamageData();

    void OnDestroy() => Active.Remove(this);

    public static Mine Spawn(Mine prefab)
    {
        while (pool.Count > 0)
        {
            Mine pooled = pool.Pop();
            if (pooled != null) // 씬 전환으로 파괴된 것은 건너뜀
            {
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }
        return Instantiate(prefab);
    }

    // 피해량·치명타 등은 던지는 순간의 슬라임 스탯으로 고정
    public void Throw(IAllyUnit owner, Vector2 from, Vector2 to, float damage, float explodeRadius, int maxHitCount, float lifetime, LayerMask hitLayerMask)
    {
        Owner = owner;
        Active.Add(this);
        this.explodeRadius = explodeRadius;
        this.maxHitCount = maxHitCount;
        this.lifeTimer = lifetime;
        this.hitLayerMask = hitLayerMask;
        landPos = to;

        damageData.Init(owner);
        damageData.damage = damage;
        damageData.attackType = owner.AttackType;

        slowTime = 0f; // 재사용 지뢰에 이전 값이 남지 않게 (SetSlow로 다시 넣음)
        IsArmed = false;
        transform.position = from;
        transform.DOKill();
        transform.DOJump(to, THROW_HEIGHT, 1, THROW_DURATION)
            .SetEase(Ease.Linear)
            .OnComplete(() =>
            {
                IsArmed = true;
                SoundManager.Play(SFXType.MineInstall); // 착지(설치)
            });
    }

    // 폭발에 맞은 적에게 time초 동안 이동속도 × rate (FixedSlowEffect, 중첩 없음)
    public void SetSlow(float time, float rate)
    {
        slowTime = time;
        slowRate = rate;
    }

    void Update()
    {
        if (!IsArmed)
            return;

        // (2026-12-05 사용자) 유지 시간 0 이하 = 적이 밟을 때까지 남음 (적이 없다고 저절로 터지지 않음 → 상한까지만 깔고 기다림)
        if (lifeTimer > 0f)
        {
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f)
            {
                Explode();
                return;
            }
        }

        if (Physics2D.OverlapCircle(landPos, TRIGGER_RANGE, hitLayerMask) != null)
            Explode();
    }

    void Explode()
    {
        IsArmed = false;
        EffectManager.Instance.Play(EffectType.SmallExplosion, landPos);
        SoundManager.Play(SFXType.MineExplosion);

        IHittable[] targets = Physics2D.OverlapCircleAll(landPos, explodeRadius, hitLayerMask)
            .Select(c => c.GetComponent<IHittable>())
            .Where(h => h != null)
            .OrderBy(h => Vector2.Distance(landPos, h.Transform.position))
            .Take(maxHitCount)
            .ToArray();

        float damage = damageData.damage;
        foreach (IHittable hit in targets)
        {
            damageData.damage = damage; // ApplyDamage 쪽에서 바뀌지 않도록 매번 원래 값
            Owner.AccumulateDamage(damage);
            hit.TakeDamage(damageData);
            if (slowTime > 0f && hit is Enemy enemy && enemy.CurHp > 0)
                enemy.ApplyStatusEffect(new FixedSlowEffect(slowTime, slowRate));
        }

        Release();
    }

    void Release()
    {
        transform.DOKill();
        IsArmed = false;
        Owner = null;
        OwnerTile = null;
        Active.Remove(this);
        gameObject.SetActive(false);
        pool.Push(this);
    }
}
