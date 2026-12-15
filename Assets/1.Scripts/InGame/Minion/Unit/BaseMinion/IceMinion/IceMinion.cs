using System.Collections.Generic;
using UnityEngine;

// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
// (2026-12-05 사용자) 기본 스킬 다시: 시트 SkillCoolTime초마다 사거리 안 서로 다른 적 최대 skillTargetCounts기(머지 레벨별)에게 빙결탄 1발씩
//   스킬 탄에 맞은 적 = 빙결(스턴) skillStunDurations초 (엘리트·보스 절반, StunOnHitBehavior). (2026-12-06) 적이 없어도 쿨타임이 차면 씀(기회 날림)
//   진화(빙빙)하면 기본 스킬 대신 진화 스킬만 (털뭉치와 같은 규칙)
public class IceMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.Snow; // (2026-12-06 사용자) 적중 이펙트 = 흰 눈송이 터짐, 폭발 없음
    float skillTimer;
    float SkillCooltime => iceMinionData != null ? iceMinionData.SkillCooltime : IceMinionData.DEFAULT_SKILL_COOLTIME;
    bool UseBaseSkill => evolution == null;

    public override float SkillProgress => Mathf.Clamp01(skillTimer / SkillCooltime);
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }

    IceBulletSpec iceBulletSpec;
    IceMinionData iceMinionData;
    public float iceDuration;
    public float iceSlowRate;
    public float skillStunDuration;
    public int skillTargetCount;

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
        skillStunDuration = iceMinionData.skillStunDurations.GetByMergeLevel(mergeLevel);
        skillTargetCount = iceMinionData.skillTargetCounts.GetByMergeLevel(mergeLevel);
        skillTimer = 0;
        base.InitMinion();
    }

    public override void Update()
    {
        base.Update();
        if (!UseBaseSkill || IsBeingDragged) // 드래그 중엔 스킬 발동 안 함
            return;
        if (skillTimer < SkillCooltime)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return;
        // (2026-12-06 사용자) 적이 없어도 쿨타임이 차면 바로 씀 (대상이 없으면 그 기회는 날림, 이전: 찬 채로 대기)
        List<Transform> targets = FindTargets(Mathf.Max(1, skillTargetCount));
        skillTimer = 0;
        NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
        PlaySkillSound(null); // (2026-12-11 사용자) 빙결 스킬 소리 (데이터 skillSfx)
        if (targets == null || targets.Count == 0)
        {
            PlaySkillAnim();
            return;
        }
        foreach (Transform target in targets)
            FireSkillBullet(((Vector2)(target.position - transform.position)).normalized);
        PlaySkillAnim();
    }

    // 스킬 탄 = 일반 빙결탄 + 맞으면 빙결(스턴)
    void FireSkillBullet(Vector2 dir)
    {
        AllyBulletObject bullet = GetBullet();
        if (bullet == null)
            return;
        bullet.AddBehavior(new StunOnHitBehavior(skillStunDuration, 1f, freeze: true)); // (2026-12-06) 빙결 = 얼음 스턴
        bullet.transform.position = FirePosition;
        bullet.Shoot(dir, AttackPower);
        if (shotModifier.tileRune != null)
            shotModifier.tileRune.OnFired(bullet);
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
