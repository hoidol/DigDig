using UnityEngine;

// 스킬(2026-11-15): SKILL_COOLTIME초마다 공격 사거리 안 적 전부에게 화상 (쿨타임이 차면 적이 없어도 바로 발동)
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class FlameMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.None; // (2026-12-05 사용자) 적중 이펙트 = 스파크 없음
    public const float SKILL_COOLTIME = 8f; // 시트 SkillCoolTime이 비었을 때 (2026-12-05 쿨타임 = 시트)
    float SkillCooltime => flameMinionData != null ? flameMinionData.GetSkillCooltime(SKILL_COOLTIME) : SKILL_COOLTIME;
    const int SKILL_MAX_TARGETS = 100; // "주변 전체" (FindTargets가 개수만큼 공간을 미리 잡아서 상한)
    float flameSkillTimer;
    public override float SkillProgress => Mathf.Clamp01(flameSkillTimer / SkillCooltime);
    public override void FillSkillForTest() { flameSkillTimer = SkillCooltime; }

    FlameBulletSpec flameBulletSpec;
    public FlameMinionData flameMinionData;
    public float burnDuration;
    // (2026-12-10 사용자) 화상 = 1초마다 1번(초당), 한 번 피해 = 현재 공격력(버프·강화 포함) × burnDpsRatio(시트 Values {1}, 0.4 = 40%), 1보다 작으면 1
    //   (이전 2026-12-07: 0.5초마다 같은 값 = 설명의 2배)
    public static float BurnTickDamage(float attackPower, float ratio) => Mathf.Max(1f, Mathf.Floor(attackPower * ratio));
    public float burnTickDamage => BurnTickDamage(AttackPower, flameMinionData.burnDpsRatio);
    public float burnDPS => burnTickDamage / StackDotEffect.TICK_INTERVAL;
    // (2026-12-05) 스킬 화상 = 시트 BaseSkillValues (시간 = 머지 레벨별, 1초마다 공격력 × 비율, 기본 화상과 같은 규칙)
    float skillBurnDuration => flameMinionData.skillBurnDurations.GetByMergeLevel(mergeLevel);
    float skillBurnDPS => BurnTickDamage(AttackPower, flameMinionData.skillBurnDpsRatio) / StackDotEffect.TICK_INTERVAL;

    public override void Spawn(Vector2 pos, int lv)
    {
        flameMinionData = MinionManager.Instance.GetMinionData(key) as FlameMinionData;
        base.Spawn(pos,lv);

        flameBulletSpec = new FlameBulletSpec();
    }

    public override void InitMinion()
    {
        burnDuration = flameMinionData.burnDurations.GetByMergeLevel(mergeLevel);
        flameSkillTimer = 0;

        base.InitMinion();
    }

    public override AllyBulletObject GetBullet()
    {
        // 탄 피해량은 스펙 damage에서 가져옴 (Shoot의 damage 인자는 탄 피해에 안 쓰임) → 안 넣으면 0이라 최소 피해 1만 들어감
        flameBulletSpec.damage = AttackPower;
        flameBulletSpec.burnDuration = burnDuration;
        flameBulletSpec.burnDPS = burnDPS;
        flameBulletSpec.StartBulletSpec();
        return flameBulletSpec.Instantiate(this);
    }

    public override void Update()
    {
        base.Update();
        // (2026-12-08) 진화(마그미)하면 기본 스킬 대신 진화 스킬(마그마 길)만
        if (IsBeingDragged || evolution != null) // 드래그 중엔 스킬 발동 안 함
            return;
        UpdateFlameSkill();
    }

    void UpdateFlameSkill()
    {
        if (flameSkillTimer < SkillCooltime)
        {
            flameSkillTimer += SkillDeltaTime;
            return;
        }
        // 쿨타임이 차면 적이 없어도 바로 발동 (대기 없음)
        flameSkillTimer = 0;
        NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
        PlaySkillAnim();
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.Flame, transform.position);
        PlaySkillSound(SFXType.FlameSkill); // (2026-12-11) 데이터 skillSfx 우선
        var targets = InGameUtil.FindTargets(transform.position, AttackRange, targetLayerMask, findTargetType, SKILL_MAX_TARGETS);
        if (targets == null)
            return;
        foreach (Transform target in targets)
        {
            if (target != null && target.TryGetComponent(out StatusEffectHandler handler))
                handler.Apply(new FlameEffect(skillBurnDuration, skillBurnDPS, this));
        }
    }
}
