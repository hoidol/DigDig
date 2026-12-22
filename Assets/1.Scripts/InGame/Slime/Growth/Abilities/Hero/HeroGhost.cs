using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 네크로멘서 발동 스킬의 망령. 닿은 적(radius 안)에게 같은 적은 hitInterval초마다 피해. duration초 뒤 사라짐
// (2026-12-15 사용자) 움직임: 적 경로 끝(주 경로 마지막 지점)에서 나와 경로 전체를 거꾸로 타고 올라감 → 경로 처음에 닿거나 시간이 끝나면 사라짐
//   여러 마리가 동시에 있을 수 있음(쿨타임만 끝나면 또 소환)
//   (이전 2026-12-13: 슬라임 자리에서 나와 공격 범위 안 가장 먼저 태어난 적에게 다가간 뒤 그 적이 온 길을 거슬러 오름)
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

    // route = 거슬러 오를 경로 (출발 → 도착 순서). 마지막 지점에서 시작
    public static HeroGhost Spawn(Slime slime, NecromancerHero owner, Transform[] route, float duration, float speed, float radius, float hitInterval, HeroGhost prefab = null)
    {
        if (route == null || route.Length == 0 || route[route.Length - 1] == null)
            return null;
        Vector3 start = route[route.Length - 1].position;
        start.z = slime.transform.position.z;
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
        if (owner != null && owner.ghostSkill != null && owner.ghostSkill.ghostMaterial != null && ghost.sr != null) // (2026-12-22 사용자) 영혼 셰이더
            ghost.sr.sharedMaterial = owner.ghostSkill.ghostMaterial;
        if (owner != null && owner.ghostSkill != null && owner.ghostSkill.ghostFxPrefab != null) // (2026-12-22 사용자) 망령을 스킬처럼 (오라·꼬리 등)
            Instantiate(owner.ghostSkill.ghostFxPrefab, ghost.transform, false);
        ghost.timer = duration;
        ghost.speed = speed;
        ghost.radius = radius;
        ghost.hitInterval = hitInterval;
        ghost.route = route;
        ghost.routeIdx = route.Length - 2; // 시작 = 마지막 지점, 다음 목표 = 그 앞 지점
        ghost.InitFacing();
        ActiveCount++;
        return ghost;
    }

    Transform[] route;   // 거슬러 오를 경로
    int routeIdx = -1;   // 다음에 향할 경로 지점 (줄어듦)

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
        if (hits.Count > 0)
            SoundManager.Play(SFXType.NecromancerGhostClaw); // (2026-12-19 사용자) 할퀴는 소리 (여러 적을 한꺼번에 쳐도 1번, 잦으면 Sound Picker 최소 간격)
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
