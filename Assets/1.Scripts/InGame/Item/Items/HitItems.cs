using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 적중·치명타 조건 (Enemy.TakeDamage → ItemSupply.BeforeHit / AfterHit)
//   isBasic = 용사 기본 공격 (스킬·아이템 피해 제외)

// 뇌진탕: (2026-12-18 사용자 ItemRecipe 창) 용사 치명타 확률 +Values[0]%, 용사 공격이 치명타면 Values[1]초 스턴 (이전: Values[0] = 스턴 초)
public class CritStunItem : Item
{
    public override void OnEquip() => NewBuff(StatType.CritChance, false).Set(Value(0, 0f));

    public override void AfterHit(ItemHitContext hit)
    {
        if (hit.bySlime && hit.crit && hit.enemy != null && hit.enemy.CurHp > 0f)
        {
            hit.enemy.ApplyStatusEffect(new StunEffect(Value(1, 0.5f)));
            Proc();
        }
    }
}

// 핏빛 연쇄: 기본 공격이 치명타면 다음 공격 치명타 확률 +Values[0]%p (최대 Values[1]중첩, 치명타가 아니면 처음부터)
public class CritChainItem : Item
{
    int stacks;

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.isBasic && stacks > 0)
            hit.data.critChance += Value(0, 8f) * stacks;
    }

    public override void AfterHit(ItemHitContext hit)
    {
        if (!hit.isBasic)
            return;
        stacks = hit.crit ? Mathf.Min(stacks + 1, Mathf.RoundToInt(Value(1, 3f))) : 0;
    }
}

// 집중 사격: 같은 적을 연속으로 때릴 때마다 기본 공격 피해 +Values[0]% (최대 +Values[1]%, 대상이 바뀌면 처음부터)
public class FocusFireItem : Item
{
    Enemy last;
    int stacks;

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!hit.isBasic)
            return;
        float step = Value(0, 6f);
        int max = step > 0f ? Mathf.FloorToInt(Value(1, 30f) / step) : 0;
        stacks = ReferenceEquals(hit.enemy, last) ? Mathf.Min(stacks + 1, max) : 0;
        last = hit.enemy;
        hit.damageMul *= 1f + step * stacks / 100f;
    }
}

// SIX: 기본 공격이 Values[0]번째로 맞을 때마다 피해 +Values[1]% (적중 수 기준)
public class EveryNthItem : Item
{
    int count;

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!hit.isBasic)
            return;
        int n = Mathf.Max(1, Mathf.RoundToInt(Value(0, 6f)));
        if (++count % n == 0)
            hit.damageMul *= 1f + Value(1, 50f) / 100f;
    }
}

// 약점 간파: 체력 Values[0]% 이하 적에게 용사 치명타 피해 +Values[1]%
public class LowHpCritPowerItem : Item
{
    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.bySlime && hit.maxHp > 0f && hit.hpBefore <= hit.maxHp * Value(0, 50f) / 100f)
            hit.data.critPower += Value(1, 50f) / 100f;
    }
}

// 첫 타: 체력이 가득 찬 적에게 용사 피해 +Values[0]%
public class FullHpDamageItem : Item
{
    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.bySlime && hit.hpBefore >= hit.maxHp)
            hit.damageMul *= 1f + Value(0, 40f) / 100f;
    }
}

// 인과응보: 상성 피해 +Values[0]%, 역상성 피해 -Values[1]% (대상 = CSV Target: 용사·정예)
public class CounterDamageItem : Item
{
    public override void BeforeHit(ItemHitContext hit)
    {
        if (!(hit.bySlime && IsTargetUnit(hit.data.Attacker)) && !(hit.byElite && IsTargetUnit(hit.data.Attacker)))
            return;
        if (hit.typeMultiplier > 1.001f)
            hit.damageMul *= 1f + Value(0, 40f) / 100f;
        else if (hit.typeMultiplier < 0.999f)
            hit.damageMul *= Mathf.Max(0f, 1f - Value(1, 10f) / 100f);
    }
}

// 처형: 용사 공격 뒤 체력 Values[0]% 이하로 남은 일반 적은 즉사 (엘리트·보스 제외)
public class ExecuteItem : Item
{
    public override void AfterHit(ItemHitContext hit)
    {
        Enemy e = hit.enemy;
        if (!hit.bySlime || e == null || e.CurHp <= 0f || e.enemyType != EnemyType.Normal)
            return;
        if (e.CurHp <= e.MaxHp * Value(0, 2f) / 100f)
            DealItemDamage(e, e.CurHp * 100f + 1f);
    }
}

// 반격: 슬라임이 피해를 입으면 다음 기본 공격 확정 치명타
public class HurtCritItem : Item
{
    bool ready;

    public override void OnSlimeDamaged(float amount) => ready = true;

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!ready || !hit.isBasic)
            return;
        hit.data.critChance = 100f;
        ready = false;
    }
}
