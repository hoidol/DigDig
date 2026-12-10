using System.Collections.Generic;
using UnityEngine;

// [A] 버서커: 근접 공격(탄 없음, 2026-11-16) — 공격 사거리(AttackRange) 안 타겟을 공격 주기마다 바로 때림
// (2026-12-08 사용자) 공격 범위 안에서 적이 죽을 때마다 광분력 +1 → 광분력이 필요 처치 수(시트 BaseSkillCoolTime 15)만큼 차면 광분 발동 후 0
//   (이전: 처치마다 공속 중첩·쿨타임 15초로 광분 → 삭제). 진화(할키니)하면 같은 처치로 진화 스킬이 참 + 패시브 2기씩 동시 공격
// 타일 아이템: 적중형(치명타·둔화·스턴 등)은 타격마다 직접 적용(회전체 OrbitOrb와 같음), 발사형(연발 등)은 탄이 없어 적용 안 됨
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BerserkerMinion : Minion
{
    BerserkerMinionData berserkerMinionData;

    public int rage; // 광분력 (처치 수)

    // (2026-12-08 사용자 시트) 기본 스킬: 광분력이 다 차고 공격 범위에 적이 있으면 범위 안 모든 적 할퀴기 + 출혈
    //   출혈 = BLEED_DURATION(3)초 동안 1초마다(2026-12-10, 이전 0.5초), 총 피해 = 공격력 × bleedRatios(머지 레벨별, 시트 BaseSkillValues {0}) → 한 번 = 총 ÷ 3
    //   머리 위 바 = 광분력 / 필요 처치 수. 진화(할키니)하면 진화 스킬만. 브레이크타임엔 안 씀, 적이 없으면 찬 채로 대기
    const int FRENZY_MAX_TARGETS = 100;
    bool UseBaseSkill => evolution == null;
    int RageMax => berserkerMinionData != null ? berserkerMinionData.RageMax : BerserkerMinionData.DEFAULT_RAGE_MAX;
    public override float SkillProgress => Mathf.Clamp01((float)rage / RageMax);
    public override void FillSkillForTest() { rage = RageMax; }
    // (2026-12-05 사용자) 머리 위 글씨 "중첩 N" 삭제 → 중첩은 머리 위 바(SkillProgress)로만

    public override void Spawn(Vector2 pos, int lv)
    {
        berserkerMinionData = MinionManager.Instance.GetMinionData(key) as BerserkerMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        rage = 0;
        base.InitMinion();
    }

    public override AllyBulletObject GetBullet() => null; // 근접 공격 (Fire 재정의)

    // 근접 공격: 사거리 안 타겟을 바로 때림. 탄 수(다중 타겟 타일 등)만큼 서로 다른 타겟
    public override void Fire(Vector2 dir)
    {
        if (dir == Vector2.zero)
            return;

        // (2026-12-08 사용자 시트) 할키 = 범위 안 적 baseTargets(2)기씩 동시, 할키니(진화) 패시브 = 1 + extraTargets(2) = 3기씩
        int perAttack = EvolutionAbility is BerserkerEvolution be ? 1 + be.ExtraTargets
            : berserkerMinionData != null ? berserkerMinionData.baseTargets : 2;
        int count = Mathf.Max(ShootCount, perAttack) + shotModifier.RollBonusShootCount();
        List<Transform> targets = count > 1 ? FindTargets(count) : new List<Transform> { targetTr };
        bool hit = false;
        foreach (Transform target in targets)
        {
            if (target == null || !target.TryGetComponent(out IHittable hittable))
                continue;
            MeleeHit(hittable, ((Vector2)(target.position - transform.position)).normalized);
            hit = true;
        }
        if (hit)
            attackTimer = 0;
    }

    // 공통 공격 소리 대신 근접 타격 소리 (공격 성공 시 Minion.Update가 1번 부름)
    public override void PlayAttackSound() => SoundManager.Play(SFXType.BerserkerHit);

    // (2026-12-05 사용자) 기본 공격 = 할퀴기 이펙트 Resources/Effect/ClawEffect (EffectType.Claw, 모양·속도는 프리팹 인스펙터 ClawEffect)
    //   EffectMaker에서 고른 1번(흰 손톱 + 흐린 붉은 잔상)을 2배 빠르게. 때릴 때마다 기울기 좌우 번갈아, 치명타면 X자 + 1.25배
    const float CLAW_CRIT_SCALE = 1.25f;
    bool clawFlip; // 때릴 때마다 기울기 방향을 번갈아 (같은 모양 반복 방지)

    void MeleeHit(IHittable hittable, Vector2 dir)
    {
        TileRune tileRune = shotModifier.tileRune;
        AllyUnitDamageData damageData = new AllyUnitDamageData();
        damageData.Init(this); // 치명타 확률(설의 버프 등) 반영
        damageData.damage = AttackPower;
        damageData.attackType = AttackType;
        if (tileRune != null)
            tileRune.ModifyDamageData(damageData);
        AccumulateDamage(damageData.damage);
        hittable.TakeDamage(damageData);
        PlayClawFx(Enemy.GetHitPosition(hittable), dir, damageData.lastHitCrit);
        IBulletBehavior hitBehavior = tileRune != null ? tileRune.HitBehavior : null; // 확률형은 읽을 때 판정하므로 한 번만 읽음
        if (hitBehavior != null)
            hitBehavior.OnHit(null, hittable, new RaycastHit2D(), dir);
    }

    void PlayClawFx(Vector2 pos, Vector2 dir, bool crit)
    {
        clawFlip = !clawFlip;
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.Claw) is ClawEffect claw)
            claw.PlayClaw(pos, dir, clawFlip, crit, crit ? CLAW_CRIT_SCALE : 1f);
    }

    public override void OnEnable()
    {
        base.OnEnable();
        GameEventBus.Subscribe<EnemyDeadEvent>(OnEnemyDeadEvent);
    }

    public override void OnDisable()
    {
        base.OnDisable();
        GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDeadEvent);
    }

    void OnEnemyDeadEvent(EnemyDeadEvent e) => TryAddRage(e.enemy);

    public override HitFxStyle HitFxStyle => HitFxStyle.None; // 할퀴기만 (공용 적중·폭발 없음)
    public override bool IsMelee => true; // (2026-11-16) 근접 공격 (탄 없음)

    // (2026-12-04) 처치 판정 = 적 몸통(충돌 범위) 기준 + 내가 마무리한 적은 항상 (타겟 찾기·타격과 같은 기준)
    //   이전: 적 중심이 사거리 안일 때만 → 몸통 끝을 때려 잡은 적이 대부분 빠져 중첩이 거의 안 쌓였음 (Wave 1 직접 처치 20 → 중첩 1)
    void TryAddRage(Enemy enemy)
    {
        if (berserkerMinionData == null || enemy == null || enemy.CurHp > 0) // Spawn 전 / 경로 끝 도착은 안 셈
            return;
        bool killedByMe = ReferenceEquals(enemy.LastAttacker, this);
        Vector2 body = enemy.ClosestBodyPoint(transform.position); // 이벤트는 충돌체를 끄기 전에 옴
        if (!killedByMe && ((Vector2)transform.position - body).sqrMagnitude > AttackRange * AttackRange)
            return;

        if (EvolutionAbility is BerserkerEvolution be)
        {
            be.AddCharge(1f); // 진화 스킬은 처치로 참
            return;
        }
        if (!UseBaseSkill || rage >= RageMax)
            return;
        rage++;
    }

    public override void Update()
    {
        base.Update();
        UpdateFrenzy();
    }

    void UpdateFrenzy()
    {
        if (!UseBaseSkill || berserkerMinionData == null || IsBeingDragged || rage < RageMax)
            return;
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return;
        List<Transform> targets = FindFrenzyTargets();
        if (targets.Count == 0) // 적이 없으면 찬 채로 대기
            return;
        rage = 0;
        float total = AttackPower * berserkerMinionData.bleedRatios.GetByMergeLevel(mergeLevel);
        float ticks = BerserkerMinionData.BLEED_DURATION / StackDotEffect.TICK_INTERVAL;
        float perTick = Mathf.Max(1f, Mathf.Ceil(total / Mathf.Max(1f, ticks)));
        foreach (Transform target in targets)
        {
            if (target == null || !target.TryGetComponent(out IHittable hittable))
                continue;
            Vector2 dir = ((Vector2)(target.position - transform.position)).normalized;
            PlayClawFx(Enemy.GetHitPosition(hittable), dir, true);
            MinionEvolution.ApplyStatus(hittable, new BleedEffect(BerserkerMinionData.BLEED_DURATION, perTick, this));
        }
        PlaySkillAnim();
        PlayAttackAnim();
        SoundManager.Play(SFXType.BerserkerHit);
        StartCoroutine(SkillFrenzyFx());
    }

    // (2026-12-09 사용자 확정) 광분 스킬 = 할퀴기(ClawEffect) 8개를 미니언 주변 반경 1 안에 흩뿌림 × 2번 (EffectMaker 할키 5번 후보)
    public const int CLAW_BURST_COUNT = 8;
    public const float CLAW_BURST_RADIUS = 1f;
    public const float CLAW_BURST_SCALE = 0.85f;
    public const float SKILL_FX_GAP = 0.2f; // 두 번째까지 간격

    System.Collections.IEnumerator SkillFrenzyFx()
    {
        PlayClawBurst(transform.position, CLAW_BURST_COUNT, CLAW_BURST_RADIUS, CLAW_BURST_SCALE);
        yield return new WaitForSeconds(SKILL_FX_GAP);
        PlayClawBurst(transform.position, CLAW_BURST_COUNT, CLAW_BURST_RADIUS, CLAW_BURST_SCALE);
    }

    // 할퀴기 count개를 center 반경 radius 안 아무 곳·아무 방향으로 (그림만, 할키 광분 스킬·할키니 진화 공용)
    public static void PlayClawBurst(Vector2 center, int count, float radius, float scale)
    {
        if (EffectManager.Instance == null)
            return;
        for (int i = 0; i < count; i++)
        {
            if (!(EffectManager.Instance.GetEffect(EffectType.Claw) is ClawEffect claw))
                return;
            Vector2 p = center + Mathf.Sqrt(Random.value) * radius * Random.insideUnitCircle.normalized;
            claw.PlayClaw(p, Random.insideUnitCircle, Random.value < 0.5f, false, scale);
        }
    }

    List<Transform> FindFrenzyTargets()
    {
        var list = InGameUtil.FindTargets(transform.position, AttackRange, targetLayerMask, findTargetType, FRENZY_MAX_TARGETS);
        return list ?? new List<Transform>();
    }
}
