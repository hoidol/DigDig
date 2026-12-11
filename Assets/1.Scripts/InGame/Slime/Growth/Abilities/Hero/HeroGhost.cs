using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 네크로멘서 발동 스킬의 망령: 적 주 경로(EnemyFieldController.MainRoute)를 끝 → 처음으로 거꾸로 따라가고, 처음에 닿으면 다시 끝에서
// 닿은 적(radius 안)에게 같은 적은 hitInterval초마다 피해. duration초 뒤 사라짐
// 그림 = (2026-12-08) 프리팹 `3.Prefabs/Hero/Skill/Necromancer/1_Ghost_Fx` (망령 스킬 프리팹 1_Ghost의 ghostPrefab, 그림·크기·색·정렬은 프리팹에서)
//        프리팹이 비면 예전처럼 슬라임 몸 스프라이트를 반투명 보라색으로 (실행 중 생성)
public class HeroGhost : MonoBehaviour
{
    [Tooltip("망령 그림 (비우면 자식 중 첫 SpriteRenderer). 그림은 왼쪽을 보게, 오른쪽으로 갈 때 flipX")]
    public SpriteRenderer body;
    [Tooltip("(2026-12-08) 이동 방향으로 기울이는 최대 각도 (90 = 위·아래로 갈 때 위·아래를 봄, 0 = 좌우 뒤집기만)")]
    public float maxTilt = 90f;
    [Tooltip("방향을 바꾸는 속도 (초당 각도)")]
    public float turnSpeed = 720f;
    [Header("할퀴기 (2026-12-11 사용자: 닿은 적을 할키 할퀴기 이펙트로, 색만 보라)")]
    public Color clawColor = new Color(0.92f, 0.8f, 1f, 1f);
    public Color clawTrailColor = new Color(0.6f, 0.2f, 1f, 0.6f);
    public float clawScale = 1f;

    NecromancerHero owner;
    float timer, speed, radius, hitInterval;
    int targetIdx;
    Vector2 moveDir = Vector2.left;
    bool clawFlip;
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    public static int ActiveCount { get; private set; }

    public static HeroGhost Spawn(Slime slime, NecromancerHero owner, float duration, float speed, float radius, float hitInterval, HeroGhost prefab = null)
    {
        var paths = EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null;
        if (paths == null || paths.Length == 0)
            return null;
        if (prefab != null)
        {
            var g = Instantiate(prefab, paths[paths.Length - 1].position, Quaternion.identity);
            g.name = "HeroGhost";
            g.owner = owner;
            g.timer = duration;
            g.speed = speed;
            g.radius = radius;
            g.hitInterval = hitInterval;
            g.targetIdx = paths.Length - 2;
            g.sr = g.body != null ? g.body : g.GetComponentInChildren<SpriteRenderer>(true);
            ActiveCount++;
            return g;
        }
        var go = new GameObject("HeroGhost");
        var ghost = go.AddComponent<HeroGhost>();
        ghost.owner = owner;
        ghost.timer = duration;
        ghost.speed = speed;
        ghost.radius = radius;
        ghost.hitInterval = hitInterval;
        go.transform.position = paths[paths.Length - 1].position;
        ghost.targetIdx = paths.Length - 2;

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
        ActiveCount++;
        return ghost;
    }

    SpriteRenderer sr;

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
        var paths = EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null;
        if (paths == null || paths.Length == 0)
            return;
        if (targetIdx < 0)
        {
            transform.position = paths[paths.Length - 1].position; // 처음에 닿으면 다시 끝에서
            targetIdx = paths.Length - 2;
            if (targetIdx < 0)
                return;
        }
        Vector2 target = paths[targetIdx].position;
        Vector2 d = target - (Vector2)transform.position;
        if (d.sqrMagnitude > 0.000001f)
            moveDir = d.normalized;
        Face(d);
        transform.position = Vector2.MoveTowards(transform.position, target, speed * Time.deltaTime);
        if (((Vector2)transform.position - target).sqrMagnitude < 0.0001f)
            targetIdx--;
    }

    // (2026-12-08 사용자) 이동 방향을 바라봄: 그림은 왼쪽을 봄 → 오른쪽으로 갈 때 flipX + 위·아래로 갈 땐 그쪽으로 기울임 (그림 = sr 오브젝트를 돌림)
    void Face(Vector2 dir)
    {
        if (sr == null || dir.sqrMagnitude < 0.000001f)
            return;
        if (Mathf.Abs(dir.x) > 0.001f)
            sr.flipX = dir.x > 0f;
        // 바라보는 쪽(오른쪽이면 +x, 왼쪽이면 -x)에서 이동 방향까지 각도
        float ang = sr.flipX ? Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg : Mathf.Atan2(dir.y, -dir.x) * Mathf.Rad2Deg * -1f;
        ang = Mathf.Clamp(Mathf.DeltaAngle(0f, ang), -maxTilt, maxTilt);
        float cur = sr.transform.localEulerAngles.z;
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.MoveTowardsAngle(cur, ang, turnSpeed * Time.deltaTime));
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
