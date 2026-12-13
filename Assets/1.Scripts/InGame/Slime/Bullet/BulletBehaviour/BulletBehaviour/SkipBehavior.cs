using UnityEngine;

// (2026-12-12 사용자) 플릭(Bounce): 맞으면 맞은 적 기준 가까운 다른 적에게 튐 (총 타격 수 = count, 첫 타격 포함, 머지 레벨별).
// 튈 자리 선택·이동·바닥 착지는 BounceBulletObject가 함 (TrySkip). 적에게 맞을 때마다 피해 × multi.
// 공용 연쇄 BounceBehavior(거울 룬 등)는 그대로 둠.
public class SkipBehavior : IBulletBehavior
{
    public int ApplyOrder => 5; // 마지막 (BounceBehavior·관통과 같음: 뒤 behavior가 끊기지 않게)
    readonly int count;
    public int Count => count;
    readonly float multi;

    public SkipBehavior(int count, float mul)
    {
        this.count = count;
        multi = mul;
    }

    public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
    {
        if (bullet is not BounceBulletObject stone)
            return true;

        bullet.damageMultiplier *= multi;
        stone.chainHitSet.Add(hit);
        return !stone.TrySkip(this, hit); // 튀거나 미니언에게 돌아가는 중 = 탄을 남김 (2026-12-12: 맞은 적 기준 가장 가까운 적, 첫 타격 포함 횟수)
    }
}
