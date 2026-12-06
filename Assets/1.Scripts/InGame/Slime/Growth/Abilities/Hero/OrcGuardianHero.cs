using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 가디언 쉴드: 마을 앞을 막아서는 방패 오크. 에너지 = 방벽(황토). 정예 버프 = (2026-11-30) 공격 시 확률로 슬로우 50% (StatType.SlowOnHitChance → EliteHitEffect, 이전: 공속 +%)
//   기본 공격 = 진동 회전체: 방패가 용사 주변(반경 = 슬라임 공격 범위)을 고정 속도로 돌며 닿은 적에게 슬라임 공격력 100% (치명타·킹 칸 룬 적중 효과 적용)
//     방패 수 = 용사 레벨 2마다 1개 (Lv.1~2 1개, 3~4 2개, 5~6 3개 … 최대 6개, 사용자 확정 2026-11-28), 회전 속도는 그대로
//     같은 적을 다시 때리는 간격 = 공속 (공속 50 = 1초, GameSetting.ATTACK_SPEED_PER_SECOND 기준) → 공속 버프가 타격 빈도로 보임
//     탄이 없어서 Weapon의 공격은 아무것도 안 함 (TryAttack = true)
//   1단계 "방패 벽" (2026-12-05 시트: 적을 고름 = 누른 곳에서 selectRadius 안 가장 가까운 적, 없으면 토스트·에너지 그대로, 이전: 누른 곳 근처 경로)
//                    그 적 자리(경로 위)로 이동해 {0}초 동안 서서(HeroPathAvatar, 칸의 슬라임·정예 버프 그대로)
//                    닿은 일반 적을 막음(이동 정지) · 엘리트·보스는 이동속도 50% · 막힌 적은 1초마다 슬라임 공격력 {1}%
//   2단계 "방패 돌진" (2026-11-30) = 언제든 사용(방패 벽 중이면 그 자리에서, 아니면 슬라임과 가장 가까운 경로에서): {0}초 동안 경로를 거꾸로(적이 오는 쪽) 달림
//                    처음 닿은 적의 경로를 따라감, 적 경로의 시작 위치에 닿으면 끝
//                    닿은 일반 적은 붙잡아 같이 이동(수 제한 없음), 엘리트·보스는 피해만. 닿은 적 1초마다 슬라임 공격력 {1}%. 끝나면 그 자리에 놓음 = 뒤로 되돌려 보냄
//                    (2026-11-30) 달리는 속도: 끌고 가는 적 1마리마다 10% 감소(곱), 엘리트에 닿아 있으면 60% · 보스면 90% 감소 (곱해서 0이 안 됨)
//                    (이전: 방패 벽 중에만, 최대 8마리, 엘리트·보스도 붙고 그러면 속도 절반)
//   (2026-11-30) 방패 회전 반경 = 슬라임 공격 범위(AttackRange), 회전 방향 = 슬라임 설정 패널 버튼(시계 ↔ 반시계), 타겟 방식 버튼은 숨김
public class OrcGuardianHero : HeroSlimeAbility, IRotationDirectionUnit
{
    public const int MAX_SHIELDS = 6;

    [Header("기본 공격: 회전 방패")]
    public float shieldRotateSpeed = 120f; // 도/초 (고정)
    public float shieldHitRadius = 0.45f;
    public float shieldDamageMul = 1f;
    public Sprite shieldSprite;
    public Color shieldColor = new Color(0.85f, 0.63f, 0.4f, 1f);

    [Header("1단계: 방패 벽")]
    public float wallDuration = 5f;
    public float wallDamageMul = 2f;
    public float wallRadius = 0.7f;
    [Tooltip("엘리트·보스 이동속도 배율 (0.5 = 50% 감소)")]
    public float wallBigEnemySlow = 0.5f;
    [Tooltip("(2026-12-05) 적 고르기: 누른 곳에서 이 거리 안의 가장 가까운 적")]
    public float selectRadius = 1.5f;

    [Header("2단계: 방패 돌진")]
    public float chargeDuration = 5f;
    public float chargeDamageMul = 2f;
    public float chargeSpeed = 3f;
    public float chargeRadius = 0.7f;
    [Tooltip("끌고 가는 적 1마리마다 속도 감소 (0.1 = 10%, 곱)")]
    public float chargeSlowPerPin = 0.1f;
    [Tooltip("엘리트에 닿아 있는 동안 속도 감소 (0.6 = 60%)")]
    public float chargeEliteSlow = 0.6f;
    [Tooltip("보스에 닿아 있는 동안 속도 감소 (0.9 = 90%)")]
    public float chargeBossSlow = 0.9f;

    float WallDuration => SkillValue(0, 0, wallDuration);
    float WallDamage => SkillValue(0, 1, wallDamageMul);
    float ChargeDuration => SkillValue(1, 0, chargeDuration);
    float ChargeDamage => SkillValue(1, 1, chargeDamageMul);

    // 용사 레벨 → 방패 수
    public static int GetShieldCount(int heroLevel) => Mathf.Clamp((heroLevel + 1) / 2, 1, MAX_SHIELDS);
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
        ? $"고른 적에게 이동해 {Num(WallDuration)}초 동안 적 경로에 서서 일반 적을 막음(엘리트·보스는 이동속도 50%), 막힌 적은 1초마다 슬라임 공격력 {Num(WallDamage * 100f)}%"
        : $"{Num(ChargeDuration)}초 동안 적 경로를 거꾸로 달리며 닿은 일반 적을 끌고 감(엘리트·보스는 피해만), 닿은 적은 1초마다 슬라임 공격력 {Num(ChargeDamage * 100f)}% (끄는 적마다 속도 -{Num(chargeSlowPerPin * 100f)}%, 엘리트 -{Num(chargeEliteSlow * 100f)}% · 보스 -{Num(chargeBossSlow * 100f)}%)";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override string GetTargetPickTextKey(int idx) => idx == 0 ? "HeroHud_TapEnemy" : base.GetTargetPickTextKey(idx); // (2026-12-05) 방패 벽 = 적을 고름
    public override float GetTargetRadius(int idx) => idx == 0 ? selectRadius : 0f;

    public override bool TryAttack(Vector2 dir) => slime != null; // 공격은 회전 방패가 함
    public override bool UseFindTarget => false; // 회전 방패라 타겟 방식 없음

    // 회전 방향 (슬라임 설정 패널 버튼, 기본 = 반시계 = 미니언 회전체와 같음)
    public RotationDirection rotationDirection = OrbitMachine.DEFAULT_ROTATION_DIRECTION;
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
        for (int i = 0; i < count; i++)
        {
            float a = (angle + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            if (shieldViews[i] != null)
                shieldViews[i].position = pos;
            foreach (Enemy e in EnemiesInRange(pos, shieldHitRadius))
            {
                if (lastShieldHit.TryGetValue(e, out float t) && now - t < interval)
                    continue;
                lastShieldHit[e] = now;
                DamageEnemy(e, SlimeAttackPower * shieldDamageMul, true, true, (pos - center).normalized);
                Fx(EffectType.Hit, e.transform.position);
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

    protected override bool CastSkill(int idx) => idx == 0 ? false : StartCharge(); // 1단계는 적을 골라야 함 (CastSkillAt)
    protected override bool CastSkillAt(int idx, Vector2 pos) => idx == 0 ? StartWall(pos) : StartCharge();

    // (2026-12-05) 누른 곳 근처 적을 골라 그 적 자리에 방패 벽
    bool StartWall(Vector2 pos)
    {
        Enemy target = PickEnemyNear(pos, selectRadius);
        if (target == null)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Hero_SelectEnemy"));
            return false; // 에너지 그대로
        }
        EndSkill();
        avatar = HeroPathAvatar.Spawn(this, target.transform.position, WallDuration, 0f, WallTick);
        if (avatar == null)
            return false;
        HeroPathAvatar mine = avatar;
        avatar.OnEnd = () => { if (avatar == mine || avatar == null) EndSkill(); };
        state = State.Wall;
        tickTimer = 1f;
        Fx(EffectType.SmallExplosion, avatar.Position); // 임시 이펙트
        HeroSkillVisual.PlayRing(avatar.Position, wallRadius, shieldColor, 0.4f, 0.1f);
        HeroImpact.Play(HeroImpact.Kind.Slam, avatar.Position, 0f); // (2026-12-04) 방패를 내려찍는 흔들림
        return true;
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

    bool StartCharge()
    {
        if (IsWallActive)
        {
            // 방패 벽 자리에서 바로 출발
            ReleaseBlocked();
            avatar.Remaining = ChargeDuration;
            avatar.Speed = chargeSpeed;
            avatar.OnTick = ChargeTick;
        }
        else
        {
            EndSkill();
            avatar = HeroPathAvatar.Spawn(this, ChargeDuration, chargeSpeed, ChargeTick);
            if (avatar == null)
                return false;
            HeroPathAvatar mine = avatar;
            avatar.OnEnd = () => { if (avatar == mine || avatar == null) EndSkill(); };
        }
        state = State.Charge;
        tickTimer = 1f;
        MaxPinnedCount = 0;
        chargeBigLastHit.Clear();
        Fx(EffectType.SmallExplosion, avatar.Position);
        HeroImpact.Play(HeroImpact.Kind.Slam, avatar.Position, 0f); // (2026-12-04) 돌진 출발 흔들림
        return true;
    }

    void ChargeTick(Vector2 pos)
    {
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
                continue;
            }
            if (IsTracked(pinned, e))
                continue;
            e.AddPin();
            pinned.Add((e, e.SpawnId, Random.insideUnitCircle * 0.25f));
            Fx(EffectType.Hit, e.transform.position); // (2026-11-30) 붙잡는 순간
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
