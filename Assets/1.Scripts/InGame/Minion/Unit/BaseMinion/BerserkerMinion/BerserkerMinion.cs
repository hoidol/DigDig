using System.Collections.Generic;
using UnityEngine;

// [A] 버서커: 근접 공격(탄 없음, 2026-11-16) — 공격 사거리(AttackRange) 안 타겟을 공격 주기마다 바로 때림
// 사거리(AttackRange) 안에서 적이 죽을 때마다 공속 중첩 (최대 maxStack). 처치 감지 범위 = 공격 사거리 (따로 없음)
// 공속 = 기본(버프 포함) × (1 + stack × attackSpeedPerStack). 마지막 처치 후 stackDuration 지나면 중첩 초기화
// 타일 아이템: 적중형(치명타·둔화·스턴 등)은 타격마다 직접 적용(회전체 OrbitOrb와 같음), 발사형(연발 등)은 탄이 없어 적용 안 됨
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BerserkerMinion : Minion
{
    BerserkerMinionData berserkerMinionData;

    public float attackSpeedPerStack;
    public int maxStack;
    public float stackDuration;

    public int stack;
    public float stackTimer;

    // (2026-12-05 사용자) 기본 스킬 광분: 쿨타임이 차고 공격 범위에 적이 있으면 frenzyDuration초 동안 0.5초마다 범위 안 모든 적 할퀴기 (공격력 × frenzyDamageRatio)
    //   머리 위 바 = 광분 쿨타임 (이전: 중첩 비율), 광분 중엔 쿨타임 멈춤 + 바 숨김. 진화(할키니)하면 진화 스킬만. 브레이크타임엔 안 씀
    const int FRENZY_MAX_TARGETS = 100;
    float skillTimer;
    float frenzyTimer, frenzyTickTimer;
    bool UseBaseSkill => evolution == null;
    float SkillCooltime => berserkerMinionData != null ? berserkerMinionData.SkillCooltime : BerserkerMinionData.DEFAULT_SKILL_COOLTIME;
    public bool IsFrenzy => frenzyTimer > 0f;
    public override float SkillProgress => IsFrenzy ? 0f : Mathf.Clamp01(skillTimer / SkillCooltime);
    public override bool IsSkillRunning => IsFrenzy;
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }
    // (2026-12-05 사용자) 머리 위 글씨 "중첩 N" 삭제 → 중첩은 머리 위 바(SkillProgress)로만

    public override void Spawn(Vector2 pos, int lv)
    {
        berserkerMinionData = MinionManager.Instance.GetMinionData(key) as BerserkerMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        attackSpeedPerStack = berserkerMinionData.attackSpeedPerStacks.GetByMergeLevel(mergeLevel);
        maxStack = berserkerMinionData.maxStack;
        stackDuration = berserkerMinionData.stackDuration;
        stack = 0;
        stackTimer = 0;
        skillTimer = 0;
        frenzyTimer = 0;
        base.InitMinion();
    }

    // 중첩은 버프까지 반영된 값에 곱함 (중첩이 바뀔 때마다 UpdateMinion으로 다시 계산)
    public override void UpdateMinion()
    {
        base.UpdateMinion();
        statDic[StatType.AttackSpeed] *= 1f + stack * attackSpeedPerStack;
    }

    public override AllyBulletObject GetBullet() => null; // 근접 공격 (Fire 재정의)

    // 근접 공격: 사거리 안 타겟을 바로 때림. 탄 수(다중 타겟 타일 등)만큼 서로 다른 타겟
    public override void Fire(Vector2 dir)
    {
        if (dir == Vector2.zero)
            return;

        int count = ShootCount + shotModifier.bonusShootCount;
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

    void OnEnemyDeadEvent(EnemyDeadEvent e) => TryAddStack(e.enemy);

    public override HitFxStyle HitFxStyle => HitFxStyle.None; // 할퀴기만 (공용 적중·폭발 없음)
    public override bool IsMelee => true; // (2026-11-16) 근접 공격 (탄 없음)

    // (2026-12-04) 처치 판정 = 적 몸통(충돌 범위) 기준 + 내가 마무리한 적은 항상 (타겟 찾기·타격과 같은 기준)
    //   이전: 적 중심이 사거리 안일 때만 → 몸통 끝을 때려 잡은 적이 대부분 빠져 중첩이 거의 안 쌓였음 (Wave 1 직접 처치 20 → 중첩 1)
    void TryAddStack(Enemy enemy)
    {
        if (berserkerMinionData == null || enemy == null || enemy.CurHp > 0) // Spawn 전 / 경로 끝 도착은 안 셈
            return;
        bool killedByMe = ReferenceEquals(enemy.LastAttacker, this);
        Vector2 body = enemy.ClosestBodyPoint(transform.position); // 이벤트는 충돌체를 끄기 전에 옴
        if (!killedByMe && ((Vector2)transform.position - body).sqrMagnitude > AttackRange * AttackRange)
            return;

        stackTimer = stackDuration; // 최대 중첩이어도 유지 시간은 갱신
        if (stack >= maxStack)
            return;

        stack++;
        UpdateMinion();
    }

    public override void Update()
    {
        base.Update();
        UpdateFrenzy();
        if (stack > 0)
        {
            stackTimer -= Time.deltaTime;
            if (stackTimer <= 0)
            {
                stack = 0;
                UpdateMinion();
            }
        }
    }

    void UpdateFrenzy()
    {
        if (!UseBaseSkill || berserkerMinionData == null || IsBeingDragged)
            return;
        if (IsFrenzy)
        {
            frenzyTimer -= SkillDeltaTime;
            frenzyTickTimer -= SkillDeltaTime;
            if (frenzyTickTimer <= 0f)
            {
                frenzyTickTimer += BerserkerMinionData.FRENZY_TICK;
                FrenzyTick();
            }
            return;
        }
        if (skillTimer < SkillCooltime)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return;
        if (FindFrenzyTargets().Count == 0) // 적이 없으면 찬 채로 대기
            return;
        skillTimer = 0;
        frenzyTimer = berserkerMinionData.frenzyDurations.GetByMergeLevel(mergeLevel);
        frenzyTickTimer = 0f; // 발동 즉시 첫 타격
        PlaySkillAnim();
        PlayPowerUpEffect(frenzyTimer);
    }

    List<Transform> FindFrenzyTargets()
    {
        var list = InGameUtil.FindTargets(transform.position, AttackRange, targetLayerMask, findTargetType, FRENZY_MAX_TARGETS);
        return list ?? new List<Transform>();
    }

    void FrenzyTick()
    {
        float damage = AttackPower * berserkerMinionData.frenzyDamageRatio;
        foreach (Transform target in FindFrenzyTargets())
        {
            if (target == null || !target.TryGetComponent(out IHittable hittable))
                continue;
            Vector2 dir = ((Vector2)(target.position - transform.position)).normalized;
            AllyUnitDamageData damageData = new AllyUnitDamageData();
            damageData.Init(this);
            damageData.damage = damage;
            damageData.attackType = AttackType;
            AccumulateDamage(damageData.damage);
            hittable.TakeDamage(damageData);
            PlayClawFx(Enemy.GetHitPosition(hittable), dir, damageData.lastHitCrit);
        }
        PlayAttackAnim();
    }
}
