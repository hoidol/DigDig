using UnityEngine;

// 늑돌이 (2026-11-26) 발동 스킬: duration초 동안 interval초마다 공격 범위 안 적 전부를 할큄 (공격력 × damageMul + 감속)
// 적이 없어도 발동 (2026-11-26). 수치 = MinionEvolutionSetting.berserker
public class BerserkerEvolution : ActiveSkillEvolution
{
    BerserkerEvolutionConfig Cfg => Config<BerserkerEvolutionConfig>();
    // (2026-12-11 사용자) 발동 조건 = 쿨타임 cooldown초(시트 EvolutionCooltime) (이전 2026-12-08: 공격 범위 안 처치 수로 참)
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 20f;
    // (2026-12-08 사용자) 패시브: 범위 안 적을 extraTargets+1(3)기씩 동시에 공격 (BerserkerMinion.Fire)
    public int ExtraTargets => Cfg != null ? Cfg.extraTargets : 2;
    protected override float Duration => Cfg != null ? Cfg.duration : 4f;
    float tickTimer;
    float frenzyTimer;
    protected override Color SkillColor => Cfg != null ? Cfg.clawColor : new Color(1f, 0.55f, 0.45f);

    // (2026-12-09 사용자 확정) 마구 할퀴는 연출 (그림만, 피해와 별개) = 할퀴기(ClawEffect)를 광분 스킬보다 크게·많이, 발동 시간 내내
    //   FRENZY_INTERVAL마다 공격 범위 안 아무 곳에 FRENZY_COUNT개 (크기 FRENZY_SCALE) + 피해 틱마다 몸 공격 모션 (이전: 코드 선 할퀴기)
    public const float FRENZY_INTERVAL = 0.12f;
    public const int FRENZY_COUNT = 10; // (2026-12-12 사용자) 2.5배 (이전 4)
    public const float FRENZY_SCALE = 1.2f;

    // (2026-12-11 사용자) 진화 스킬 소리(초당 할퀴기)는 발동 때 한 번이 아니라 도는 동안 SOUND_INTERVAL초마다
    // (2026-12-12 사용자) 진화 스킬 소리가 루프(지금 = 랜스 스킬 소리 루프)면 스킬 도는 동안 루프로 (0.5초마다 내지 않음)
    protected override bool PlaySkillSfxOnCast => SkillSfxLoops;
    const float SOUND_INTERVAL = 0.5f;
    float soundTimer;

    protected override bool TryStart()
    {
        soundTimer = 0f; // 바로 한 번
        tickTimer = 0f; // 바로 한 번
        frenzyTimer = 0f;
        minion.PlayPowerUpEffect(Duration);
        if (Has(EffectType.FistAura) && EffectManager.Instance.GetEffect(EffectType.FistAura) is FxEffect fx) // (2026-12-22 사용자) 광분 기운
        {
            fx.PlayFollow(minion.transform, 0f);
            auraFx = fx;
        }
        return true;
    }

    FxEffect auraFx;
    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 피스트 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (Has(EffectType.FistCast))
            EffectManager.Instance.Play(EffectType.FistCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    void PlayFrenzy(BerserkerEvolutionConfig cfg, Vector2 center)
    {
        BerserkerMinion.PlayClawBurst(center, FRENZY_COUNT, Mathf.Max(0.5f, minion.AttackRange) * 0.9f, FRENZY_SCALE);
    }

    protected override void RunTick(float dt)
    {
        BerserkerEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return;
        if (!minion.IsBeingDragged)
        {
            frenzyTimer -= dt;
            if (frenzyTimer <= 0f)
            {
                frenzyTimer = FRENZY_INTERVAL;
                PlayFrenzy(cfg, minion.transform.position);
            }
        }
        soundTimer -= dt;
        if (!SkillSfxLoops && soundTimer <= 0f)
        {
            soundTimer = SOUND_INTERVAL;
            PlaySkillSfx();
        }
        tickTimer -= dt;
        if (tickTimer > 0f)
            return;
        tickTimer = Mathf.Max(0.05f, cfg.interval);
        if (minion.IsBeingDragged)
            return;
        Vector2 center = minion.transform.position;
        float damage = minion.AttackPower * cfg.damageMul;
        bool hit = false;
        bool hitFx = Has(EffectType.FistHit);
        foreach (IHittable e in FindEnemies(minion, center, minion.AttackRange))
        {
            DealDamage(minion, e, damage);
            if (hitFx) // (2026-12-22 사용자) 할퀴기 피해를 받은 적마다
                EffectManager.Instance.Play(EffectType.FistHit, Enemy.GetHitPosition(e));
            if (cfg.slowDuration > 0f)
                ApplyStatus(e, new FixedSlowEffect(cfg.slowDuration, cfg.slowRate)); // (2026-12-03) 범위 안 = 80% 감속 (slowRate) (이전 슬로우 중첩)
            hit = true;
        }
        minion.PlayAttackAnim(); // 할퀼 때마다 몸도 움찔
        if (hit && !HasSkillSfx) // (2026-12-11) 진화 스킬 소리를 고르면 그 소리가 0.5초마다 대신 남
            SoundManager.Play(SFXType.BerserkerHit);
    }

    protected override void End()
    {
        if (auraFx != null && minion != null && auraFx.FollowTarget == minion.transform)
            auraFx.StopFollow();
        auraFx = null;
        if (minion != null)
            minion.StopPowerUpEffect();
    }
}
