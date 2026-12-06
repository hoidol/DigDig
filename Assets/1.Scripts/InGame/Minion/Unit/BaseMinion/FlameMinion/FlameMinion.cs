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
    // (2026-12-01) 화상 초당 피해 = 현재 공격력(버프·강화 포함) × burnDpsRatio, 올림
    public float burnDPS => Mathf.Ceil(AttackPower * flameMinionData.burnDpsRatio);
    // (2026-12-05) 스킬 화상 = 시트 BaseSkillValues (시간 = 머지 레벨별, 초당 피해 = 공격력 × 비율)
    float skillBurnDuration => flameMinionData.skillBurnDurations.GetByMergeLevel(mergeLevel);
    float skillBurnDPS => Mathf.Ceil(AttackPower * flameMinionData.skillBurnDpsRatio);

    public override void Spawn(Vector2 pos, int lv)
    {
        flameMinionData = MinionManager.Instance.GetMinionData(key) as FlameMinionData;
        base.Spawn(pos,lv);

        flameBulletSpec = new FlameBulletSpec();
    }

    public override void InitMinion()
    {
        burnDuration = flameMinionData.burnDuration;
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
        if (IsBeingDragged) // 드래그 중엔 스킬 발동 안 함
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
        PlaySkillAnim();
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.Flame, transform.position);
        SoundManager.Play(SFXType.FlameSkill);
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
