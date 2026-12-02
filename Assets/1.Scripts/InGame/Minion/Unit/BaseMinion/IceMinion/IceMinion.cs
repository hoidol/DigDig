using UnityEngine;

// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
// (2026-12-02 사용자) 기본 스킬 삭제 → 스킬은 진화(빙빙, IceEvolution)했을 때만
//   (이전 2026-12-01: 13초마다 사거리 안 적 최대 3기에게 빙결탄 1발씩)
public class IceMinion : Minion
{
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
        base.InitMinion();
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
