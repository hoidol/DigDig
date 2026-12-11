using UnityEngine;

// 콩콩이(티기니) (2026-12-08 사용자): 패시브 = 첫 타격(연쇄 전)에 맞은 적만 확률 스턴
// + 발동 스킬(자동, 쿨타임 buffCooldown): buffDuration초 동안 공속 × buffAttackSpeedMul + 맞은 자리 반경 splashRadius 스플래시 공격력 × splashDamageMul. 적이 없어도 발동
// (이전: 스플래시·스턴 항상, 모든 타격)
// 수치 = MinionEvolutionSetting.bounce
public class BounceEvolution : ActiveSkillEvolution
{
    BounceEvolutionConfig Cfg => Config<BounceEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.buffCooldown : 7f;
    protected override float Duration => Cfg != null ? Cfg.buffDuration : 4f;
    Buff buff;
    protected override Color SkillColor => new Color(0.5f, 1f, 0.55f); // 초록 (공속 버프)

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        BounceEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return;
        if (IsActiveSkillRunning && cfg.splashDamageMul > 0f) // 스킬 동안 맞을 때마다 주변 스플래시 (튕길 때마다도)
            bullet.AddBehavior(new EvolutionSplashOnHit(minion, cfg.splashDamageMul, cfg.splashRadius, SkillColor));
        if (cfg.stunChance > 0f)
            bullet.AddBehavior(new FirstHitStun(cfg.stunDuration, cfg.stunChance));
    }

    // 연쇄 전 첫 타격만 확률 스턴 (BounceBehavior(ApplyOrder 5)보다 먼저 = 아직 맞은 적 기록이 없을 때)
    class FirstHitStun : IBulletBehavior
    {
        readonly StunOnHitBehavior stun;
        public FirstHitStun(float duration, float chance) { stun = new StunOnHitBehavior(duration, chance); }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (bullet is AllyBulletObject ally && ally.chainHitSet.Count > 0)
                return true;
            return stun.OnHit(bullet, hit, hit2D, shootDir);
        }
    }

    protected override bool TryStart()
    {
        BounceEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return false;
        buff = new Buff(StatType.AttackSpeed, cfg.buffAttackSpeedMul, StatOpType.Multiply);
        minion.AddBuff(buff);
        Minion.PlaySkillBuffSound(); // (2026-12-11 사용자) 이전: SFXType.PowerUp
        // (2026-12-09 사용자) 발동 중 표시 = 빠른 빛 줄 초록 (Resources/Effect/BounceFrenzyEffect), 발동 원 연출 없음
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.BounceFrenzy) is FxEffect fx)
        {
            fx.PlayFollow(minion.transform, Duration);
            frenzyFx = fx;
        }
        return true;
    }

    FxEffect frenzyFx;
    protected override void PlayCastEffect() { }

    protected override void End()
    {
        if (buff != null && minion != null)
            minion.RemoveBuff(buff);
        if (frenzyFx != null && minion != null && frenzyFx.FollowTarget == minion.transform)
            frenzyFx.StopFollow();
        frenzyFx = null;
        buff = null;
    }
}
