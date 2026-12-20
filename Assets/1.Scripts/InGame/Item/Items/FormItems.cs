using System.Collections.Generic;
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
// (2026-12-18 사용자) 용사 태그 상관없이 모두 씀: 회전체(Orbit) 용사가 아니면 오빗 미니언과 같은 회전체 Values[0]개가
//   슬라임 주변(반경 ALT_RADIUS 고정)을 돎. 그림 = 오빗 미니언 프리팹의 OrbitOrb (MinionData "Orbit".prefab → orbitMachine.orbitOrbPrefab)
//   회전 속도 = 오빗 orbitRotationSpeed × 슬라임 공속 / ATTACK_SPEED_PER_SECOND × 원심력 · 회전체당 공격 간격 = OrbitMinion.ORB_HIT_INTERVAL
//   닿은 적 = 슬라임 공격력 100% 기본 공격 (치명타·칸 룬 적용, 가디언 회전 방패와 같은 방식)
public class ExtraOrbitItem : Item
{
    public const float ALT_RADIUS = 1.9f;
    const float ALT_HIT_RADIUS = 0.45f; // 가디언 shieldHitRadius와 같음 (적 중심 기준)
    const string ORBIT_MINION_KEY = "Orbit";

    readonly List<Transform> orbs = new List<Transform>();
    readonly List<float> nextHitTime = new List<float>();
    float angle;
    bool warned;

    // (2026-12-18 사용자 ItemRecipe 창) 회전체 +Values[0], 용사 기본 공격이 맞은 적 이동속도 -Values[1]% (SLOW_DURATION초), 체력 +Values[2]
    //   (이전: Values[1] = 공격 속도 +%)
    public const float SLOW_DURATION = 1f;
    public override int OrbitBonusCount => Mathf.RoundToInt(Value(0, 1f));
    public override void OnEquip() => NewBuff(StatType.MaxHp, false).Set(Value(2, 0f));
    public override void OnUnequip() => DestroyOrbs();

    // 이미 더 센 고정 둔화(진흙 등)가 걸려 있으면 안 걺 (FixedSlowEffect는 센 배율·긴 시간을 합쳐서, 약한 둔화가 센 둔화를 늘리지 않게)
    public override void AfterHit(ItemHitContext hit)
    {
        if (!hit.isBasic || hit.enemy == null || hit.enemy.CurHp <= 0f || hit.enemy.statusEffectHandler == null)
            return;
        float rate = Mathf.Clamp01(1f - Value(1, 10f) / 100f);
        if (rate >= 1f || hit.enemy.statusEffectHandler.FixedSlowRate < rate)
            return;
        hit.enemy.statusEffectHandler.Apply(new FixedSlowEffect(SLOW_DURATION, rate));
    }

    bool UsesOwnOrbs
    {
        get
        {
            HeroSlimeAbility hero = Hero;
            return hero == null || hero.AttackForm != HeroAttackForm.Orbit;
        }
    }

    public override void Tick(float dt)
    {
        if (slime == null)
            return;
        bool show = UsesOwnOrbs && GameManager.Instance != null && GameManager.Instance.isPlaying
            && !slime.IsBeingDragged && !HeroSlimeAbility.IsSlimeAway;
        int count = show ? Mathf.Max(0, OrbitBonusCount) : 0;
        while (orbs.Count < count)
        {
            Transform orb = CreateOrb();
            if (orb == null)
                break;
            orbs.Add(orb);
            nextHitTime.Add(0f);
        }
        count = Mathf.Min(count, orbs.Count);
        for (int i = 0; i < orbs.Count; i++)
            if (orbs[i] != null)
                orbs[i].gameObject.SetActive(i < count);
        if (count == 0)
            return;

        float speed = slime.statMgr != null ? slime.statMgr.AttackSpeed : GameSetting.ATTACK_SPEED_PER_SECOND;
        float sign = OrbitMinion.DEFAULT_ROTATION == RotationDirection.Clockwise ? -1f : 1f;
        angle = Mathf.Repeat(angle + sign * OrbitRotationSpeed * slime.itemSupply.OrbitSpeedMul * speed / GameSetting.ATTACK_SPEED_PER_SECOND * dt, 360f);
        Vector2 center = slime.transform.position;
        float now = Time.time;
        for (int i = 0; i < count; i++)
        {
            float a = (angle + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ALT_RADIUS;
            if (orbs[i] != null)
                orbs[i].position = pos;
            if (now < nextHitTime[i])
                continue;
            Enemy target = null;
            float best = float.MaxValue;
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, ALT_HIT_RADIUS))
            {
                float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
                if (d < best) { best = d; target = e; }
            }
            if (target == null)
                continue;
            nextHitTime[i] = now + OrbitMinion.ORB_HIT_INTERVAL;
            DealBasicDamage(target, AttackPower, (pos - center).normalized);
            SoundManager.Play(SFXType.OrbitHit);
        }
    }

    internal static float OrbitRotationSpeed
    {
        get
        {
            if (MinionManager.Instance != null && MinionManager.Instance.minionDataDic.TryGetValue(ORBIT_MINION_KEY, out MinionData d) && d is OrbitMinionData od)
                return od.orbitRotationSpeed;
            return 120f;
        }
    }

    internal static OrbitOrb FindOrbPrefab()
    {
        if (MinionManager.Instance == null || !MinionManager.Instance.minionDataDic.TryGetValue(ORBIT_MINION_KEY, out MinionData d) || d == null)
            return null;
        OrbitMinion m = d.prefab as OrbitMinion;
        return m != null && m.orbitMachine != null ? m.orbitMachine.orbitOrbPrefab : null;
    }

    // 오빗 회전체 프리팹을 그림으로만 복사 (충돌·OrbitOrb 피해 처리는 지움, 피해는 Tick에서)
    Transform CreateOrb() => CreateOrbView(ref warned);

    // (2026-12-18) 에픽 파편 궤도도 씀
    internal static Transform CreateOrbView(ref bool warned)
    {
        OrbitOrb prefab = FindOrbPrefab();
        if (prefab == null)
        {
            if (!warned)
                Debug.LogWarning("추가 궤도: 오빗 미니언 프리팹의 orbitMachine.orbitOrbPrefab을 못 찾음 (MinionData Orbit)");
            warned = true;
            return null;
        }
        GameObject go = Object.Instantiate(prefab.gameObject);
        go.name = "ExtraOrbitOrb";
        foreach (Collider2D c in go.GetComponentsInChildren<Collider2D>(true))
        {
            c.enabled = false;
            Object.Destroy(c);
        }
        foreach (OrbitOrb o in go.GetComponentsInChildren<OrbitOrb>(true))
            Object.Destroy(o);
        return go.transform;
    }

    void DestroyOrbs()
    {
        foreach (Transform t in orbs)
            if (t != null)
                Object.Destroy(t.gameObject);
        orbs.Clear();
        nextHitTime.Clear();
    }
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
