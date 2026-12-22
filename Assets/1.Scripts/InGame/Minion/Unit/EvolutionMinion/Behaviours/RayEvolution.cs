using UnityEngine;

// 처령 (2026-12-03 사용자): 엘리트·보스에게 치명타가 터지면 치명타 배율 BigEnemyCritPower(3, RayMinion → AllyUnitDamageData.bigEnemyCritPower)
// + 그 적 주변(보스·엘리트 본인 제외) 적에게 그 피해 × bossSplashRatio (범위 bossSplashRadius)
// (2026-12-03) 진화하면 강적 치명타 확률 배율 = bigEnemyCritChanceMul(10, 기본 처럴 4 대신). 수치 = MinionEvolutionSetting.ray (시트 EvolutionValues = 강적 치명타 확률 배율, 스플래시 비율)
public class RayEvolution : MinionEvolution
{
    RayEvolutionConfig Cfg => Config<RayEvolutionConfig>();
    public float BigEnemyCritPower => Cfg != null ? Cfg.bigEnemyCritPower : 0f;
    public float BigEnemyCritChanceMul => Cfg != null ? Cfg.bigEnemyCritChanceMul : 0f; // (2026-12-03) 진화 = 강적 치명타 확률 10배

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        RayEvolutionConfig cfg = Cfg;
        if (cfg != null)
            bullet.AddBehavior(new CritSplash(minion, cfg.bossSplashRatio));
    }

    // (2026-12-09 사용자) 강적 치명타 폭발 그림 = RayCritFlare(4갈래 별빛), 크기 = 진화 전 2배 · 진화 3배
    //   실제 폭발 범위도 그림 크기를 따름: 반경 = CRIT_FX_RADIUS(그림 크기 1일 때 보이는 반경) × 크기 → 진화 전 0.8 · 진화 1.2
    public const float CRIT_FX_SCALE = 2f;
    public const float CRIT_FX_SCALE_EVOLVED = 3f;
    public const float CRIT_FX_RADIUS = 0.4f;
    public const float GLINT_CRIT_FX_RADIUS = 1.2f; // (2026-12-22) 글린트 전용 폭발 그림 크기 1일 때 반경 (= 지금 글린트 범위)
    public static float CritScale(Minion owner) => owner != null && owner.isEvolved ? CRIT_FX_SCALE_EVOLVED : CRIT_FX_SCALE;
    public static float CritRadius(Minion owner) => CRIT_FX_RADIUS * CritScale(owner);

    // 엘리트·보스에게 치명타가 터지면 그 적 주변 적에게 실제 피해 × ratio (기본 처럴 = 머지 레벨별 비율, 처령 = 진화 비율)
    public static void Splash(Minion owner, BulletObject bullet, IHittable hit, float ratio)
    {
        float radius = CritRadius(owner);
        if (owner == null || ratio <= 0f || !(hit is Enemy enemy) || enemy.enemyType == EnemyType.Normal)
            return;
        if (!(bullet is AllyBulletObject ab) || ab.DamageData == null || !ab.DamageData.lastHitCrit)
            return;
        Vector2 center = hit.Transform.position;
        bool glint = owner.isEvolved && EffectManager.Instance != null;
        bool glintCrit = glint && EffectManager.Instance.HasEffect(EffectType.GlintCrit);
        bool glintHit = glint && EffectManager.Instance.HasEffect(EffectType.GlintSplashHit);
        if (glintCrit) // (2026-12-22 사용자) 글린트 전용 폭발 (크기 1 = 반경 GLINT_CRIT_FX_RADIUS)
            EffectManager.Instance.Play(EffectType.GlintCrit, center, radius / GLINT_CRIT_FX_RADIUS);
        else if (EffectManager.Instance != null) // (2026-12-12 사용자) 피해가 0이어도(면역 쉴드 등) 폭발 그림은 보이게 = 피해 계산보다 먼저
            EffectManager.Instance.Play(EffectType.RayCritBurst, center, CritScale(owner), null); // (2026-12-11 사용자) 빛 탄 5번 Impact, 글린트 = 3배로 더 넓게
        float damage = ab.DamageData.lastHitDamage * ratio;
        if (damage <= 0f)
            return;
        foreach (IHittable e in FindEnemies(owner, center, radius))
            if (e != hit)
            {
                DealDamage(owner, e, damage);
                if (glintHit) // (2026-12-22 사용자) 휘말린 적마다
                    EffectManager.Instance.Play(EffectType.GlintSplashHit, e is Enemy se ? (Vector2)Enemy.GetHitPosition(se) : (Vector2)e.Transform.position);
            }
    }

    public class CritSplash : IBulletBehavior
    {
        readonly Minion owner;
        readonly float ratio;
        public CritSplash(Minion owner, float ratio) { this.owner = owner; this.ratio = ratio; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            Splash(owner, bullet, hit, ratio);
            return true;
        }
    }
}
