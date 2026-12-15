using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 용사 공격 형태 전용 (진열 조건 = CSV HeroTags Melee/Shooter/Orbit)

// 관통 화살촉: 탄이 적 Values[0]기를 더 관통 (Projectile = 탄에 관통, Hitscan = 맞은 적 근처 다른 적 Values[0]기에게도 공격력만큼 피해)
public class PierceItem : Item
{
    public override void OnBulletFired(SlimeBulletObject bullet)
    {
        if (bullet != null)
            bullet.AddBehavior(new PierceBehavior(1 + Mathf.RoundToInt(Value(0, 1f)), 1f));
    }

    public override void AfterHit(ItemHitContext hit)
    {
        HeroSlimeAbility hero = Hero;
        if (!hit.isBasic || hero == null || hero.AttackForm != HeroAttackForm.Hitscan || hit.enemy == null)
            return;
        Vector2 pos = hit.enemy.transform.position;
        int count = Mathf.RoundToInt(Value(0, 1f));
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Value(1, 1.5f)))
        {
            if (count <= 0)
                break;
            if (e == hit.enemy)
                continue;
            DealItemDamage(e, AttackPower);
            count--;
        }
    }
}

// 회전 베기: Values[0]번째 공격마다 용사 주변(공격 범위) 360도 공격, 공격력 Values[1]%
public class SpinSlashItem : Item
{
    int count;

    public override void OnSlimeAttack(Weapon weapon)
    {
        if (slime == null || slime.statMgr == null)
            return;
        int n = Mathf.Max(1, Mathf.RoundToInt(Value(0, 5f)));
        if (++count % n != 0)
            return;
        Vector2 pos = slime.transform.position;
        float radius = slime.statMgr.AttackRange;
        HeroSkillVisual.PlaySwing(pos, Vector2.right, radius, 360f, Color.white);
        float damage = AttackPower * Value(1, 100f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, radius))
            DealItemDamage(e, damage);
    }
}

// 넓은 칼날: 근거리 기본 공격 최대 대상 +Values[0], 기본 공격 피해 -Values[1]%
public class WideBladeItem : Item
{
    public override int SwingBonusHits => Mathf.RoundToInt(Value(0, 1f));

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.isBasic)
            hit.damageMul *= Mathf.Max(0f, 1f - Value(1, 10f) / 100f);
    }
}

// 추가 궤도: 회전체(방패) +Values[0]개, (2026-12-15) 공격 속도 +Values[1]% (비우면 없음)
public class ExtraOrbitItem : Item
{
    public override int OrbitBonusCount => Mathf.RoundToInt(Value(0, 1f));
    public override void OnEquip() => NewBuff(StatType.AttackSpeed, true).Set(Value(1, 0f));
}

// 원심력: 회전 속도 +Values[0]%, 회전체(기본 공격) 피해 +Values[1]%
public class OrbitSpeedItem : Item
{
    public override float OrbitSpeedMul => 1f + Value(0, 30f) / 100f;

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit.isBasic)
            hit.damageMul *= 1f + Value(1, 15f) / 100f;
    }
}
