using DG.Tweening;
using UnityEngine;

// (2026-12-07) 강적 면역 쉴드 그림 (Resources/Effect/ImmuneShield 프리팹). 후보 9개 = 3.Prefabs/Effect/ImmuneShield/Shield_N
// (메뉴 Tools/Enemy/Create Immune Shield Candidates (EffectMaker) → EffectMaker에서 비교 → 고른 것을 Resources로 복사)
// 하위 SpriteRenderer·ParticleSystem을 면역 색(StrongEnemyGuard.GetColor)으로 칠함. 부품마다 흰색 섞기·투명도·회전·맥박 = ShieldPart
// Effect 상속 → EffectMaker가 Play()를 부르면 previewColor로 보여 줌 (게임에선 StrongEnemyGuard가 Show/Hide)
public class ImmuneShieldView : Effect
{
    [Tooltip("EffectMaker 미리보기 색·반지름")]
    public Color previewColor = new Color(0.35f, 0.6f, 1f);
    public float previewRadius = 0.45f;
    public float popTime = 0.25f;
    public float hideTime = 0.2f;
    [Range(0f, 1f)] public float particleWhiteMix = 0.4f;

    ShieldPart[] parts;
    SpriteRenderer[] renderers;
    float[] rendererAlpha;
    ParticleSystem[] particles;
    float[] particleAlpha;
    Color color = Color.white;
    float fade;
    float baseScale = 1f;
    float rippleScale;
    bool showing;
    bool collected;

    void Collect()
    {
        if (collected)
            return;
        collected = true;
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        rendererAlpha = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            rendererAlpha[i] = renderers[i].color.a;
        parts = new ShieldPart[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            parts[i] = renderers[i].GetComponent<ShieldPart>();
        particles = GetComponentsInChildren<ParticleSystem>(true);
        particleAlpha = new float[particles.Length];
        for (int i = 0; i < particles.Length; i++)
            particleAlpha[i] = particles[i].main.startColor.color.a;
    }

    // EffectMaker 미리보기
    public override void Play() => Show(previewColor, previewRadius);

    public void Show(Color c, float radius)
    {
        Collect();
        gameObject.SetActive(true);
        showing = true;
        color = c;
        baseScale = radius * 2f; // 그림 지름 = 1 유닛
        DOTween.Kill(this);
        transform.DOKill();
        transform.localScale = Vector3.one * baseScale * 0.3f;
        transform.DOScale(baseScale, popTime).SetEase(Ease.OutBack);
        fade = 0f;
        DOTween.To(() => fade, v => fade = v, 1f, popTime).SetTarget(this);
        for (int i = 0; i < particles.Length; i++)
        {
            var main = particles[i].main;
            Color pc = Color.Lerp(c, Color.white, particleWhiteMix);
            pc.a = particleAlpha[i];
            main.startColor = pc;
            particles[i].Clear(true);
            particles[i].Play(true);
        }
        ApplyColors();
    }

    public void Hide()
    {
        if (!showing)
            return;
        showing = false;
        Collect();
        transform.DOKill();
        DOTween.Kill(this);
        transform.DOScale(baseScale * 1.25f, hideTime).SetEase(Ease.OutQuad);
        DOTween.To(() => fade, v => fade = v, 0f, hideTime).SetTarget(this)
            .OnComplete(() => { if (!showing && this != null) gameObject.SetActive(false); });
        foreach (ParticleSystem p in particles)
            p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // 면역으로 막았을 때 출렁
    public void Ripple() => rippleScale = 0.12f;

    void OnDisable() => DOTween.Kill(this);

    void Update()
    {
        if (!collected)
            return;
        ApplyColors();
        if (!showing || DOTween.IsTweening(transform))
            return;
        rippleScale = Mathf.MoveTowards(rippleScale, 0f, Time.deltaTime * 0.6f);
        transform.localScale = Vector3.one * baseScale * (1f + rippleScale);
    }

    void ApplyColors()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            ShieldPart part = parts[i];
            Color c = Color.Lerp(color, Color.white, part != null ? part.whiteMix : 0f);
            c.a = rendererAlpha[i] * fade * (part != null ? part.AlphaPulse : 1f);
            renderers[i].color = c;
        }
    }
}
