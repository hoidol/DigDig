using UnityEngine;

// (2026-12-03 사용자) 기본 스킬 없음 (이전 2026-11-15: 8초마다 3방향 도탄 원형 발사, MinionData.csv HasSkill FALSE)
// 기본 탄 = (2026-12-10 사용자) 물수제비 (SkipBehavior + BounceBulletObject: 맞으면 날아가던 방향 앞으로 통통 3번 튐)
//   + 첫 타격 좁은 범위 스플래시 (FirstHitSplash, 첫 타격 받은 적 제외)
// (이전: 연쇄 바운드 BounceBehavior = 주변 가장 가까운 다른 적을 쫓아가 타격 → 전디와 겹쳐서 변경)
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BounceMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.BounceRing; // (2026-12-09 사용자) 적중 = 아주 작은 흰 고리 하나 (파동 느낌), 폭발 없음

    // (2026-12-09 사용자) 첫 타격(튕기기 전)에 맞은 적 = 흰 고리 + 초록 고리, 이후 튕겨서 맞은 적 = 흰 고리만
    public static readonly Color FIRST_HIT_RING_COLOR = new Color(0.5f, 1f, 0.55f, 1f);
    public const float FIRST_HIT_RING_SCALE = 1.5f;
    const float SPLASH_WAVE_FX_PER_RADIUS = 0.6f; // 공용 파동(CommonWave) 크기 0.6 = 반경 1 (티기니 스플래시와 같은 기준)

    protected override void OnBulletFired(AllyBulletObject bullet)
    {
        float mul = bounceMinionData != null ? bounceMinionData.firstHitSplashMuls.GetByMergeLevel(mergeLevel) : 0f;
        float radius = bounceMinionData != null ? bounceMinionData.firstHitSplashRadius : 0f;
        bullet.AddBehavior(new FirstHitSplash(this, mul, radius));
    }

    // (2026-12-10 사용자) 첫 타격 = 초록 고리 + 좁은 범위 스플래시 (공격력 × mul, 첫 타격 받은 적은 제외 = 그 적은 기본 피해만)
    class FirstHitSplash : IBulletBehavior
    {
        readonly Minion owner;
        readonly float mul, radius;
        public FirstHitSplash(Minion owner, float mul, float radius) { this.owner = owner; this.mul = mul; this.radius = radius; }
        public int ApplyOrder => 0; // SkipBehavior(5)보다 먼저 = 아직 맞은 적 기록이 없을 때
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (bullet is AllyBulletObject ally && ally.chainHitSet.Count > 0)
                return true;
            if (hit == null || hit.Transform == null)
                return true;
            Vector2 ringPos = hit is Enemy e ? (Vector2)e.HitPosition : (Vector2)hit.Transform.position;
            Vector2 center = hit.Transform.position;
            if (EffectManager.Instance != null)
            {
                EffectManager.Instance.Play(EffectType.BounceHit, ringPos, FIRST_HIT_RING_SCALE, FIRST_HIT_RING_COLOR);
                if (mul > 0f && radius > 0f)
                    EffectManager.Instance.Play(EffectType.CommonWave, center, SPLASH_WAVE_FX_PER_RADIUS * radius, FIRST_HIT_RING_COLOR);
            }
            if (owner == null || mul <= 0f || radius <= 0f)
                return true;
            float damage = owner.AttackPower * mul;
            foreach (IHittable other in MinionEvolution.FindEnemies(owner, center, radius))
                if (other != hit)
                    MinionEvolution.DealDamage(owner, other, damage);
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
        bounceCount = bounceMinionData.bounceCount; // (2026-12-10 사용자) 3 고정
        bounceBulletSpec = new BounceBulletSpec();
        base.InitMinion();
    }

    public override AllyBulletObject GetBullet()
    {
        bounceBulletSpec.bounce = bounceCount;
        bounceBulletSpec.damage = AttackPower;
        bounceBulletSpec.multi = 1f - bounceMinionData.damageDecayPerHit;
        bounceBulletSpec.StartBulletSpec();

        return bounceBulletSpec.Instantiate(this);
    }


}