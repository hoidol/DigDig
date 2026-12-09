using UnityEngine;

public class HitEffect : ParticleEffect
{
    // (2026-12-03) 적중 이펙트 색·크기 (EnemyHitFx). 원래 색은 처음 한 번 기록해 두고 매번 그 색 기준으로 섞음 (풀링 재사용 대비)
    ParticleSystem.MinMaxGradient[] baseColors;
    Vector3 baseScale = Vector3.one;
    bool baseRecorded;

    void RecordBase()
    {
        if (baseRecorded)
            return;
        baseRecorded = true;
        baseScale = transform.localScale;
        if (particleSystems == null || particleSystems.Length == 0)
            particleSystems = GetComponentsInChildren<ParticleSystem>(true);
        baseColors = new ParticleSystem.MinMaxGradient[particleSystems.Length];
        for (int i = 0; i < particleSystems.Length; i++)
            baseColors[i] = particleSystems[i].main.startColor;
    }

    public override void Play(Vector2 point, Vector2 dir)
    {
        Play(point);
        transform.right = -dir;
    }

    public override void Play(Vector2 point)
    {
        RecordBase();
        ApplyLook(Color.white, 0f, 1f); // 공용 호출은 원래 모양 그대로
        base.Play(point);
    }

    // tint 쪽으로 tintAmount(0~1)만큼 섞은 색 + 원래 크기 × scale. 파티클 Scaling Mode = Hierarchy라 크기가 그대로 반영됨
    public void PlayHit(Vector2 point, Color tint, float tintAmount, float scale) => PlayHit(point, tint, tintAmount, scale, null, 0f);

    // (2026-12-09) 튀는 불꽃(이름에 Spark·Trail)만 따로 색 (전디: 불꽃을 더 노랗게)
    public void PlayHit(Vector2 point, Color tint, float tintAmount, float scale, Color? sparkTint, float sparkTintAmount)
    {
        RecordBase();
        ApplyLook(tint, tintAmount, scale);
        if (sparkTint.HasValue)
            for (int i = 0; i < particleSystems.Length; i++)
            {
                string n = particleSystems[i].name;
                if (n.Contains("Spark") || n.Contains("Trail"))
                    ApplyColor(i, sparkTint.Value, sparkTintAmount);
            }
        base.Play(point);
        transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
    }

    void ApplyLook(Color tint, float tintAmount, float scale)
    {
        transform.localScale = baseScale * scale;
        for (int i = 0; i < particleSystems.Length; i++)
            ApplyColor(i, tint, tintAmount);
    }

    void ApplyColor(int i, Color tint, float tintAmount)
    {
        {
            ParticleSystem.MainModule main = particleSystems[i].main;
            ParticleSystem.MinMaxGradient g = baseColors[i];
            if (tintAmount <= 0f)
            {
                main.startColor = g;
                return;
            }
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Color:
                    main.startColor = Mix(g.color, tint, tintAmount);
                    break;
                case ParticleSystemGradientMode.TwoColors:
                    main.startColor = new ParticleSystem.MinMaxGradient(Mix(g.colorMin, tint, tintAmount), Mix(g.colorMax, tint, tintAmount));
                    break;
                default:
                    main.startColor = g; // 그라데이션은 그대로
                    break;
            }
        }
    }

    static Color Mix(Color c, Color tint, float t)
    {
        Color m = Color.Lerp(c, tint, t);
        m.a = c.a; // 투명도는 원래 값
        return m;
    }
}
