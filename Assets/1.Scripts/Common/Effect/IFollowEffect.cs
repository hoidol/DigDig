using UnityEngine;

// (2026-12-09) 대상을 따라다니는 이펙트 공용 (버프 표시 BuffEffectDisplay): ParticleEffect · FxEffect
public interface IFollowEffect
{
    Transform FollowTarget { get; }        // 따라다니는 중인 대상 (끝나는 중이면 null)
    void PlayFollow(Transform target, float duration);
    void StopFollow();                     // 끝내기 (FxEffect = 서서히 사라짐)
}
