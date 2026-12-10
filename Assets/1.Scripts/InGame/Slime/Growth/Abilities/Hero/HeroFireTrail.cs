using System.Collections.Generic;
using UnityEngine;

// (2026-12-10 사용자 시트) 화염술사 1단계 "불길": 고른 적 자리에서 그 적의 경로를 거꾸로(적이 오는 쪽으로) 올라가는 불길
//   duration초 동안 speed로 이동, 경로 시작(입구)에 닿으면 끝. 불길 머리 반경 radius 안 적 = FireMageHero.TrailHit (같은 적 hitInterval초마다)
//   구간 = 적의 pathIdx 기준 (HeroPathAvatar.LockToEnemyRoute와 같은 규칙: 적은 route[pathIdx-1] → route[pathIdx] 위)
//   그림 = FireMageHero.trailEffectPrefab (불꽃 파티클이 월드 공간이라 지나간 자리에 불꽃이 남았다 사라짐), 비우면 짧은 불꽃 선
//   용사는 칸에 그대로 (경로로 나가지 않음), 브레이크타임이 되면 바로 끝
public class HeroFireTrail : MonoBehaviour
{
    const float FX_FADE_TIME = 0.9f;

    FireMageHero owner;
    List<Vector2> route;
    int targetIdx;
    float timer, speed, radius, hitInterval, flameTimer;
    GameObject fx;
    Color color;
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    public static int ActiveCount { get; private set; }
    public Vector2 Position => transform.position;

    public static HeroFireTrail Spawn(FireMageHero owner, Enemy target, float duration, float speed, float radius, float hitInterval, Color color, GameObject effectPrefab)
    {
        if (owner == null || target == null)
            return null;
        Transform[] r = target.route ?? (EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null);
        if (r == null || r.Length < 2)
            return null;
        var points = new List<Vector2>(r.Length);
        foreach (Transform t in r)
        {
            if (t == null)
                return null;
            points.Add(t.position);
        }
        var go = new GameObject("HeroFireTrail");
        go.transform.position = target.transform.position;
        var f = go.AddComponent<HeroFireTrail>();
        f.owner = owner;
        f.route = points;
        f.targetIdx = Mathf.Max(Mathf.Clamp(target.pathIdx, 0, r.Length - 1) - 1, 0); // 거꾸로 = 적이 지나온 지점
        f.timer = duration;
        f.speed = speed;
        f.radius = radius;
        f.hitInterval = Mathf.Max(0.05f, hitInterval);
        f.color = color;
        if (effectPrefab != null)
            f.fx = Instantiate(effectPrefab, go.transform.position, Quaternion.identity, go.transform);
        ActiveCount++;
        f.Tick();
        return f;
    }

    void OnDestroy()
    {
        ActiveCount--;
        if (fx == null)
            return;
        // 지나간 자리 불꽃이 자연스럽게 사라지게 떼어 내고 방출만 멈춤
        fx.transform.SetParent(null, true);
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        foreach (var sr in fx.GetComponentsInChildren<SpriteRenderer>())
            sr.enabled = false;
        Destroy(fx, FX_FADE_TIME);
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        float dt = Time.deltaTime;
        timer -= dt;
        if (owner == null || timer <= 0f || GameManager.Instance.isBreakTime)
        {
            Destroy(gameObject);
            return;
        }
        if (!Move(speed * dt))
        {
            Destroy(gameObject); // 경로 시작(입구)에 닿음
            return;
        }
        Tick();
        if (fx == null)
            SpawnFlameLines(dt);
    }

    void Tick()
    {
        float now = Time.time;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(transform.position, radius))
        {
            if (lastHit.TryGetValue(e, out float t) && now - t < hitInterval)
                continue;
            lastHit[e] = now;
            owner.TrailHit(e);
        }
    }

    // false = 경로 끝(거꾸로 = 입구)에 닿음
    bool Move(float dist)
    {
        int guard = 0;
        while (dist > 0f && guard++ < 16)
        {
            Vector2 pos = transform.position;
            Vector2 target = route[targetIdx];
            float d = Vector2.Distance(pos, target);
            if (d > dist)
            {
                transform.position = Vector2.MoveTowards(pos, target, dist);
                return true;
            }
            transform.position = target;
            dist -= d;
            if (targetIdx - 1 < 0)
                return false;
            targetIdx--;
        }
        return true;
    }

    // 프리팹이 없을 때: 머리 주변에서 위로 피어오르는 짧은 불꽃 선
    void SpawnFlameLines(float dt)
    {
        flameTimer -= dt;
        while (flameTimer <= 0f)
        {
            flameTimer += 0.05f;
            Vector2 from = (Vector2)transform.position + Random.insideUnitCircle * radius;
            Vector2 to = from + new Vector2(Random.Range(-0.1f, 0.1f), Random.Range(0.35f, 0.6f));
            Color c = Color.Lerp(color, new Color(1f, 0.85f, 0.3f, color.a), Random.value);
            LineRenderer lr = HeroSkillVisual.CreateLine("Flame", c, 0.08f);
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
            lr.positionCount = 2;
            HeroSkillVisual.Run(lr.gameObject, 0.4f, t =>
            {
                Vector2 tip = Vector2.Lerp(from, to, t);
                lr.SetPosition(0, Vector2.Lerp(from, tip, 0.4f));
                lr.SetPosition(1, tip);
                HeroSkillVisual.SetAlpha(lr, c, 1f - t);
            });
        }
    }
}
