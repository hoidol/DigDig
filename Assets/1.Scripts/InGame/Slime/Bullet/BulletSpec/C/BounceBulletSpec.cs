using UnityEngine;

// [불탄]
// 적중 시 30% 확률로 화상 적용
public class BounceBulletSpec : AllyBulletSpec
{
    public int bounce;
    public float multi = 1;

    public BounceBulletSpec()
    {
        key = "Bounce";
    }

    public override void StartBulletSpec()
    {
        base.StartBulletSpec();
        AddBulletBehaviour(new SkipBehavior(bounce, multi)); // (2026-12-10 사용자) 물수제비 (이전: BounceBehavior 연쇄)
    }

}
