using UnityEngine;

// (2026-12-09 사용자) 공용 그림 이펙트 (범위 원·파동 스플래시·버프 등) = EffectManager로 재생되는 Effect
// - 나타남(fadeIn, body가 appearFrom 크기에서 커짐) → 유지(hold, 0 = Stop/EndEffect 부를 때까지) → 사라짐(fadeOut) → 꺼짐(풀로)
// - 투명도 = Alpha → 하위 FxPart가 곱함. 반복 파티클은 사라지기 시작할 때 방출을 멈춤
// - 색 = FxTint(SetColor), 크기 = EffectManager.Play(type, pos, scale) 또는 transform 크기
// - PlayFollow(대상, 시간) = 대상을 따라다니며 그 시간 유지 (버프)
public class FxEffect : Effect, IFollowEffect
{
    [Header("시간 (초)")]
    public float fadeIn = 0.12f;
    public float hold = 1f;          // 0 = Stop() 부를 때까지 유지
    public float fadeOut = 0.3f;
    public bool unscaledTime;

    [Header("나타날 때 크기")]
    public Transform body;           // 비우면 크기 연출 없음
    public float appearFrom = 0.85f;

    public float Alpha { get; private set; } = 1f;

    float age, holdTime, stopAt = -1f;
    Vector3 bodyScale;
    bool bodyScaleSaved;
    Transform follow;
    Vector3 followOffset;
    ParticleSystem[] particles;
    FxTint tint;

    public override void Init()
    {
        particles = GetComponentsInChildren<ParticleSystem>(true);
        tint = GetComponent<FxTint>();
    }

    void OnEnable() => Restart(hold);

    void Restart(float holdSec)
    {
        if (body != null && !bodyScaleSaved)
        {
            bodyScale = body.localScale;
            bodyScaleSaved = true;
        }
        age = 0f;
        holdTime = holdSec;
        stopAt = -1f;
        Alpha = fadeIn > 0f ? 0f : 1f;
        ApplyBody(0f);
        if (particles != null)
            foreach (var ps in particles)
                if (ps != null)
                {
                    ps.Clear(true);
                    ps.Play(true);
                }
    }

    public override void Play()
    {
        base.Play();
        follow = null;
        Restart(hold);
    }

    public override void Play(Vector2 point)
    {
        base.Play(point);
        follow = null;
        Restart(hold);
    }

    public override void Play(Vector2 point, Color color)
    {
        Play(point);
        SetColor(color);
    }

    // 따라다니는 대상 (사라지는 중이면 null → 버프가 다시 걸리면 새 이펙트)
    public Transform FollowTarget => stopAt < 0f ? follow : null;

    public void PlayFollow(Transform target, float duration) => PlayFollow(target, duration, Vector3.zero);

    public void StopFollow() => Stop();

    // pos에 hold초 유지 후 사라짐 (범위 원 등)
    public void PlayFor(Vector2 point, float holdSec)
    {
        base.Play(point);
        follow = null;
        Restart(holdSec);
    }

    // 대상을 따라다니며 duration초 유지 (0 = Stop까지)
    public void PlayFollow(Transform target, float duration, Vector3 offset)
    {
        follow = target;
        followOffset = offset;
        gameObject.SetActive(true);
        if (target != null)
            transform.position = target.position + offset;
        Restart(duration);
    }

    public void SetColor(Color c)
    {
        if (tint == null)
            tint = GetComponent<FxTint>();
        if (tint != null)
            tint.SetColor(c);
    }

    // 사라지기 시작 (끝나면 꺼짐)
    public void Stop()
    {
        if (stopAt < 0f)
            stopAt = age;
        if (particles != null)
            foreach (var ps in particles)
                if (ps != null)
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    public override void EndEffect()
    {
        follow = null;
        base.EndEffect();
    }

    void LateUpdate()
    {
        float dt = unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        age += dt;

        if (follow != null)
        {
            if (!follow.gameObject.activeInHierarchy)
            {
                follow = null;
                Stop();
            }
            else
                transform.position = follow.position + followOffset;
        }

        if (stopAt < 0f && holdTime > 0f && age >= fadeIn + holdTime)
            Stop();

        float a = fadeIn > 0f ? Mathf.Clamp01(age / fadeIn) : 1f;
        if (stopAt >= 0f)
        {
            float t = fadeOut > 0f ? (age - stopAt) / fadeOut : 1f;
            a *= 1f - Mathf.Clamp01(t);
            if (t >= 1f)
            {
                Alpha = 0f;
                EndEffect();
                return;
            }
        }
        Alpha = a;
        ApplyBody(fadeIn > 0f ? Mathf.Clamp01(age / fadeIn) : 1f);
    }

    void ApplyBody(float t)
    {
        if (body == null || !bodyScaleSaved)
            return;
        float e = 1f - (1f - t) * (1f - t);
        body.localScale = bodyScale * Mathf.Lerp(appearFrom, 1f, e);
    }
}
