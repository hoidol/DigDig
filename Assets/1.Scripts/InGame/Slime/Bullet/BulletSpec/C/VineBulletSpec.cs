using UnityEngine;

// (2026-12-02) 잎새 씨앗탄: 적중 시 rootChance(0~1) 확률로 속박 (RootEffect = 감속 + 지속 피해)
// 탄 프리팹 = AddressableResources/BulletObject/Level1/Vine (key "Vine")
public class VineBulletSpec : AllyBulletSpec
{
    public float rootChance;
    public float rootDuration;
    public float rootSlowRate;
    public float rootDps;

    public VineBulletSpec()
    {
        key = "Vine";
    }

    public override void StartBulletSpec()
    {
        base.StartBulletSpec();
        AddBulletBehaviour(new RootOnHitBehavior(rootChance, rootDuration, rootSlowRate, rootDps));
    }
}

public class RootOnHitBehavior : IBulletBehavior
{
    public int ApplyOrder => 0;
    readonly float chance, duration, slowRate, dps;

    public RootOnHitBehavior(float chance, float duration, float slowRate, float dps)
    {
        this.chance = chance;
        this.duration = duration;
        this.slowRate = slowRate;
        this.dps = dps;
    }

    public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
    {
        if (Random.value >= chance)
            return true;
        StatusEffectHandler handler = (hit as Component)?.GetComponent<StatusEffectHandler>();
        handler?.Apply(new RootEffect(duration, slowRate, dps, (bullet as AllyBulletObject)?.allyUnitDamageData?.allyUnit));
        return true;
    }
}
