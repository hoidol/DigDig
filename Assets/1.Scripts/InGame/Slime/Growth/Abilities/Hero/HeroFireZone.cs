using UnityEngine;

// (2026-11-28) 화염술사 1단계 "불길": 누른 곳 원 안에 duration초 동안 불길, tickInterval초마다 범위 피해 + 화상 (발동 즉시 1번)
// 그림 = (2026-12-08) FireMageHero.zoneEffectPrefab (반경 1 기준 → radius배, 끝나면 방출을 멈추고 FX_FADE_TIME 동안 남은 불꽃이 사라짐)
//        비우면 예전: 바닥 원 + 위로 피어오르는 짧은 불꽃 선
public class HeroFireZone : MonoBehaviour
{
    const float FLAME_SPAWN_INTERVAL = 0.06f;
    const float FLAME_LIFE = 0.35f;

    FireMageHero owner;
    Vector2 center;
    Color color;
    float radius, timer, tickInterval, tickTimer, flameTimer;
    LineRenderer ring;
    GameObject fx;
    const float FX_FADE_TIME = 0.8f;
    public static int ActiveCount { get; private set; }

    public static HeroFireZone Spawn(FireMageHero owner, Vector2 pos, float radius, float duration, float tickInterval, Color color, GameObject effectPrefab = null)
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
        if (effectPrefab != null)
        {
            z.fx = Instantiate(effectPrefab, pos, Quaternion.identity);
            z.fx.transform.localScale = effectPrefab.transform.localScale * radius;
        }
        else
        {
            z.ring = HeroSkillVisual.CreateLine("Ring", color, 0.08f, true, go.transform);
            HeroSkillVisual.SetCircle(z.ring, pos, radius);
        }
        ActiveCount++;
        z.Tick(); // 발동 즉시 1번
        return z;
    }

    void OnDestroy()
    {
        ActiveCount--;
        if (fx == null)
            return;
        // 방출을 멈추고 남은 불꽃은 자연스럽게 사라진 뒤 삭제, 바닥 그림은 바로 끔
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        foreach (var sr in fx.GetComponentsInChildren<SpriteRenderer>())
            sr.enabled = false;
        Destroy(fx, FX_FADE_TIME);
    }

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

        if (fx != null)
            return; // 프리팹 이펙트가 알아서 움직임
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
