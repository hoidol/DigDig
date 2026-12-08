using UnityEngine;

// 빙빙이(돌다다) (2026-12-08) 패시브: 회전체에 맞은 적 고정 둔화 + (2026-11-26) 발동 스킬: duration초 동안 회전체가 닿은 적 주변에 스플래시 피해(회전체 피해 × splashDamageMul) + 감속 (맞은 적 포함)
// 수치 = MinionEvolutionSetting.orbit
public class OrbitEvolution : ActiveSkillEvolution
{
    OrbitEvolutionConfig Cfg => Config<OrbitEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 10f;
    protected override float Duration => Cfg != null ? Cfg.duration : 5f;
    SplashSlow behaviour;
    protected override Color SkillColor => new Color(0.8f, 0.6f, 1f); // 보라

    // (2026-12-08 사용자) 패시브: 회전체에 맞은 적 passiveSlowDuration초 동안 passiveSlowAmount만큼 느려짐 (고정 둔화, 중첩 없음)
    PassiveSlow passive;
    void LateUpdate()
    {
        if (!(minion is OrbitMinion orbit) || orbit.orbitMachine == null)
            return;
        passive ??= new PassiveSlow(this);
        foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs) // 회전체가 새로 생겨도 붙도록 매 프레임 확인
            if (orb != null && !orb.bulletBehaviors.Contains(passive))
                orb.AddBulletBehaviour(passive);
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        if (minion is OrbitMinion orbit && orbit.orbitMachine != null && passive != null)
            foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs)
                if (orb != null)
                    orb.bulletBehaviors.Remove(passive);
        passive = null;
    }

    class PassiveSlow : IBulletBehavior
    {
        readonly OrbitEvolution owner;
        public PassiveSlow(OrbitEvolution owner) { this.owner = owner; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            OrbitEvolutionConfig cfg = owner != null ? owner.Cfg : null;
            if (cfg != null && hit != null && cfg.passiveSlowDuration > 0f && cfg.passiveSlowAmount > 0f)
                ApplyStatus(hit, new FixedSlowEffect(cfg.passiveSlowDuration, 1f - cfg.passiveSlowAmount));
            return true;
        }
    }

    protected override bool TryStart()
    {
        if (!(minion is OrbitMinion orbit) || orbit.orbitMachine == null)
            return false;
        behaviour = new SplashSlow(this);
        foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs)
            if (orb != null)
                orb.AddBulletBehaviour(behaviour);
        minion.PlayPowerUpEffect(Duration);
        return true;
    }

    protected override void End()
    {
        if (minion is OrbitMinion orbit && orbit.orbitMachine != null && behaviour != null)
            foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs)
                if (orb != null)
                    orb.bulletBehaviors.Remove(behaviour);
        behaviour = null;
        if (minion != null)
            minion.StopPowerUpEffect();
    }

    void Splash(IHittable hit)
    {
        OrbitEvolutionConfig cfg = Cfg;
        if (cfg == null || minion == null || !(minion is OrbitMinion orbit))
            return;
        Vector2 center = hit.Transform.position;
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.SmallExplosion, center, cfg.splashEffectScale); // (2026-12-08 사용자) 터지는 효과
        HeroSkillVisual.PlayRing(center, cfg.splashRadius, SkillColor, 0.25f, 0.06f); // 스플래시 범위
        float damage = orbit.orbitMachine.damage * cfg.splashDamageMul;
        foreach (IHittable e in FindEnemies(minion, center, cfg.splashRadius))
        {
            if (e != hit)
                DealDamage(minion, e, damage);
            if (cfg.slowDuration > 0f)
                ApplyStatus(e, new SlowEffect(cfg.slowDuration));
        }
    }

    class SplashSlow : IBulletBehavior
    {
        readonly OrbitEvolution owner;
        public SplashSlow(OrbitEvolution owner) { this.owner = owner; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (owner != null && hit != null)
                owner.Splash(hit);
            return true;
        }
    }
}
