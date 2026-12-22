using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 가디언 쉴드: 마을 앞을 막아서는 방패 오크. 에너지 = 방벽(황토). 정예 버프 = (2026-11-30) 공격 시 확률로 슬로우 50% (StatType.SlowOnHitChance → EliteHitEffect, 이전: 공속 +%)
//   기본 공격 = 진동 회전체: 방패가 용사 주변(반경 = 슬라임 공격 범위)을 고정 속도로 돌며 닿은 적에게 슬라임 공격력 100% (치명타·킹 칸 룬 적중 효과 적용)
//     방패 수 = 용사 레벨 2마다 1개 (Lv.1~2 1개, 3~4 2개, 5~6 3개 … 최대 6개, 사용자 확정 2026-11-28)
//     (2026-12-12 사용자) 회전 속도 = shieldRotateSpeed × 공속 / ATTACK_SPEED_PER_SECOND (미니언 회전체와 같은 기준) → 공속 버프(용사가 될거야! 등)면 빨리 돎 (이전: 고정 120도/초)
//     같은 적을 다시 때리는 간격 = 공속 (공속 50 = 1초, GameSetting.ATTACK_SPEED_PER_SECOND 기준) → 공속 버프가 타격 빈도로 보임
//     탄이 없어서 Weapon의 공격은 아무것도 안 함 (TryAttack = true)
//   1단계 "방패 벽" (2026-12-07 사용자 시트: 바닥 아무 곳이나 누름 = 적을 안 골라도 됨, 이전 2026-12-05: 적을 골라야 했음)
//                    누른 곳을 내려찍어 반경 slamRadius 안 적에게 슬라임 공격력 {0}% + 이펙트
//                    (2026-12-12 사용자) 큰 방패가 위에서 떨어져 꽂히는 그림(DropShield), 피해는 꽂히는 순간(dropTime초 뒤)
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
    public float shieldRotateSpeed = 120f; // 도/초, 공속 50(ATTACK_SPEED_PER_SECOND)일 때 기준 → 공속에 비례 (2026-12-12, 이전: 고정)
    public float shieldHitRadius = 0.45f;
    public float shieldDamageMul = 1f;
    [Tooltip("(2026-12-17 사용자) 방패 하나의 공격 간격(초, 실제 게임 시간): 한 번 맞히면 이 시간 동안 그 방패는 어떤 적도 안 맞힘 (오빗 회전체와 같은 방식, OrbitMinion.ORB_HIT_INTERVAL). 이전 = 같은 적만 공속 간격")]
    public float shieldHitInterval = OrbitMinion.ORB_HIT_INTERVAL;
    public Sprite shieldSprite;
    [Tooltip("(2026-12-12 사용자) 회전 방패 그림 크기 배율 (1 → 0.7). 맞는 범위(shieldHitRadius)는 그대로")]
    public float shieldScale = 0.7f;
    public Color shieldColor = new Color(0.85f, 0.63f, 0.4f, 1f);
    [Tooltip("(2026-12-22 사용자) 회전 방패마다 붙는 효과 (방패 자식, 월드 크기, 비면 없음). 후보 = Tools/Hero/Create Guardian Shield Fx Candidates → Use Guardian Orbit Shield Fx/N")]
    public GameObject shieldFxPrefab;

    public float wallDuration => wallSkill.wallDuration; // 수치 = OrcGuardianWallSkill 프리팹
    public float wallDamageMul => wallSkill.wallDamageMul; // 수치 = OrcGuardianWallSkill 프리팹
    public float wallRadius => wallSkill.wallRadius; // 수치 = OrcGuardianWallSkill 프리팹
    public float wallBigEnemySlow => wallSkill.wallBigEnemySlow; // 수치 = OrcGuardianWallSkill 프리팹
    public float slamRadius => wallSkill.slamRadius * SkillRangeMul; // 수치 = OrcGuardianWallSkill 프리팹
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
    // (2026-12-12 사용자 시트) {3} = 방패 벽이 한 번에 막는 최대 적 수 (죽거나 풀려나면 자리가 빔). 방패 돌진은 제한 없음 (닿는 일반 적 전부 끌고 감)
    int WallMaxBlock => Mathf.Max(0, Mathf.RoundToInt(SkillValue(0, 3, wallSkill.wallMaxBlock)));

    // 용사 레벨 → 방패 수
    public static int GetShieldCount(int heroLevel) => Mathf.Clamp(1 + (heroLevel + 1) / 2, 2, MAX_SHIELDS);
    // (2026-12-14) 상점 아이템 보너스 (추가 궤도, 최대 MAX_SHIELDS 넘을 수 있음)
    public int ShieldCount => GetShieldCount(HeroLevel) + (slime != null ? slime.itemSupply.OrbitBonusCount : 0);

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
    readonly List<float> shieldNextHitTime = new List<float>(); // 방패마다 다음에 맞힐 수 있는 시각 (Time.time)

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.GuardianShield"), ShieldCount, MAX_SHIELDS);

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳을 내려찍어 범위 안 적에게 슬라임 공격력 {Num(SlamDamage * 100f)}%, {Num(WallDuration)}초 동안 적 경로에 서서 일반 적을 막음(엘리트·보스는 이동속도 50%), 막힌 적은 1초마다 슬라임 공격력 {Num(WallDamage * 100f)}% (최대 {WallMaxBlock}기)"
        : $"고른 적에게서 {Num(ChargeDuration)}초 동안 적 경로를 거꾸로 달리며 닿은 일반 적을 끌고 감(엘리트·보스는 피해만), 닿은 적은 1초마다 슬라임 공격력 {Num(ChargeDamage * 100f)}%, 방패 벽 중 사용 시 막던 적에게 {Num(ChargeWallBurst * 100f)}% (끄는 적마다 속도 -{Num(chargeSlowPerPin * 100f)}%, 엘리트 -{Num(chargeEliteSlow * 100f)}% · 보스 -{Num(chargeBossSlow * 100f)}%, 100%를 넘으면 뒤로 밀림)";

    // (2026-12-08 사용자) 방패 돌진 = 방패 벽 중이면 그 자리에서 바로, 아니면 적을 골라 그 적 자리에서 출발
    public override bool NeedsTargetPosition(int idx) => idx == 0 || (idx == 1 && !IsWallActive);
    public override string GetTargetPickTextKey(int idx) => idx == 1 ? "HeroHud_TapEnemy" : base.GetTargetPickTextKey(idx);
    public override float GetTargetRadius(int idx) => idx == 0 ? slamRadius : idx == 1 ? chargeSelectRadius : 0f; // (2026-12-07) 바닥을 누름, 범위 원 = 내려찍기 범위

    public override bool TryAttack(Vector2 dir) => slime != null; // 공격은 회전 방패가 함
    public override bool CountsWeaponAttack => false; // (2026-12-17) 공격 횟수는 방패 타격마다 (UpdateShields)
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

        // (2026-12-12 사용자) 방패 벽 내려찍기로 용사가 떨어지는 동안 = 떨어지는 그림을 따라 돎
        Vector2 center = dropBody != null ? (Vector2)dropBody.position : avatar != null ? avatar.Position : (Vector2)slime.transform.position;
        float radius = slime.statMgr != null ? slime.statMgr.AttackRange : 1.4f;
        float sign = rotationDirection == RotationDirection.Clockwise ? -1f : 1f;
        float speed = slime.statMgr != null ? slime.statMgr.AttackSpeed : GameSetting.ATTACK_SPEED_PER_SECOND;
        // (2026-12-12 사용자) 회전 속도도 공속에 비례 (이전: 고정이라 방패 수가 적으면 공속 버프가 타격 횟수에 안 나타남)
        angle = Mathf.Repeat(angle + sign * shieldRotateSpeed * (slime != null ? slime.itemSupply.OrbitSpeedMul : 1f) * speed / GameSetting.ATTACK_SPEED_PER_SECOND * Time.deltaTime, 360f);
        float now = Time.time;
        while (shieldNextHitTime.Count < count)
            shieldNextHitTime.Add(0f);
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
            // (2026-12-17 사용자) 방패당 공격 간격: 간격이 지났으면 범위 안 가장 가까운 적 1기만 맞히고 shieldHitInterval초 쉼
            if (now < shieldNextHitTime[i])
                continue;
            Enemy e = null;
            float best = float.MaxValue;
            foreach (Enemy c in EnemiesInRange(pos, shieldHitRadius))
            {
                float d = ((Vector2)c.transform.position - pos).sqrMagnitude;
                if (d < best) { best = d; e = c; }
            }
            if (e != null)
            {
                shieldNextHitTime[i] = now + shieldHitInterval;
                // (2026-12-17 사용자) 방패가 적을 때릴 때마다 = 기본 공격 1회 (일곱 번째 일격 등 공격 횟수 기준)
                attackIdOverride = slime.weapon != null ? slime.weapon.NextAttackId() : 0;
                try { DamageEnemy(e, SlimeAttackPower * shieldDamageMul, true, true, (pos - center).normalized); }
                finally { attackIdOverride = 0; }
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
            sr.transform.localScale = Vector3.one * shieldScale;
            if (shieldFxPrefab != null) // (2026-12-22 사용자) 회전 방패 효과
            {
                GameObject fx = Instantiate(shieldFxPrefab, sr.transform);
                fx.transform.localPosition = Vector3.zero;
                fx.transform.localScale = Vector3.one / Mathf.Max(0.001f, shieldScale);
            }
            return sr.transform;
        }
        // 임시 그림 = 두꺼운 원 (방패 그림이 생기면 shieldSprite)
        LineRenderer lr = HeroSkillVisual.CreateLine("GuardianShield", shieldColor, 0.12f, true);
        lr.useWorldSpace = false;
        lr.positionCount = 16;
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * (shieldHitRadius * 0.7f * shieldScale));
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
        DropShield(pos); // (2026-12-12 사용자) 방패가 떨어져 꽂히는 순간 Slam(pos)
        HeroPathAvatar mine = avatar;
        avatar.OnEnd = () => { if (avatar == mine || avatar == null) EndSkill(); };
        state = State.Wall;
        tickTimer = 1f;
        SetSkillFx(wallSkill.wallFxPrefab); // (2026-12-22 사용자) 방패 벽 유지 효과
        Fx(EffectType.SmallExplosion, avatar.Position); // 임시 이펙트
        HeroSkillVisual.PlayRing(avatar.Position, wallRadius, shieldColor, 0.4f, 0.1f);
        return true;
    }

    // (2026-12-12 사용자) 방패 벽 내려찍기 그림 = 용사가 위에서 떨어져 내려찍음 (이전: 큰 방패가 떨어짐)
    //   경로 위 용사(avatar) 그림을 잠깐 숨기고 같은 그림 복사본이 dropHeight에서 가속(dropPower)하며 떨어짐
    //   → 착지 순간 Slam(누른 곳 범위 피해) + 흙먼지 + 쇼크웨이브, 용사가 납작해졌다 출렁. 수치 = OrcGuardianWallSkill 프리팹
    Transform dropBody; // 떨어지는 중인 용사 그림 (회전 방패 중심)

    void DropShield(Vector2 pos)
    {
        OrcGuardianWallSkill cfg = wallSkill;
        float fall = Mathf.Max(0.01f, cfg.dropTime);
        HeroSkillVisual.PlayAimRing(pos, slamRadius, shieldColor, fall);
        HeroPathAvatar a = avatar;
        // (2026-12-12 사용자) 막는 느낌 = 적 경로 반대 방향(적이 오는 쪽)을 바라봄 (avatar는 거꾸로 → HeadingPoint = 경로 위쪽 지점)
        if (a != null)
            a.FaceTo(a.HeadingPoint);
        SpriteRenderer body = a != null ? a.GetComponent<SpriteRenderer>() : null;
        if (body == null || body.sprite == null)
        {
            HeroSkillVisual.Delay(fall, () => { if (this != null) { Slam(pos); PlaySlamDust(pos, cfg); } });
            return;
        }
        body.enabled = false;
        var copy = new GameObject("GuardianSlamBody").AddComponent<SpriteRenderer>();
        copy.sprite = body.sprite;
        copy.color = body.color;
        copy.flipX = body.flipX;
        copy.sortingLayerID = body.sortingLayerID;
        copy.sortingOrder = body.sortingOrder;
        Vector3 baseScale = a.transform.localScale;
        copy.transform.localScale = baseScale;
        Vector2 land = a.Position;
        dropBody = copy.transform;
        HeroSkillVisual.Run(copy.gameObject, fall, k =>
        {
            float f = Mathf.Pow(k, cfg.dropPower);
            copy.transform.position = land + Vector2.up * cfg.dropHeight * (1f - f);
            float stretch = Mathf.Lerp(0f, 0.15f, k); // 빨라질수록 살짝 길쭉
            copy.transform.localScale = new Vector3(baseScale.x * (1f - stretch), baseScale.y * (1f + stretch), 1f);
            if (k < 1f)
                return;
            if (body != null)
                body.enabled = true;
            if (this == null)
                return;
            if (dropBody == copy.transform)
                dropBody = null;
            Slam(pos);
            PlaySlamDust(pos, cfg);
            if (a != null)
                PlayLandSquash(a.transform, baseScale, cfg);
        });
    }

    // 착지: 용사 그림이 납작해졌다 출렁이며 원래대로 (경로 위 avatar의 크기만, 위치·판정은 그대로)
    static void PlayLandSquash(Transform t, Vector3 baseScale, OrcGuardianWallSkill cfg)
    {
        if (cfg.dropSquashTime <= 0f || cfg.dropSquash <= 0f)
            return;
        var go = new GameObject("GuardianLandSquash");
        HeroSkillVisual.Run(go, cfg.dropSquashTime, k =>
        {
            if (t == null)
                return;
            float s = Mathf.Cos(k * Mathf.PI * 3f) * (1f - k) * (1f - k) * cfg.dropSquash;
            t.localScale = k >= 1f ? baseScale : new Vector3(baseScale.x * (1f + s), baseScale.y * (1f - s), 1f);
        });
    }

    // 착지 흙먼지: 덩어리가 사방으로 튀며 커지다 사라짐 + 돌 파편
    void PlaySlamDust(Vector2 pos, OrcGuardianWallSkill cfg)
    {
        Color c = cfg.dropDustColor;
        int n = Mathf.Max(0, cfg.dropDustCount);
        for (int i = 0; i < n; i++)
        {
            float ang = (i + Random.Range(-0.3f, 0.3f)) / Mathf.Max(1, n) * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.55f); // 바닥이라 위아래는 납작하게
            float dist = slamRadius * Random.Range(0.6f, 1f);
            float size = Random.Range(0.12f, 0.22f);
            float life = Random.Range(0.4f, 0.6f);
            Vector2 from = pos + dir * 0.15f;
            var dust = HeroSkillVisual.CreateLine("GuardianSlamDust", c, size, true);
            HeroSkillVisual.Run(dust.gameObject, life, t =>
            {
                float e = 1f - (1f - t) * (1f - t); // 처음 빠르게 퍼지고 느려짐
                HeroSkillVisual.SetCircle(dust, from + dir * dist * e + Vector2.up * 0.15f * t, Mathf.Lerp(size * 0.5f, size * 1.8f, t), 12);
                dust.widthMultiplier = Mathf.Lerp(size, size * 0.3f, t);
                HeroSkillVisual.SetAlpha(dust, c, 1f - t);
            });
        }
        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.StoneBreak, pos, 0.6f);
            if (cfg.dropSplashScale > 0f)
                EffectManager.Instance.Play(EffectType.CommonSplash, pos, slamRadius * cfg.dropSplashScale, c); // 흙먼지 덩어리 (공용 스플래시를 흙색으로)
        }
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
        HeroImpact.Play(HeroImpact.Kind.Burst, pos, slamRadius * 1.5f, shieldColor); // (2026-12-12 사용자) 용사가 떨어져 내려찍음 = 흔들림 + 쇼크웨이브 (이전 SoftSlam 약하게)
    }

    void WallTick(Vector2 pos)
    {
        foreach (Enemy e in EnemiesInRange(pos, wallRadius))
        {
            if (e.CanBeBlocked)
            {
                if (!IsTracked(blocked, e) && AliveBlockedCount() < WallMaxBlock) // (2026-12-12) 최대 수가 차면 그냥 지나감
                {
                    e.AddBlocker();
                    blocked.Add((e, e.SpawnId));
                    PlayBlockSound(); // (2026-12-12 사용자) 벽에 막힐 때마다 = 방패 부딪힘 소리
                    if (wallSkill.blockFxPrefab != null) // (2026-12-22 사용자) 막히는 순간 효과
                        Destroy(Instantiate(wallSkill.blockFxPrefab, Enemy.GetHitPosition(e), Quaternion.identity), FX_LIFE);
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

    int AliveBlockedCount()
    {
        int n = 0;
        foreach (var (e, id) in blocked)
            if (IsSameLife(e, id))
                n++;
        return n;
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
        chargeLastPos = avatar.Position;
        dragFxTimer = 0f;
        dragDebrisTimer = 0f;
        MaxPinnedCount = 0;
        chargeBigLastHit.Clear();
        SetSkillFx(chargeSkill.chargeFxPrefab); // (2026-12-22 사용자) 돌진 효과 (방패 벽에서 바로 돌진하면 벽 효과를 바꿈)
        Fx(EffectType.SmallExplosion, avatar.Position);
        HeroImpact.Play(HeroImpact.Kind.Slam, avatar.Position, 0f); // (2026-12-04) 돌진 출발 흔들림
        SoundManager.Play(SoundManager.HasClip(SFXType.GuardianCharge) ? SFXType.GuardianCharge : SFXType.GuardianSlam); // (2026-12-12 사용자) 돌진 발동 소리 = Sound Picker "가디언 쉴드" 칸 (비면 예전 "쿵")
        return true;
    }

    Vector2 chargeLastPos, chargeDir = Vector2.left; // (2026-12-12) 달리는 방향 = 끝날 때 끌린 적이 관성으로 밀리는 방향

    void ChargeTick(Vector2 pos)
    {
        Vector2 step = pos - chargeLastPos;
        if (step.sqrMagnitude > 0.000001f)
            chargeDir = step.normalized;
        chargeLastPos = pos;
        if (skillFx != null) // 돌진 효과 앞(+x) = 달리는 방향
            skillFx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(chargeDir.y, chargeDir.x) * Mathf.Rad2Deg);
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
            if (IsTracked(pinned, e)) // (2026-12-12 사용자) 수 제한 없음 = 닿는 일반 적 전부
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
        {
            // (2026-12-12 사용자) 빼는 방식: 남은 비율이 음수면 앞으로 못 가고 뒤로 밀림 (끄는 적이 많을수록 빠르게)
            float mul = GetChargeSpeedMul(pinned.Count, touchElite, touchBoss);
            avatar.Speed = chargeSpeed * Mathf.Max(0f, mul);
            float push = mul < 0f ? chargeSpeed * -mul * chargeSkill.chargePushMul : 0f;
            if (push > 0f)
                push = Mathf.Min(push, FastestEnemySpeed() * chargeSkill.chargePushMaxEnemySpeedRatio); // (2026-12-12 사용자) 가장 빠른 적 이동 속도의 50%까지
            avatar.PushSpeed = push;
        }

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
    float lastBlockSoundTime = -1f;

    // 방패 벽에 적이 새로 막힐 때 부딪힘 소리 (여럿이 한 번에 막혀도 chargeBumpInterval에 한 번)
    void PlayBlockSound()
    {
        if (Time.unscaledTime - lastBlockSoundTime < chargeBumpInterval)
            return;
        lastBlockSoundTime = Time.unscaledTime;
        SoundManager.Play(SFXType.ShieldBump);
    }

    void PlayChargeBump(Vector2 pos)
    {
        if (Time.unscaledTime - lastChargeBumpTime < chargeBumpInterval)
            return;
        lastChargeBumpTime = Time.unscaledTime;
        SoundManager.Play(SFXType.ShieldBump);
        HeroImpact.Play(HeroImpact.Kind.Bump, pos, chargeBumpWaveRadius, shieldColor);
        if (chargeSkill.bumpEffectPrefab != null) // (2026-12-12 사용자) 부딪힌 자리 작은 이펙트 (EffectMaker로 고름)
        {
            GameObject fx = Instantiate(chargeSkill.bumpEffectPrefab, pos, Quaternion.identity);
            fx.transform.localScale = Vector3.one * chargeSkill.bumpEffectScale;
            Destroy(fx, chargeSkill.bumpEffectLife);
        }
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
        PlayKickDust(pos + foot, move.normalized); // (2026-12-12 사용자) 뒤로 튀는 흙먼지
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

    // (2026-12-12 사용자) 달리는 반대쪽(뒤)으로 흙먼지가 튀어 퍼지며 사라짐
    void PlayKickDust(Vector2 foot, Vector2 moveDir)
    {
        OrcGuardianChargeSkill cfg = chargeSkill;
        Color c = dragDustColor;
        for (int i = 0; i < cfg.kickDustCount; i++)
        {
            float size = Random.Range(cfg.kickDustSize.x, cfg.kickDustSize.y);
            Vector2 back = (-moveDir + Random.insideUnitCircle * 0.45f).normalized;
            Vector2 drift = back * cfg.kickDustDistance * Random.Range(0.6f, 1f) + Vector2.up * Random.Range(0.08f, 0.2f);
            Vector2 from = foot - moveDir * 0.12f + Random.insideUnitCircle * 0.06f;
            var lr = HeroSkillVisual.CreateLine("GuardianKickDust", c, size, true);
            HeroSkillVisual.Run(lr.gameObject, cfg.kickDustLife, t =>
            {
                float e = 1f - (1f - t) * (1f - t);
                HeroSkillVisual.SetCircle(lr, from + drift * e, Mathf.Lerp(size * 0.35f, size * 1.4f, e), 12);
                lr.widthMultiplier = Mathf.Lerp(size, size * 0.3f, t);
                HeroSkillVisual.SetAlpha(lr, c, (1f - t) * (1f - t));
            });
        }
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

    // (2026-12-12 사용자) 필드에 있는 적 중 가장 빠른 기본 이동 속도 (둔화 전 EnemyData.moveSpeed, 없으면 일반 적 기준)
    const float DEFAULT_ENEMY_SPEED = 2.6f;
    static float FastestEnemySpeed()
    {
        float max = 0f;
        if (EnemyFieldController.Instance != null)
            foreach (Enemy e in EnemyFieldController.Instance.activeEnemies)
                if (e != null && e.enemyData != null)
                    max = Mathf.Max(max, e.enemyData.moveSpeed);
        return max > 0f ? max : DEFAULT_ENEMY_SPEED;
    }

    // 방패 돌진 속도 배율 (2026-12-12 빼는 방식, 아래)
    // (2026-12-12 사용자) 빼는 방식 (이전: 곱): 1 - 끄는 수 × chargeSlowPerPin - 엘리트 닿음 chargeEliteSlow - 보스 닿음 chargeBossSlow. 음수 = 뒤로 밀림
    public float GetChargeSpeedMul(int pinCount, bool touchElite, bool touchBoss)
        => ChargeSpeedMul(pinCount, touchElite, touchBoss, chargeSlowPerPin, chargeEliteSlow, chargeBossSlow);

    public static float ChargeSpeedMul(int pinCount, bool touchElite, bool touchBoss, float perPin, float eliteSlow, float bossSlow)
        => 1f - Mathf.Max(0, pinCount) * perPin - (touchElite ? eliteSlow : 0f) - (touchBoss ? bossSlow : 0f);

    void EndSkill()
    {
        ReleaseBlocked();
        // (2026-12-01) 놓을 때 경로 인덱스 = 용사가 달리던 경로 기준 (그 지점이 적 경로에 있으면 그 index부터, 없으면 가장 가까운 구간)
        Transform forward = avatar != null ? avatar.ForwardNextPoint : null;
        bool chargeEnd = state == State.Charge;
        foreach (var (e, id, _) in pinned)
            if (IsSameLife(e, id))
            {
                e.RemovePin();
                if (chargeEnd)
                {
                    // (2026-12-12 사용자) 끝까지 끌린 적 = 0.3초 스턴 + 관성으로 그림이 뒤로 밀렸다 앞으로 와서 흔들림
                    if (chargeSkill.chargeEndStun > 0f)
                        ApplyStatus(e, new StunEffect(chargeSkill.chargeEndStun));
                    e.PlayVisualSway(chargeDir, chargeSkill.chargeEndSwayDistance, chargeSkill.chargeEndSwayTime);
                }
                int idx = forward != null && e.route != null ? System.Array.IndexOf(e.route, forward) : -1;
                if (idx >= 0)
                    e.SetRoute(e.route, idx); // 놓은 자리에서 다시 경로를 따라감 (= 뒤로 되돌려 보냄)
                else
                    e.ResetPathToNearest();
            }
        pinned.Clear();
        state = State.None;
        SetSkillFx(null);
        HeroPathAvatar a = avatar;
        avatar = null;
        if (a != null)
        {
            a.OnEnd = null;
            Destroy(a.gameObject);
        }
    }

    // ---- (2026-12-22 사용자) 스킬 동안 용사(경로 위 그림)에 붙는 효과: 몸 그림 가운데, 크기 = 월드 단위 (용사 배율 상쇄)
    const float FX_LIFE = 1.5f;
    const float SKILL_FX_FADE = 0.6f; // 떼어 낸 뒤 남은 알갱이·꼬리가 사라질 때까지
    GameObject skillFx;

    void SetSkillFx(GameObject prefab)
    {
        if (skillFx != null)
        {
            GameObject old = skillFx;
            skillFx = null;
            old.transform.SetParent(null, true);
            foreach (ParticleSystem ps in old.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (TrailRenderer tr in old.GetComponentsInChildren<TrailRenderer>())
                tr.emitting = false;
            foreach (SpriteRenderer sr in old.GetComponentsInChildren<SpriteRenderer>())
                sr.enabled = false;
            Destroy(old, SKILL_FX_FADE);
        }
        if (prefab == null || avatar == null)
            return;
        Transform t = avatar.transform;
        skillFx = Instantiate(prefab, t);
        Vector3 s = t.lossyScale;
        skillFx.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, Mathf.Abs(s.x)), 1f / Mathf.Max(0.001f, Mathf.Abs(s.y)), 1f);
        Vector3 center = avatar.TryGetComponent(out SpriteRenderer body) && body.sprite != null ? body.bounds.center : t.position;
        skillFx.transform.position = new Vector3(center.x, center.y, t.position.z);
        skillFx.transform.rotation = Quaternion.identity;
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
