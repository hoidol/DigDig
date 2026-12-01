using UnityEngine;

// 뭉치 (2026-11-26) 발동 스킬(쿨타임이 차면 자동): duration초 동안 공속 × skillAttackSpeedMul + 공격마다 360° 원형 fanCount방향, 탄마다 피해 × fanDamageMul
// 적이 없어도 발동 (2026-11-26). 수치 = MinionEvolutionSetting.random
public class RandomEvolution : ActiveSkillEvolution
{
    RandomEvolutionConfig Cfg => Config<RandomEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 10f;
    protected override float Duration => Cfg != null ? Cfg.duration : 3f;
    bool spawningExtra;
    protected override Color SkillColor => new Color(1f, 0.85f, 0.3f); // 노랑 (속사)
    Buff buff;

    protected override bool TryStart()
    {
        RandomEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return false;
        buff = new Buff(StatType.AttackSpeed, cfg.skillAttackSpeedMul, StatOpType.Multiply);
        minion.AddBuff(buff);
        minion.PlayPowerUpEffect(Duration);
        return true;
    }

    protected override void End()
    {
        if (buff != null && minion != null)
        {
            minion.RemoveBuff(buff);
            minion.StopPowerUpEffect();
        }
        buff = null;
    }

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        RandomEvolutionConfig cfg = Cfg;
        if (spawningExtra || cfg == null || !IsActiveSkillRunning || cfg.fanCount <= 1)
            return;
        bullet.damageMultiplier = cfg.fanDamageMul; // Shoot 뒤라 덮어써도 됨
        spawningExtra = true;
        // (2026-12-01) 360° 원형: 원래 탄 방향부터 같은 간격 (이전: 원래 탄을 가운데로 부채꼴)
        float gap = 360f / cfg.fanCount;
        for (int i = 1; i < cfg.fanCount; i++)
        {
            float angle = i * gap;
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * bullet.shootDir;
            AllyBulletObject b = bullet.spec.Instantiate(bullet.allyUnit);
            b.transform.position = bullet.shootPos;
            b.Shoot(dir, bullet.shootDamage);
            b.damageMultiplier = cfg.fanDamageMul;
        }
        spawningExtra = false;
    }
}
