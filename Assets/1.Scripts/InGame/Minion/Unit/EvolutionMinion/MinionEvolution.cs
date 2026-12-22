using System.Collections.Generic;
using UnityEngine;

// (2026-11-24) 5성 진화 갈래의 특수 동작. 진화할 때 미니언 자식 오브젝트에 붙음 → OnEquip, 미니언이 사라지거나 새 미니언이 되면 OnUnequip 후 삭제
// 진화해도 미니언 클래스·key는 그대로 (피해 집계·미션·합성 등 key 기준 시스템 유지). 종마다 이 클래스를 상속해서 동작을 만든다
// (2026-11-26) 수치는 MinionEvolutionSetting(Resources 에셋)의 종별 Config → 동작 클래스는 Config<T>로 읽기만
//   훅: OnBulletFired(탄을 쏠 때마다) · 발동 스킬(HasActiveSkill: 쿨타임이 차면 자동 발동, ActiveSkillEvolution)
public abstract class MinionEvolution : MonoBehaviour
{
    protected Minion minion;
    public EvolutionConfig config;

    protected T Config<T>() where T : EvolutionConfig => config as T;

    public virtual void OnEquip(Minion owner)
    {
        minion = owner;
    }

    public virtual void OnUnequip()
    {
    }

    // 미니언이 탄 1발을 쏠 때마다 (Minion.FireBullet, 타일 룬 효과가 붙은 뒤)
    public virtual void OnBulletFired(AllyBulletObject bullet) { }

    // ---- 발동 스킬 (2026-11-30 쿨타임이 차면 자동 발동). 없으면 HasActiveSkill false
    public virtual bool HasActiveSkill => false;
    public virtual float ActiveSkillProgress => 0f;   // 쿨타임 0~1 (1 = 준비됨)
    public virtual float ActiveSkillCooldown => 0f;   // (2026-12-15) 쿨타임(초), Minion.ChargeSkillRatio용
    public virtual bool IsActiveSkillRunning => false; // 발동 중 (버튼 잠김)
    public bool IsActiveSkillReady => HasActiveSkill && !IsActiveSkillRunning && ActiveSkillProgress >= 1f;
    public virtual bool UseActiveSkill() => false;    // 쓰면 true (대상이 없으면 false = 그대로 대기)

    // ---- 공용 도우미
    // 드래그 중이 아니고 게임 진행 중 (스킬 타이머·자동 발동 조건)
    protected bool CanAct => minion != null && !minion.IsBeingDragged
        && (GameManager.Instance == null || GameManager.Instance.isPlaying);

    // 미니언 공격 기준 피해 1번 (치명타·피해 집계 포함)
    public static void DealDamage(Minion owner, IHittable target, float damage, AttackType? attackType = null)
    {
        if (owner == null || target == null || target.CurHp <= 0)
            return;
        AllyUnitDamageData data = new AllyUnitDamageData();
        data.Init(owner);
        data.damage = damage;
        data.attackType = attackType ?? owner.AttackType;
        owner.AccumulateDamage(data.damage);
        target.TakeDamage(data);
    }

    // center 반경 radius 안 적 (가까운 순, 최대 maxCount)
    public static List<IHittable> FindEnemies(Minion owner, Vector2 center, float radius, int maxCount = 30)
    {
        var result = new List<IHittable>();
        var targets = InGameUtil.FindTargets(center, radius, owner.targetLayerMask, FindTargetType.Closest, maxCount);
        if (targets == null)
            return result;
        foreach (Transform t in targets)
            if (t != null && t.TryGetComponent(out IHittable h) && h.CurHp > 0)
                result.Add(h);
        return result;
    }

    public static void ApplyStatus(IHittable target, StatusEffect effect)
    {
        if (target is Component c && c != null && c.TryGetComponent(out StatusEffectHandler handler))
            handler.Apply(effect);
    }

    // chance(0~1) 확률로 스턴
    public static void TryStun(IHittable target, float chance, float duration)
    {
        if (chance > 0f && duration > 0f && Random.value < chance)
            ApplyStatus(target, new StunEffect(duration));
    }
}

// (2026-12-03) 탄이 적을 맞히면 그 자리 반경 radius 안 다른 적에게 공격력 × damageMul 스플래시 (직접 맞은 적 제외). 기니·깨모 진화
public class EvolutionSplashOnHit : IBulletBehavior
{
    const float WAVE_FX_SCALE = 0.6f;
    readonly Minion owner;
    readonly float damageMul, radius;
    readonly Color color;
    readonly EffectType? fxType; // (2026-12-22 사용자) 전용 이펙트 (있으면 공용 파동 대신, 크기 = radius)
    public EvolutionSplashOnHit(Minion owner, float damageMul, float radius, Color color, EffectType? fxType = null)
    {
        this.owner = owner; this.damageMul = damageMul; this.radius = radius; this.color = color; this.fxType = fxType;
    }
    public int ApplyOrder => 0;
    public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
    {
        if (owner == null || hit == null || damageMul <= 0f || radius <= 0f)
            return true;
        Vector2 center = hit.Transform.position;
        // (2026-12-09 사용자) 티기니 스플래시 = 공용 파동형(CommonWave) 크기 0.6
        if (fxType.HasValue && EffectManager.Instance != null && EffectManager.Instance.HasEffect(fxType.Value))
            EffectManager.Instance.Play(fxType.Value, hit is Enemy he ? (Vector2)he.HitPosition : center, radius);
        else if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.CommonWave, center, WAVE_FX_SCALE, color);
        float damage = owner.AttackPower * damageMul;
        // (2026-12-12 사용자) 한 번 던진 돌은 같은 적을 두 번 때리지 않음: 이미 맞은 적(chainHitSet)은 스플래시도 빼고, 스플래시로 맞은 적도 맞은 적으로 기록 (튀어서 다시 안 감)
        var hitSet = bullet is AllyBulletObject ally ? ally.chainHitSet : null;
        foreach (IHittable e in MinionEvolution.FindEnemies(owner, center, radius))
        {
            if (e == hit || (hitSet != null && hitSet.Contains(e)))
                continue;
            MinionEvolution.DealDamage(owner, e, damage);
            hitSet?.Add(e);
        }
        return true;
    }
}
