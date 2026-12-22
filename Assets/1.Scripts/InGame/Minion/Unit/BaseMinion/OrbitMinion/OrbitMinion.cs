using UnityEngine;

//플레이어가 공격하면 같이 방향으로 쏨
//충돌 안하게 하자
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class OrbitMinion : Minion, IRotationDirectionUnit
{
    // (2026-12-05 사용자) 적중 이펙트 = 파편만 → (2026-12-22 사용자) 회전체 부딪힘 이펙트(MinionOrbitHit)가 있으면 그것
    public override HitFxStyle HitFxStyle => EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.MinionOrbitHit) ? HitFxStyle.OrbitHit : HitFxStyle.Debris;

    // 회전 방향 설정 (설정 버튼). 타겟을 노리지 않으므로 타겟 방식 버튼은 숨김
    public RotationDirection RotationDirection => orbitMachine.rotationDirection;
    public void SetRotationDirection(RotationDirection direction) => orbitMachine.rotationDirection = direction;
    public override bool UseFindTarget => false;
    public const RotationDirection DEFAULT_ROTATION = RotationDirection.Clockwise; // (2026-12-06 사용자, 이전 반시계)

    public OrbitMachine orbitMachine;
    public OrbitMinionData orbitMinionData;
    public int orbitCount;
    public float rotationSpeed;
    public float radius; // (2026-11-30) = 공격 범위 AttackRange (MinionData.csv, 사거리 버프·강화 카드 반영)

    public override void Spawn(Vector2 pos, int lv)
    {
        orbitMinionData = MinionManager.Instance.GetMinionData(key) as OrbitMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        orbitCount = orbitMinionData.orbitCount.GetByMergeLevel(mergeLevel);
        EndSkill();
        skillTimer = 0f;

        base.InitMinion();

        //회전 머신 설정
        orbitMachine.damage = AttackPower;
        orbitMachine.attackType = AttackType;
        orbitMachine.owner = this;
        orbitMachine.rotationDirection = DEFAULT_ROTATION; // (2026-12-06 사용자) 도나 기본 회전 = 시계 방향

        Debug.Log($"OrbitMinion InitMinion() {key} MergeLevel {mergeLevel} AttackPower {AttackPower}");
        for (int i = 0; i < orbitCount; i++)
            orbitMachine.AddOrbit();
    }

    // ── (2026-12-11 사용자 시트) 기본 스킬: 쿨타임마다 skillDurations초 동안 회전체 하나가 50% 슬로우 (진화하면 진화 스킬만) ──
    // (2026-12-11 사용자) 스킬 회전체 = 기존 남색보다 더 어둡게 + 각인 아이콘(OrbitOrb.slowSkillIcon = PictoIcon/stun, 아이콘 색은 프리팹에서 회전체보다 조금 밝은 남색) + 일반 회전체보다 15% 크게
    //   (2026-12-12) 모양 바꾸기 = OrbitOrb.SetSkillLook (진화 스킬은 모든 회전체, OrbitEvolution)
    float skillTimer;
    float skillLeft;               // 남은 스킬 시간 (> 0 = 발동 중)
    OrbitOrb skillOrb;
    SkillSlow skillSlow;
    bool UseBaseSkill => evolution == null;
    float SkillCooltime => orbitMinionData != null ? orbitMinionData.SkillCooltime : OrbitMinionData.DEFAULT_SKILL_COOLTIME;
    public override float SkillProgress => skillLeft > 0f ? 1f : Mathf.Clamp01(skillTimer / SkillCooltime);
    public override bool IsSkillRunning => skillLeft > 0f;
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }

    // (2026-12-17 사용자) 회전체 하나의 공격 간격(초): 한 번 맞히면 이 시간 동안 그 회전체는 어떤 적도 안 맞힘 (이전: 같은 적만 0.5초, 닿을 때만)
    //   이클립스(진화)는 OrbitEvolutionConfig.orbHitInterval (기본 같은 값)
    public const float ORB_HIT_INTERVAL = 0.1f; // (2026-12-17 사용자) 0.2 → 0.1

    public override void Update()
    {
        base.Update();
        if (orbitMachine != null && !isEvolved) // 진화(이클립스)는 OrbitEvolution이 넣음
            foreach (OrbitOrb orb in orbitMachine.orbitOrbs)
                if (orb != null)
                    orb.orbHitInterval = ORB_HIT_INTERVAL;
        if (skillLeft > 0f)
        {
            skillLeft -= Time.deltaTime;
            if (skillLeft <= 0f || !UseBaseSkill || skillOrb == null || !skillOrb.gameObject.activeInHierarchy)
                EndSkill();
            return;
        }
        if (!UseBaseSkill || IsBeingDragged || orbitMinionData == null || !orbitMinionData.hasSkill)
            return;
        if (skillTimer < SkillCooltime)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return;
        StartSkill();
    }

    void StartSkill()
    {
        if (orbitMachine == null || orbitMachine.orbitOrbs.Count == 0)
            return;
        skillTimer = 0f;
        NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
        skillLeft = orbitMinionData.skillDurations.GetByMergeLevel(mergeLevel);
        skillOrb = orbitMachine.orbitOrbs[0];
        skillSlow ??= new SkillSlow();
        skillOrb.AddBulletBehaviour(skillSlow);
        skillOrb.SetSkillLook(true);
        PlaySkillSound(null);
    }

    void EndSkill()
    {
        skillLeft = 0f;
        if (skillOrb != null)
        {
            skillOrb.bulletBehaviors.Remove(skillSlow);
            skillOrb.SetSkillLook(false);
        }
        skillOrb = null;
    }

    public override void OnDisable()
    {
        EndSkill();
        base.OnDisable();
    }

    class SkillSlow : IBulletBehavior
    {
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (hit != null)
                MinionEvolution.ApplyStatus(hit, new FixedSlowEffect(OrbitMinionData.SKILL_SLOW_HIT_DURATION, 1f - OrbitMinionData.SKILL_SLOW_AMOUNT));
            return true;
        }
    }

    public override void StartDrag()
    {
        base.StartDrag();
        orbitMachine.gameObject.SetActive(false);
    }
    public override void EndDrag(Tile t)
    {
        base.EndDrag(t);
        orbitMachine.gameObject.SetActive(true);
    }

    public override void UpdateMinion()
    {
        base.UpdateMinion();
        orbitMachine.damage = AttackPower;
        // 회전 속도 = 공속 (버프 반영 후 값). 공격 타이머와 같은 기준: AttackSpeed가 ATTACK_SPEED_PER_SECOND일 때 orbitRotationSpeed
        rotationSpeed = orbitMinionData.orbitRotationSpeed * AttackSpeed / GameSetting.ATTACK_SPEED_PER_SECOND;
        orbitMachine.rotationSpeed = rotationSpeed;
        // 회전 반경 = 공격 범위 (버프 반영 후 값)
        radius = AttackRange;
        orbitMachine.SetRadius(radius);
        Debug.Log($"OrbitMinion UpdateMinion() {key} MergeLevel {mergeLevel} AttackPower {AttackPower}");
        orbitMachine.UpdateOrbitMachine();
    }
    // 발사 없음. 타이머만 리셋 (안 하면 attackTimer가 1 이상으로 남아 매 프레임 타겟을 찾음)
    public override void Fire(Vector2 dir)
    {
        attackTimer = 0;
    }

    public override AllyBulletObject GetBullet()
    {
        return null;
    }
}