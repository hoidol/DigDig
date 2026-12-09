using UnityEngine;

// (2026-12-02) 잎새 (Vine): 공속 느림, 한 번 공격에 서로 다른 적 최대 shootCount(3)기에게 씨앗탄 (마법)
// 맞은 적 머지 레벨별 확률(7/12/17/22/27%)로 속박 = 감속 + 지속 피해 (RootEffect). 수치 = ToryMinionData
// 진화(잎새목) = MinionEvolutionSetting.vine + EvolutionMinion/Behaviours/ToryEvolution
public class ToryMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.GreenHit; // (2026-12-09 사용자) 적중 = 공용 Hit을 초록으로
    ToryBulletSpec vineBulletSpec;
    public ToryMinionData vineMinionData;

    public override void Spawn(Vector2 pos, int lv)
    {
        vineMinionData = MinionManager.Instance.GetMinionData(key) as ToryMinionData;
        base.Spawn(pos, lv);
        vineBulletSpec = new ToryBulletSpec();
    }

    public override int ShootCount => vineMinionData != null ? vineMinionData.shootCount : 3;

    // 속박 초당 피해 = 현재 공격력(버프·강화 포함) × 비율, 올림
    public float RootDps => vineMinionData != null ? Mathf.Ceil(AttackPower * vineMinionData.rootDpsRatio) : 0f;
    public float RootSlowRate => vineMinionData != null ? vineMinionData.rootSlowRates.GetByMergeLevel(mergeLevel) : 0.5f;
    public float RootDuration => vineMinionData != null ? vineMinionData.rootDurations.GetByMergeLevel(mergeLevel) : 3f;

    public override AllyBulletObject GetBullet()
    {
        if (vineBulletSpec == null)
            vineBulletSpec = new ToryBulletSpec();
        vineBulletSpec.damage = AttackPower;
        vineBulletSpec.rootChance = vineMinionData != null ? vineMinionData.rootChances.GetByMergeLevel(mergeLevel) : 0f;
        vineBulletSpec.rootDuration = RootDuration;
        vineBulletSpec.rootSlowRate = RootSlowRate;
        vineBulletSpec.rootDps = RootDps;
        vineBulletSpec.StartBulletSpec();
        return vineBulletSpec.Instantiate(this);
    }
}
