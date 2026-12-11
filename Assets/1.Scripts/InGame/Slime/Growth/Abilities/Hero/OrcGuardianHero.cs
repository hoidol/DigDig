using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 가디언 쉴드: 마을 앞을 막아서는 방패 오크. 에너지 = 방벽(황토). 정예 버프 = (2026-11-30) 공격 시 확률로 슬로우 50% (StatType.SlowOnHitChance → EliteHitEffect, 이전: 공속 +%)
//   기본 공격 = 진동 회전체: 방패가 용사 주변(반경 = 슬라임 공격 범위)을 고정 속도로 돌며 닿은 적에게 슬라임 공격력 100% (치명타·킹 칸 룬 적중 효과 적용)
//     방패 수 = 용사 레벨 2마다 1개 (Lv.1~2 1개, 3~4 2개, 5~6 3개 … 최대 6개, 사용자 확정 2026-11-28), 회전 속도는 그대로
//     같은 적을 다시 때리는 간격 = 공속 (공속 50 = 1초, GameSetting.ATTACK_SPEED_PER_SECOND 기준) → 공속 버프가 타격 빈도로 보임
//     탄이 없어서 Weapon의 공격은 아무것도 안 함 (TryAttack = true)
//   1단계 "방패 벽" (2026-12-07 사용자 시트: 바닥 아무 곳이나 누름 = 적을 안 골라도 됨, 이전 2026-12-05: 적을 골라야 했음)
//                    누른 곳을 내려찍어 반경 slamRadius 안 적에게 슬라임 공격력 {0}% + 이펙트
//                    그다음 누른 곳과 가장 가까운 경로 위에 {1}초 동안 서서(HeroPathAvatar, 칸의 슬라임·정예 버프 그대로)
//                    닿은 일반 적을 막음(이동 정지) · 엘리트·보스는 이동속도 50% · 막힌 적은 1초마다 슬라임 공격력 {2}%
//   2단계 "방패 돌진" (2026-11-30) = 언제든 사용(방패 벽 중이면 그 자리에서, 아니면 슬라임과 가장 가까운 경로에서): {0}초 동안 경로를 거꾸로(적이 오는 쪽) 달림
//                    처음 닿은 적의 경로를 따라감, 적 경로의 시작 위치에 닿으면 끝
//                    닿은 일반 적은 붙잡아 같이 이동(수 제한 없음), 엘리트·보스는 피해만. 닿은 적 1초마다 슬라임 공격력 {1}%. 끝나면 그 자리에 놓음 = 뒤로 되돌려 보냄
//                    (2026-11-30) 달리는 속도: 끌고 가는 적 1마리마다 10% 감소(곱), 엘리트에 닿아 있으면 60% · 보스면 90% 감소 (곱해서 0이 안 됨)
//                    (이전: 방패 벽 중에만, 최대 8마리, 엘리트·보스도 붙고 그러면 속도 절반)
//   (2026-11-30) 방패 회전 반경 = 슬라임 공격 범위(AttackRange), 회전 방향 = 슬라임 설정 패널 버튼(시계 ↔ 반시계), 타겟 방식 버튼은 숨김
public class OrcGuardianHero : HeroSlimeAbility, IRotationDirectionUnit
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 방패 벽 수치 프리팹 (3.Prefabs/Hero/Skill/OrcGuardian)")] public OrcGuardianWallSkill wallSkill;
    [Tooltip("(2026-12-10) 2단계: 방패 돌진 수치 프리팹 (3.Prefabs/Hero/Skill/OrcGuardian)")] public OrcGuardianChargeSkill chargeSkill;

    public const int MAX_SHIELDS = 7; // (2026-12-08 시트 Attack) 시작 2개, 레벨 2업마다 +1, 최대 7개

    [Header("기본 공격: 회전 방패")]
    public float shieldRotateSpeed = 120f; // 도/초 (고정)
    public float shieldHitRadius = 0.45f;
    public float shieldDamageMul = 1f;
    public Sprite shieldSprite;
    public Color shieldColor = new Color(0.85f, 0.63f, 0.4f, 1f);

    public float wallDuration => wallSkill.wallDuration; // 수치 = OrcGuardianWallSkill 프리팹
    public float wallDamageMul => wallSkill.wallDamageMul; // 수치 = OrcGuardianWallSkill 프리팹
    public float wallRadius => wallSkill.wallRadius; // 수치 = OrcGuardianWallSkill 프리팹
    public float wallBigEnemySlow => wallSkill.wallBigEnemySlow; // 수치 = OrcGuardianWallSkill 프리팹
    public float slamRadius => wallSkill.slamRadius; // 수치 = OrcGuardianWallSkill 프리팹
    public float slamDamageMul => wallSkill.slamDamageMul; // 수치 = OrcGuardianWallSkill 프리팹

    public float chargeDuration => chargeSkill.chargeDuration; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeDamageMul => chargeSkill.chargeDamageMul; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeSpeed => chargeSkill.chargeSpeed; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeRadius => chargeSkill.chargeRadius; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeSlowPerPin => chargeSkill.chargeSlowPerPin; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeEliteSlow => chargeSkill.chargeEliteSlow; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeBossSlow => chargeSkill.chargeBossSlow; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeSelectRadius => chargeSkill.chargeSelectRadius; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeWallBurstMul => chargeSkill.chargeWallBurstMul; // 수치 = OrcGuardianChargeSkill 프리팹

    // (2026-12-07) 시트 Skill1Value 자리 = 내려찍기 피해·벽 유지 시간·막힌 적 피해
    float SlamDamage => SkillValue(0, 0, slamDamageMul);
    float WallDuration => SkillValue(0, 1, wallDuration);
    float WallDamage => SkillValue(0, 2, wallDamageMul);
    float ChargeDuration => SkillValue(1, 0, chargeDuration);
    float ChargeDamage => SkillValue(1, 1, chargeDamageMul);
    float ChargeWallBurst => SkillValue(1, 2, chargeWallBurstMul); // (2026-12-08) 방패 벽 중 사용 시 막힌 적 피해

    // 용사 레벨 → 방패 수
    public static int GetShieldCount(int heroLevel) => Mathf.Clamp(1 + (heroLevel + 1) / 2, 2, MAX_SHIELDS);
    public int ShieldCount => GetShieldCount(HeroLevel);

    enum State { None, Wall, Charge }
    State state;
    HeroPathAvatar avatar;
    float tickTimer;
    readonly List<(Enemy enemy, int spawnId)> blocked = new List<(Enemy, int)>();
    readonly List<(Enemy enemy, int spawnId, Vector2 offset)> pinned = new List<(Enemy, int, Vector2)>();
    readonly Dictionary<Enemy, float> chargeBigLastHit = new Dictionary<Enemy, float>(); // 엘리트·보스 = 피해만 (1초마다)
    public bool IsWallActive => state == State.Wall && avatar != null;
    public bool IsCharging => state == State.Charge && avatar != null;
    public int PinnedCount => pinned.Count;
    public Vector2? AvatarPosition => avatar != null ? avatar.Position : (Vector2?)null;
    public int MaxPinnedCount { get; private set; } // 테스트용 (이번 돌진에 붙잡은 최대 수)
    public int ShieldHitCount { get; private set; }

    // ---- 회전 방패
    float angle;
    readonly List<Transform> shieldViews = new List<Transform>();
    readonly Dictionary<Enemy, float> lastShieldHit = new Dictionary<Enemy, float>();

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.OrcGuardian"), ShieldCount, MAX_SHIELDS);

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳을 내려찍어 범위 안 적에게 슬라임 공격력 {Num(SlamDamage * 100f)}%, {Num(WallDuration)}초 동안 적 경로에 서서 일반 적을 막음(엘리트·보스는 이동속도 50%), 막힌 적은 1초마다 슬라임 공격력 {Num(WallDamage * 100f)}%"
        : $"고른 적에게서 {Num(ChargeDuration)}초 동안 적 경로를 거꾸로 달리며 닿은 일반 적을 끌고 감(엘리트·보스는 피해만), 닿은 적은 1초마다 슬라임 공격력 {Num(ChargeDamage * 100f)}%, 방패 벽 중 사용 시 막던 적에게 {Num(ChargeWallBurst * 100f)}% (끄는 적마다 속도 -{Num(chargeSlowPerPin * 100f)}%, 엘리트 -{Num(chargeEliteSlow * 100f)}% · 보스 -{Num(chargeBossSlow * 100f)}%)";

    // (2026-12-08 사용자) 방패 돌진 = 방패 벽 중이면 그 자리에서 바로, 아니면 적을 골라 그 적 자리에서 출발
    public override bool NeedsTargetPosition(int idx) => idx == 0 || (idx == 1 && !IsWallActive);
    public override string GetTargetPickTextKey(int idx) => idx == 1 ? "HeroHud_TapEnemy" : base.GetTargetPickTextKey(idx);
    public override float GetTargetRadius(int idx) => idx == 0 ? slamRadius : idx == 1 ? chargeSelectRadius : 0f; // (2026-12-07) 바닥을 누름, 범위 원 = 내려찍기 범위

    public override bool TryAttack(Vector2 dir) => slime != null; // 공격은 회전 방패가 함
    public override bool UseFindTarget => false; // 회전 방패라 타겟 방식 없음
    public override bool PlaysWeaponSound => false; // (2026-12-07) 쏘지 않으니 무기 소리(활 쏘는 소리) 없음

    // 회전 방향 (슬라임 설정 패널 버튼, (2026-12-07) 기본 = 시계 방향)
    public RotationDirection rotationDirection = RotationDirection.CounterClockwise; // (2026-12-08 사용자) 기본 = 반시계 방향 (2026-12-07 시계)
    public RotationDirection RotationDirection => rotationDirection;
    public void SetRotationDirection(RotationDirection direction) => rotationDirection = direction;

    protected override void OnHeroUnequip()
    {
        EndSkill();
        foreach (Transform t in shieldViews)
            if (t != null)
                Destroy(t.gameObject);
        shieldViews.Clear();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (Transform t in shieldViews)
            if (t != null)
                Destroy(t.gameObject);
    }

    protected override void Update()
    {
        base.Update();
        if (slime == null)
            return;
        // 경로 오브젝트가 사라지는 순간(시간 끝·브레이크타임) 놓는 건 OnAvatarEnd. 여기는 혹시 남은 경우만
        if (state != State.None && avatar == null)
            EndSkill();
        UpdateShields();
    }

    // 회전 방패 (용사 = 경로에 나가 있으면 그 자리, 아니면 슬라임)
    void UpdateShields()
    {
        int count = ShieldCount;
        while (shieldViews.Count < count)
            shieldViews.Add(CreateShieldView());
        bool playing = GameManager.Instance != null && GameManager.Instance.isPlaying && !slime.IsBeingDragged;
        for (int i = 0; i < shieldViews.Count; i++)
            if (shieldViews[i] != null)
                shieldViews[i].gameObject.SetActive(playing && i < count);
        if (!playing)
            return;

        Vector2 center = avatar != null ? avatar.Position : (Vector2)slime.transform.position;
        float radius = slime.statMgr != null ? slime.statMgr.AttackRange : 1.4f;
        float sign = rotationDirection == RotationDirection.Clockwise ? -1f : 1f;
        angle = Mathf.Repeat(angle + sign * shieldRotateSpeed * Time.deltaTime, 360f);
        float speed = slime.statMgr != null ? slime.statMgr.AttackSpeed : GameSetting.ATTACK_SPEED_PER_SECOND;
        float interval = speed > 0f ? GameSetting.ATTACK_SPEED_PER_SECOND / speed : 1f;
        float now = Time.time;
        // (2026-12-07 사용자) 방패 그림 좌우 = 용사가 바라보는 방향 (그림은 왼쪽을 봄 → 오른쪽이면 flipX)
        bool facingRight = avatar != null ? avatar.FacingRight : slime.IsFacingRight;
        for (int i = 0; i < count; i++)
        {
            float a = (angle + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            if (shieldViews[i] != null)
            {
                shieldViews[i].position = pos;
                if (shieldViews[i].TryGetComponent(out SpriteRenderer shieldSr))
                    shieldSr.flipX = facingRight;
            }
            foreach (Enemy e in EnemiesInRange(pos, shieldHitRadius))
            {
                if (lastShieldHit.TryGetValue(e, out float t) && now - t < interval)
                    continue;
                lastShieldHit[e] = now;
                DamageEnemy(e, SlimeAttackPower * shieldDamageMul, true, true, (pos - center).normalized);
                Fx(EffectType.Hit, e.transform.position);
                SoundManager.Play(SFXType.OrbitHit); // (2026-12-07 사용자) 방패에 닿을 때마다 피격 소리 (미니언 회전체와 같은 소리)
                ShieldHitCount++;
            }
        }
    }

    Transform CreateShieldView()
    {
        if (shieldSprite != null)
        {
            SpriteRenderer sr = HeroSkillVisual.CreateSprite("GuardianShield", shieldSprite, shieldColor);
            return sr.transform;
        }
        // 임시 그림 = 두꺼운 원 (방패 그림이 생기면 shieldSprite)
        LineRenderer lr = HeroSkillVisual.CreateLine("GuardianShield", shieldColor, 0.12f, true);
        lr.useWorldSpace = false;
        lr.positionCount = 16;
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * (shieldHitRadius * 0.7f));
        }
        return lr.transform;
    }

    // ---- 스킬
    public override bool IsSkillRunning(int idx) => (idx == 0 && IsWallActive) || (idx == 1 && state == State.Charge && avatar != null) || base.IsSkillRunning(idx); // (2026-12-06) 방패 벽·방패 돌진 중

    protected override bool CastSkill(int idx) => idx == 0 ? false : StartCharge(null); // 1단계는 위치를 골라야 함 (CastSkillAt)
    protected override bool CastSkillAt(int idx, Vector2 pos) => idx == 0 ? StartWall(pos) : StartCharge(pos);

    // (2026-12-07) 누른 곳 내려찍기(범위 피해) → 누른 곳과 가장 가까운 경로 위에 방패 벽
    bool StartWall(Vector2 pos)
    {
        EndSkill();
        avatar = HeroPathAvatar.Spawn(this, pos, WallDuration, 0f, WallTick);
        if (avatar == null)
            return false; // 경로가 없는 맵 = 에너지 그대로
        Slam(pos);
        HeroPathAvatar mine = avatar;
        avatar.OnEnd = () => { if (avatar == mine || avatar == null) EndSkill(); };
        state = State.Wall;
        tickTimer = 1f;
        Fx(EffectType.SmallExplosion, avatar.Position); // 임시 이펙트
        HeroSkillVisual.PlayRing(avatar.Position, wallRadius, shieldColor, 0.4f, 0.1f);
        return true;
    }

    // 내려찍기: 누른 곳 반경 slamRadius 안 적 전부 피해 + 이펙트
    void Slam(Vector2 pos)
    {
        foreach (Enemy e in EnemiesInRange(pos, slamRadius))
        {
            DamageEnemy(e, SlimeAttackPower * SlamDamage, true, false, (Vector2)e.transform.position - pos, TAG_SKILL1);
            Fx(EffectType.Hit, e.transform.position);
        }
        Fx(EffectType.Explosion, pos);
        SoundManager.Play(SFXType.GuardianSlam); // (2026-12-07 사용자) 내려찍는 "쿵"
        HeroSkillVisual.PlayRing(pos, slamRadius, shieldColor, 0.45f, 0.12f);
        HeroSkillVisual.PlayRing(pos, slamRadius * 0.6f, Color.white, 0.3f, 0.06f);
        HeroImpact.Play(HeroImpact.Kind.SoftSlam, pos, slamRadius * 1.3f, shieldColor); // (2026-12-07 사용자) 약한 흔들림 + 약한 쇼크웨이브
    }

    void WallTick(Vector2 pos)
    {
        foreach (Enemy e in EnemiesInRange(pos, wallRadius))
        {
            if (e.CanBeBlocked)
            {
                if (!IsTracked(blocked, e))
                {
                    e.AddBlocker();
                    blocked.Add((e, e.SpawnId));
                }
            }
            else
                ApplyStatus(e, new FixedSlowEffect(0.2f, wallBigEnemySlow)); // 엘리트·보스: 벽 근처에 있는 동안 둔화
        }
        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f)
            return;
        tickTimer += 1f;
        foreach (var (e, id) in blocked.ToArray())
            if (IsSameLife(e, id))
            {
                DamageEnemy(e, SlimeAttackPower * WallDamage, false, false, default, TAG_SKILL1);
                Fx(EffectType.Hit, e.transform.position); // (2026-11-30) 막힌 적 피해 표시
            }
        HeroSkillVisual.PlayRing(pos, wallRadius, shieldColor, 0.3f, 0.05f); // (2026-11-30) 1초마다 벽 범위가 출렁
    }

    // pos = 적을 고른 곳 (방패 벽 중이면 무시하고 벽 자리에서 바로)
    bool StartCharge(Vector2? pos)
    {
        if (IsWallActive)
        {
            // 방패 벽 자리에서 바로 출발 + 막고 있던 적들에게 피해 (시트 Skill2Value {2})
            foreach (var (e, id) in blocked.ToArray())
                if (IsSameLife(e, id))
                {
                    DamageEnemy(e, SlimeAttackPower * ChargeWallBurst, false, false, default, TAG_SKILL2);
                    Fx(EffectType.Hit, e.transform.position);
                }
            ReleaseBlocked();
            avatar.Remaining = ChargeDuration;
            avatar.Speed = chargeSpeed;
            avatar.OnTick = ChargeTick;
        }
        else
        {
            Enemy target = pos.HasValue ? PickEnemyNear(pos.Value, chargeSelectRadius) : null;
            if (target == null)
            {
                ToastCanvas.Toast(TranslateManager.GetText("Hero_SelectEnemy"));
                return false; // 에너지 그대로
            }
            EndSkill();
            avatar = HeroPathAvatar.Spawn(this, target.transform.position, ChargeDuration, chargeSpeed, ChargeTick);
            if (avatar == null)
                return false;
            avatar.LockToEnemyRoute(target, true); // 고른 적 자리에서 그 적의 경로를 거꾸로
            avatar.EnableAfterimage(shieldColor); // (2026-12-11 사용자) 돌진하는 동안 잔상
            HeroPathAvatar mine = avatar;
            avatar.OnEnd = () => { if (avatar == mine || avatar == null) EndSkill(); };
        }
        state = State.Charge;
        tickTimer = 1f;
        dragFxLastPos = avatar.Position;
        dragFxTimer = 0f;
        dragDebrisTimer = 0f;
        MaxPinnedCount = 0;
        chargeBigLastHit.Clear();
        Fx(EffectType.SmallExplosion, avatar.Position);
        HeroImpact.Play(HeroImpact.Kind.Slam, avatar.Position, 0f); // (2026-12-04) 돌진 출발 흔들림
        SoundManager.Play(SFXType.GuardianSlam); // (2026-12-08 사용자) 돌진 출발 "쿵"
        return true;
    }

    void ChargeTick(Vector2 pos)
    {
        UpdateDragFx(pos);
        // 죽었거나 풀에서 다시 나온 적은 뺌
        for (int i = pinned.Count - 1; i >= 0; i--)
            if (!IsSameLife(pinned[i].enemy, pinned[i].spawnId))
                pinned.RemoveAt(i);
        float now = Time.time;
        bool touchElite = false, touchBoss = false;
        foreach (Enemy e in EnemiesInRange(pos, chargeRadius))
        {
            if (avatar != null)
                avatar.LockToEnemyRoute(e); // 처음 닿은 적의 경로를 거꾸로 (이미 고정됐으면 무시)
            if (e.IsEliteOrBoss)
            {
                if (e is Boss)
                    touchBoss = true;
                else
                    touchElite = true;
                // 엘리트·보스 = 끌지 않고 피해만 (1초마다)
                if (chargeBigLastHit.TryGetValue(e, out float t) && now - t < 1f)
                    continue;
                chargeBigLastHit[e] = now;
                DamageEnemy(e, SlimeAttackPower * ChargeDamage, false, false, default, TAG_SKILL2);
                Fx(EffectType.Hit, e.transform.position); // (2026-11-30)
                PlayChargeBump(e.transform.position);
                continue;
            }
            if (IsTracked(pinned, e))
                continue;
            e.AddPin();
            pinned.Add((e, e.SpawnId, Random.insideUnitCircle * 0.25f));
            Fx(EffectType.Hit, e.transform.position); // (2026-11-30) 붙잡는 순간
            PlayChargeBump(e.transform.position);
        }
        MaxPinnedCount = Mathf.Max(MaxPinnedCount, pinned.Count);
        foreach (var (e, _, offset) in pinned)
            e.transform.position = pos + offset;
        if (avatar != null)
            avatar.Speed = chargeSpeed * GetChargeSpeedMul(pinned.Count, touchElite, touchBoss);

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f)
            return;
        tickTimer += 1f;
        foreach (var (e, id, _) in pinned.ToArray())
            if (IsSameLife(e, id))
            {
                DamageEnemy(e, SlimeAttackPower * ChargeDamage, false, false, default, TAG_SKILL2);
                Fx(EffectType.Hit, e.transform.position); // (2026-11-30)
            }
    }

    // (2026-12-08 사용자) 방패 돌진이 적에 부딪힐 때마다(일반 적을 붙잡는 순간 · 엘리트·보스에 닿아 피해) = 방패 부딪힘 소리 + 아주 작은 흔들림·쇼크웨이브
    //   한 번에 여럿이 닿아도 chargeBumpInterval(실제 시간)에 한 번만
    public float chargeBumpInterval => chargeSkill.chargeBumpInterval; // 수치 = OrcGuardianChargeSkill 프리팹
    public float chargeBumpWaveRadius => chargeSkill.chargeBumpWaveRadius; // 수치 = OrcGuardianChargeSkill 프리팹
    float lastChargeBumpTime = -1f;

    void PlayChargeBump(Vector2 pos)
    {
        if (Time.unscaledTime - lastChargeBumpTime < chargeBumpInterval)
            return;
        lastChargeBumpTime = Time.unscaledTime;
        SoundManager.Play(SFXType.ShieldBump);
        HeroImpact.Play(HeroImpact.Kind.Bump, pos, chargeBumpWaveRadius, shieldColor);
    }

    // ---- (2026-12-07 사용자) 방패 돌진 = 땅이 끌리는 이펙트: 지나간 자리에 긁힌 자국 2줄 + 흙먼지 + 가끔 돌 파편
    public Color dragDustColor => chargeSkill.dragDustColor; // 수치 = OrcGuardianChargeSkill 프리팹
    public Color dragScrapeColor => chargeSkill.dragScrapeColor; // 수치 = OrcGuardianChargeSkill 프리팹
    public float dragFxInterval => chargeSkill.dragFxInterval; // 수치 = OrcGuardianChargeSkill 프리팹
    public float dragDebrisInterval => chargeSkill.dragDebrisInterval; // 수치 = OrcGuardianChargeSkill 프리팹
    public float dragScrapeLife => chargeSkill.dragScrapeLife; // 수치 = OrcGuardianChargeSkill 프리팹
    Vector2 dragFxLastPos;
    float dragFxTimer, dragDebrisTimer;

    void UpdateDragFx(Vector2 pos)
    {
        dragFxTimer -= Time.deltaTime;
        dragDebrisTimer -= Time.deltaTime;
        Vector2 move = pos - dragFxLastPos;
        if (dragFxTimer > 0f || move.sqrMagnitude < 0.0004f)
            return;
        dragFxTimer = dragFxInterval;
        Vector2 from = dragFxLastPos;
        dragFxLastPos = pos;
        Vector2 side = new Vector2(-move.y, move.x).normalized * 0.16f;
        Vector2 foot = new Vector2(0f, -0.25f); // 발밑 쪽
        PlayScrape(from + foot + side, pos + foot + side);
        PlayScrape(from + foot - side, pos + foot - side);
        PlayDust(pos + foot - move.normalized * 0.15f + Random.insideUnitCircle * 0.08f);
        if (dragDebrisTimer <= 0f && EffectManager.Instance != null)
        {
            dragDebrisTimer = dragDebrisInterval;
            EffectManager.Instance.Play(EffectType.StoneBreak, pos + foot, 0.35f);
        }
    }

    void PlayScrape(Vector2 a, Vector2 b)
    {
        Color c = dragScrapeColor;
        var lr = HeroSkillVisual.CreateLine("GuardianDragScrape", c, 0.05f);
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        HeroSkillVisual.Run(lr.gameObject, dragScrapeLife, t => HeroSkillVisual.SetAlpha(lr, c, 1f - t));
    }

    void PlayDust(Vector2 p)
    {
        Color c = dragDustColor;
        float size = Random.Range(0.08f, 0.14f);
        Vector2 drift = Random.insideUnitCircle * 0.15f + Vector2.up * 0.12f;
        var lr = HeroSkillVisual.CreateLine("GuardianDragDust", c, size, true);
        HeroSkillVisual.Run(lr.gameObject, 0.45f, t =>
        {
            HeroSkillVisual.SetCircle(lr, p + drift * t, Mathf.Lerp(size * 0.4f, size * 1.6f, t), 12);
            lr.widthMultiplier = Mathf.Lerp(size, size * 0.4f, t);
            HeroSkillVisual.SetAlpha(lr, c, 1f - t);
        });
    }

    // 방패 돌진 속도 배율: 끌고 가는 적 1마리마다 ×(1 - 10%), 엘리트 닿음 ×0.4, 보스 닿음 ×0.1
    public float GetChargeSpeedMul(int pinCount, bool touchElite, bool touchBoss)
    {
        float mul = Mathf.Pow(1f - chargeSlowPerPin, Mathf.Max(0, pinCount));
        if (touchElite)
            mul *= 1f - chargeEliteSlow;
        if (touchBoss)
            mul *= 1f - chargeBossSlow;
        return mul;
    }

    void EndSkill()
    {
        ReleaseBlocked();
        // (2026-12-01) 놓을 때 경로 인덱스 = 용사가 달리던 경로 기준 (그 지점이 적 경로에 있으면 그 index부터, 없으면 가장 가까운 구간)
        Transform forward = avatar != null ? avatar.ForwardNextPoint : null;
        foreach (var (e, id, _) in pinned)
            if (IsSameLife(e, id))
            {
                e.RemovePin();
                int idx = forward != null && e.route != null ? System.Array.IndexOf(e.route, forward) : -1;
                if (idx >= 0)
                    e.SetRoute(e.route, idx); // 놓은 자리에서 다시 경로를 따라감 (= 뒤로 되돌려 보냄)
                else
                    e.ResetPathToNearest();
            }
        pinned.Clear();
        state = State.None;
        HeroPathAvatar a = avatar;
        avatar = null;
        if (a != null)
        {
            a.OnEnd = null;
            Destroy(a.gameObject);
        }
    }

    void ReleaseBlocked()
    {
        foreach (var (e, id) in blocked)
            if (IsSameLife(e, id))
                e.RemoveBlocker();
        blocked.Clear();
    }

    static bool IsSameLife(Enemy e, int spawnId) => e != null && e.isActiveAndEnabled && e.SpawnId == spawnId && e.CurHp > 0;

    static bool IsTracked(List<(Enemy, int)> list, Enemy e)
    {
        foreach (var (x, id) in list)
            if (x == e && x.SpawnId == id)
                return true;
        return false;
    }

    static bool IsTracked(List<(Enemy, int, Vector2)> list, Enemy e)
    {
        foreach (var (x, id, _) in list)
            if (x == e && x.SpawnId == id)
                return true;
        return false;
    }
}
