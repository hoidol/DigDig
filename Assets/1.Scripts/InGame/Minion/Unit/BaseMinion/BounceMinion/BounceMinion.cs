using UnityEngine;

// (2026-12-03 사용자) 기본 스킬 없음 (이전 2026-11-15: 8초마다 3방향 도탄 원형 발사, MinionData.csv HasSkill FALSE)
// 기본 탄 = (2026-12-10 사용자) 물수제비 (SkipBehavior + BounceBulletObject: 맞으면 날아가던 방향 앞으로 통통 3번 튐)
//   (2026-12-15 사용자) 제어형: 맞은 적마다 슬로우 (첫 타격 30%, 튕길 때마다 약해짐, BounceSlowOnHit). 이전 첫 타격 스플래시 피해는 삭제
// (이전: 연쇄 바운드 BounceBehavior = 주변 가장 가까운 다른 적을 쫓아가 타격 → 전디와 겹쳐서 변경)
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BounceMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.BounceRing; // (2026-12-09 사용자) 적중 = 아주 작은 흰 고리 하나 (파동 느낌), 폭발 없음

    // (2026-12-09 사용자) 첫 타격(튕기기 전)에 맞은 적 = 흰 고리 + 초록 고리, 이후 튕겨서 맞은 적 = 흰 고리만
    public static readonly Color FIRST_HIT_RING_COLOR = new Color(0.5f, 1f, 0.55f, 1f);
    public const float FIRST_HIT_RING_SCALE = 1.5f;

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
            NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
            bullet.AddBehavior(new StunOnHitBehavior(bounceMinionData.skillStunDurations.GetByMergeLevel(mergeLevel)));
            PlaySkillAnim();
            PlaySkillSound(null);
        }

        if (bounceMinionData != null)
            bullet.AddBehavior(new BounceSlowOnHit(bounceMinionData, mergeLevel));
    }

    // (2026-12-15 사용자) 맞은 적마다 슬로우: hitIndex번째 타격 = 첫 타격 슬로우 - 감소 × hitIndex (BounceMinionData.GetSlowAmount)
    //   첫 타격 = 흰 고리 + 초록 고리 (2026-12-09)
    class BounceSlowOnHit : IBulletBehavior
    {
        readonly BounceMinionData data;
        readonly int mergeLv;
        public BounceSlowOnHit(BounceMinionData data, int mergeLv) { this.data = data; this.mergeLv = mergeLv; }
        public int ApplyOrder => 0; // SkipBehavior(5)보다 먼저 = chainCount가 아직 이번 타격 전 값
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            int hitIndex = bullet is AllyBulletObject ally ? ally.chainCount : 0;
            if (hit != null && hit.Transform != null && EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.MinionBounceHit))
            {
                // (2026-12-22 사용자) 돌이 맞고 튕길 때 이펙트 (맞을 때마다)
                Vector2 pos = hit is Enemy he ? (Vector2)he.HitPosition : (Vector2)hit.Transform.position;
                EffectManager.Instance.Play(EffectType.MinionBounceHit, pos);
            }
            if (hitIndex == 0 && hit != null && hit.Transform != null && EffectManager.Instance != null)
            {
                Vector2 ringPos = hit is Enemy e0 ? (Vector2)e0.HitPosition : (Vector2)hit.Transform.position;
                EffectManager.Instance.Play(EffectType.BounceHit, ringPos, FIRST_HIT_RING_SCALE, FIRST_HIT_RING_COLOR);
            }
            float slow = data.GetSlowAmount(mergeLv, hitIndex);
            if (slow > 0f && hit is Enemy enemy)
            {
                var handler = enemy.GetComponent<StatusEffectHandler>();
                if (handler != null)
                    handler.Apply(new FixedSlowEffect(data.slowDurations.GetByMergeLevel(mergeLv), Mathf.Clamp01(1f - slow)));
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
        bounceBulletSpec.multi = 1f - bounceMinionData.damageDecayPerHits.GetByMergeLevel(mergeLevel); // (2026-12-15) 머지 레벨별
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