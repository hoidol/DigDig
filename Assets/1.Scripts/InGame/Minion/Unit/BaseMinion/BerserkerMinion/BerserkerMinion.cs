using System.Collections.Generic;
using UnityEngine;

// [A] 버서커: 근접 공격(탄 없음, 2026-11-16) — 공격 사거리(AttackRange) 안 타겟을 공격 주기마다 바로 때림
// (2026-12-11 사용자) 처치 중첩(광분력) 삭제 → 기본 스킬(광분)은 시트 BaseSkillCoolTime초마다, 진화 스킬은 EvolutionCooltime초마다 (시간으로 참)
//   기본 공격이 맞을 때마다 10% 확률로 출혈 (시트 Values: {0}초 동안 초당 공격력 × {1})
//   (이전 2026-12-08: 공격 범위 안 처치마다 광분력 +1 → 필요 처치 수가 차면 광분)
// 타일 아이템: 적중형(치명타·둔화·스턴 등)은 타격마다 직접 적용(회전체 OrbitOrb와 같음), 발사형(연발 등)은 탄이 없어 적용 안 됨
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BerserkerMinion : Minion
{
    BerserkerMinionData berserkerMinionData;

    float skillTimer;

    // (2026-12-11 사용자) 기본 스킬: 쿨타임(시트 BaseSkillCoolTime)이 차고 공격 범위에 적이 있으면 범위 안 모든 적 할퀴기 + 출혈
    //   출혈 = BLEED_DURATION(3)초 동안 1초마다, 총 피해 = 공격력 × bleedRatios(머지 레벨별, 시트 BaseSkillValues {0}) → 한 번 = 총 ÷ 3
    //   머리 위 바 = 쿨타임 진행. 진화(할키니)하면 진화 스킬만. 브레이크타임엔 안 씀, 적이 없으면 찬 채로 대기
    const int FRENZY_MAX_TARGETS = 100;
    bool UseBaseSkill => evolution == null;
    float SkillCooltime => berserkerMinionData != null ? berserkerMinionData.SkillCooltime : BerserkerMinionData.DEFAULT_SKILL_COOLTIME;
    public override float SkillProgress => Mathf.Clamp01(skillTimer / SkillCooltime);
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }
    // (2026-12-05 사용자) 머리 위 글씨 "중첩 N" 삭제 → 중첩은 머리 위 바(SkillProgress)로만

    public override void Spawn(Vector2 pos, int lv)
    {
        berserkerMinionData = MinionManager.Instance.GetMinionData(key) as BerserkerMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        skillTimer = 0;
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
    public override void PlayAttackSound() // (2026-12-11) 데이터에 공격 소리가 있으면 그것 (Sound Picker 미니언 칸), 없으면 BerserkerHit
    {
        if (HasAttackSfxClip)
            base.PlayAttackSound();
        else
            SoundManager.Play(SFXType.BerserkerHit);
    }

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
        TryHitBleed(hittable);
        IBulletBehavior hitBehavior = tileRune != null ? tileRune.HitBehavior : null; // 확률형은 읽을 때 판정하므로 한 번만 읽음
        if (hitBehavior != null)
            hitBehavior.OnHit(null, hittable, new RaycastHit2D(), dir);
    }

    // (2026-12-11 사용자 시트) 기본 공격 확률 출혈: BLEED_CHANCE(10%)로 hitBleedDurations초 동안 초당 공격력 × hitBleedRatios (머지 레벨별)
    void TryHitBleed(IHittable hittable)
    {
        if (berserkerMinionData == null || Random.value >= BerserkerMinionData.BLEED_CHANCE)
            return;
        float duration = berserkerMinionData.hitBleedDurations.GetByMergeLevel(mergeLevel);
        float perTick = Mathf.Max(1f, Mathf.Ceil(AttackPower * berserkerMinionData.hitBleedRatios.GetByMergeLevel(mergeLevel)));
        if (duration > 0f)
            MinionEvolution.ApplyStatus(hittable, new BleedEffect(duration, perTick, this));
    }

    // (2026-12-12 사용자) 잘 안 보여서: 기본 공격 할퀴기 1.5배 / 진화(피스트) 1.8배 + 진한 색 (진한 빨강 손톱 + 짙은 잔상)
    const float CLAW_SCALE = 1.5f;
    const float CLAW_SCALE_EVOLVED = 1.8f;
    static readonly Color EVOLVED_CLAW_COLOR = new Color(1f, 0.32f, 0.22f, 1f);
    static readonly Color EVOLVED_CLAW_TRAIL = new Color(0.75f, 0.02f, 0.02f, 0.9f);

    void PlayClawFx(Vector2 pos, Vector2 dir, bool crit)
    {
        clawFlip = !clawFlip;
        if (EffectManager.Instance == null || !(EffectManager.Instance.GetEffect(EffectType.Claw) is ClawEffect claw))
            return;
        float scale = (isEvolved ? CLAW_SCALE_EVOLVED : CLAW_SCALE) * (crit ? CLAW_CRIT_SCALE : 1f);
        if (isEvolved)
            claw.PlayClaw(pos, dir, clawFlip, crit, scale, EVOLVED_CLAW_COLOR, EVOLVED_CLAW_TRAIL);
        else
            claw.PlayClaw(pos, dir, clawFlip, crit, scale);
    }

    public override HitFxStyle HitFxStyle => HitFxStyle.None; // 할퀴기만 (공용 적중·폭발 없음)
    public override bool IsMelee => true; // (2026-11-16) 근접 공격 (탄 없음)

    public override void Update()
    {
        base.Update();
        UpdateFrenzy();
    }

    void UpdateFrenzy()
    {
        if (!UseBaseSkill || berserkerMinionData == null || IsBeingDragged)
            return;
        if (skillTimer < SkillCooltime)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return;
        List<Transform> targets = FindFrenzyTargets();
        if (targets.Count == 0) // 적이 없으면 찬 채로 대기
            return;
        skillTimer = 0;
        NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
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
        PlaySkillSound(SFXType.BerserkerHit); // (2026-12-11) 데이터 skillSfx 우선
        StartCoroutine(SkillFrenzyFx());
    }

    // (2026-12-09 사용자 확정) 광분 스킬 = 할퀴기(ClawEffect) 8개를 미니언 주변 반경 1 안에 흩뿌림 × 2번 (EffectMaker 할키 5번 후보)
    public const int CLAW_BURST_COUNT = 12; // (2026-12-12 사용자) 1.5배 (이전 8)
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
