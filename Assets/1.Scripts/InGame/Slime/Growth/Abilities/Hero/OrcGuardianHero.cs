using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 가디언 쉴드: 마을 앞을 막아서는 방패 오크. 에너지 = 방벽(황토). 정예 버프 = 공속 +% (Multiply)
//   기본 공격 = 진동 회전체: 방패가 용사 주변(반경 = 슬라임 공격 범위)을 고정 속도로 돌며 닿은 적에게 슬라임 공격력 100% (치명타·킹 칸 룬 적중 효과 적용)
//     방패 수 = 용사 레벨 2마다 1개 (Lv.1~2 1개, 3~4 2개, 5~6 3개 … 최대 6개, 사용자 확정 2026-11-28), 회전 속도는 그대로
//     같은 적을 다시 때리는 간격 = 공속 (공속 50 = 1초, GameSetting.ATTACK_SPEED_PER_SECOND 기준) → 공속 버프가 타격 빈도로 보임
//     탄이 없어서 Weapon의 공격은 아무것도 안 함 (TrySlimeAttack = true)
//   1단계 "방패 벽" = {0}초 동안 용사가 슬라임과 가장 가까운 적 경로에 나가 서서(HeroPathAvatar, 칸의 슬라임·정예 버프 그대로)
//                    닿은 일반 적을 막음(이동 정지) · 엘리트·보스는 이동속도 50% · 막힌 적은 1초마다 슬라임 공격력 {1}%
//   2단계 "방패 돌진" = 방패 벽 동안만 사용: 벽이 풀리고 {0}초 동안 경로를 거꾸로(적이 오는 쪽) 달리며 닿은 적을 붙잡아 같이 이동 (최대 {2}마리)
//                    엘리트·보스도 붙고, 하나라도 붙으면 달리는 속도 절반. 붙잡힌 적 초당 슬라임 공격력 {1}%. 끝나면 그 자리에 놓음 = 뒤로 되돌려 보냄
public class OrcGuardianHero : HeroSlimeAbility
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

    [Header("2단계: 방패 돌진")]
    public float chargeDuration = 5f;
    public float chargeDamageMul = 2f;
    public int chargeMaxPins = 8;
    public float chargeSpeed = 3f;
    public float chargeRadius = 0.7f;

    float WallDuration => SkillValue(0, 0, wallDuration);
    float WallDamage => SkillValue(0, 1, wallDamageMul);
    float ChargeDuration => SkillValue(1, 0, chargeDuration);
    float ChargeDamage => SkillValue(1, 1, chargeDamageMul);
    int ChargeMaxPins => Mathf.RoundToInt(SkillValue(1, 2, chargeMaxPins));

    // 용사 레벨 → 방패 수
    public static int GetShieldCount(int heroLevel) => Mathf.Clamp((heroLevel + 1) / 2, 1, MAX_SHIELDS);
    public int ShieldCount => GetShieldCount(HeroLevel);

    enum State { None, Wall, Charge }
    State state;
    HeroPathAvatar avatar;
    float tickTimer;
    readonly List<(Enemy enemy, int spawnId)> blocked = new List<(Enemy, int)>();
    readonly List<(Enemy enemy, int spawnId, Vector2 offset)> pinned = new List<(Enemy, int, Vector2)>();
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

    protected override string GetAttackFormText() => $"회전 방패 {ShieldCount}개 (용사 레벨 2마다 +1, 최대 {MAX_SHIELDS})";

    protected override string GetSkillText(int idx) => idx == 0
        ? $"{Num(WallDuration)}초 동안 가까운 적 경로에 서서 일반 적을 막음(엘리트·보스는 이동속도 50%), 막힌 적은 1초마다 슬라임 공격력 {Num(WallDamage * 100f)}%"
        : $"방패 벽 동안만: {Num(ChargeDuration)}초 동안 경로를 거꾸로 달리며 닿은 적을 붙잡아 같이 이동 (최대 {ChargeMaxPins}마리), 초당 슬라임 공격력 {Num(ChargeDamage * 100f)}%";

    public override bool TrySlimeAttack(Vector2 dir) => slime != null; // 공격은 회전 방패가 함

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
        angle = Mathf.Repeat(angle + shieldRotateSpeed * Time.deltaTime, 360f);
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
    protected override bool CastSkill(int idx) => idx == 0 ? StartWall() : StartCharge();

    bool StartWall()
    {
        EndSkill();
        avatar = HeroPathAvatar.Spawn(this, WallDuration, 0f, WallTick);
        if (avatar == null)
            return false;
        HeroPathAvatar mine = avatar;
        avatar.OnEnd = () => { if (avatar == mine || avatar == null) EndSkill(); };
        state = State.Wall;
        tickTimer = 1f;
        Fx(EffectType.SmallExplosion, avatar.Position); // 임시 이펙트
        HeroSkillVisual.PlayRing(avatar.Position, wallRadius, shieldColor, 0.4f, 0.1f);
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
                DamageEnemy(e, SlimeAttackPower * WallDamage, false, false, default, TAG_SKILL1);
    }

    bool StartCharge()
    {
        if (!IsWallActive)
        {
            ToastCanvas.Toast("방패 벽 중에만 쓸 수 있습니다");
            return false; // 에너지 그대로
        }
        ReleaseBlocked();
        state = State.Charge;
        avatar.Remaining = ChargeDuration;
        avatar.Speed = chargeSpeed;
        avatar.OnTick = ChargeTick;
        tickTimer = 1f;
        MaxPinnedCount = 0;
        Fx(EffectType.SmallExplosion, avatar.Position);
        return true;
    }

    void ChargeTick(Vector2 pos)
    {
        // 죽었거나 풀에서 다시 나온 적은 뺌
        for (int i = pinned.Count - 1; i >= 0; i--)
            if (!IsSameLife(pinned[i].enemy, pinned[i].spawnId))
                pinned.RemoveAt(i);
        if (pinned.Count < ChargeMaxPins)
            foreach (Enemy e in EnemiesInRange(pos, chargeRadius))
            {
                if (pinned.Count >= ChargeMaxPins)
                    break;
                if (IsTracked(pinned, e))
                    continue;
                e.AddPin();
                pinned.Add((e, e.SpawnId, Random.insideUnitCircle * 0.25f));
            }
        MaxPinnedCount = Mathf.Max(MaxPinnedCount, pinned.Count);
        bool heavy = false;
        foreach (var (e, _, offset) in pinned)
        {
            e.transform.position = pos + offset;
            heavy |= e.IsEliteOrBoss;
        }
        if (avatar != null)
            avatar.Speed = heavy ? chargeSpeed * 0.5f : chargeSpeed; // 엘리트·보스가 붙으면 절반

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f)
            return;
        tickTimer += 1f;
        foreach (var (e, id, _) in pinned.ToArray())
            if (IsSameLife(e, id))
                DamageEnemy(e, SlimeAttackPower * ChargeDamage, false, false, default, TAG_SKILL2);
    }

    void EndSkill()
    {
        ReleaseBlocked();
        foreach (var (e, id, _) in pinned)
            if (IsSameLife(e, id))
            {
                e.RemovePin();
                e.ResetPathToNearest(); // 놓은 자리에서 다시 경로를 따라감 (= 뒤로 되돌려 보냄)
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
