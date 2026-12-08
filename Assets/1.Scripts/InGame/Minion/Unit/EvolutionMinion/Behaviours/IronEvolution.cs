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
        IronEvolutionConfig cfg = Cfg;
        if (cfg != null)
            bullet.AddBehavior(new CritSplash(minion, cfg.bossSplashRatio, cfg.bossSplashRadius));
    }

    public const float DEFAULT_SPLASH_RADIUS = 1.5f;

    // 엘리트·보스에게 치명타가 터지면 그 적 주변 적에게 실제 피해 × ratio (기본 처럴 = 머지 레벨별 비율, 처령 = 진화 비율)
    public static void Splash(Minion owner, BulletObject bullet, IHittable hit, float ratio, float radius)
    {
        if (owner == null || ratio <= 0f || !(hit is Enemy enemy) || enemy.enemyType == EnemyType.Normal)
            return;
        if (!(bullet is AllyBulletObject ab) || ab.DamageData == null || !ab.DamageData.lastHitCrit)
            return;
        float damage = ab.DamageData.lastHitDamage * ratio;
        if (damage <= 0f)
            return;
        Vector2 center = hit.Transform.position;
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.SmallExplosion, center);
        HeroSkillVisual.PlayRing(center, radius, new Color(0.85f, 0.9f, 1f), 0.3f, 0.09f); // 스플래시 범위
        foreach (IHittable e in FindEnemies(owner, center, radius))
            if (e != hit)
                DealDamage(owner, e, damage);
    }

    public class CritSplash : IBulletBehavior
    {
        readonly Minion owner;
        readonly float ratio, radius;
        public CritSplash(Minion owner, float ratio, float radius) { this.owner = owner; this.ratio = ratio; this.radius = radius; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            Splash(owner, bullet, hit, ratio, radius);
            return true;
        }
    }
}
