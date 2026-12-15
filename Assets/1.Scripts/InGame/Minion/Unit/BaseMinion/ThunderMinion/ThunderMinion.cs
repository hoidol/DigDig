using System.Collections.Generic;
using UnityEngine;

// 천둥 슬라임: 타겟 위치에 낙뢰를 떨어뜨려 주변 범위 피해 (탄이 날아가지 않음)
// 낙뢰 범위는 머지 레벨로 커짐 (ThunderMinionData.strikeRadiuses)
// (2026-11-26) 진화 = ThunderEvolution (구름 3개 번개, MinionEvolutionSetting.thunder). 예전 [각성] 감속 삭제
// (2026-12-05 사용자) 기본 스킬: 시트 SkillCoolTime초마다 공격 범위 안 가까운 적 skillTargetCounts기(머지 레벨별 2·2·3·3·5)에게 번개 + skillStunDuration초 스턴
//   (엘리트·보스 절반 = StunEffect 기본), 적이 없으면 찬 채로 대기, 브레이크타임엔 안 씀. 진화(묵묵천천)하면 기본 스킬 대신 진화 스킬만
public class ThunderMinion : Minion
{
    float skillTimer;
    float SkillCooltime => thunderMinionData != null ? thunderMinionData.SkillCooltime : ThunderMinionData.DEFAULT_SKILL_COOLTIME;
    bool UseBaseSkill => evolution == null;
    public int skillTargetCount;

    public override float SkillProgress => Mathf.Clamp01(skillTimer / SkillCooltime);
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }

    ThunderMinionData thunderMinionData;
    ThunderBulletSpec thunderBulletSpec;
    public float strikeRadius;
    public int maxHitCount;

    public override void Spawn(Vector2 pos, int lv)
    {
        thunderMinionData = MinionManager.Instance.GetMinionData(key) as ThunderMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        thunderBulletSpec = new ThunderBulletSpec();
        strikeRadius = thunderMinionData.strikeRadiuses.GetByMergeLevel(mergeLevel);
        maxHitCount = thunderMinionData.maxHitCounts.GetByMergeLevel(mergeLevel);
        skillTargetCount = thunderMinionData.skillTargetCounts.GetByMergeLevel(mergeLevel);
        skillTimer = 0;
        base.InitMinion();
    }

    public override void Update()
    {
        base.Update();
        if (!UseBaseSkill || IsBeingDragged)
            return;
        if (skillTimer < SkillCooltime)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return;
        List<Transform> targets = InGameUtil.FindTargets(transform.position, AttackRange, targetLayerMask, FindTargetType.Closest, Mathf.Max(1, skillTargetCount));
        if (targets == null || targets.Count == 0)
            return;
        PlaySkillSound(null); // (2026-12-11 사용자) 번개 스킬 소리 (데이터 skillSfx)
        skillTimer = 0;
        NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
        foreach (Transform t in targets)
        {
            if (t == null)
                continue;
            if (EffectManager.Instance != null)
                EffectManager.Instance.Play(EffectType.ThunderBlue, t.position, 0.7f); // (2026-12-05) 묵천 = 파란 번개 70%
            if (t.TryGetComponent(out StatusEffectHandler handler))
                handler.Apply(new StunEffect(thunderMinionData.skillStunDuration));
        }
        PlaySkillAnim();
    }

    public override AllyBulletObject GetBullet()
    {
        thunderBulletSpec.damage = AttackPower;
        thunderBulletSpec.strikeRadius = strikeRadius;
        thunderBulletSpec.maxHitCount = maxHitCount;
        thunderBulletSpec.maxDistance = AttackRange;
        thunderBulletSpec.hitLayerMask = targetLayerMask;
        thunderBulletSpec.StartBulletSpec();

        return thunderBulletSpec.Instantiate(this);
    }
}
