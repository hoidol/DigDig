using UnityEngine;

// 아이스(감속): 몸통 스프라이트(SpriteForStatusEffect)를 하늘색으로 틴트
// (2026-12-06 사용자) 냉기(Chill) 표시 = 몸이 파래지는 것만 (자식 파티클은 기본으로 끔, showParticles로 켬). 얼음 결정 = 빙결(FreezeEffect, 스턴)
public class ChillStatusEffectView : StatusEffectView
{
    public Color tintColor = new Color(0.6f, 0.85f, 1f, 1f);
    public bool showParticles;

    SpriteForStatusEffect[] sprites;

    public override void Play()
    {
        base.Play();
        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
            if (ps.transform != transform)
                ps.gameObject.SetActive(showParticles);
        if (sprites == null)
            sprites = GetComponentInParent<StatusEffectHandler>()?.GetComponentsInChildren<SpriteForStatusEffect>(true);
        if (sprites != null)
        {
            foreach (var sprite in sprites)
                sprite.SetTint(tintColor);
        }

    }

    public override void Stop()
    {
        base.Stop();
        if (sprites == null)
            return;

        foreach (var sprite in sprites)
            sprite.ResetTint();
    }
}
