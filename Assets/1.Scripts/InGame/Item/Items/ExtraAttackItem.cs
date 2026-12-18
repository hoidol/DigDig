using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

// (2026-12-14 사용자) 용사 기본 공격마다 Values[0]% 확률로 한 번 더 공격 (두번 베기 = 검 용사 / 연속 샷 = 원거리 용사)
//   추가 공격 = Weapon.QueueExtraAttack (잠깐 뒤 같은 기본 공격 한 번, 추가 공격은 다시 추가 공격을 부르지 않음, 공격 타이머는 그대로)
// (2026-12-18 사용자) 용사 태그 상관없이 모두 씀 (CSV HeroTags 비움):
//   공격 형태가 맞는 용사(IsNativeForm) = 위처럼 같은 기본 공격 한 번 더, 아니면 AltAttack (DELAY초 뒤, 공격 타이밍마다 확률 판정)
//   연사 장치(ExtraShotItem) = 원거리가 아니면 슬라임 기본 탄 한 발 · 연속 베기(ExtraSlashItem) = 근거리가 아니면 흰 베기
public class ExtraAttackItem : Item
{
    public const float DELAY = 0.15f;

    protected virtual bool IsNativeForm(HeroSlimeAbility hero) => true;
    protected virtual void AltAttack(Weapon weapon) { }

    bool altQueued;

    // (2026-12-18 사용자 ItemRecipe 창) 연사 장치·연속 베기 = 용사 치명타 확률 +Values[0]%, 추가 공격 확률 = Values[1]% (이전: Values[0] = 확률만)
    //   CSV Class "ExtraAttack"(예전 공용)은 Values[0] = 확률 그대로
    protected virtual int ChanceIndex => 0;
    protected virtual int CritIndex => -1;

    public override void OnEquip()
    {
        if (CritIndex >= 0)
            NewBuff(StatType.CritChance, false).Set(Value(CritIndex, 0f));
    }

    public override void OnSlimeAttack(Weapon weapon)
    {
        if (weapon == null || Random.Range(0f, 100f) >= Value(ChanceIndex))
            return;
        if (IsNativeForm(Hero))
            weapon.QueueExtraAttack(DELAY);
        else
        {
            if (altQueued)
                return;
            AltAttackAsync(weapon).Forget();
        }
        Proc();
    }

    async UniTaskVoid AltAttackAsync(Weapon weapon)
    {
        altQueued = true;
        try
        {
            await UniTask.Delay(TimeSpan.FromSeconds(DELAY), cancellationToken: weapon.GetCancellationTokenOnDestroy());
        }
        catch (OperationCanceledException) { return; }
        finally { altQueued = false; }
        if (weapon == null || slime == null || GameManager.Instance == null || !GameManager.Instance.isPlaying
            || slime.IsBeingDragged || HeroSlimeAbility.IsSlimeAway)
            return;
        AltAttack(weapon);
    }
}

// 연사 장치: 원거리(Projectile·Hitscan) 용사 = 기본 공격 한 번 더, 그 밖 = 공격 타겟에게 슬라임 기본 탄 한 발 (근거리·회전체 용사는 탄 프리팹이 없어 슬라임 기본 탄)
public class ExtraShotItem : ExtraAttackItem
{
    protected override int CritIndex => 0;
    protected override int ChanceIndex => 1;
    protected override bool IsNativeForm(HeroSlimeAbility hero) => hero == null || HeroAttackForms.IsRanged(hero.AttackForm);

    protected override void AltAttack(Weapon weapon)
    {
        Vector2 dir = weapon.GetAttackDirection();
        if (dir == Vector2.zero)
            return;
        weapon.Shoot(null, dir);
    }
}

// 연속 베기: 근거리(Melee) 용사 = 기본 공격 한 번 더, 그 밖 = 공격 타겟 쪽으로 흰 베기 (기사 휘두르기보다 좁음)
//   타겟이 베기 반경 밖(원거리 용사)이면 베기가 타겟 앞에서 일어남 → 공격 타겟은 항상 맞음
public class ExtraSlashItem : ExtraAttackItem
{
    public const float SLASH_RADIUS = 1.5f; // 기사 = 공격 범위 1.6 + 0.3 = 1.9
    public const float SLASH_ANGLE = 110f;  // 기사 = 170도
    public const int SLASH_MAX_HITS = 3;    // 기사 = 3기 (넓은 칼날 보너스 없음)
    const float SLASH_HIT_PADDING = 0.15f;  // 기사와 같음 (적 몸통 기준)

    protected override int CritIndex => 0;
    protected override int ChanceIndex => 1;
    protected override bool IsNativeForm(HeroSlimeAbility hero) => hero != null && hero.AttackForm == HeroAttackForm.Melee;

    protected override void AltAttack(Weapon weapon)
    {
        Transform targetTr = weapon.FindTarget();
        Enemy target = targetTr != null ? targetTr.GetComponentInParent<Enemy>() : null;
        if (target == null || target.CurHp <= 0f || target.IsDying)
            return;
        Vector2 from = slime.transform.position;
        Vector2 to = target.transform.position;
        Vector2 dir = (to - from).sqrMagnitude > 0.0001f ? (to - from).normalized : Vector2.right;
        Vector2 center = (target.ClosestBodyPoint(from) - from).magnitude <= SLASH_RADIUS ? from : to - dir * (SLASH_RADIUS * 0.6f);

        float radius = SLASH_RADIUS + SLASH_HIT_PADDING;
        float cos = Mathf.Cos(SLASH_ANGLE * 0.5f * Mathf.Deg2Rad);
        var hits = new List<Enemy>();
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
        {
            if (e == target)
                continue;
            Vector2 near = e.ClosestBodyPoint(center) - center;
            if (near.sqrMagnitude > radius * radius)
                continue;
            Vector2 d = (Vector2)e.transform.position - center;
            if (near.sqrMagnitude > 0.0001f && d.sqrMagnitude > 0.0001f && Vector2.Dot(d.normalized, dir) < cos && Vector2.Dot(near.normalized, dir) < cos)
                continue;
            hits.Add(e);
        }
        hits.Sort((a, b) => (a.ClosestBodyPoint(center) - center).sqrMagnitude.CompareTo((b.ClosestBodyPoint(center) - center).sqrMagnitude));
        hits.Insert(0, target);
        if (hits.Count > SLASH_MAX_HITS)
            hits.RemoveRange(SLASH_MAX_HITS, hits.Count - SLASH_MAX_HITS);

        foreach (Enemy e in hits)
        {
            DealBasicDamage(e, AttackPower, dir);
            EffectManager.Instance?.Play(EffectType.Hit, e.transform.position);
        }
        HeroSkillVisual.PlaySwing(center, dir, SLASH_RADIUS, SLASH_ANGLE, Color.white);
        SoundManager.Play(SFXType.SwordSlash);
    }
}
