using UnityEngine;

// (2026-11-28) 화염술사 1단계 "불길": 누른 곳 원 안에 duration초 동안 불길, tickInterval초마다 범위 피해 + 화상 (발동 즉시 1번)
// 그림 = 바닥 원 + 위로 피어오르는 짧은 불꽃 선 (임시)
public class HeroFireZone : MonoBehaviour
{
    const float FLAME_SPAWN_INTERVAL = 0.06f;
    const float FLAME_LIFE = 0.35f;

    FireMageHero owner;
    Vector2 center;
    Color color;
    float radius, timer, tickInterval, tickTimer, flameTimer;
    LineRenderer ring;
    public static int ActiveCount { get; private set; }

    public static HeroFireZone Spawn(FireMageHero owner, Vector2 pos, float radius, float duration, float tickInterval, Color color)
    {
        var go = new GameObject("HeroFireZone");
        go.transform.position = pos;
        var z = go.AddComponent<HeroFireZone>();
        z.owner = owner;
        z.center = pos;
        z.radius = radius;
        z.timer = duration;
        z.color = color;
        z.tickInterval = Mathf.Max(0.05f, tickInterval);
        z.ring = HeroSkillVisual.CreateLine("Ring", color, 0.08f, true, go.transform);
        HeroSkillVisual.SetCircle(z.ring, pos, radius);
        ActiveCount++;
        z.Tick(); // 발동 즉시 1번
        return z;
    }

    void OnDestroy() => ActiveCount--;

    void Tick()
    {
        tickTimer = tickInterval;
        if (owner != null)
            owner.ZoneTick(center, radius);
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        float dt = Time.deltaTime;
        timer -= dt;
        if (owner == null || timer <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        tickTimer -= dt;
        if (tickTimer <= 0f)
            Tick();

        HeroSkillVisual.SetAlpha(ring, color, timer < 0.4f ? timer / 0.4f : 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 6f)));
        flameTimer -= dt;
        while (flameTimer <= 0f)
        {
            flameTimer += FLAME_SPAWN_INTERVAL;
            SpawnFlame();
        }
    }

    // 원 안 랜덤 지점에서 위로 피어오르는 짧은 선
    void SpawnFlame()
    {
        Vector2 from = center + Random.insideUnitCircle * radius;
        Vector2 to = from + new Vector2(Random.Range(-0.1f, 0.1f), Random.Range(0.35f, 0.6f));
        Color c = Color.Lerp(color, new Color(1f, 0.85f, 0.3f, color.a), Random.value);
        LineRenderer lr = HeroSkillVisual.CreateLine("Flame", c, 0.08f);
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
        lr.positionCount = 2;
        HeroSkillVisual.Run(lr.gameObject, FLAME_LIFE, t =>
        {
            Vector2 tip = Vector2.Lerp(from, to, t);
            lr.SetPosition(0, Vector2.Lerp(from, tip, 0.4f));
            lr.SetPosition(1, tip);
            HeroSkillVisual.SetAlpha(lr, c, 1f - t);
        });
    }
}
