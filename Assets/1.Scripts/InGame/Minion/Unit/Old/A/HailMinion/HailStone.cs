using UnityEngine;

// 빙석 슬라임의 눈: 적중 처리는 MovingHitObject, 위치는 HailMinion이 경로(PathLoop)로 정해 줌
// 추가 효과: iceChance% 확률로 얼음
public class HailStone : MovingHitObject
{
    public float iceChance;     // %
    public float iceDuration = 1f;
    // (2026-11-26) 눈송이 진화(IceEvolution)용: 빙결 감속률·확률 스턴 (빙석 미니언은 기본값 = 기본 감속률, 스턴 없음)
    [System.NonSerialized] public float iceSlowRate = ChillEffect.DEFAULT_SLOW_RATE;
    [System.NonSerialized] public float stunChance;   // 0~1
    [System.NonSerialized] public bool stunWithIce;   // (2026-12-02) true면 얼릴 때 스턴도 (stunChance 대신 iceChance로 한 번 판정)
    [System.NonSerialized] public float stunDuration;
    // (2026-11-30) 눈송이 진화: 부딪힐 때마다 알림 (부딪힌 수를 세서 사라짐)
    [System.NonSerialized] public System.Action<HailStone, IHittable> onHit;
    public Transform spriteTr;
    [Tooltip("스프라이트 회전 속도(도/초). 회전 방향은 HailMinion 경로 순환 방향(시계/반시계)을 따름")]
    public float spinSpeed = 360f;

    // 경로 순환 방향으로 spriteTr 회전 (HailMinion.UpdateHails에서 게임 진행 중에만 호출)
    public void Spin(RotationDirection direction, float deltaTime)
    {
        if (spriteTr == null)
            return;
        float sign = direction == RotationDirection.Clockwise ? -1f : 1f; // z+ = 반시계
        spriteTr.Rotate(0f, 0f, sign * spinSpeed * deltaTime);
    }

    protected override void OnHit(IHittable hittable)
    {
        if (!(hittable is Enemy enemy) || !enemy.gameObject.activeInHierarchy)
            return;
        onHit?.Invoke(this, hittable);
        StatusEffectHandler handler = enemy.GetComponent<StatusEffectHandler>();
        if (handler == null)
            return;
        bool iced = Random.Range(0f, 100f) < iceChance;
        if (iced)
            handler.Apply(new ChillEffect(iceDuration, iceSlowRate));
        // (2026-12-02) stunWithIce = 얼릴 때만 스턴 (한 번 판정, 눈송이 진화)
        bool stun = stunWithIce ? iced : stunChance > 0f && Random.value < stunChance;
        if (stun && stunDuration > 0f)
            handler.Apply(stunWithIce ? new FreezeEffect(stunDuration) : new StunEffect(stunDuration)); // (2026-12-06) 얼릴 때 스턴 = 빙결
    }
}
