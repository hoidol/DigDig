using UnityEngine;

// 콩콩이(티기니) (2026-12-08 사용자): 패시브 = 첫 타격(연쇄 전)에 맞은 적만 확률 스턴
// + 발동 스킬(자동, 쿨타임 buffCooldown): buffDuration초 동안 맞은 자리 반경 splashRadius 스플래시 공격력 × splashDamageMul
//   + (2026-12-12 사용자 시트) 맞은 적 skillStunChance 확률 skillStunDuration초 스턴 (튈 때마다 확률 -skillStunChanceDecay). 적이 없어도 발동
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
            bullet.AddBehavior(new EvolutionSplashOnHit(minion, cfg.splashDamageMul, cfg.splashRadius, SkillColor, EffectType.PebbleSplash));
        if (IsActiveSkillRunning && cfg.skillStunChance > 0f) // (2026-12-12 사용자 시트) 스킬 동안 맞은 적 확률 스턴, 튈 때마다 확률 감소
            bullet.AddBehavior(new SkillStun(cfg.skillStunDuration, cfg.skillStunChance, cfg.skillStunChanceDecay));
        if (cfg.stunChance > 0f)
            bullet.AddBehavior(new FirstHitStun(cfg.stunDuration, cfg.stunChance, cfg.bigEnemyStunChance));
    }

    // 연쇄 전 첫 타격만 확률 스턴 (SkipBehavior(ApplyOrder 5)보다 먼저 = 아직 맞은 적 기록이 없을 때)
    // (2026-12-11 사용자) 30% 확률 1초 / 강적(엘리트·보스) 10% 확률 0.5초 (시간 절반은 StatusEffectHandler 공통 규칙)
    class FirstHitStun : IBulletBehavior
    {
        readonly StunOnHitBehavior stun;
        readonly float chance, bigChance;
        public FirstHitStun(float duration, float chance, float bigChance)
        {
            stun = new StunOnHitBehavior(duration);
            this.chance = chance;
            this.bigChance = bigChance;
        }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (bullet is AllyBulletObject ally && ally.chainCount > 0) // (2026-12-12) 첫 타격 판정 = 튄 횟수 0 (스플래시로 맞은 적도 chainHitSet에 넣게 되어 Count로는 못 봄)
                return true;
            float c = hit is Enemy e && e.IsEliteOrBoss ? bigChance : chance;
            if (Random.value >= c)
                return true;
            return stun.OnHit(bullet, hit, hit2D, shootDir);
        }
    }

    // (2026-12-12 사용자 시트) 스킬 스턴: 직접 맞은 적만 chance - decay × 튄 횟수 확률로 duration초 스턴 (강적 절반 = StatusEffectHandler 규칙)
    // 표시 = 적 프리팹 "Stun" 표시 (일반 스턴과 같음)
    const float BIG_ENEMY_SKILL_STUN_CHANCE_MUL = 0.5f;
    class SkillStun : IBulletBehavior
    {
        readonly float duration, chance, decay;
        public SkillStun(float duration, float chance, float decay) { this.duration = duration; this.chance = chance; this.decay = decay; }
        public int ApplyOrder => 0; // SkipBehavior(5)보다 먼저 = chainCount가 이번 타격의 튄 횟수
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (!(hit is Enemy enemy) || enemy.CurHp <= 0f)
                return true;
            int bounced = bullet is AllyBulletObject ally ? ally.chainCount : 0;
            float c = chance - decay * bounced;
            if (enemy.IsEliteOrBoss)
                c *= BIG_ENEMY_SKILL_STUN_CHANCE_MUL; // (2026-12-12 사용자) 강적은 스턴 확률 절반 (시간 절반은 StatusEffectHandler 규칙)
            if (c <= 0f || Random.value >= c)
                return true;
            enemy.GetComponent<StatusEffectHandler>()?.Apply(new StunEffect(duration));
            // (2026-12-22 사용자 "스킬 스턴은 일반 스턴으로") 따로 터지는 이펙트 없음 = 적 프리팹 "Stun" 표시만 (이전: 노란 별빛 폭발 RayCritFlare)
            return true;
        }
    }

    protected override bool TryStart()
    {
        BounceEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return false;
        if (cfg.buffAttackSpeedMul > 1f) // (2026-12-11 사용자) 공속 버프는 시트에 배율이 있을 때만 (지금 = 스플래시만)
        {
            buff = new Buff(StatType.AttackSpeed, cfg.buffAttackSpeedMul, StatOpType.Multiply);
            minion.AddBuff(buff);
        }
        if (!HasSkillSfx) // (2026-12-12 사용자) 진화 스킬 소리(evolutionSkillSfx = 뭉치 기본 스킬과 같은 소리)가 있으면 그것만 (발동 때 ActiveSkillEvolution이 냄, 이전: 둘 다 겹침)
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
    // (2026-12-22 사용자) 발동 = 페블 전용 이펙트 (없으면 없음, 이전부터 빠른 빛 줄만)
    protected override void PlayCastEffect()
    {
        if (EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.PebbleCast))
            EffectManager.Instance.Play(EffectType.PebbleCast, minion.transform.position);
    }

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
