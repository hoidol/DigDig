using UnityEngine;

// 둔화: 발사 시 chance% 확률로 그 탄에 슬로우(duration초)를 붙임. 붙은 탄은 맞는 적마다 슬로우
public class SlowTileRune : TileRune //타일 위에 설치되는 아이템
{
    public float chance = 30f;
    public float duration = 3f; // (2026-11-25) 2 → 3초
    // (2026-12-07) Values 세 번째 묶음 = 느려지는 양 (0.6 = 60% 느려짐 = 이동속도 × 0.4, FixedSlowEffect 중첩 없음).
    // 음수 = 값 없음 → 이전처럼 슬로우 중첩(SlowEffect, 한 번에 ×0.5)
    public float slowAmount = -1f;

    protected override void ApplyLevelValue(float v)
    {
        chance = v; // 레벨 수치 = 슬로우 확률
    }

    // (2026-12-07) Values 두 번째 묶음 = 슬로우 시간(초)
    protected override void ApplyExtraLevelValue(int idx, float v)
    {
        if (idx == 0)
            duration = v;
        else if (idx == 1)
            slowAmount = v;
        else
            return;
        slowBehavior = null;
    }

    // 설명 {2} = 느려지는 양 % (0.6 → 60)
    protected override string FormatExtraLevelValue(int idx, float value) =>
        idx == 1 ? FormatNumber(value * 100f) : base.FormatExtraLevelValue(idx, value);

    SlowOnHitBehavior slowBehavior;

    // 읽을 때마다 확률 판정 → 탄은 발사 시(OnFired) 1번, 탄이 없는 Orbit은 적중마다 1번
    public override IBulletBehavior HitBehavior =>
        Random.Range(0f, 100f) < chance ? slowBehavior ??= new SlowOnHitBehavior(1f, duration, slowAmount) : null;
}
