using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 드래곤 슬라이어: 처음으로 화염 드래곤을 잡은 용사, 엘리트·보스에게 강함. 에너지 = 투지. 정예 버프 = 강적 피해 +% (StatType.EliteBossDamage)
//   기본 공격 = 카오스 근거리 검 (기사처럼 타겟 방향 부채꼴 휘두르기, 탄 없음, 슬라임 칸 룬 적용)
//     맞은 적 burnChance 확률로 화상 + 화상 걸린 적을 때리면 치명타 확률 +burningCritChance% (그 타격만)
//   (2026-12-01 HeroData.csv 기준으로 다시 만듦)
//   (2026-12-08 사용자 시트) 스킬 순서 바꿈: 1단계 = 비검, 2단계 = 드래곤 슬래시 (화상 적 슬로우 70%)
//   2단계 "드래곤 슬래시" = 슬라임 주변 360°, 반경 = 공격 범위 × slashRangeMul(1.5)로 크게 휘두르기: 슬라임 공격력 {0}%, 맞기 전 화상 걸린 적은 {1}초 동안 50% 슬로우
//                          (2026-12-05 시트: 스턴 → 슬로우)
//                          (화상 적 치명타 +40%는 기본 공격과 같음, 범위 안에 적이 없어도 발동 = 에너지 소모)
//   1단계 "비검" = 슬라임 공격 범위 × flyingSwordRangeMul(4) 안에서 가까운 적부터 {0}기에게 검을 날려, (2026-12-08) 꽂힌 자리 반경 1 스플래시로 슬라임 공격력 {1}% ((2026-12-05 시트) 확정 치명타 삭제)
//                  한 마리라도 처치하면 에너지 1개 충전 시간의 {2}(0.5 = 50%)만큼 즉시 충전 (한 번 쓸 때 1회)
public class DragonSlayerHero : HeroSlimeAbility
{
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
    public float burnDpsMul = 0.4f; // (2026-12-07 시트) 0.5초마다 데미지의 20% = 초당 40%
    [Tooltip("화상 걸린 적을 때릴 때 치명타 확률 +% (30 = +30%)")]
    public float burningCritChance = 30f; // (2026-12-01) 40 → 30
    public Color swingColor = new Color(1f, 0.45f, 0.5f, 0.9f);

    [Header("2단계: 드래곤 슬래시")]
    public float slashDamageMul = 10f;
    [Tooltip("(2026-12-05) 화상 걸린 적 슬로우 시간 (시트 Skill2Value {1})")]
    public float slashSlowTime = 3f;
    [Tooltip("화상 걸린 적 이동속도 배율 (0.3 = 70% 감소)")]
    public float slashSlowRate = 0.3f; // (2026-12-08 시트) 50 → 70% 슬로우
    [Tooltip("휘두르기 반경 = 슬라임 공격 범위 × 이 값")]
    public float slashRangeMul = 1.5f;
    public float slashAngle = 360f; // (2026-12-01 사용자) 360°

    [Header("1단계: 비검")]
    public int flyingSwordCount = 6;
    public float flyingSwordDamageMul = 4f;
    [Tooltip("처치하면 에너지 1개 충전 시간의 이 비율만큼 즉시 충전 (0.5 = 50%)")]
    public float flyingSwordEnergyRefund = 0.5f;
    [Tooltip("비검 대상 찾는 범위 = 슬라임 공격 범위 × 이 값")]
    public float flyingSwordRangeMul = 4f;
    [Tooltip("(2026-12-08 시트) 비검이 꽂힌 자리 스플래시 반경 (반경 안 적 전부 같은 피해)")]
    public float flyingSwordSplashRadius = 1f;
    [Tooltip("스플래시 터지는 이펙트 크기 배율 (SmallExplosion)")]
    public float flyingSwordExplodeScale = 1.2f;

    // (2026-12-08) 스킬 순서: 0 = 비검, 1 = 드래곤 슬래시
    const int SWORD_IDX = 0, SLASH_IDX = 1;
    float SlashDamage => SkillValue(SLASH_IDX, 0, slashDamageMul);
    float SlashSlowTime => SkillValue(SLASH_IDX, 1, slashSlowTime);
    int FlyingSwordCount => Mathf.Max(1, Mathf.RoundToInt(SkillValue(SWORD_IDX, 0, flyingSwordCount)));
    float FlyingSwordDamage => SkillValue(SWORD_IDX, 1, flyingSwordDamageMul);
    float FlyingSwordRefund => SkillValue(SWORD_IDX, 2, flyingSwordEnergyRefund);
    float BurnDps => SlimeAttackPower * burnDpsMul;
    float SlashRadius => slime.statMgr.AttackRange * slashRangeMul + 0.3f;

    // 테스트용
    public int LastSlashHitCount { get; private set; }
    public int LastSlashSlowCount { get; private set; }
    public int LastFlyingSwordCount { get; private set; }
    public bool LastFlyingSwordKilled { get; private set; }

    float pendingEnergyRefund; // 비검 처치 충전: 에너지를 쓴 뒤(FinishUse) 넣어야 해서 다음 Update에 넣음

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.DragonSlayer"), Num(burnChance * 100f), Num(burningCritChance), Num(burnDpsMul * FlameEffect.TICK_INTERVAL * 100f), swingMaxHits); // {3} = 최대 대상 수, {2} = 0.5초마다 데미지의 %

    protected override string GetSkillText(int idx) => idx == SLASH_IDX
        ? $"공격 범위 {Num(slashRangeMul)}배로 검을 크게 휘둘러 슬라임 공격력 {Num(SlashDamage * 100f)}%, 화상 걸린 적은 {Num(SlashSlowTime)}초 동안 {Num((1f - slashSlowRate) * 100f)}% 슬로우"
        : $"공격 범위 {Num(flyingSwordRangeMul)}배 안 {FlyingSwordCount}기에게 비검, 꽂힌 자리 반경 {Num(flyingSwordSplashRadius)} 스플래시 슬라임 공격력 {Num(FlyingSwordDamage * 100f)}%, 처치하면 에너지 {Num(FlyingSwordRefund * 100f)}% 충전";

    protected override void Update()
    {
        base.Update();
        if (pendingEnergyRefund > 0f)
        {
            AddChargeTime(pendingEnergyRefund);
            pendingEnergyRefund = 0f;
        }
    }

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
        foreach (Enemy e in LimitClosest(EnemiesInFan(center, dir, radius + swingHitPadding, swingAngle), center, swingMaxHits))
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
        LastSlashSlowCount = 0;
        Vector2 dir = GetSlashDir(center);
        List<Enemy> targets = EnemiesInFan(center, dir, radius + swingHitPadding, slashAngle); // 적이 없어도 발동
        float damage = SlimeAttackPower * SlashDamage, slowTime = SlashSlowTime;
        foreach (Enemy e in targets)
        {
            bool burning = FireMageHero.GetBurnStack(e) > 0; // 맞기 전 화상 기준
            DamageEnemy(e, damage, true, false, dir, TAG_SKILL2, burning ? burningCritChance : 0f);
            Fx(EffectType.Hit, e.transform.position);
            LastSlashHitCount++;
            if (burning && slowTime > 0f && e != null && e.CurHp > 0)
            {
                ApplyStatus(e, new FixedSlowEffect(slowTime, slashSlowRate));
                LastSlashSlowCount++;
            }
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, slashAngle, swingColor);
        Fx(EffectType.Explosion, center + dir * radius * 0.5f); // 임시 이펙트
        // (2026-12-04) 타격감: 맞은 적이 있으면 히트스톱까지, 허공이면 흔들림 + 쇼크웨이브만
        HeroImpact.Play(targets.Count > 0 ? HeroImpact.Kind.Heavy : HeroImpact.Kind.Burst, center, radius * 1.2f, swingColor);
        return true;
    }

    // 슬라임 공격 범위 × flyingSwordRangeMul 안에서 가까운 순서로 count명 (보스 포함)
    List<Enemy> ClosestToSlime(int count)
    {
        Vector2 c = slime.transform.position;
        var list = EnemiesInRange(c, slime.statMgr.AttackRange * flyingSwordRangeMul);
        list.RemoveAll(e => e == null || e.CurHp <= 0);
        list.Sort((a, b) => ((Vector2)a.transform.position - c).sqrMagnitude.CompareTo(((Vector2)b.transform.position - c).sqrMagnitude));
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }

    bool FlyingSwords()
    {
        List<Enemy> targets = ClosestToSlime(FlyingSwordCount);
        LastFlyingSwordCount = targets.Count;
        LastFlyingSwordKilled = false;
        if (targets.Count == 0)
            return false;
        Vector2 from = slime.transform.position;
        float damage = SlimeAttackPower * FlyingSwordDamage;
        bool killed = false;
        // (2026-12-08 시트) 비검이 꽂힌 자리에서 터짐 = 반경 flyingSwordSplashRadius 안 적 전부 피해 (여러 비검의 폭발에 겹치면 겹친 만큼)
        foreach (Enemy e in targets)
        {
            Vector2 to = e.transform.position;
            PlaySlashLine(from, to);
            PlaySwordBurst(to);
            foreach (Enemy hit in EnemiesInRange(to, flyingSwordSplashRadius))
            {
                if (hit == null || hit.CurHp <= 0)
                    continue;
                DamageEnemy(hit, damage, true, false, ((Vector2)hit.transform.position - from).normalized, TAG_SKILL1); // (2026-12-05) 확정 치명타 삭제
                if (hit.CurHp <= 0)
                    killed = true;
            }
        }
        LastFlyingSwordKilled = killed;
        HeroImpact.Play(HeroImpact.Kind.Strike, from, 0f); // (2026-12-04) 비검이 꽂히는 순간 짧은 히트스톱
        if (killed && FlyingSwordRefund > 0f)
            pendingEnergyRefund = ChargeTime * FlyingSwordRefund;
        return true;
    }

    // 비검 스플래시 터지는 이펙트: 작은 폭발 + 범위 고리 2개 + 흰 섬광 고리
    void PlaySwordBurst(Vector2 pos)
    {
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.SmallExplosion, pos, flyingSwordExplodeScale);
        Fx(EffectType.Hit, pos);
        HeroSkillVisual.PlayRing(pos, flyingSwordSplashRadius, swingColor, 0.3f, 0.09f);
        HeroSkillVisual.PlayRing(pos, flyingSwordSplashRadius * 0.55f, Color.white, 0.18f, 0.06f);
    }

    // 검기 그림 (슬라임 → 대상, 굵은 선이 빠르게 뻗었다 사라짐)
    void PlaySlashLine(Vector2 from, Vector2 to)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("FlyingSword", swingColor, 0.2f);
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.3f));
        lr.positionCount = 2;
        HeroSkillVisual.Run(lr.gameObject, 0.3f, t =>
        {
            lr.SetPosition(0, from);
            lr.SetPosition(1, Vector2.Lerp(from, to, Mathf.Min(1f, t * 3f)));
            HeroSkillVisual.SetAlpha(lr, swingColor, 1f - Mathf.Max(0f, t - 0.33f) * 1.5f);
        });
    }
}
