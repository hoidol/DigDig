using UnityEngine;

// 뭉치 → 털뭉치 (2026-12-02 단일 적 폭딜) 발동 스킬(쿨타임이 차면 자동, 적이 없어도 발동):
//   duration초 동안 공속 × skillAttackSpeedMul + 공격마다 탄이 fanCount발 부채꼴로 동시에 나감 (원래 탄 가운데, 사이 fanAngle도 → 좁게 모아 한 적에게 몰아침)
//   탄 피해 = 공격력 × fanDamageMul. 진화하면 기본 뭉치 스킬(RandomMinion 공속 버프)은 안 씀 (이것으로 대체)
// 수치 = MinionData.csv EvolutionValues(지속·공속 배율·탄 수·탄 피해)·EvolutionCooltime → MinionEvolutionSetting.random
// (이전: 2026-12-02 나선형 / 2026-12-01 원형 5방향)
public class RandomEvolution : ActiveSkillEvolution
{
    RandomEvolutionConfig Cfg => Config<RandomEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 15f;
    protected override float Duration => Cfg != null ? Cfg.duration : 4f;
    protected override Color SkillColor => new Color(1f, 0.85f, 0.3f); // 노랑 (속사)
    Buff buff;
    bool spawningExtra;

    protected override bool TryStart()
    {
        RandomEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return false;
        if (cfg.skillAttackSpeedMul > 0f && !Mathf.Approximately(cfg.skillAttackSpeedMul, 1f))
        {
            buff = new Buff(StatType.AttackSpeed, cfg.skillAttackSpeedMul, StatOpType.Multiply);
            minion.AddBuff(buff);
        }
        Minion.PlaySkillBuffSound(); // (2026-12-11 사용자) 스킬 버프 공용 소리
        // (2026-12-09 사용자) 발동 중 표시 = 빠른 빛 줄 (Resources/Effect/RandomFrenzyEffect, 이전 PowerUpEffect)
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.RandomFrenzy) is FxEffect fx)
        {
            frenzyFx = fx;
            fx.PlayFollow(minion.transform, Duration, new Vector3(0f, RandomMinion.FRENZY_FX_OFFSET_Y, 0f)); // (2026-12-12 사용자) 기본 스킬과 같이 y +0.27
        }
        return true;
    }

    FxEffect frenzyFx;

    // (2026-12-11 사용자) 진화 스킬 소리(잭팟)는 발동 때가 아니라 부채꼴 탄을 쏠 때마다
    protected override bool PlaySkillSfxOnCast => false;

    // 발동 순간 공용 원 + Hit(임시) 대신 빛 줄만 → (2026-12-22 사용자) 잭팟 전용 발동 이펙트 (없으면 없음)
    protected override void PlayCastEffect()
    {
        if (EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.JackpotCast))
            EffectManager.Instance.Play(EffectType.JackpotCast, minion.transform.position);
    }

    protected override void End()
    {
        if (minion != null)
        {
            if (buff != null)
                minion.RemoveBuff(buff);
        }
        if (frenzyFx != null && minion != null && frenzyFx.FollowTarget == minion.transform)
            frenzyFx.StopFollow();
        frenzyFx = null;
        buff = null;
    }

    // 스킬 중 탄 1발마다: 그 탄을 가운데로 부채꼴 fanCount발 (추가 탄은 다시 안 거침)
    public override void OnBulletFired(AllyBulletObject bullet)
    {
        RandomEvolutionConfig cfg = Cfg;
        if (spawningExtra || cfg == null || !IsActiveSkillRunning)
            return;
        bullet.damageMultiplier = cfg.fanDamageMul; // Shoot 뒤라 덮어써도 됨
        int count = Mathf.Max(1, cfg.fanCount);
        if (count <= 1)
            return;
        PlaySkillSfx(); // (2026-12-11 사용자) 부채꼴 발사마다
        if (EffectManager.Instance != null)
            EffectManager.Instance.PlayDir(EffectType.JackpotFan, bullet.shootPos, bullet.shootDir); // (2026-12-22 사용자) 부채꼴 발사 이펙트
        spawningExtra = true;
        float start = -cfg.fanAngle * (count - 1) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            float angle = start + cfg.fanAngle * i;
            if (Mathf.Abs(angle) < 0.01f || (count % 2 == 0 && i == count - 1))
                continue; // 가운데 = 원래 탄 (짝수면 마지막 하나를 원래 탄이 대신해 총 count발)
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * bullet.shootDir;
            AllyBulletObject b = bullet.spec.Instantiate(bullet.allyUnit);
            b.transform.position = bullet.shootPos;
            b.Shoot(dir, bullet.shootDamage);
            b.damageMultiplier = cfg.fanDamageMul;
        }
        spawningExtra = false;
    }
}
