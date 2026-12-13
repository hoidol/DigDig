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

    // ── (2026-12-11 사용자 시트) 기본 스킬: 쿨타임이 차면 다음에 던지는 돌이 맞히는 적 모두 스턴 (진화하면 진화 스킬만) ──
    float skillTimer;
    bool UseBaseSkill => evolution == null;
    float SkillCooltime => bounceMinionData != null ? bounceMinionData.SkillCooltime : BounceMinionData.DEFAULT_SKILL_COOLTIME;
    bool SkillReady => UseBaseSkill && bounceMinionData != null && bounceMinionData.hasSkill && skillTimer >= SkillCooltime;
    public override float SkillProgress => Mathf.Clamp01(skillTimer / SkillCooltime);
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }

    protected override bool UseLockedHit => true; // (2026-12-12 사용자) 첫 던지기 = 노린 적에게 정확히 (BounceBulletObject.LockTarget)

    public override void Update()
    {
        base.Update();
        if (UseBaseSkill && !IsBeingDragged && skillTimer < SkillCooltime)
            skillTimer += SkillDeltaTime; // 차면 다음 던지기까지 기다림 (기회를 날리지 않음)
    }

    protected override void OnBulletFired(AllyBulletObject bullet)
    {
        if (SkillReady)
        {
            skillTimer = 0f;
            bullet.AddBehavior(new StunOnHitBehavior(bounceMinionData.skillStunDurations.GetByMergeLevel(mergeLevel)));
            PlaySkillAnim();
            PlaySkillSound(null);
        }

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
            if (bullet is AllyBulletObject ally && ally.chainCount > 0) // (2026-12-12) 첫 타격 판정 = 튄 횟수 0 (스플래시로 맞은 적도 chainHitSet에 넣게 되어 Count로는 못 봄)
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
            // (2026-12-12 사용자) 스플래시로 맞은 적도 맞은 적으로 기록 → 돌이 튀어서 다시 때리지 않음 (한 번 때린 적은 또 안 때림)
            var hitSet = bullet is AllyBulletObject a ? a.chainHitSet : null;
            foreach (IHittable other in MinionEvolution.FindEnemies(owner, center, radius))
            {
                if (other == hit || (hitSet != null && hitSet.Contains(other)))
                    continue;
                MinionEvolution.DealDamage(owner, other, damage);
                hitSet?.Add(other);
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
        bounceBulletSpec = new BounceBulletSpec();
        skillTimer = 0f;
        base.InitMinion();
    }

    public override AllyBulletObject GetBullet()
    {
        bounceCount = bounceMinionData.bounceCounts.GetByMergeLevel(mergeLevel); // (2026-12-12 사용자) 머지 레벨별 튀는 횟수 (BounceMinionData.bounceCounts, 이전 3 고정)
        bounceBulletSpec.bounce = bounceCount;
        bounceBulletSpec.damage = AttackPower;
        bounceBulletSpec.multi = 1f - bounceMinionData.damageDecayPerHit;
        bounceBulletSpec.StartBulletSpec();

        AllyBulletObject bullet = bounceBulletSpec.Instantiate(this);
        if (bullet is BounceBulletObject stone)
        {
            stone.SetVisualScale(isEvolved ? EVOLVED_BULLET_SCALE : 1f);
            stone.SetSpeedMul(BULLET_SPEED_MUL);
        }
        return bullet;
    }
    const float EVOLVED_BULLET_SCALE = 1.2f; // (2026-12-12 사용자) 페블(진화) 돌 20% 크게
    const float BULLET_SPEED_MUL = 3f; // (2026-12-12 사용자) 돌 이동 속도 3배 (던지기·튀기·돌아오기). 처음엔 페블만 → 플릭도 느려서 어색하다고 둘 다


}