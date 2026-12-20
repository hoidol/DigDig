using UnityEngine;

// (2026-12-19 사용자) 용사 → 정예 미니언으로 점프하듯 포물선을 그리며 날아가는 이펙트 (각인 "스킬 사용 시" 버프, EffectType.EngraveJump)
//   날아가는 동안 = 루트 아래 그림·파티클·TrailRenderer, 닿으면 그것들은 멈추고(꼬리는 자연히 사라짐) 꺼진 자식 "Impact"를 켬
//   값은 프리팹 인스펙터에서. EffectMaker(SpawnTarget.EliteJump)도 이 필드 이름을 읽어 같은 궤적으로 보여 줌
//   후보 = 3.Prefabs/Effect/EngraveJump (HeroCoreJumpEffectBuilder), 게임 = Resources/Effect/EngraveJumpEffect
public class FxJumpEffect : Effect
{
    public const string IMPACT_CHILD = "Impact";

    [Header("점프")]
    public float jumpTime = 0.4f;           // 한 번 뛰는 시간(초)
    public float jumpHeight = 0.7f;         // 포물선 꼭대기 높이 (기본)
    public float heightPerDistance = 0.25f; // 거리 1마다 더 높아짐
    public bool alignToVelocity;            // 날아가는 방향으로 돌림 (+x = 앞)
    public int bounceCount;                 // 닿은 뒤 그 자리에서 작게 더 튀는 횟수
    public float bounceHeightMul = 0.35f;   // 튈 때마다 높이 배율
    public float stagger = 0.07f;           // 대상이 여럿이면 차례로 출발하는 간격 (부르는 쪽이 씀)

    [Header("닿은 뒤")]
    public float fadeTime = 0.6f;           // 꼬리·Impact가 사라질 시간

    Transform target;
    Vector3 from, lastTo;
    float age, delay, landAge;
    int hop;
    bool flying, landed;
    Transform impact;
    Quaternion baseRot;

    public override void Init()
    {
        impact = transform.Find(IMPACT_CHILD);
        baseRot = transform.rotation;
    }

    // start → target으로 delaySec 뒤 출발
    public void PlayJump(Vector2 start, Transform to, float delaySec = 0f)
    {
        gameObject.SetActive(true);
        target = to;
        from = start;
        lastTo = to != null ? to.position : (Vector3)start;
        transform.position = from;
        transform.rotation = baseRot;
        age = 0f;
        landAge = 0f;
        hop = 0;
        delay = Mathf.Max(0f, delaySec);
        flying = true;
        landed = false;
        SetFlyParts(delay <= 0f);
        if (impact != null)
            impact.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!flying && !landed)
            return;
        float dt = Time.deltaTime;
        if (target != null && target.gameObject.activeInHierarchy)
            lastTo = target.position;

        if (landed)
        {
            transform.position = lastTo;
            landAge += dt;
            if (landAge >= fadeTime)
                EndEffect();
            return;
        }

        if (delay > 0f)
        {
            delay -= dt;
            transform.position = from;
            if (delay <= 0f)
                SetFlyParts(true);
            return;
        }

        age += dt;
        Vector3 start = hop == 0 ? from : lastTo;
        float h = HopHeight(hop, start, lastTo);
        float time = hop == 0 ? jumpTime : jumpTime * 0.5f;
        float t = Mathf.Clamp01(age / Mathf.Max(0.01f, time));
        Vector3 prev = transform.position;
        transform.position = ArcPos(start, lastTo, h, t);
        if (alignToVelocity)
        {
            Vector3 v = transform.position - prev;
            if (v.sqrMagnitude > 0.000001f)
                transform.rotation = baseRot * Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
        }
        if (t < 1f)
            return;
        if (hop < bounceCount)
        {
            hop++;
            age = 0f;
            return;
        }
        Land();
    }

    float HopHeight(int i, Vector3 a, Vector3 b)
    {
        if (i == 0)
            return jumpHeight + heightPerDistance * Vector2.Distance(a, b);
        return jumpHeight * Mathf.Pow(bounceHeightMul, i); // 제자리에서 점점 작게
    }

    public static Vector3 ArcPos(Vector3 a, Vector3 b, float height, float t)
        => Vector3.Lerp(a, b, t) + Vector3.up * (height * 4f * t * (1f - t));

    void Land()
    {
        flying = false;
        landed = true;
        landAge = 0f;
        transform.position = lastTo;
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
            if (!IsImpact(sr.transform))
                sr.enabled = false;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
            if (!IsImpact(ps.transform))
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        foreach (var tr in GetComponentsInChildren<TrailRenderer>(true))
            tr.emitting = false;
        if (impact != null)
            impact.gameObject.SetActive(true);
    }

    // 날아가는 부품 켜기/끄기 (출발 전엔 안 보임)
    void SetFlyParts(bool on)
    {
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
            if (!IsImpact(sr.transform))
                sr.enabled = on;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            if (IsImpact(ps.transform))
                continue;
            if (on)
            {
                ps.Clear(false);
                ps.Play(false);
            }
            else
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        foreach (var tr in GetComponentsInChildren<TrailRenderer>(true))
        {
            tr.Clear();
            tr.emitting = on;
        }
    }

    bool IsImpact(Transform t) => impact != null && t.IsChildOf(impact);

    public override void EndEffect()
    {
        flying = false;
        landed = false;
        target = null;
        base.EndEffect();
    }
}
