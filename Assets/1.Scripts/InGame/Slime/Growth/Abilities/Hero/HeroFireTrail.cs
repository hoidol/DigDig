using System.Collections.Generic;
using UnityEngine;

// (2026-12-10 사용자 시트) 화염술사 1단계 "불길": 고른 적 자리에서 그 적의 경로를 거꾸로(적이 오는 쪽으로) 올라가는 불길
// (2026-12-11 사용자) 불길이 지나간 자리가 남음:
//   ① 머리가 moveTime초 동안 speed로 경로를 거꾸로 올라가며 바닥 불을 깔음 (입구에 닿으면 거기서 멈춤)
//   ② 끝점에 도착한 뒤 persistTime초(시트 Skill1Value {0}) 동안 깔린 불길이 그대로 유지 → 사라짐
//   깔린 구간(시작점 ~ 머리) 어디든 반경 radius 안 적 = FireMageHero.TrailHit (같은 적 hitInterval초마다, 까는 중·유지 중 모두)
//   구간 = 적의 pathIdx 기준 (HeroPathAvatar.LockToEnemyRoute와 같은 규칙: 적은 route[pathIdx-1] → route[pathIdx] 위)
//   그림 = 머리 headFx(FireMageTrailSkill.trailEffectPrefab, 도착하면 방출 멈춤) + 바닥 불 groundFx(zoneEffectPrefab, groundSpacing마다 하나, 반경 1 기준 → radius 배)
//          둘 다 비면 짧은 불꽃 선
//   용사는 칸에 그대로 (경로로 나가지 않음), 브레이크타임이 되면 바로 끝
public class HeroFireTrail : MonoBehaviour
{
    const float FX_FADE_TIME = 0.9f;

    FireMageHero owner;
    List<Vector2> route;
    readonly List<Vector2> laid = new List<Vector2>(); // 깔린 불길 꺾은선 (시작점 → 지나간 지점들, 마지막 = 머리 위치)
    int targetIdx;
    float moveTimer, persistTimer, speed, radius, hitInterval, flameTimer;
    float groundSpacing, groundScale, groundDist;
    bool arrived;
    GameObject headFx, groundPrefab;
    readonly List<GameObject> groundFxs = new List<GameObject>();
    Color color;
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    public static int ActiveCount { get; private set; }
    public Vector2 Position => transform.position;
    public bool Arrived => arrived;
    public float LaidLength { get; private set; } // 테스트용: 깔린 길이

    public static HeroFireTrail Spawn(FireMageHero owner, Enemy target, float moveTime, float persistTime, float speed, float radius, float hitInterval, Color color,
        GameObject headPrefab, GameObject groundPrefab, float groundSpacing, float groundScale)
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
        f.moveTimer = Mathf.Max(0f, moveTime);
        f.persistTimer = Mathf.Max(0f, persistTime);
        f.speed = speed;
        f.radius = radius;
        f.hitInterval = Mathf.Max(0.05f, hitInterval);
        f.color = color;
        f.groundPrefab = groundPrefab;
        f.groundSpacing = Mathf.Max(0.1f, groundSpacing);
        f.groundScale = groundScale;
        f.laid.Add(go.transform.position);
        f.laid.Add(go.transform.position); // 마지막 = 머리 (움직이면서 갱신)
        if (headPrefab != null)
            f.headFx = Instantiate(headPrefab, go.transform.position, Quaternion.identity, go.transform);
        f.DropGround(go.transform.position);
        ActiveCount++;
        f.Tick();
        return f;
    }

    void OnDestroy()
    {
        ActiveCount--;
        StopHeadFx();
        foreach (GameObject g in groundFxs)
            FadeOut(g);
        groundFxs.Clear();
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        float dt = Time.deltaTime;
        if (owner == null || GameManager.Instance.isBreakTime)
        {
            Destroy(gameObject);
            return;
        }
        if (!arrived)
        {
            float step = Mathf.Min(dt, moveTimer);
            moveTimer -= dt;
            bool more = Move(speed * step);
            if (!more || moveTimer <= 0f)
                Arrive(); // 끝점 도착 (이동 시간 끝 또는 입구)
        }
        else
        {
            persistTimer -= dt;
            if (persistTimer <= 0f)
            {
                Destroy(gameObject);
                return;
            }
        }
        Tick();
        if (headFx == null && groundPrefab == null && !arrived)
            SpawnFlameLines(dt);
    }

    void Arrive()
    {
        arrived = true;
        StopHeadFx(); // 머리 불꽃은 멈추고 바닥 불만 남김
        DropGround(transform.position);
    }

    // 깔린 구간 어디든 반경 안 적
    void Tick()
    {
        float now = Time.time;
        float sqr = radius * radius;
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
        {
            if (DistSqToLaid(e.transform.position) > sqr)
                continue;
            if (lastHit.TryGetValue(e, out float t) && now - t < hitInterval)
                continue;
            lastHit[e] = now;
            owner.TrailHit(e);
        }
    }

    float DistSqToLaid(Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < laid.Count; i++)
        {
            Vector2 a = laid[i], ab = laid[i + 1] - a;
            float len = ab.sqrMagnitude;
            float t = len > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
            best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
        }
        return best;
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
                Advance(Vector2.MoveTowards(pos, target, dist));
                return true;
            }
            Advance(target);
            laid.Add(target); // 꺾이는 지점 고정, 새 머리
            dist -= d;
            if (targetIdx - 1 < 0)
                return false;
            targetIdx--;
        }
        return true;
    }

    // 머리를 옮기며 groundSpacing마다 바닥 불
    void Advance(Vector2 to)
    {
        Vector2 from = transform.position;
        float d = Vector2.Distance(from, to);
        transform.position = to;
        laid[laid.Count - 1] = to;
        LaidLength += d;
        groundDist += d;
        while (groundDist >= groundSpacing)
        {
            groundDist -= groundSpacing;
            float back = d > 0f ? Mathf.Clamp01(groundDist / d) : 0f;
            DropGround(Vector2.Lerp(to, from, back));
        }
    }

    void DropGround(Vector2 pos)
    {
        if (groundPrefab == null)
            return;
        GameObject g = Instantiate(groundPrefab, pos, Quaternion.identity);
        g.transform.localScale = groundPrefab.transform.localScale * groundScale;
        groundFxs.Add(g);
    }

    void StopHeadFx()
    {
        if (headFx == null)
            return;
        headFx.transform.SetParent(null, true);
        FadeOut(headFx);
        headFx = null;
    }

    // 파티클은 방출만 멈추고 자연스럽게 사라짐
    static void FadeOut(GameObject g)
    {
        if (g == null)
            return;
        foreach (var ps in g.GetComponentsInChildren<ParticleSystem>())
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        foreach (var sr in g.GetComponentsInChildren<SpriteRenderer>())
            sr.enabled = false;
        Destroy(g, FX_FADE_TIME);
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
