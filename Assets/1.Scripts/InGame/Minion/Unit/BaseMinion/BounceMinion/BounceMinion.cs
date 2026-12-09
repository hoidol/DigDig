using UnityEngine;

// (2026-12-03 사용자) 기본 스킬 없음 (이전 2026-11-15: 8초마다 3방향 도탄 원형 발사, MinionData.csv HasSkill FALSE)
// 기본 탄 = 연쇄 바운드 (BounceBehavior: 맞으면 주변 가장 가까운 다른 적을 쫓아가 타격)
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BounceMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.BounceRing; // (2026-12-09 사용자) 적중 = 아주 작은 흰 고리 하나 (파동 느낌), 폭발 없음

    // (2026-12-09 사용자) 첫 타격(튕기기 전)에 맞은 적 = 흰 고리 + 초록 고리, 이후 튕겨서 맞은 적 = 흰 고리만
    public static readonly Color FIRST_HIT_RING_COLOR = new Color(0.5f, 1f, 0.55f, 1f);
    public const float FIRST_HIT_RING_SCALE = 1.5f;

    protected override void OnBulletFired(AllyBulletObject bullet)
    {
        bullet.AddBehavior(new FirstHitRing());
    }

    class FirstHitRing : IBulletBehavior
    {
        public int ApplyOrder => 0; // BounceBehavior(5)보다 먼저 = 아직 맞은 적 기록이 없을 때
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (bullet is AllyBulletObject ally && ally.chainHitSet.Count > 0)
                return true;
            if (EffectManager.Instance != null && hit != null && hit.Transform != null)
            {
                Vector2 pos = hit is Enemy e ? (Vector2)e.HitPosition : (Vector2)hit.Transform.position;
                EffectManager.Instance.Play(EffectType.BounceHit, pos, FIRST_HIT_RING_SCALE, FIRST_HIT_RING_COLOR);
            }
            return true;
        }
    }
    BounceBulletSpec bounceBulletSpec;
    public int bounceCount;
    public BounceMinionData bounceMinionData;
    public override void Spawn(Vector2 pos, int lv)
    {
        bounceMinionData = MinionManager.Instance.GetMinionData(key) as BounceMinionData;
        base.Spawn(pos, lv);
    }

    // public override int ShootCount => bounceMinionData.shootCounts.GetByMergeLevel(mergeLevel);

    public override void InitMinion()
    {
        bounceCount = bounceMinionData.bounces.GetByMergeLevel(mergeLevel);
        bounceBulletSpec = new BounceBulletSpec();
        base.InitMinion();
    }

    public override AllyBulletObject GetBullet()
    {
        bounceBulletSpec.bounce = bounceCount;
        bounceBulletSpec.damage = AttackPower;
        bounceBulletSpec.multi = 0.7f;
        bounceBulletSpec.StartBulletSpec();

        return bounceBulletSpec.Instantiate(this);
    }


}