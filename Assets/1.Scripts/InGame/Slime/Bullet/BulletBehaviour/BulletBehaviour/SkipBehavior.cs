using UnityEngine;

// (2026-12-10 사용자) 기니(Bounce) 물수제비: 맞으면 옆 적을 쫓지 않고, 날아가던 방향 그대로 앞으로 통통 튐 (횟수 = count, 기니는 3 고정).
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
        return !stone.TrySkip(this); // 튀면 탄을 남김
    }
}
