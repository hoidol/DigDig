using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;
using System.Linq;
using DG.Tweening;
using Cysharp.Threading.Tasks;
using TMPro;
public abstract class Enemy : MonoBehaviour, IHittable
{
    public EnemyType enemyType; // 적 종류 구분
    [System.NonSerialized] public float lastHitFxTime = -1f, lastBigHitFxTime = -1f, lastWeakFxTime = -1f; // (2026-12-03) 적중 이펙트 간격 (EnemyHitFx)

    public DefenceType defenceType;
    public EnemyData enemyData; //게임 데이터
    [field: SerializeField]
    public StatusEffectHandler statusEffectHandler
    {

        get; private set;
    }
    public float MaxHp => maxHp;
    [SerializeField] public float maxHp;//{ get; private set; }
    public float CurHp => curHp;
    [field: SerializeField] public float curHp;// { get; private set; }

    [SerializeField] protected Transform root;
    [SerializeField] protected Transform hpPoint;
    public Transform HpPoint => hpPoint != null ? hpPoint : transform; // 머리 위 체력바·데미지 텍스트 위치
    [Tooltip("맞는 위치(몸통). 번개 연쇄 선 등이 여기를 향함. 비우면 적 위치(발밑)")]
    [SerializeField] protected Transform hitPoint;
    public Vector3 HitPosition => hitPoint != null ? hitPoint.position : transform.position;

    // 적이면 HitPoint, 그 외(돌 등)는 Transform 위치
    public static Vector3 GetHitPosition(IHittable target)
    {
        return target is Enemy enemy ? enemy.HitPosition : target.Transform.position;
    }
    // 머리 위 체력바(EnemyWorldCanvas) 사용 여부
    public virtual bool UseHpUI => true;
    // 큰 체력바(체력 글씨 포함) 사용: 엘리트·보너스 엘리트·보스·보급 적
    public virtual bool UseBigHpUI => enemyType != EnemyType.Normal;

    // (2026-12-19 사용자) 보급 적(EnemyType.Supply) 삭제 → 보급품은 wave 10·20·30·40 끝에 (ItemSupplySystem). enum 값만 남김
    protected Rigidbody2D rg2d;
    public Rigidbody2D Rigidbody2D => rg2d;
    protected Collider2D col2d;
    // (2026-12-01) 몸통(충돌 범위)에서 p와 가장 가까운 점. 근거리 휘두르기 판정이 타겟 탐색(OverlapCircle = 충돌 범위 기준)과 같도록
    public Vector2 ClosestBodyPoint(Vector2 p) =>
        col2d != null && col2d.enabled ? col2d.ClosestPoint(p) : (Vector2)transform.position;
    public bool followingPlayer;

    public Transform Transform => transform;


    public float apearTime = 2; //떨어지면서 등장하는 시간
    public const float MOVE_SPEED = 2; //떨어지면서 등장하는 시간

    public EnemyDamageData damageData = new EnemyDamageData();
    // public TMP_Text hpText;
    public int pathIdx; // 다음에 향할 route 지점 인덱스
    // (2026-11-24) 이 적이 걷는 경로 (출발 → 도착). Spawn 때 기본 = 주 경로(EnemyFieldController.MainRoute), 일반 적은 SetRoute로 갈래 지정
    [System.NonSerialized] public Transform[] route;
    Vector2 moveDir; // pathIdx 지점으로 전환할 때 캐싱한 이동 방향 (목표 지점을 지나쳤는지 판정용)
    int moveDirIdx = -1; // moveDir가 어느 pathIdx 기준인지. -1이면 다시 계산
    [SerializeField] private  EnemyDefence enemyDefence;

    // 스프라이트 프리팹(자식)의 Animator. Walk = 기본(이동), 죽으면 Dead 재생 후 끝나면 비활성화
    public Animator animator;
    public static readonly int WALK_ANIM_HASH = Animator.StringToHash("Walk");
    public static readonly int DEAD_ANIM_HASH = Animator.StringToHash("Dead");
    // Dead 애니메이션이 끝나지 않는 경우(상태 없음·속도 0 등) 대비 최대 대기 시간
    public const float DEAD_ANIM_MAX_TIME = 3f;
    // Dead 애니메이션이 완전히 끝나기 이만큼(초) 전에 비활성화 (마지막 프레임에 멈춰 보이거나 루프 클립이 처음으로 튀는 것 방지). 최소 1프레임 전
    public const float DEAD_ANIM_END_EARLY_TIME = 0.1f;
    // 처치되어 Dead 애니메이션 재생 중 (충돌·이동 없음, 끝나면 비활성화 후 풀로)
    public bool IsDying { get; private set; }
    float dyingTimer;

    public virtual void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        PrepareAnimator(animator);
        rg2d = GetComponent<Rigidbody2D>();
        col2d = GetComponent<Collider2D>();
        statusEffectHandler = GetComponent<StatusEffectHandler>();
        statusEffectHandler?.Init();
        enemyDefence = GetComponent<EnemyDefence>();
        // 프리팹에 방어 컴포넌트가 없으면 defenceType에 맞는 것을 붙임
        if (enemyDefence == null)
            enemyDefence = (EnemyDefence)gameObject.AddComponent(EnemyDefence.GetDefenceClass(DefenceType));
        // (2026-12-04) 피격 번쩍임 (몸 그림 = EnemyBody 아래, 그림이 바뀌면 SetBodySkin에서 다시 지정)
        if (!TryGetComponent(out hitFlash))
            hitFlash = gameObject.AddComponent<HitFlash>();
        if (bodyRoot == null)
            bodyRoot = FindBodyRoot();
        hitFlash.SetTarget(bodyRoot != null ? bodyRoot : transform);
    }
    HitFlash hitFlash;
    // (2026-12-12 사용자) 평소 피격보다 센 흰 번쩍임 (제일검 검기 질주 칼에 맞을 때). brighten = 0~1 밝기, duration = 사라지는 시간
    public void FlashStrong(float brighten, float duration) { if (hitFlash != null) hitFlash.Flash(1f, brighten, duration); }
    //적 생성 시 호출
    public int wave;
    public AllyUnitDamageData killedBy; // 처치한 공격 (코인 타일이 처치한 유닛인지 확인. 지급 후 null)
    // 이동 막기 (철벽 슬라임 방패 등). 막는 쪽이 여러 개일 수 있어 개수로 관리, 0이면 이동
    int blockerCount;
    public bool IsBlocked => CanBeBlocked && blockerCount > 0;
    // 엘리트/보스는 막기 무시 (방패에 닿아도 계속 이동, 막기 슬롯도 차지하지 않음)
    public virtual bool CanBeBlocked => !IsEliteOrBoss;
    public bool IsEliteOrBoss => this is EliteEnemy || this is Boss;
    public void AddBlocker() => blockerCount++;
    public void RemoveBlocker() => blockerCount = Mathf.Max(0, blockerCount - 1);
    // (2026-11-28) 붙잡힘 (가디언 쉴드 방패 돌진): 엘리트·보스도 자기 이동을 멈추고 붙잡은 쪽이 위치를 옮김. 놓으면 ResetPathToNearest
    int pinCount;
    public bool IsPinned => pinCount > 0;
    public void AddPin() => pinCount++;
    public void RemovePin() => pinCount = Mathf.Max(0, pinCount - 1);
    // 풀링 재사용 구분용 (Spawn마다 증가). 막는 쪽이 이전 생애의 적을 해제하지 않도록 확인
    public int SpawnId { get; private set; }

    // 마지막으로 피해를 준 아군 (처치 판정용, 스폰마다 초기화)
    public IAllyUnit LastAttacker { get; private set; }

    // (2026-11-24) 소환 순서 (게임 전체 통틀어 증가). 타겟 방식 First = 사거리 안에서 이 값이 가장 작은 적
    static long spawnOrderCounter;
    public long SpawnOrder { get; private set; }

    public virtual void Spawn(Vector2 pos, int wave)
    {
        SpawnOrder = ++spawnOrderCounter;
        LastAttacker = null;
        this.wave = wave;
        killedBy = null;
        IsDying = false;
        // 위치를 먼저 정하고 활성화 → 풀에서 꺼낸 적이 이전 위치(죽은 자리)에서 켜졌다가 옮겨지지 않게.
        // rigidbody 위치도 바로 맞춤 (transform만 바꾸면 다음 물리 단계까지 이전 위치에 남아 한두 프레임 튐)
        transform.position = pos;
        gameObject.SetActive(true);
        rg2d.position = pos;
        rg2d.linearVelocity = Vector2.zero;
        statusEffectHandler?.Reset();
        pathIdx = 0;
        route = EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null;
        moveDirIdx = -1;
        blockerCount = 0;
        pinCount = 0;
        SpawnId++;
        Apear();
        ApplyBodySkin(); // (2026-11-30) wave에 맞는 몸 그림 (일반 적만) → 그 Animator로 아래 Walk 재생
        hitStopUntil = 0f; // 풀 재사용: 히트스톱으로 멈춘 애니메이션 되돌림
        hitStopAnimPaused = false;
        ResetBodyFeel(); // 풀 재사용: 펀치·밀림 중에 꺼진 몸 그림 자리 되돌림
        if (animator != null)
            animator.speed = 1f;
        maxHp = GetHp();
        maxHp *= EnemyTrait.Begin(this); // (2026-12-28 사용자) 적 특성 (질주·거대 등 체력 배율, 맵 고유 특성 포함)
        curHp = maxHp;
        if (UseHpUI)
            EnemyWorldCanvas.Instance?.Attach(this); // 머리 위 체력바
        // 풀에서 재사용될 때 Dead 상태에 멈춰 있지 않도록 Walk부터
        ResetBodyScales();
        PlayAnim(WALK_ANIM_HASH);
        StrongEnemyGuard.Begin(this); // (2026-12-07) 엘리트·보스 방어 스킬 (면역 쉴드)

        // damageData.damage = GetAttackPower();
    }

    // 최종 체력 = 페이즈 체력 * 에너미 배율
    public float GetHp()
    {
        float hp = GetWaveHp(wave);

        // 시간에 따른 체력 증가 (주석 처리)
        // float nextHp = GetWaveHp(wave + 1);
        // // 10초 단위로 끊어서 웨이브 진행률 계산 (0~1)
        // float elapsed = GameSetting.WAVE_TIME - GameManager.Instance.mainWaveTimer;
        // int timeStep = Mathf.FloorToInt(elapsed / GameSetting.ENEMY_HP_INCREASE_INTERVAL);
        // float progress = Mathf.Clamp01(timeStep * GameSetting.ENEMY_HP_INCREASE_INTERVAL / GameSetting.WAVE_TIME);
        // hp += (nextHp - hp) * GameSetting.ENEMY_HP_REACH_RATIO * progress;

        return hp * enemyData.hpMultiplier;
    }

    // 페이즈 시작 체력 = enemyHp * (1 + addHpRatioPerWave * wave) * multiHpPerWave^wave
    float GetWaveHp(int wave) => CalcWaveHp(GameManager.Instance.stageData, wave);

    // (2026-11-26) 계산만 따로 (테스트 패널 체력 표시도 같이 씀). wave = waveIdx(0부터)
    public static float CalcWaveHp(StageData stageData, int wave)
    {
        // float hp = stageData.enemyHp + (stageData.enemyHp * (1f + stageData.addHpRatioPerWave) * (float)wave);
        // float hp = stageData.enemyHp + stageData.enemyHp * ((1 + stageData.addHpRatioPerWave) * wave);
        if (stageData == null)
            return 0f;
        float hp = stageData.enemyHp * (1 + stageData.addHpRatioPerWave * wave);

        // 5 wave 구간 배율 (StageData.cycleHpMuls, GameSetting.HP_CYCLE_WAVE_INTERVAL)
        return hp * Mathf.Pow(stageData.multiHpPerWave, wave) * stageData.GetCycleHpMul(wave);
    }

    // 최종 공격력 = enemyAtk * (1 + addAtkRatioPerWave * wave) * multiAtkPerWave^wave * 에너미 배율
    // public float GetAttackPower()
    // {
    //     StageData stageData = GameManager.Instance.stageData;
    //     int wave = GameManager.Instance.wave;
    //     float atk = stageData.enemyAtk * (1 + stageData.addAtkRatioPerWave * wave);
    //     atk *= Mathf.Pow(stageData.multiAtkPerWave, wave);
    //     return atk * enemyData.attackPowerMultiplier;
    // }

    const float APEAR_POP_DURATION = 0.15f;
    public virtual void Apear()
    {
        gameObject.SetActive(true);

        if (col2d != null)
            col2d.enabled = false;

        transform.DOKill();
        transform.localScale = Vector3.zero;
        transform.DOScale(1f, APEAR_POP_DURATION).SetEase(Ease.OutBack)
            .OnComplete(() =>
            {
                // 등장 중에 죽었으면 충돌을 다시 켜지 않음
                if (col2d != null && !IsDying)
                    col2d.enabled = true;
            });
    }


    // 모든 적 정지 (모래시계 권능). Time.time 기준
    static float freezeAllUntil;
    public static bool IsFrozenAll => Time.time < freezeAllUntil;
    public static void FreezeAll(float seconds) => freezeAllUntil = Mathf.Max(freezeAllUntil, Time.time + seconds);
    public static void ClearFreezeAll() => freezeAllUntil = 0f;

    // (2026-12-11 사용자) 히트스톱 = 게임 전체(timeScale) 대신 맞은 적만 잠깐 멈춤 (이동·애니메이션). 실제 시간 기준
    float hitStopUntil;
    bool hitStopAnimPaused;
    public bool IsHitStopped => Time.unscaledTime < hitStopUntil;
    public void PlayHitStop(float seconds)
    {
        if (seconds <= 0f || IsDying)
            return;
        hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
    }

    #region 스킬 타격 그림 효과 (2026-12-11 사용자)
    // 게임 오브젝트(이동·경로·충돌)는 그대로, 몸 그림 자리(Root/EnemyBody)만 잠깐 찌그러지거나(펀치) 밀렸다 돌아옴.
    // root는 좌우 뒤집기(scale.x)·피격 흔들림(DOShakeRotation)이 쓰므로 bodyRoot에만. 수치는 HeroImpact에서
    bool bodyBaseCached;
    Vector3 bodyBasePos, bodyBaseScale;
    float punchStart = -1f, punchTime;
    Vector2 punchAmount;
    float knockStart = -1f, knockTime;
    Vector2 knockWorld;
    bool knockSway; // (2026-12-12) true = 밀렸다 돌아오며 흔들림 (PlayVisualSway)

    bool CacheBodyBase()
    {
        if (bodyRoot == null)
            bodyRoot = FindBodyRoot();
        if (bodyRoot == null)
            return false;
        if (!bodyBaseCached)
        {
            bodyBaseCached = true;
            bodyBasePos = bodyRoot.localPosition;
            bodyBaseScale = bodyRoot.localScale;
        }
        return true;
    }

    // amount = (가로 늘어남, 세로 늘어남) 비율. 맞는 순간 가장 크게 → 흔들리며 원래대로
    public void PlayHitPunch(Vector2 amount, float time)
    {
        if (time <= 0f || !CacheBodyBase())
            return;
        punchAmount = amount;
        punchTime = time;
        punchStart = Time.time;
    }

    // worldDir = 밀리는 방향(월드), distance = 월드 거리. 빠르게 밀렸다 천천히 돌아옴
    public void PlayVisualKnock(Vector2 worldDir, float distance, float time)
    {
        if (time <= 0f || distance <= 0f || !CacheBodyBase())
            return;
        if (worldDir.sqrMagnitude < 0.0001f)
            worldDir = UnityEngine.Random.insideUnitCircle;
        knockWorld = worldDir.normalized * distance;
        knockTime = time;
        knockStart = Time.time;
        knockSway = false;
    }

    // (2026-12-12 사용자) 관성 흔들림: worldDir 쪽으로 밀렸다 → 반대로 넘어왔다 → 줄어들며 멈춤 (가디언 방패 돌진이 끝나 놓인 적)
    public void PlayVisualSway(Vector2 worldDir, float distance, float time)
    {
        PlayVisualKnock(worldDir, distance, time);
        if (knockStart >= 0f)
            knockSway = true;
    }

    void ResetBodyFeel()
    {
        punchStart = knockStart = -1f;
        if (bodyBaseCached && bodyRoot != null)
        {
            bodyRoot.localPosition = bodyBasePos;
            bodyRoot.localScale = bodyBaseScale;
        }
    }

    protected virtual void LateUpdate()
    {
        if (!bodyBaseCached || bodyRoot == null || (punchStart < 0f && knockStart < 0f))
            return;
        Vector3 scale = bodyBaseScale;
        if (punchStart >= 0f)
        {
            float t = (Time.time - punchStart) / punchTime;
            if (t >= 1f)
                punchStart = -1f;
            else
            {
                float f = Mathf.Cos(t * Mathf.PI * 3f) * (1f - t) * (1f - t); // 1에서 시작해 한 번 반대로 튕기고 0
                scale = new Vector3(bodyBaseScale.x * (1f + punchAmount.x * f), bodyBaseScale.y * (1f + punchAmount.y * f), bodyBaseScale.z);
            }
        }
        Vector3 pos = bodyBasePos;
        if (knockStart >= 0f)
        {
            float t = (Time.time - knockStart) / knockTime;
            if (t >= 1f)
                knockStart = -1f;
            else
            {
                const float OUT = 0.25f; // 앞 25% 동안 밀리고 나머지로 돌아옴
                float f = knockSway
                    ? Mathf.Sin(t * Mathf.PI * 3.5f) * (1f - t) * (1f - t) // 밀림 → 반대로 넘어옴 → 줄어들며 멈춤
                    : t < OUT ? 1f - (1f - t / OUT) * (1f - t / OUT) : 1f - Mathf.SmoothStep(0f, 1f, (t - OUT) / (1f - OUT));
                Transform parent = bodyRoot.parent;
                Vector3 local = parent != null ? parent.InverseTransformVector(knockWorld) : (Vector3)knockWorld;
                local.z = 0f;
                pos = bodyBasePos + local * f;
            }
        }
        bodyRoot.localScale = scale;
        bodyRoot.localPosition = pos;
    }
    #endregion

    void UpdateHitStopAnim()
    {
        bool stop = IsHitStopped && !IsDying;
        if (stop == hitStopAnimPaused)
            return;
        hitStopAnimPaused = stop;
        if (animator != null)
            animator.speed = stop ? 0f : 1f;
    }

    public virtual void Update()
    {
        UpdateHitStopAnim();
        if (IsDying)
        {
            UpdateDying();
            return;
        }

        if (!GameManager.Instance.isPlaying)
        {
            rg2d.linearVelocity = Vector2.zero;
            return;
        }

        if ((statusEffectHandler != null && statusEffectHandler.IsStunned) || IsBlocked || IsPinned || IsFrozenAll || IsHitStopped)
        {
            rg2d.linearVelocity = Vector2.zero;
            return;
        }


        UpdateMoving();
    }

    const float PATH_ARRIVE_DISTANCE = 0.1f;

    // 경로 지정 (일반 적 = 소환 지점마다 다른 갈래). startIdx = 처음 향할 지점 (보통 0 = 출발 지점, 이미 그 자리에 있으면 바로 다음으로)
    public void SetRoute(Transform[] newRoute, int startIdx = 0)
    {
        route = newRoute;
        pathIdx = startIdx;
        moveDirIdx = -1;
    }

    // (2026-11-28) 다른 자리로 옮겨진 뒤 (방패 돌진에 끌려감) 지금 위치에서 가장 가까운 경로 구간의 다음 지점부터 다시 이동
    public void ResetPathToNearest()
    {
        Transform[] paths = route ?? (EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null);
        if (paths == null || paths.Length < 2)
            return;
        Vector2 pos = transform.position;
        float best = float.MaxValue;
        int bestNext = pathIdx;
        for (int i = 0; i < paths.Length - 1; i++)
        {
            Vector2 a = paths[i].position, b = paths[i + 1].position, ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(pos - a, ab) / ab.sqrMagnitude) : 0f;
            float d = (a + ab * t - pos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                bestNext = i + 1;
            }
        }
        SetRoute(paths, bestNext);
        if (rg2d != null)
            rg2d.position = pos;
    }

    // route[pathIdx]를 향해 이동, 도착하면 다음 지점으로. 마지막 지점 도착 시 ReachPathEnd
    // 방향은 지점 전환 시 한 번만 계산(moveDir)하고, 남은 거리를 그 방향으로 투영해서
    // 0 이하(= 지나침)거나 이번 프레임 이동량 이하면 지점에 스냅 후 다음 지점으로 → 목표를 넘어가지 않음
    public virtual void UpdateMoving()
    {
        Transform[] paths = route ?? EnemyFieldController.Instance.MainRoute;
        float slowRate = statusEffectHandler != null ? statusEffectHandler.SlowRate : 1f;
        if (IsEliteOrBoss) // (2026-12-08 사용자) 엘리트·보스는 둔화 효과 절반 (80% 느려짐 → 40%), 스턴 시간 절반과 같은 규칙
            slowRate = StatusEffectHandler.ToBigEnemySlowRate(slowRate);
        float speed = enemyData.moveSpeed * slowRate * EnemyTrait.GetSpeedMul(this); // (2026-12-28) 적 특성 질주·거대
        float arriveDist = Mathf.Max(PATH_ARRIVE_DISTANCE, speed * Time.deltaTime);

        Vector2 pos = transform.position;
        while (pathIdx < paths.Length)
        {
            Vector2 target = paths[pathIdx].position;
            if (moveDirIdx != pathIdx)
            {
                moveDir = (target - pos).normalized;
                moveDirIdx = pathIdx;
            }

            if (Vector2.Dot(target - pos, moveDir) > arriveDist)
                break;

            pos = target;
            transform.position = target;
            pathIdx++;
        }

        if (pathIdx >= paths.Length)
        {
            ReachPathEnd();
            return;
        }

        rg2d.linearVelocity = moveDir * speed;
        UpdateFacing(moveDir);
    }

    // 경로 끝 도착: 캐릭터 체력 감소 후 제거 (보상 없음)
    protected virtual void ReachPathEnd()
    {
        rg2d.linearVelocity = Vector2.zero;
        ItemSupply.NotifyEnemyLeaked(this); // (2026-12-14) 상점 아이템: 마지막 방어선
        Slime.Instance.TakeDamage(damageData);
        Destroy();
    }


    public virtual void ApplyStatusEffect(StatusEffect effect)
    {
        if (statusEffectHandler == null)
        {
            statusEffectHandler = GetComponent<StatusEffectHandler>();
            if (statusEffectHandler == null)
            {
                statusEffectHandler = gameObject.AddComponent<StatusEffectHandler>();
            }
        }
        statusEffectHandler.Apply(effect);
    }
    public virtual void CancelAttack()
    {

    }



    // IHittable 인터페이스 구현 부
    public const float HIT_FLASH_INDIRECT = 0.5f; // (2026-12-04) 직접 공격이 아닌 피해(화상·출혈 틱, 번개 연쇄 등) 번쩍임 세기
    public virtual void TakeDamage(DamageData damage)
    {
        if (curHp <= 0)
            return;
        // (2026-12-28 사용자) 적 특성: 보호막이 막으면 피해 없음. 맞으면 은신이 잠깐 드러나고 재생이 멈춤
        if (EnemyTrait.OnHit(this, damage, hpPoint != null ? (Vector2)hpPoint.position : (Vector2)transform.position))
            return;
        // 방어 타입 배율, 만능 공격, 거인 사냥 배율은 EnemyDefence에서 계산
        float multiplier = enemyDefence.CalculateDamage(damage);
        // (2026-12-07) 강적 면역 쉴드: (2026-12-15 사용자) 피해 면역이면 받는 피해 30%만 + 쉴드 출렁 (이전: 피해 0 + "[면역]")
        StrongEnemyGuard guard = StrongEnemyGuard.Get(this);
        if (guard != null && guard.ReducesDamage)
        {
            multiplier *= StrongEnemyGuard.DAMAGE_TAKEN_RATE;
            guard.OnReduced();
        }
        // 낙인 중첩만큼 받는 피해 증가 (모든 공격)
        if (statusEffectHandler != null)
            multiplier *= statusEffectHandler.StigmaDamageMul * statusEffectHandler.CurseDamageMul;
        // 피해 숫자 연출용: 방어 타입 표 배율(약점·내성, 만능은 1)과 최대 체력(피해량 비례 크기)
        float typeMultiplier = damage.IgnoreDefence ? 1f : DefenceInfo.Get(damage.attackType, defenceType);
        // (2026-12-28 사용자) 적 특성 약점(화염 약점 등): 그 미니언 피해 배율, 약점 적중 연출도 같이
        float traitMul = EnemyTrait.GetDamageMul(this, damage);
        if (traitMul != 1f)
        {
            multiplier *= traitMul;
            typeMultiplier *= traitMul;
        }
        // (2026-12-14) 상점 아이템: 슬라임·정예 칸 미니언 공격의 피해 배율·치명타 조정 (첫 타·상성·확정 치명타 등)
        ItemHitContext itemHit = ItemSupply.BeforeHit(this, damage, typeMultiplier);
        if (itemHit != null)
            multiplier *= itemHit.damageMul;
        float prevHp = curHp;
        if (damage is AllyUnitDamageData ad)
            ad.hitBigEnemy = enemyType != EnemyType.Normal; // 엘리트·보스 치명타 배율용 (처럴)
        curHp = Mathf.Max(0, curHp - damage.ApplyDamage(hpPoint.transform.position, multiplier, typeMultiplier, maxHp));
        ItemSupply.RestoreHit(itemHit);
        // 피해 집계: 실제로 줄어든 체력만 (마무리 일격의 넘친 피해 제외)
        DamageMeterSystem.Record(damage, prevHp - curHp);
        if (damage.Attacker != null)
            LastAttacker = damage.Attacker; // (2026-11-21) 마지막으로 때린 아군 (경험치 룬: 처치한 유닛 판정)
        // if (curHp > 1)
        //     hpText.text = ((int)curHp).ToString();
        // else if (0 < curHp && curHp <= 1)
        //     hpText.text = "1";

        OnHpChanged();
        EnemyHitFx.OnHit(this, damage, prevHp - curHp); // (2026-12-03) 모든 아군 적중 이펙트 (미니언·용사 공통)
        if (prevHp > curHp && hitFlash != null)
        {
            // (2026-12-23 사용자) 약점 적중 = 몸 찌그러짐 + 센 번쩍임 (같은 적 간격 EnemyHitFx.WEAK_INTERVAL)
            if (EnemyHitFx.IsWeakHit(damage, typeMultiplier) && Time.time - lastWeakFxTime >= EnemyHitFx.WEAK_INTERVAL)
            {
                lastWeakFxTime = Time.time;
                hitFlash.Flash(1f, EnemyHitFx.WEAK_FLASH_BRIGHTEN, EnemyHitFx.WEAK_FLASH_TIME);
                PlayHitPunch(EnemyHitFx.WEAK_PUNCH, EnemyHitFx.WEAK_PUNCH_TIME);
            }
            else
                hitFlash.Flash(damage is AllyUnitDamageData ? 1f : HIT_FLASH_INDIRECT); // (2026-12-04) 피격 번쩍임 (지속 피해 등은 약하게)
        }
        if (curHp >= 1)
        {
            EliteHitEffect.OnHit(this, damage); // (2026-11-30) 정예 버프: 미니언 공격 시 확률로 슬로우·출혈
            ItemSupply.NotifyAllyHit(this, damage); // (2026-12-14) 상점 아이템: 적중 시 슬로우·스턴 등
        }
        if (curHp < 1)
        {
            curHp = 0; // 0~1 사이로 남으면 같은 프레임 다른 탄에 다시 죽어 EnemyDeadEvent가 중복 발행됨
            killedBy = damage as AllyUnitDamageData;
            Reward();
            Destroy();
        }
        ItemSupply.AfterHit(itemHit); // (2026-12-14) 상점 아이템: 치명타 스턴·처형 등 (처치·제거까지 끝난 뒤)
    }

    // 프리팹에 지정된 방어 타입 (StageData 적 프리팹 딕셔너리 키와 같은 값). 엘리트는 EnemyData를 Normal로 공유하므로 enemyData 기준이 아님
    public DefenceType DefenceType => defenceType;

    // (2026-12-05) 방어 타입 바꾸기 (보스 = 시트 BossDefenceType, 테스트 E키). 방어 컴포넌트도 그 타입 것으로 교체
    public void SetDefenceType(DefenceType type)
    {
        defenceType = type;
        // 데이터(체력 배율·이동 속도)도 그 방어 타입 것으로 (EnemyData.csv, 없으면 EnemyManager가 Normal로 대체)
        EnemyData data = EnemyManager.GetEnemyData(enemyType, type);
        if (data != null)
            enemyData = data;
        EnemyDefence cur = GetComponent<EnemyDefence>();
        if (cur != null && cur.DefenceType == type)
        {
            enemyDefence = cur;
            return;
        }
        if (cur != null)
            DestroyImmediate(cur);
        enemyDefence = (EnemyDefence)gameObject.AddComponent(EnemyDefence.GetDefenceClass(type));
    }

    public int face;
    public void UpdateFacing(Vector2 vec)
    {
        face = vec.x >= 0 ? 1 : -1;
        // (2026-12-03) 그림은 모두 왼쪽을 봄 (프리팹 크기는 양수) → 오른쪽으로 갈 때 뒤집음
        root.localScale = new Vector3(-face, 1, 1);
    }


    // (2026-12-28) 소환 직후 체력 배율 (적 특성 쌍둥이 엘리트 = 70%)
    public void ScaleHp(float mul)
    {
        if (mul <= 0f || Mathf.Approximately(mul, 1f))
            return;
        maxHp *= mul;
        curHp = maxHp;
        OnHpChanged();
    }

    // (2026-12-28) 체력 회복 (적 특성 재생). 최대 체력을 넘지 않음
    public void Heal(float amount)
    {
        if (amount <= 0f || curHp <= 0f || IsDying)
            return;
        curHp = Mathf.Min(maxHp, curHp + amount);
        OnHpChanged();
    }

    protected virtual void OnHpChanged()
    {
        EnemyWorldCanvas.Instance?.Refresh(this);
    }
    public virtual void Reward()
    {
        
    }
    // 처치(체력 0) 또는 경로 끝 도착 시. 처치면 Dead 애니메이션 후 비활성화, 경로 끝이면 바로 비활성화
    public virtual void Destroy()
    {
        if (IsDying)
            return;
        StrongEnemyGuard.End(this);
        EnemyTrait.End(this);
        EffectManager.Instance.Play(EffectType.StoneBreak, transform.position);
        GameEventBus.Publish(new EnemyDeadEvent(this));
        GameResultStats.RecordEnemyRemoved(this, curHp <= 0); // (2026-11-27) 결과 화면: 처치 / 경로 끝 도착
        if (curHp <= 0)
            ItemSupply.NotifyEnemyKilled(this); // (2026-12-14) 상점 아이템: 처치한 유닛(LastAttacker) 기준 효과
        if (curHp <= 0)
            SoundManager.Play(this is Boss ? SFXType.BossDead : SFXType.EnemyDead);

        if (curHp <= 0 && HasAnimState(DEAD_ANIM_HASH))
            StartDying();
        else
            Deactivate();
    }

    void StartDying()
    {
        IsDying = true;
        dyingTimer = 0;
        if (col2d != null)
            col2d.enabled = false;
        rg2d.linearVelocity = Vector2.zero;
        EnemyWorldCanvas.Instance?.Release(this); // Dead 애니메이션 중엔 체력바 숨김
        PlayAnim(DEAD_ANIM_HASH);
    }

    // Dead 상태의 재생이 한 번 끝나기 직전(DEAD_ANIM_END_EARLY_TIME 전)에 비활성화. Dead 클립이 루프여도 한 번만 보여줌
    void UpdateDying()
    {
        rg2d.linearVelocity = Vector2.zero;
        dyingTimer += Time.deltaTime;
        if (dyingTimer >= DEAD_ANIM_MAX_TIME || IsDeadAnimEnd())
            Deactivate();
    }

    bool IsDeadAnimEnd()
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return true;
        if (animator.IsInTransition(0))
            return false;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.shortNameHash != DEAD_ANIM_HASH)
            return false;
        // 남은 재생 시간(초) = 남은 비율 × 클립 길이 / 재생 속도
        float speed = Mathf.Abs(info.speed * info.speedMultiplier * animator.speed);
        if (speed <= 0f)
            return false; // 멈춰 있으면 DEAD_ANIM_MAX_TIME으로 종료
        float remaining = (1f - info.normalizedTime) * info.length / speed;
        return remaining <= Mathf.Max(DEAD_ANIM_END_EARLY_TIME, Time.deltaTime);
    }

    // 비활성화 후 스포너 풀로 반환 (스포너가 만든 적이 아니면 비활성화만)
    public void Deactivate()
    {
        IsDying = false;
        EnemyWorldCanvas.Instance?.Release(this);
        gameObject.SetActive(false);
        if (EnemyFieldController.Instance != null)
            EnemyFieldController.Instance.ReturnToPool(this);
    }

    #region 몸 그림 교체 (2026-11-30, EnemyBodySkin)
    // 그림 프리팹을 넣는 자리 = Root/EnemyBody (비우면 이름으로 찾음)
    [SerializeField] Transform bodyRoot;
    readonly Dictionary<GameObject, GameObject> bodyInstances = new(); // 그림 프리팹 → 이 적에 만든 그림 (꺼 두고 재사용)
    GameObject currentBodyPrefab;
    bool originalBodyHidden;

    // 일반 적·엘리트 = wave별 (방어 타입 폴더), 보스 = 스테이지별. 보너스 엘리트는 프리팹 그림 그대로. 그림이 없으면 그대로
    void ApplyBodySkin()
    {
        SetBodySkin(GetBodySkinPrefab(wave));
        // 꺼진 채로 미리 입힌 그림(PrepareBodySkin)은 상태이상 색 갱신을 못 했음 → 켜진 지금
        if (tintRefreshPending)
        {
            tintRefreshPending = false;
            if (bodyRoot != null && bodyRoot.TryGetComponent(out SpriteForStatusEffect tint))
                tint.Refresh();
        }
    }

    GameObject GetBodySkinPrefab(int waveIdx)
    {
        if (this is Boss)
            return EnemyBodySkin.GetBossPrefab(CurrentStageOrder);
        if (enemyType == EnemyType.Normal)
            return EnemyBodySkin.GetPrefab(DefenceType, waveIdx);
        if (enemyType == EnemyType.Elite)
            return EnemyBodySkin.GetElitePrefab(DefenceType, waveIdx);
        return null;
    }

    // (2026-12-11) 웨이브 시작 버벅임 수정: 브레이크타임에 풀 안의(꺼진) 적에 다음 wave 그림을 미리 만들어 입힘 (EnemyFieldController.PrepareForWave)
    // → wave 중 Spawn에서는 같은 그림이라 Instantiate 없이 지나감. 새로 만들었으면 true
    public bool PrepareBodySkin(int waveIdx)
    {
        GameObject prefab = GetBodySkinPrefab(waveIdx);
        if (prefab == null || prefab == currentBodyPrefab)
            return false;
        SetBodySkin(prefab);
        return true;
    }
    bool tintRefreshPending;

    // 테스트 도구(그림 전부 보기): 원하는 그림을 바로 입히고 Walk (wave·스테이지 규칙 무시)
    public void ForceBodySkin(GameObject prefab)
    {
        SetBodySkin(prefab);
        ResetBodyScales();
        PlayAnim(WALK_ANIM_HASH);
    }

    // (2026-12-02) Walk 시작 = 그림 자식들 크기를 처음 값으로 (루트 = 그림 프리팹 루트는 안 건드림)
    // Dead 등 다른 애니메이션이 찌그러뜨린 크기가 Walk 클립이 건드리지 않는 오브젝트에 남아 찌그러진 채 시작하던 것 수정.
    // 처음 값 = 그림을 만들 때 기록 (대부분 1, 좌우·상하 뒤집기용 -1 등은 그대로)
    readonly Dictionary<GameObject, (Transform[] trs, Vector3[] scales)> bodyScaleDefaults = new();

    void RecordBodyScales(GameObject body)
    {
        Transform[] trs = body.GetComponentsInChildren<Transform>(true);
        var list = new List<Transform>();
        var scales = new List<Vector3>();
        foreach (Transform t in trs)
        {
            if (t == body.transform)
                continue;
            list.Add(t);
            scales.Add(t.localScale);
        }
        bodyScaleDefaults[body] = (list.ToArray(), scales.ToArray());
    }

    void ResetBodyScales()
    {
        GameObject body = currentBodyPrefab != null && bodyInstances.TryGetValue(currentBodyPrefab, out GameObject b) ? b : null;
        if (body == null || !bodyScaleDefaults.TryGetValue(body, out var d))
            return;
        for (int i = 0; i < d.trs.Length; i++)
            if (d.trs[i] != null)
                d.trs[i].localScale = d.scales[i];
    }

    public string BodySkinName => currentBodyPrefab != null ? currentBodyPrefab.name : null;

    void SetBodySkin(GameObject prefab)
    {
        if (prefab == null || prefab == currentBodyPrefab)
            return;
        if (bodyRoot == null)
            bodyRoot = FindBodyRoot();
        if (bodyRoot == null)
        {
            Debug.LogWarning($"[Enemy] {name}: EnemyBody 없음 → 몸 그림 교체 안 함");
            return;
        }
        if (!originalBodyHidden) // 프리팹에 들어 있던 그림은 끔 (자식 그림 + EnemyBody 자체 그림 = 보스의 예전 한 장 그림)
        {
            originalBodyHidden = true;
            foreach (Transform child in bodyRoot)
                child.gameObject.SetActive(false);
            if (bodyRoot.TryGetComponent(out SpriteRenderer ownSprite))
                ownSprite.enabled = false;
        }
        if (currentBodyPrefab != null && bodyInstances.TryGetValue(currentBodyPrefab, out GameObject old) && old != null)
            old.SetActive(false);
        if (!bodyInstances.TryGetValue(prefab, out GameObject body) || body == null)
        {
            body = Instantiate(prefab, bodyRoot, false); // 위치·크기·좌우 = 그림 프리팹 값
            body.name = prefab.name;
            bodyInstances[prefab] = body;
            RecordBodyScales(body);
        }
        body.SetActive(true);
        currentBodyPrefab = prefab;
        animator = body.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        PrepareAnimator(animator);
        // 상태이상 색(SpriteForStatusEffect)이 새 그림의 SpriteRenderer를 쓰게
        // 꺼진 상태에선 SpriteRenderer를 못 찾아(GetComponentsInChildren 비활성 제외) 색 갱신을 Spawn까지 미룸
        if (!gameObject.activeInHierarchy)
            tintRefreshPending = true;
        else if (bodyRoot.TryGetComponent(out SpriteForStatusEffect tint))
            tint.Refresh();
        if (hitFlash != null)
            hitFlash.SetTarget(body.transform); // 피격 번쩍임도 새 그림으로
    }

    public static int CurrentStageOrder => StageManager.TestStageOrder >= 0 ? StageManager.TestStageOrder
        : GameManager.Instance != null && GameManager.Instance.stageData != null
        ? GameManager.Instance.stageData.order : UserDataManager.stageOrder;

    Transform FindBodyRoot()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "EnemyBody")
                return t;
        return null;
    }
    #endregion

    // (2026-12-03) 풀링 찌그러짐 수정: 꺼질 때 애니메이션이 건드린 값(뼈 크기·회전·위치, 그림 알파, Dead 오브젝트 켜짐)을 처음 값으로 되돌림.
    // 원인 = Dead 재생 중(끝나기 직전) 꺼지면 Animator가 다시 켜질 때 그 찌그러진 모습을 "기본값"으로 다시 잡아,
    //   Walk가 건드리지 않는 뼈(Dead만 크기·회전을 바꾸는 다리 뼈 등)는 Write Defaults로 찌그러진 값이 계속 써졌음
    //   (ResetBodyScales로 크기를 되돌려도 같은 프레임에 Animator가 다시 덮어씀, 회전·위치는 아예 안 되돌렸음)
    static void PrepareAnimator(Animator a)
    {
        if (a != null)
            a.writeDefaultValuesOnDisable = true;
    }

    bool HasAnimState(int hash) => animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, hash);

    void PlayAnim(int hash)
    {
        if (HasAnimState(hash))
            animator.Play(hash, 0, 0f);
    }

    public bool CanHit()
    {
        return curHp > 0 && !IsDying;
    }

}
