using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 드래곤 슬라이어: 처음으로 화염 드래곤을 잡은 용사, 엘리트·보스에게 강함. 에너지 = 투지. 정예 버프 = 강적 피해 +% (StatType.EliteBossDamage)
//   기본 공격 = 카오스 근거리 검 (기사처럼 타겟 방향 부채꼴 휘두르기, 탄 없음, 슬라임 칸 룬 적용)
//     맞은 적 burnChance 확률로 화상 (화상 걸린 적 치명타 +burningCritChance%는 2026-12-23 사용자 0 = 없음)
//   (2026-12-01 HeroData.csv 기준으로 다시 만듦)
//   (2026-12-08 사용자 시트) 스킬 순서 바꿈: 1단계 = 비검, 2단계 = 드래곤 슬래시 (화상 적 슬로우 70%)
//   2단계 "드래곤 슬래시" = 슬라임 주변 360°, 반경 = 공격 범위 × slashRangeMul(1.5)로 크게 휘두르기: 슬라임 공격력 {0}%, 맞기 전 화상 걸린 적은 {1}초 스턴 (엘리트·보스 절반)
//                          (2026-12-05 시트: 스턴 → 슬로우) → (2026-12-11 사용자 시트) 다시 화상 걸린 적 {1}초 스턴 (엘리트·보스 절반)
//                          (화상 적 치명타 +40%는 기본 공격과 같음, 범위 안에 적이 없어도 발동 = 에너지 소모)
//   1단계 "비검" = (2026-12-10 사용자 시트) {0}초 동안 비검(swordCount자루)이 용사 위치에서 나선형으로 돌며 안쪽 → 바깥으로 서서히 퍼짐 (FlyingSwordSpiral, 확산 속도 = 비검 프리팹 spreadSpeed, 최대 = 공격 범위 × swordEndRadiusMul)
//                  칼에 닿은 적(swordHitRadius) 슬라임 공격력 {1}% (같은 적 swordHitInterval초마다), 적이 없어도 발동
//                  한 마리라도 처치하면 에너지 1개 충전 시간의 {2}(0.8 = 80%)만큼 즉시 충전 (한 번 쓸 때 1회)
//                  (이전: 공격 범위 4배 안 가까운 적 N기에게 비검 + 꽂힌 자리 스플래시)
//   (2026-12-14 사용자 시트) 비검 = {0}초(3/5) 동안 돌며 0.5초당 {1}%(0.5/0.7) + 화상 {2}, 회전이 끝나면 칼마다 체력이 가장 높은 적 쪽으로 날아가 관통 (지나가는 적 전부 공격력 × launchDamageMul(100%), 칼마다 같은 적 1번)
//                  (2026-12-17 사용자) 회전 끝에 칼날이 바라보는 방향으로 날아감(적이 없어도), 확산 빠르게(swordSpreadTimeRatio 0.15), 칼 1.5배. 에너지 충전({3})은 시트 값이 남아 있어 그대로 (날아가는 칼 처치 포함)
public class DragonSlayerHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 비검 수치 프리팹 (3.Prefabs/Hero/Skill/DragonSlayer)")] public DragonSlayerFlyingSwordSkill flyingSwordSkill;
    [Tooltip("(2026-12-10) 2단계: 드래곤 슬래시 수치 프리팹 (3.Prefabs/Hero/Skill/DragonSlayer)")] public DragonSlayerSlashSkill slashSkill;

    [Header("기본 공격: 근거리 검")]
    public int swingMaxHits = 3; // (2026-12-08 시트 Attack) 기본 공격 최대 3기 (가까운 적부터)
    public float swingAngle = 170f; // (2026-12-01) 140 → 170
    [Tooltip("(2026-12-01) 타격 판정 반경 = 그림 반경 + 이 값. 타겟은 적 충돌 범위(몸통)까지 쳐서 찾는데 판정은 적 중심이라 끝에 있는 적이 빗나가던 것 보정 (휘두르기·드래곤 슬래시 공통)")]
    public float swingHitPadding = 0.15f; // (2026-12-01) 판정이 적 몸통(충돌 범위) 기준이 되어 0.6 → 0.15 (타겟 탐색 범위와 거의 같게)
    public float swingDamageMul = 1f;
    [Tooltip("맞은 적에게 화상을 걸 확률 (0.2 = 20%)")]
    public float burnChance = 0.3f; // (2026-12-07 시트 Attack) 20 → 30%
    public float burnDuration = 3f;
    [Tooltip("화상 초당 피해 = 슬라임 공격력 × 이 값")]
    public float burnDpsMul = 0.35f; // (2026-12-07 시트) 초당 40% → (2026-12-12 사용자 시트) 초당 35%
    [Tooltip("화상 걸린 적을 때릴 때 치명타 확률 +% (30 = +30%)")]
    public float burningCritChance = 0f; // (2026-12-01) 40 → 30 → (2026-12-12 사용자 시트) 10 → (2026-12-23 사용자) 0 = 화상 치명타 없앰 (대신 레벨당 치명타 확률 AddCritChance 2)
    public Color swingColor = new Color(1f, 0.45f, 0.5f, 0.9f);

    public float slashDamageMul => slashSkill.slashDamageMul; // 수치 = DragonSlayerSlashSkill 프리팹
    public float slashStunTime => slashSkill.slashStunTime; // 수치 = DragonSlayerSlashSkill 프리팹
    public float slashRangeMul => slashSkill.slashRangeMul; // 수치 = DragonSlayerSlashSkill 프리팹
    public float slashAngle => slashSkill.slashAngle; // 수치 = DragonSlayerSlashSkill 프리팹

    public float flyingSwordDuration => flyingSwordSkill.flyingSwordDuration; // 수치 = DragonSlayerFlyingSwordSkill 프리팹
    public float flyingSwordDamageMul => flyingSwordSkill.flyingSwordDamageMul; // 수치 = DragonSlayerFlyingSwordSkill 프리팹
    public float flyingSwordEnergyRefund => flyingSwordSkill.flyingSwordEnergyRefund; // 수치 = DragonSlayerFlyingSwordSkill 프리팹
    public FlyingSwordSpiral flyingSwordPrefab => flyingSwordSkill.flyingSwordPrefab; // 수치 = DragonSlayerFlyingSwordSkill 프리팹
    public float swordEndRadiusMul => flyingSwordSkill.swordEndRadiusMul; // 수치 = DragonSlayerFlyingSwordSkill 프리팹
    public float swordHitRadius => flyingSwordSkill.swordHitRadius; // 수치 = DragonSlayerFlyingSwordSkill 프리팹
    public float swordHitInterval => flyingSwordSkill.swordHitInterval; // 수치 = DragonSlayerFlyingSwordSkill 프리팹

    // (2026-12-08) 스킬 순서: 0 = 비검, 1 = 드래곤 슬래시
    const int SWORD_IDX = 0, SLASH_IDX = 1;
    float SlashDamage => SkillValue(SLASH_IDX, 0, slashDamageMul);
    float SlashStunTime => SkillValue(SLASH_IDX, 1, slashStunTime);
    float FlyingSwordDuration => SkillValue(SWORD_IDX, 0, flyingSwordDuration);
    float FlyingSwordDamage => SkillValue(SWORD_IDX, 1, flyingSwordDamageMul);
    float FlyingSwordBurnDpsMul => SkillValue(SWORD_IDX, 2, flyingSwordSkill.flyingSwordBurnDpsMul); // (2026-12-12 사용자 시트) 비검 화상
    float FlyingSwordRefund => SkillValue(SWORD_IDX, 3, flyingSwordEnergyRefund); // (2026-12-12 시트) {2} → {3}
    float BurnDps => SlimeAttackPower * burnDpsMul;
    float SlashRadius => slime.statMgr.AttackRange * slashRangeMul * SkillRangeMul + 0.3f;

    // 테스트용
    public int LastSlashHitCount { get; private set; }
    public int LastSlashStunCount { get; private set; }
    public int LastFlyingSwordCount { get; private set; } // 마지막 비검에 맞은 수 (같은 적 여러 번 포함)
    public bool LastFlyingSwordKilled { get; private set; }

    float pendingEnergyRefund; // 비검 처치 충전: 에너지를 쓴 뒤(FinishUse) 넣어야 해서 다음 Update에 넣음
    FlyingSwordSpiral spiral;
    float lastSwordSfxTime = -999f;
    float swordTimer;
    bool swordRefunded;
    readonly Dictionary<Enemy, float> swordLastHit = new Dictionary<Enemy, float>();
    readonly HashSet<(int, Enemy)> launchHit = new HashSet<(int, Enemy)>(); // (2026-12-14) 날아가는 칼마다 맞힌 적 (칼마다 1번)
    public bool IsFlyingSwordActive => swordTimer > 0f || IsSwordLaunching;
    bool IsSwordLaunching => spiral != null && spiral.IsLaunching;
    public int LastSwordLaunchHitCount { get; private set; } // 테스트용: 날아가는 칼에 맞은 수

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.DragonSlayer"), Num(burnChance * 100f), Num(burningCritChance), Num(burnDpsMul * FlameEffect.TICK_INTERVAL * 100f), swingMaxHits); // {3} = 최대 대상 수, {2} = 초당 데미지의 %

    protected override string GetSkillText(int idx) => idx == SLASH_IDX
        ? $"공격 범위 {Num(slashRangeMul)}배로 검을 크게 휘둘러 슬라임 공격력 {Num(SlashDamage * 100f)}%, 화상 걸린 적은 {Num(SlashStunTime)}초 스턴 (엘리트·보스 절반)"
        : $"{Num(FlyingSwordDuration)}초 동안 비검이 용사 주변을 돌며 {Num(swordHitInterval)}초당 슬라임 공격력 {Num(FlyingSwordDamage * 100f)}%, {Num(flyingSwordSkill.flyingSwordBurnDuration)}초 동안 초당 공격력 {Num(FlyingSwordBurnDpsMul * 100f)}% 화상, 회전이 끝나면 칼날이 바라보는 방향으로 날아가 관통 {Num(flyingSwordSkill.launchDamageMul * 100f)}%";

    protected override void Update()
    {
        base.Update();
        if (pendingEnergyRefund > 0f)
        {
            AddChargeTime(pendingEnergyRefund);
            pendingEnergyRefund = 0f;
        }
        UpdateFlyingSwords();
        UpdateSkillLoopSfx(SFXType.DragonSlayerSkill1, swordTimer > 0f);
    }

    protected override float GetSkillRunTime(int idx) => idx == SWORD_IDX ? FlyingSwordDuration : base.GetSkillRunTime(idx); // 비검이 도는 동안

    public override bool TryAttack(Vector2 dir)
    {
        if (slime == null || slime.statMgr == null)
            return false;
        Swing(dir);
        RunRuneBurst(() => Swing(dir));
        return true;
    }

    void Swing(Vector2 dir)
    {
        Vector2 center = slime.transform.position;
        float radius = slime.statMgr.AttackRange + 0.3f; // 그림 반경 (무기 타겟 탐색 범위와 같음)
        foreach (Enemy e in LimitClosest(EnemiesInFan(center, dir, radius + swingHitPadding, swingAngle), center, SwingMaxHits(swingMaxHits)))
        {
            float crit = FireMageHero.GetBurnStack(e) > 0 ? burningCritChance : 0f; // 맞기 전 화상 기준
            DamageEnemy(e, SlimeAttackPower * swingDamageMul, true, true, dir, null, crit);
            Fx(EffectType.Hit, e.transform.position);
            if (e != null && e.CurHp > 0 && Random.value < burnChance)
                Burn(e, 1);
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, swingAngle, swingColor);
    }

    // (2026-12-01) 몸통(충돌 범위) 기준 판정 = 공용 EnemiesInSwing
    static List<Enemy> EnemiesInFan(Vector2 center, Vector2 dir, float radius, float angle) => EnemiesInSwing(center, dir, radius, angle);

    void Burn(Enemy e, int stacks)
    {
        for (int i = 0; i < stacks && e != null && e.CurHp > 0; i++)
            ApplyStatus(e, new FlameEffect(burnDuration, BurnDps, slime));
    }

    protected override bool CastSkill(int idx) => idx == SLASH_IDX ? DragonSlash() : FlyingSwords();

    // 휘두르는 방향 (360°면 그림 시작 방향만) = 무기 타겟, 없으면 오른쪽
    Vector2 GetSlashDir(Vector2 center)
    {
        Transform t = slime.weapon != null ? slime.weapon.FindTarget() : null;
        Vector2 to = t != null ? (Vector2)t.position - center : Vector2.zero;
        return to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.right;
    }

    bool DragonSlash()
    {
        Vector2 center = slime.transform.position;
        float radius = SlashRadius;
        LastSlashHitCount = 0;
        LastSlashStunCount = 0;
        Vector2 dir = GetSlashDir(center);
        List<Enemy> targets = EnemiesInFan(center, dir, radius + swingHitPadding, slashAngle); // 적이 없어도 발동
        float damage = SlimeAttackPower * SlashDamage, stunTime = SlashStunTime;
        foreach (Enemy e in targets)
        {
            bool burning = FireMageHero.GetBurnStack(e) > 0; // 맞기 전 화상 기준
            DamageEnemy(e, damage, true, false, dir, TAG_SKILL2, burning ? burningCritChance : 0f);
            Fx(EffectType.Hit, e.transform.position);
            LastSlashHitCount++;
            if (burning && stunTime > 0f && e != null && e.CurHp > 0)
            {
                ApplyStatus(e, new StunEffect(stunTime)); // 엘리트·보스는 StunEffect가 절반
                if (slashSkill.burnStunFxPrefab != null) // (2026-12-22 사용자) 화상 적 스턴 이펙트
                    Destroy(Instantiate(slashSkill.burnStunFxPrefab, Enemy.GetHitPosition(e), Quaternion.identity), FX_LIFE);
                LastSlashStunCount++;
            }
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, slashAngle, swingColor);
        SoundManager.Play(SFXType.DragonSlayerSkill2); // (2026-12-11 사용자) 드래곤 슬래시 소리
        if (slashSkill.slashFxPrefab != null) // (2026-12-22 사용자) 드래곤 슬래시 이펙트 (임시 Explosion 대신)
        {
            GameObject fx = Instantiate(slashSkill.slashFxPrefab, center, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
            fx.transform.localScale *= radius / Mathf.Max(0.01f, slashSkill.slashFxDesignRadius);
            Destroy(fx, FX_LIFE);
        }
        Fx(EffectType.Explosion, center + dir * radius * 0.5f); // (2026-12-22 사용자) 원래 폭발도 같이 ("지금 있는 이펙트랑 합쳐서")
        // (2026-12-04) 타격감: 맞은 적이 있으면 히트스톱까지, 허공이면 흔들림 + 쇼크웨이브만
        HeroImpact.Play(targets.Count > 0 ? HeroImpact.Kind.Heavy : HeroImpact.Kind.Burst, center, radius * 1.2f, swingColor, targets); // (2026-12-11 사용자) 히트스톱은 맞은 적만
        return true;
    }

    bool FlyingSwords()
    {
        StopFlyingSwords();
        swordTimer = FlyingSwordDuration;
        swordRefunded = false;
        swordLastHit.Clear();
        launchHit.Clear();
        LastSwordLaunchHitCount = 0;
        LastFlyingSwordCount = 0;
        LastFlyingSwordKilled = false;
        if (flyingSwordPrefab != null)
        {
            spiral = Instantiate(flyingSwordPrefab, slime.transform.position, Quaternion.identity);
            spiral.autoPlay = false;
            spiral.waitLaunch = true; // (2026-12-14) 회전이 끝나면 이 스크립트가 Launch
            float endRadius = slime.statMgr.AttackRange * swordEndRadiusMul;
            // (2026-12-12 사용자) 지속 시간(1~1.5초)이 짧아 spreadSpeed만으로는 최대 반경에 못 닿음 → 지속 시간 × swordSpreadTimeRatio 안에 다 벌어지게 확산 속도를 올림
            float spreadTime = Mathf.Max(0.05f, swordTimer * flyingSwordSkill.swordSpreadTimeRatio);
            spiral.spreadSpeed = Mathf.Max(spiral.spreadSpeed, (endRadius - spiral.startRadius) / spreadTime);
            spiral.Play(slime.transform, swordTimer, endRadius);
        }
        else
            Debug.LogWarning("[DragonSlayerHero] flyingSwordPrefab 비어 있음 → 메뉴 Tools/Hero/Create Dragon Slayer · Fire Mage Skill Effects 실행");
        Fx(EffectType.Hit, slime.transform.position);
        PlaySkillStartSfx(SFXType.DragonSlayerSkill1); // (2026-12-11 사용자) 비검 소리 (루프면 Update에서 도는 동안)
        return true; // 적이 없어도 발동
    }

    // 비검이 도는 동안 매 프레임: 칼 자리마다 닿은 적 (같은 적 swordHitInterval초마다)
    void UpdateFlyingSwords()
    {
        if (swordTimer <= 0f && !IsSwordLaunching)
            return;
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        if (GameManager.Instance.isBreakTime || spiral == null)
        {
            StopFlyingSwords();
            return;
        }
        if (IsSwordLaunching)
        {
            UpdateSwordLaunch();
            return;
        }
        swordTimer -= Time.deltaTime;
        if (swordTimer <= 0f)
        {
            swordTimer = 0f;
            LaunchSwords();
            return;
        }
        float now = Time.time;
        float damage = SlimeAttackPower * FlyingSwordDamage;
        float burnDps = SlimeAttackPower * FlyingSwordBurnDpsMul;
        Vector2 center = slime.transform.position;
        foreach (Vector2 p in spiral.SwordPositions)
            foreach (Enemy e in EnemiesInRange(p, swordHitRadius))
            {
                if (swordLastHit.TryGetValue(e, out float t) && now - t < swordHitInterval)
                    continue;
                swordLastHit[e] = now;
                DamageEnemy(e, damage, true, false, ((Vector2)e.transform.position - center).normalized, TAG_SKILL1);
                Fx(EffectType.Hit, e.transform.position);
                if (burnDps > 0f && e.CurHp > 0)
                    ApplyStatus(e, new FlameEffect(flyingSwordSkill.flyingSwordBurnDuration, burnDps, slime)); // (2026-12-12 사용자 시트) 비검에 맞으면 화상
                PlaySwordHitSfx();
                LastFlyingSwordCount++;
                CheckSwordKill(e);
            }
    }

    void CheckSwordKill(Enemy e)
    {
        if (e.CurHp > 0)
            return;
        LastFlyingSwordKilled = true;
        if (!swordRefunded && FlyingSwordRefund > 0f)
        {
            swordRefunded = true; // 한 번 쓸 때 1회
            pendingEnergyRefund += ChargeTime * FlyingSwordRefund;
        }
    }

    void PlaySwordHitSfx()
    {
        if (Time.unscaledTime - lastSwordSfxTime < flyingSwordSkill.swordHitSfxGap)
            return;
        lastSwordSfxTime = Time.unscaledTime;
        // (2026-12-12 사용자) 비검에 맞을 때 = 전용 칸 DragonSlayerSwordHit(Sound Picker, 볼륨·피치 = 그 칸), 비면 회전체 소리 OrbitHit(볼륨 swordHitSfxVolume)
        if (SoundManager.HasClip(SFXType.DragonSlayerSwordHit))
            SoundManager.Play(SFXType.DragonSlayerSwordHit);
        else
            SoundManager.Play(SFXType.OrbitHit, flyingSwordSkill.swordHitSfxVolume, 0f);
    }

    // (2026-12-17 사용자) 회전 끝: 칼마다 칼날이 바라보는 방향으로 날아가 관통 (적이 없어도 날아감)
    //   (이전 2026-12-14: 체력이 가장 높은 적 쪽으로, 적이 없으면 사라짐)
    const float FX_LIFE = 2f;

    void LaunchSwords()
    {
        // (2026-12-22 사용자 "날아가는 비검에 효과가 중요") 칼마다 붙어 같이 날아가는 효과 (비면 비검 프리팹 값 그대로)
        if (flyingSwordSkill.launchFxPrefab != null)
            spiral.launchSwordFx = flyingSwordSkill.launchFxPrefab;
        spiral.Launch(slime.statMgr.AttackRange * flyingSwordSkill.launchDistanceMul);
    }

    // 날아가는 칼: 이번 프레임에 지나간 선분에 닿은 적 = 공격력 × launchDamageMul (칼마다 같은 적 1번, 관통)
    void UpdateSwordLaunch()
    {
        IReadOnlyList<Vector2> cur = spiral.SwordPositions, prev = spiral.PrevSwordPositions;
        float damage = SlimeAttackPower * flyingSwordSkill.launchDamageMul;
        float r = flyingSwordSkill.launchHitRadius, sqr = r * r;
        List<Enemy> enemies = AliveEnemies();
        for (int i = 0; i < cur.Count && i < prev.Count; i++)
        {
            Vector2 a = prev[i], b = cur[i];
            if ((b - a).sqrMagnitude < 0.000001f)
                continue;
            Vector2 dir = (b - a).normalized;
            foreach (Enemy e in enemies)
            {
                if (e == null || e.CurHp <= 0 || launchHit.Contains((i, e)))
                    continue;
                if (SqrDistToSegment(e.transform.position, a, b) > sqr)
                    continue;
                launchHit.Add((i, e));
                DamageEnemy(e, damage, true, false, dir, TAG_SKILL1);
                Fx(EffectType.Hit, e.transform.position);
                PlaySwordHitSfx();
                LastSwordLaunchHitCount++;
                LastFlyingSwordCount++;
                CheckSwordKill(e);
            }
        }
    }

    static float SqrDistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return (p - (a + ab * t)).sqrMagnitude;
    }

    void StopFlyingSwords()
    {
        swordTimer = 0f;
        launchHit.Clear();
        if (spiral != null)
            spiral.Stop();
        spiral = null;
    }

    protected override void OnHeroUnequip()
    {
        StopSkillLoopSfx();
        StopFlyingSwords();
        base.OnHeroUnequip();
    }
}
