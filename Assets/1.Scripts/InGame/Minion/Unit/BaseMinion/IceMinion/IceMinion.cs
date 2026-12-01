using System.Collections.Generic;
using UnityEngine;

// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
// (2026-12-01) 스킬: SKILL_COOLTIME초마다 사거리 안 서로 다른 적 최대 SKILL_TARGET_COUNT기에게 빙결탄 1발씩
//              (적이 2기면 2발만, 적이 없으면 찬 채로 대기)
public class IceMinion : Minion
{
    public const float SKILL_COOLTIME = 10f;
    public const int SKILL_TARGET_COUNT = 3;
    float skillTimer;

    public override float SkillProgress => Mathf.Clamp01(skillTimer / SKILL_COOLTIME);
    public override void FillSkillForTest() { skillTimer = SKILL_COOLTIME; }

    IceBulletSpec iceBulletSpec;
    IceMinionData iceMinionData;
    public float iceDuration;
    public float iceSlowRate;

    public override void Spawn(Vector2 pos, int lv)
    {
        iceMinionData = MinionManager.Instance.GetMinionData(key) as IceMinionData;
        base.Spawn(pos, lv);
    }

    // (2026-11-24) 얼음(눈송이)은 가까운 적이 기본 (빙결·감속을 가까이 온 적에게)
    public override FindTargetType DefaultFindTargetType => FindTargetType.Closest;

    public override void InitMinion()
    {
        iceBulletSpec = new IceBulletSpec();

        iceDuration = iceMinionData.durations.GetByMergeLevel(mergeLevel);
        iceSlowRate = iceMinionData.slowRate.GetByMergeLevel(mergeLevel);
        skillTimer = 0;
        base.InitMinion();
    }

    public override void Update()
    {
        base.Update();
        if (IsBeingDragged) // 드래그 중엔 스킬 발동 안 함
            return;
        if (skillTimer < SKILL_COOLTIME)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        List<Transform> targets = FindTargets(SKILL_TARGET_COUNT);
        if (targets == null || targets.Count == 0)
            return;
        skillTimer = 0;
        foreach (Transform target in targets)
            FireBullet(((Vector2)(target.position - transform.position)).normalized);
        PlaySkillAnim();
    }

    public override AllyBulletObject GetBullet()
    {
        iceBulletSpec.damage = AttackPower;
        iceBulletSpec.duration = iceDuration;
        iceBulletSpec.slowRate = iceSlowRate;

        iceBulletSpec.StartBulletSpec();
        return iceBulletSpec.Instantiate(this);
    }
}
