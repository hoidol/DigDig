using DG.Tweening;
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

    [Header("(2026-12-08) 부딪힐 때 눈 터지는 효과")]
    [Tooltip("부딪힌 자리에 눈송이 터짐(SnowBurst) 크기 (0 = 없음)")] public float hitSnowScale = 1.3f;
    [Tooltip("눈 터짐 사이 최소 시간(초) — 적이 몰려 있을 때 너무 많이 나오지 않게")] public float hitSnowInterval = 0.06f;
    [Tooltip("부딪힐 때 눈덩이가 찌그러지는 정도")] public float hitSquash = 0.18f;
    [Tooltip("(2026-12-08 사용자) 부딪힐 때마다 소리. (2026-12-12 사용자) = 오빗 회전체가 적에 닿는 소리 SFXType.OrbitHit (이전 ShieldBump, 겹침 간격은 SoundManager 칸 minInterval)")] public bool hitSound = true;
    float lastSnowTime = -1f;

    protected override void OnHit(IHittable hittable)
    {
        if (!(hittable is Enemy enemy) || !enemy.gameObject.activeInHierarchy)
            return;
        PlayHitSnow(enemy.transform.position);
        if (hitSound)
            SoundManager.Play(SFXType.OrbitHit); // (2026-12-12 사용자) 오빗 공격(회전체 닿음)과 같은 소리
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

    // 눈덩이와 적 사이(부딪힌 자리)에서 눈이 터지듯 퍼짐 + 눈덩이가 살짝 찌그러졌다 돌아옴
    void PlayHitSnow(Vector2 enemyPos)
    {
        if (hitSnowScale <= 0f || Time.time - lastSnowTime < hitSnowInterval)
            return;
        lastSnowTime = Time.time;
        Vector2 contact = Vector2.Lerp(transform.position, enemyPos, 0.5f);
        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.SnowBurst, contact, hitSnowScale * Random.Range(0.9f, 1.1f));
            EffectManager.Instance.Play(EffectType.SnowBurst, enemyPos, hitSnowScale * 0.6f); // 적 몸에 묻은 눈
        }
        if (spriteTr != null && hitSquash > 0f)
        {
            spriteTr.DOKill(true);
            spriteTr.DOPunchScale(new Vector3(hitSquash, -hitSquash, 0f), 0.2f, 6, 0.6f).SetLink(spriteTr.gameObject);
        }
    }
}
