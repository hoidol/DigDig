using UnityEngine;

// 처령 (2026-12-03 사용자): 엘리트·보스에게 치명타가 터지면 치명타 배율 BigEnemyCritPower(3, IronMinion → AllyUnitDamageData.bigEnemyCritPower)
// + 그 적 주변(보스·엘리트 본인 제외) 적에게 그 피해 × bossSplashRatio (범위 bossSplashRadius)
// (2026-12-03) 진화하면 강적 치명타 확률 배율 = bigEnemyCritChanceMul(10, 기본 처럴 4 대신). 수치 = MinionEvolutionSetting.iron (시트 EvolutionValues = 강적 치명타 확률 배율, 스플래시 비율)
public class IronEvolution : MinionEvolution
{
    IronEvolutionConfig Cfg => Config<IronEvolutionConfig>();
    public float BigEnemyCritPower => Cfg != null ? Cfg.bigEnemyCritPower : 0f;
    public float BigEnemyCritChanceMul => Cfg != null ? Cfg.bigEnemyCritChanceMul : 0f; // (2026-12-03) 진화 = 강적 치명타 확률 10배

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        bullet.AddBehavior(new CritSplash(this));
    }

    void Splash(BulletObject bullet, IHittable hit)
    {
        IronEvolutionConfig cfg = Cfg;
        if (cfg == null || minion == null || !(hit is Enemy enemy) || enemy.enemyType == EnemyType.Normal)
            return;
        if (!(bullet is AllyBulletObject ab) || ab.DamageData == null || !ab.DamageData.lastHitCrit)
            return;
        float damage = ab.DamageData.lastHitDamage * cfg.bossSplashRatio;
        if (damage <= 0f)
            return;
        Vector2 center = hit.Transform.position;
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.SmallExplosion, center);
        HeroSkillVisual.PlayRing(center, cfg.bossSplashRadius, new Color(0.85f, 0.9f, 1f), 0.3f, 0.09f); // 스플래시 범위
        foreach (IHittable e in FindEnemies(minion, center, cfg.bossSplashRadius))
            if (e != hit)
                DealDamage(minion, e, damage);
    }

    class CritSplash : IBulletBehavior
    {
        readonly IronEvolution owner;
        public CritSplash(IronEvolution owner) { this.owner = owner; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (owner != null)
                owner.Splash(bullet, hit);
            return true;
        }
    }
}
