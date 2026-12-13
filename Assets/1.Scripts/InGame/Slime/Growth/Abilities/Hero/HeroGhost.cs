using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 네크로멘서 발동 스킬의 망령. 닿은 적(radius 안)에게 같은 적은 hitInterval초마다 피해. duration초 뒤 사라짐
// (2026-12-13 사용자) 움직임: 슬라임 자리에서 나와 목표 적(슬라임 공격 범위 안에서 가장 먼저 태어난 적)에게 다가감
//   → 닿으면 그 적이 지나온 경로(그 적의 route, pathIdx 앞쪽)를 거꾸로 타고 올라감 → 경로 처음에 닿으면 사라짐
//   목표 적이 다가가는 중에 죽으면 그 자리에서 바로 거슬러 오름. 여러 마리가 동시에 있을 수 있음(쿨타임만 끝나면 또 소환)
// 그림 = (2026-12-08) 프리팹 `3.Prefabs/Hero/Skill/Necromancer/1_Ghost_Fx` (망령 스킬 프리팹 1_Ghost의 ghostPrefab, 그림·크기·색·정렬은 프리팹에서)
//        프리팹이 비면 예전처럼 슬라임 몸 스프라이트를 반투명 보라색으로 (실행 중 생성)
public class HeroGhost : MonoBehaviour
{
    [Tooltip("망령 그림 (비우면 자식 중 첫 SpriteRenderer). 그림은 왼쪽을 보게, 오른쪽으로 갈 때 이 오브젝트 Scale x를 음수로 (회전 없음)")]
    public SpriteRenderer body;
    [Header("할퀴기 (2026-12-11 사용자: 닿은 적을 할키 할퀴기 이펙트로, 색만 보라)")]
    public Color clawColor = new Color(0.92f, 0.8f, 1f, 1f);
    public Color clawTrailColor = new Color(0.6f, 0.2f, 1f, 0.6f);
    public float clawScale = 1f;

    NecromancerHero owner;
    float timer, speed, radius, hitInterval;
    Vector2 moveDir = Vector2.left;
    bool clawFlip;
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    public static int ActiveCount { get; private set; }

    public static HeroGhost Spawn(Slime slime, NecromancerHero owner, Enemy target, float duration, float speed, float radius, float hitInterval, HeroGhost prefab = null)
    {
        if (target == null)
            return null;
        Vector3 start = slime.transform.position;
        HeroGhost ghost;
        if (prefab != null)
        {
            ghost = Instantiate(prefab, start, Quaternion.identity);
            ghost.name = "HeroGhost";
            ghost.sr = ghost.body != null ? ghost.body : ghost.GetComponentInChildren<SpriteRenderer>(true);
        }
        else
        {
            var go = new GameObject("HeroGhost");
            ghost = go.AddComponent<HeroGhost>();
            go.transform.position = start;
            SpriteRenderer src = null;
            foreach (var r in slime.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.sprite != null) { src = r; break; }
            var sr = go.AddComponent<SpriteRenderer>();
            if (src != null)
            {
                sr.sprite = src.sprite;
                sr.sortingLayerID = src.sortingLayerID;
                sr.sortingOrder = src.sortingOrder + 10;
                Vector3 s = src.transform.lossyScale;
                go.transform.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), 1f); // (2026-12-03) 크기는 양수, 방향은 flipX로
            }
            sr.color = new Color(0.7f, 0.45f, 1f, 0.65f);
            ghost.sr = sr;
        }
        ghost.owner = owner;
        ghost.timer = duration;
        ghost.speed = speed;
        ghost.radius = radius;
        ghost.hitInterval = hitInterval;
        ghost.SetTarget(target);
        ghost.InitFacing();
        ActiveCount++;
        return ghost;
    }

    // 목표 적 (다가가는 중). 닿거나 죽으면 null → 그 적의 경로를 거슬러 오름
    Enemy target;
    int targetSpawnId;
    Vector3 targetLastPos;
    Transform[] route;   // 거슬러 오를 경로 (목표 적의 route)
    int routeIdx = -1;   // 다음에 향할 경로 지점 (줄어듦)
    bool climbing;

    void SetTarget(Enemy e)
    {
        target = e;
        targetSpawnId = e.SpawnId;
        RememberTarget();
    }

    // 목표 적이 지금 있는 경로·위치를 기억 (죽어도 거기서 거슬러 오르게)
    void RememberTarget()
    {
        targetLastPos = target.transform.position;
        route = target.route ?? (EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null);
        routeIdx = target.pathIdx - 1; // 마지막으로 지난 지점
    }

    bool TargetAlive => target != null && target.SpawnId == targetSpawnId && target.gameObject.activeInHierarchy && !target.IsDying && target.CurHp > 0;

    SpriteRenderer sr;
    float baseScaleX = 1f; // 그림 오브젝트의 원래 Scale x 크기 (양수)

    void InitFacing()
    {
        if (sr == null)
            return;
        sr.flipX = false;
        sr.transform.localRotation = Quaternion.identity;
        baseScaleX = Mathf.Abs(sr.transform.localScale.x);
        if (baseScaleX < 0.0001f)
            baseScaleX = 1f;
    }

    void OnDestroy()
    {
        ActiveCount--;
        SetLoopSound(false);
    }

    // (2026-12-11 사용자) 망령 소리 = NecromancerSkill1 (Sound Picker "네크로맨서 스킬"). 루프로 저장했으면 도는 동안 계속(게임 멈추면 같이 멈춤), 아니면 소환할 때 1번(NecromancerHero)
    bool loopOn;
    void SetLoopSound(bool on)
    {
        if (loopOn == on)
            return;
        loopOn = on;
        SoundManager.SetLoop(SFXType.NecromancerSkill1, this, on);
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
        {
            SetLoopSound(false);
            return;
        }
        SetLoopSound(SoundManager.IsLoop(SFXType.NecromancerSkill1));
        timer -= Time.deltaTime;
        if (timer <= 0f || owner == null)
        {
            Destroy(gameObject);
            return;
        }
        Move();
        HitEnemies();
    }

    void Move()
    {
        if (!climbing)
        {
            bool alive = TargetAlive;
            if (alive)
                RememberTarget();
            Vector2 to = targetLastPos;
            Vector2 d0 = to - (Vector2)transform.position;
            if (d0.sqrMagnitude > 0.000001f)
                moveDir = d0.normalized;
            Face(d0);
            transform.position = Vector2.MoveTowards(transform.position, to, speed * Time.deltaTime);
            float dist2 = ((Vector2)transform.position - to).sqrMagnitude;
            if (dist2 <= radius * radius * 0.25f || (!alive && dist2 < 0.0001f))
            {
                climbing = true; // 닿음 (또는 죽은 자리에 도착) → 그 적이 온 길을 거슬러
                target = null;
            }
            return;
        }
        if (route == null || routeIdx < 0 || routeIdx >= route.Length || route[routeIdx] == null)
        {
            Destroy(gameObject); // 경로 처음까지 거슬러 오름
            return;
        }
        Vector2 targetPos = route[routeIdx].position;
        Vector2 d = targetPos - (Vector2)transform.position;
        if (d.sqrMagnitude > 0.000001f)
            moveDir = d.normalized;
        Face(d);
        transform.position = Vector2.MoveTowards(transform.position, targetPos, speed * Time.deltaTime);
        if (((Vector2)transform.position - targetPos).sqrMagnitude < 0.0001f)
            routeIdx--;
    }

    // (2026-12-12 사용자) 이동 방향을 바라봄: 회전 없이 좌우만. 그림은 왼쪽을 봄 → 오른쪽으로 갈 때 그림 오브젝트(Body) Scale x를 음수로
    //   위·아래로만 움직일 땐(가로 이동 거의 없음) 그대로 유지
    void Face(Vector2 dir)
    {
        if (sr == null || Mathf.Abs(dir.x) <= 0.001f)
            return;
        Vector3 sc = sr.transform.localScale;
        sc.x = dir.x > 0f ? -baseScaleX : baseScaleX;
        sr.transform.localScale = sc;
    }

    void HitEnemies()
    {
        if (EnemyFieldController.Instance == null)
            return;
        float sqr = radius * radius;
        var hits = new List<Enemy>();
        foreach (Enemy e in EnemyFieldController.Instance.GetTargetEnemies()) // (2026-11-25) 보스 포함
        {
            if (((Vector2)(e.transform.position - transform.position)).sqrMagnitude > sqr)
                continue;
            if (lastHit.TryGetValue(e, out float t) && Time.time - t < hitInterval)
                continue;
            hits.Add(e);
        }
        foreach (Enemy e in hits)
        {
            lastHit[e] = Time.time;
            owner.GhostHit(e);
            PlayClawFx(e);
        }
    }

    // (2026-12-11 사용자) 부딪힌 적을 할퀴는 이펙트 = 할키 할퀴기(EffectType.Claw)를 보라색으로, 방향 = 망령 진행 방향
    void PlayClawFx(Enemy e)
    {
        if (e == null || EffectManager.Instance == null)
            return;
        if (!(EffectManager.Instance.GetEffect(EffectType.Claw) is ClawEffect claw))
            return;
        clawFlip = !clawFlip;
        claw.PlayClaw(Enemy.GetHitPosition(e), moveDir, clawFlip, false, clawScale, clawColor, clawTrailColor);
    }
}
