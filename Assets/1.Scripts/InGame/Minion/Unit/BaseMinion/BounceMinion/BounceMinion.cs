using UnityEngine;

// (2026-12-03 사용자) 기본 스킬 없음 (이전 2026-11-15: 8초마다 3방향 도탄 원형 발사, MinionData.csv HasSkill FALSE)
// 기본 탄 = 연쇄 바운드 (BounceBehavior: 맞으면 주변 가장 가까운 다른 적을 쫓아가 타격)
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class BounceMinion : Minion
{
    BounceBulletSpec bounceBulletSpec;
    public int bounceCount;
    public BounceMinionData bounceMinionData;
    public override void Spawn(Vector2 pos, int lv)
    {
        bounceMinionData = MinionManager.Instance.GetMinionData(key) as BounceMinionData;
        base.Spawn(pos, lv);
    }

    // public override int ShootCount => bounceMinionData.shootCounts.GetByMergeLevel(mergeLevel);

    public override void InitMinion()
    {
        bounceCount = bounceMinionData.bounces.GetByMergeLevel(mergeLevel);
        bounceBulletSpec = new BounceBulletSpec();
        base.InitMinion();
    }

    public override AllyBulletObject GetBullet()
    {
        bounceBulletSpec.bounce = bounceCount;
        bounceBulletSpec.damage = AttackPower;
        bounceBulletSpec.multi = 0.7f;
        bounceBulletSpec.StartBulletSpec();

        return bounceBulletSpec.Instantiate(this);
    }


}