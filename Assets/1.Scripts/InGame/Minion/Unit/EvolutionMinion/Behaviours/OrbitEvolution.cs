using UnityEngine;

// 빙빙이(돌다다) (2026-12-08) 패시브: 회전체에 맞은 적 고정 둔화 + (2026-11-26) 발동 스킬: duration초 동안 회전체가 닿은 적 주변에 스플래시 피해(회전체 피해 × splashDamageMul) + 감속 (맞은 적 포함)
// 수치 = MinionEvolutionSetting.orbit
// (2026-12-12 사용자) 스킬 발동 중 = 모든 회전체 모양 변함(OrbitOrb.SetSkillLook, 도나 기본 스킬은 1개만)
//   회전체가 적에 닿는 소리: 평소 = 오빗과 같은 OrbitHit, 볼륨만 + hitVolumeAdd(0.1)
//   / 스킬 발동 중 = (2026-12-17 사용자) Orbit 데이터 evolutionSkillSfx (Sound Picker "미니언 · 오빗 → 이클립스" 진화 스킬 · 닿은 곳 범위 피해 묶음)
//     → 발동할 때는 안 내고 회전체가 닿을 때마다. 비면 evolvedAttackSfx, 그것도 비면 OrbitHit
//     (이전: 닿는 소리 = evolvedAttackSfx, 진화 스킬 소리 = 발동 때 1번 → Sound Picker에서 고른 소리가 닿을 때 안 났음)
public class OrbitEvolution : ActiveSkillEvolution
{
    OrbitEvolutionConfig Cfg => Config<OrbitEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 10f;
    protected override float Duration => Cfg != null ? Cfg.duration : 5f;
    protected override bool UseSkillAura => true; // (2026-12-28 사용자) 발동 중 표시가 따로 없음 → 잔잔한 오로라
    SplashSlow behaviour;
    bool skillOn; // TryStart ~ End
    protected override Color SkillColor => new Color(0.8f, 0.6f, 1f); // 보라
    protected override bool PlaySkillSfxOnCast => false; // (2026-12-17) 진화 스킬 소리 = 회전체가 닿을 때마다 (LateUpdate → OrbitOrb.hitSfxOverride)

    // (2026-12-08 사용자) 패시브: 회전체에 맞은 적 passiveSlowDuration초 동안 passiveSlowAmount만큼 느려짐 (고정 둔화, 중첩 없음)
    PassiveSlow passive;
    void LateUpdate()
    {
        if (!(minion is OrbitMinion orbit) || orbit.orbitMachine == null)
            return;
        passive ??= new PassiveSlow(this);
        SFXData hitSfx = null;
        if (minion.minionData != null)
        {
            hitSfx = minion.minionData.evolutionSkillSfx;
            if (hitSfx == null || hitSfx.audioClip == null)
                hitSfx = minion.minionData.evolvedAttackSfx;
        }
        foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs) // 회전체가 새로 생겨도 붙도록 매 프레임 확인
        {
            if (orb == null)
                continue;
            if (!orb.bulletBehaviors.Contains(passive))
                orb.AddBulletBehaviour(passive);
            orb.hitSfxOverride = skillOn ? hitSfx : null;
            orb.hitVolumeAdd = Cfg != null ? Cfg.hitVolumeAdd : 0f;
            orb.orbHitInterval = Cfg != null ? Cfg.orbHitInterval : OrbitMinion.ORB_HIT_INTERVAL; // (2026-12-17 사용자) 회전체당 공격 간격
            if (skillOn && !orb.HasSkillLook && orb.gameObject.activeInHierarchy)
                orb.SetSkillLook(true);
        }
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        if (minion is OrbitMinion orbit && orbit.orbitMachine != null && passive != null)
            foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs)
                if (orb != null)
                {
                    orb.bulletBehaviors.Remove(passive);
                    orb.hitSfxOverride = null;
                    orb.hitVolumeAdd = 0f;
                    orb.orbHitInterval = 0f;
                }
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
            {
                orb.AddBulletBehaviour(behaviour);
                orb.SetSkillLook(true); // (2026-12-12 사용자) 모든 회전체 모양 변함
            }
        skillOn = true;
        minion.PlayPowerUpEffect(Duration);
        StartOrbFx(orbit);
        return true;
    }

    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 이클립스 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (Has(EffectType.EclipseCast))
            EffectManager.Instance.Play(EffectType.EclipseCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    // (2026-12-22 사용자) 스킬 중 회전체마다 따라다니는 이펙트
    readonly System.Collections.Generic.List<(FxEffect fx, Transform orb)> orbFxs = new System.Collections.Generic.List<(FxEffect, Transform)>();
    void StartOrbFx(OrbitMinion orbit)
    {
        StopOrbFx();
        if (!Has(EffectType.EclipseOrb))
            return;
        foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs)
            if (orb != null && orb.gameObject.activeInHierarchy && EffectManager.Instance.GetEffect(EffectType.EclipseOrb) is FxEffect fx)
            {
                fx.PlayFollow(orb.transform, 0f);
                orbFxs.Add((fx, orb.transform));
            }
    }

    void StopOrbFx()
    {
        foreach (var (fx, orb) in orbFxs)
            if (fx != null && fx.FollowTarget == orb)
                fx.StopFollow();
        orbFxs.Clear();
    }

    protected override void End()
    {
        if (minion is OrbitMinion orbit && orbit.orbitMachine != null && behaviour != null)
            foreach (OrbitOrb orb in orbit.orbitMachine.orbitOrbs)
                if (orb != null)
                {
                    orb.bulletBehaviors.Remove(behaviour);
                    orb.SetSkillLook(false);
                }
        behaviour = null;
        skillOn = false;
        StopOrbFx();
        if (minion != null)
            minion.StopPowerUpEffect();
    }

    void Splash(IHittable hit)
    {
        OrbitEvolutionConfig cfg = Cfg;
        if (cfg == null || minion == null || !(minion is OrbitMinion orbit))
            return;
        Vector2 center = hit.Transform.position;
        if (Has(EffectType.EclipseSplash)) // (2026-12-22 사용자) 이클립스 전용 (반경 0.6 = 크기 1)
            EffectManager.Instance.Play(EffectType.EclipseSplash, hit is Enemy he ? (Vector2)he.HitPosition : center, cfg.splashRadius / 0.6f);
        else if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.CommonSplash, center, cfg.splashEffectScale, SkillColor); // (2026-12-09 사용자) 폭발형 공용 스플래시 보라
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
