using UnityEngine;

// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class PierceMinion : Minion
{
    // (2026-12-05 사용자) 적중 이펙트 = 도나처럼 파편만 → (2026-12-22 사용자) 관통 이펙트(MinionPierceHit, 탄 방향)가 있으면 그것만 (PierceFxOnHit)
    static bool HasPierceFx => EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.MinionPierceHit);
    public override HitFxStyle HitFxStyle => HasPierceFx ? HitFxStyle.None : HitFxStyle.Debris;
    public PierceMinionData pierceMinionData;
    PierceBulletSpec pierceBulletSpec;
    public int pierceCount;

    public override void Spawn(Vector2 pos, int lv)
    {
        pierceMinionData = MinionManager.Instance.GetMinionData(key) as PierceMinionData;
        base.Spawn(pos, lv);
    }


    public override void InitMinion()
    {
        pierceBulletSpec = new PierceBulletSpec();
        pierceCount = pierceMinionData.pierceCount.GetByMergeLevel(mergeLevel);


        base.InitMinion();
    }
    // (2026-12-11 사용자 시트) 맞은 적마다 30% 확률 출혈 (관통 behavior(5)보다 먼저 = 관통 중인 적도)
    protected override void OnBulletFired(AllyBulletObject bullet)
    {
        bullet.AddBehavior(new BleedOnHit(this));
        if (HasPierceFx)
            bullet.AddBehavior(new PierceFxOnHit());
    }

    // (2026-12-22 사용자) 관통될 때 이펙트 = 맞은 적 자리에 탄 방향으로
    class PierceFxOnHit : IBulletBehavior
    {
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (hit == null || hit.Transform == null || EffectManager.Instance == null)
                return true;
            Vector2 pos = hit is Enemy e ? (Vector2)e.HitPosition : (Vector2)hit.Transform.position;
            EffectManager.Instance.PlayDir(EffectType.MinionPierceHit, pos, shootDir);
            return true;
        }
    }

    class BleedOnHit : IBulletBehavior
    {
        readonly PierceMinion owner;
        public BleedOnHit(PierceMinion owner) { this.owner = owner; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            PierceMinionData data = owner != null ? owner.pierceMinionData : null;
            if (data == null || hit == null || Random.value >= PierceMinionData.BLEED_CHANCE)
                return true;
            float duration = data.bleedDurations.GetByMergeLevel(owner.mergeLevel);
            float perTick = Mathf.Max(1f, Mathf.Ceil(owner.AttackPower * data.bleedRatios.GetByMergeLevel(owner.mergeLevel)));
            if (duration > 0f)
                MinionEvolution.ApplyStatus(hit, new BleedEffect(duration, perTick, owner));
            return true;
        }
    }

    public override AllyBulletObject GetBullet()
    {
        pierceBulletSpec.pierceCount = pierceCount;
        pierceBulletSpec.damage = AttackPower;
        pierceBulletSpec.multi = 1f - pierceMinionData.damageDecayPerHit;
        pierceBulletSpec.StartBulletSpec();

        AllyBulletObject bulletObj = pierceBulletSpec.Instantiate(this);
        bulletObj.transform.localScale = Vector3.one;
        return bulletObj;
    }


    // public override string GetDescription(int level =0)
    // {
    //     return "관통탄을 발사합니다";
    // }
}