using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-12-02 사용자) 처럴 = 빛의 저격수 (카오스): 넓은 사거리·빠른 공속(MinionData.csv), 일반 탄
//   - 사거리 안에 엘리트·보스가 있으면 먼저 노림 (가까운 순), 없으면 평소 타겟 방식
//   - 엘리트·보스를 맞히면 치명타 확률 × IronMinionData.bigEnemyCritChanceMul (AllyUnitDamageData.bigEnemyCritChanceMul)
// 진화(처령, 2026-12-03) = IronEvolution: 엘리트·보스 치명타 배율 3(평소 2) + 엘리트·보스에게 치명타가 터지면 주변 적에게 그 피해의 30%
// (이전: 엘리트·보스 피해 배율 1.5~4배 + 일반 적 확률 스턴 → 삭제)
public class IronMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.PlainSpark; // (2026-12-09 사용자) 적중 이펙트 = HitSpark 그대로(색 섞지 않음), 빛·폭발 없음
    const string GLINT_BULLET_KEY = "Glint";
    IronMinionData ironMinionData;
    AllyBulletSpec allyBulletSpec;

    public override float BigEnemyCritChanceMul => EvolutionAbility is IronEvolution evo && evo.BigEnemyCritChanceMul > 0f ? evo.BigEnemyCritChanceMul // 진화 = 10배
        : ironMinionData != null ? ironMinionData.bigEnemyCritChanceMuls.GetByMergeLevel(mergeLevel) : 4f;
    protected override bool UseLockedHit => true; // (2026-12-12 사용자) 충돌 판정 말고 노린 적(강적 우선)을 정확히 맞힘
    public override float BigEnemyCritPower => EvolutionAbility is IronEvolution evo ? evo.BigEnemyCritPower : 0f;

    // (2026-12-08 사용자) 기본 처럴도 강적에게 치명타가 터지면 주변 폭발 (실제 피해 × 머지 레벨별 critSplashRatios, 시트 Values {1}). 진화하면 진화 비율(IronEvolution)
    protected override void OnBulletFired(AllyBulletObject bullet)
    {
        bullet.AddBehavior(BigHitSound.Instance); // (2026-12-12 사용자) 강적에 맞으면 소리 (진화해도)
        if (EvolutionAbility == null && ironMinionData != null)
            bullet.AddBehavior(new IronEvolution.CritSplash(this, ironMinionData.critSplashRatios.GetByMergeLevel(mergeLevel)));
    }

    // (2026-12-12 사용자) 탄이 엘리트·보스에 맞을 때 SFXType.IronBigHit (겹침 간격 = SoundManager 칸 minInterval)
    class BigHitSound : IBulletBehavior
    {
        public static readonly BigHitSound Instance = new BigHitSound();
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (hit is Enemy e && e.enemyType != EnemyType.Normal)
                SoundManager.Play(SFXType.IronBigHit);
            return true;
        }
    }

    public override void Spawn(Vector2 pos, int lv)
    {
        ironMinionData = MinionManager.Instance.GetMinionData(key) as IronMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        allyBulletSpec = new AllyBulletSpec { key = this.key }; // (2026-12-05) 탄 프리팹 = BulletObject/Minion/{key} (미니언마다 그림 따로)
        base.InitMinion();
    }

    // 사거리 안 엘리트·보스 (몸통 기준, 가까운 순)
    List<Transform> FindBigEnemies()
    {
        Vector2 pos = transform.position;
        float range = AttackRange;
        return EnemyFieldController.Instance == null ? new List<Transform>()
            : EnemyFieldController.Instance.GetTargetEnemies()
                .Where(e => e != null && e.gameObject.activeInHierarchy && e.CurHp > 0 && e.enemyType != EnemyType.Normal
                            && Vector2.Distance(pos, e.ClosestBodyPoint(pos)) <= range)
                .OrderBy(e => Vector2.Distance(pos, e.transform.position))
                .Select(e => e.transform)
                .ToList();
    }

    public override Transform FindTarget()
    {
        List<Transform> big = FindBigEnemies();
        return big.Count > 0 ? big[0] : base.FindTarget();
    }

    // 여러 발(다중 타겟 룬 등)이면 강적 먼저, 남는 탄은 평소 방식으로 다른 적
    public override List<Transform> FindTargets(int count)
    {
        List<Transform> result = FindBigEnemies().Take(count).ToList();
        if (result.Count < count)
            foreach (Transform t in base.FindTargets(count))
            {
                if (result.Count >= count)
                    break;
                if (!result.Contains(t))
                    result.Add(t);
            }
        return result;
    }

    public override AllyBulletObject GetBullet()
    {
        // (2026-12-11 사용자) 탄 그림: 레이 = BulletObject/Minion/Iron(빛 바늘) · 글린트(진화) = Glint(빛 창). Glint 프리팹이 없으면 Iron
        allyBulletSpec.key = isEvolved && BulletManager.Instance.bulletPrefabDic.ContainsKey(GLINT_BULLET_KEY) ? GLINT_BULLET_KEY : key;
        allyBulletSpec.damage = AttackPower;
        allyBulletSpec.StartBulletSpec();
        return allyBulletSpec.Instantiate(this);
    }
}
