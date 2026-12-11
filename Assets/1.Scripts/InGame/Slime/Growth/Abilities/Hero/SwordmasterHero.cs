using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 제일검: 고려시대 최고의 검사, 검술의 달인. 에너지 = 검기(하늘). 정예 버프 = (2026-11-30) 공격 시 확률로 출혈 (StatType.BleedOnHitChance → EliteHitEffect, 이전: 치명타 피해 +%)
//   기본 공격 = 물리 근거리 범위 공격 (기사처럼 부채꼴 휘두르기, 슬라임 칸 룬 적용). (2026-11-30) 기본 공격 출혈 삭제 (시트 Attack 열)
//   출혈 = BleedEffect ((2026-12-10) 2초 동안 1초마다 올림(용사 레벨 / 2) × 2 고정 피해, 최대 3중첩) — 정예 버프와 같은 출혈
//   1단계 "검기 질주" (2026-11-30) = 적을 골라(위치 지정 → 누른 곳과 가장 가까운 적) 그 적 자리로 이동해 {0}초 동안 그 적의 경로를 거꾸로(적이 오는 쪽) 달리며
//                      닿은 적에게 슬라임 공격력 {1}% + 50% 확률로 출혈 (같은 적 0.5초마다). (2026-12-05 시트) 이동속도 감소 삭제
//                      (2026-12-08 시트) 검기 질주 출혈 = {2}초 동안 0.5초마다 데미지의 {3} (정예 버프 출혈과 따로 계산, 같은 출혈 중첩 3개 규칙)
//                      닿을 때마다 그 적 쪽으로 칼 휘두르기(평소 기본 공격 그림을 3배 빠르게) + 검기 질주 소리(SwordmasterSkill1)
//                      적 경로의 시작 위치에 닿으면 끝. 용사 그림은 경로 위 오브젝트(HeroPathAvatar), 칸의 슬라임은 그대로 (정예 버프 유지, 몸은 숨김, 기본 공격 안 함)
//   2단계 "검성의 자세" (2026-11-30) = {0}초 동안 공격 범위 +{1} + 출혈이 있는 적을 공격하면 100% 치명타 (이전: 모든 공격 치명타)
public class SwordmasterHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 검기 질주 수치 프리팹 (3.Prefabs/Hero/Skill/Swordmaster)")] public SwordmasterDashSkill dashSkill;
    [Tooltip("(2026-12-10) 2단계: 검성의 자세 수치 프리팹 (3.Prefabs/Hero/Skill/Swordmaster)")] public SwordmasterStanceSkill stanceSkill;

    [Header("기본 공격: 근거리 휘두르기")]
    public int swingMaxHits = 4; // (2026-12-08 시트 Attack) 기본 공격 최대 4기 (가까운 적부터)
    public float swingAngle = 170f; // (2026-12-01) 150 → 170
    [Tooltip("(2026-12-01) 타격 판정 반경 = 그림 반경 + 이 값. 타겟은 적 충돌 범위(몸통)까지 쳐서 찾는데 판정은 적 중심이라 끝에 있는 적이 빗나가던 것 보정")]
    public float swingHitPadding = 0.15f; // (2026-12-01) 판정이 적 몸통(충돌 범위) 기준이 되어 0.6 → 0.15 (타겟 탐색 범위와 거의 같게)
    public float swingDamageMul = 1f;
    public Color swingColor = new Color(0.6f, 0.85f, 1f, 0.9f);

    public float dashDuration => dashSkill.dashDuration; // 수치 = SwordmasterDashSkill 프리팹
    public float dashDamageMul => dashSkill.dashDamageMul; // 수치 = SwordmasterDashSkill 프리팹
    public float dashSpeed => dashSkill.dashSpeed; // 수치 = SwordmasterDashSkill 프리팹
    public float dashRadius => dashSkill.dashRadius; // 수치 = SwordmasterDashSkill 프리팹
    public float dashHitInterval => dashSkill.dashHitInterval; // 수치 = SwordmasterDashSkill 프리팹
    public float dashBleedChance => dashSkill.dashBleedChance; // 수치 = SwordmasterDashSkill 프리팹
    public float dashBleedDuration => dashSkill.dashBleedDuration; // 수치 = SwordmasterDashSkill 프리팹
    public float dashBleedDamageMul => dashSkill.dashBleedDamageMul; // 수치 = SwordmasterDashSkill 프리팹
    public float dashSlashTime => dashSkill.dashSlashTime; // 수치 = SwordmasterDashSkill 프리팹
    public float dashSlashRadius => dashSkill.dashSlashRadius; // 수치 = SwordmasterDashSkill 프리팹
    public float selectRadius => dashSkill.selectRadius; // 수치 = SwordmasterDashSkill 프리팹

    public float stanceDuration => stanceSkill.stanceDuration; // 수치 = SwordmasterStanceSkill 프리팹
    public float stanceRangeAdd => stanceSkill.stanceRangeAdd; // 수치 = SwordmasterStanceSkill 프리팹

    float DashDuration => SkillValue(0, 0, dashDuration);
    float DashDamage => SkillValue(0, 1, dashDamageMul);
    float DashBleedDuration => SkillValue(0, 2, dashBleedDuration);
    float DashBleedDamage => SkillValue(0, 3, dashBleedDamageMul);
    float StanceDuration => SkillValue(1, 0, stanceDuration);
    float StanceRangeAdd => SkillValue(1, 1, stanceRangeAdd);
    protected override bool IsRangeParam(int idx, int n) => idx == 1 && n == 1;

    HeroPathAvatar dash;
    readonly Dictionary<Enemy, float> dashLastHit = new Dictionary<Enemy, float>();
    float stanceTimer;
    readonly List<Buff> stanceBuffs = new List<Buff>();
    public bool IsDashing => dash != null;
    public Vector2? DashPosition => dash != null ? dash.Position : (Vector2?)null;
    public bool IsStanceActive => stanceTimer > 0f;
    public int DashHitCount { get; private set; } // 테스트용

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.Swordmaster"), swingMaxHits);

    protected override string GetSkillText(int idx) => idx == 0
        ? $"고른 적에게 이동해 {Num(DashDuration)}초 동안 적 경로를 거꾸로 달리며 닿은 적에게 슬라임 공격력 {Num(DashDamage * 100f)}% + {Num(dashBleedChance * 100f)}% 확률로 {Num(DashBleedDuration)}초간 출혈(초당 데미지의 {Num(DashBleedDamage * 100f)}%)"
        : $"{Num(StanceDuration)}초 동안 공격 범위 +{Num(StanceRangeAdd)}, 출혈이 있는 적 공격 시 100% 치명타";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override string GetTargetPickTextKey(int idx) => idx == 0 ? "HeroHud_TapEnemy" : base.GetTargetPickTextKey(idx); // 검기 질주 = 적을 고름
    public override float GetTargetRadius(int idx) => idx == 0 ? selectRadius : 0f;

    static bool HasBleed(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.HasEffect(BleedEffect.EFFECT_KEY);
    // 검성의 자세: 출혈이 있는 적이면 이 타격 치명타 확정
    float StanceCrit(Enemy e) => IsStanceActive && HasBleed(e) ? 100f : 0f;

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
        foreach (Enemy e in LimitClosest(EnemiesInSwing(center, dir, radius + swingHitPadding, swingAngle), center, swingMaxHits))
        {
            DamageEnemy(e, SlimeAttackPower * swingDamageMul, true, true, dir, null, StanceCrit(e));
            Fx(EffectType.Hit, e.transform.position);
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, swingAngle, swingColor);
    }

    public void Bleed(Enemy e)
    {
        if (e != null && e.CurHp > 0 && slime != null)
            ApplyStatus(e, BleedEffect.Create(slime));
    }

    // (2026-12-08 사용자) 검기 질주 중엔 다른 스킬(검성의 자세·용사가 될거야!) 못 씀
    public override int BlockingSkillIndex(int idx) => IsDashing && idx != 0 ? 0 : -1;
    public override bool IsSkillRunning(int idx) => (idx == 0 && IsDashing) || (idx == 1 && IsStanceActive) || base.IsSkillRunning(idx); // (2026-12-06) 검기 질주·검성의 자세 중

    protected override bool CastSkill(int idx) => idx == 0 ? false : StartStance(); // 1단계는 적을 골라야 함 (CastSkillAt)
    protected override bool CastSkillAt(int idx, Vector2 pos) => idx == 0 ? StartDash(pos) : StartStance();

    // 누른 곳과 가장 가까운 적 (selectRadius 안)
    Enemy PickEnemy(Vector2 pos) => PickEnemyNear(pos, selectRadius);

    bool StartDash(Vector2 pos)
    {
        Enemy target = PickEnemy(pos);
        if (target == null)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Hero_SelectEnemy"));
            return false; // 에너지 그대로
        }
        if (dash != null)
            Destroy(dash.gameObject);
        dashLastHit.Clear();
        dash = HeroPathAvatar.Spawn(this, target.transform.position, DashDuration, dashSpeed, DashTick);
        if (dash == null)
            return false;
        dash.LockToEnemyRoute(target, true); // 고른 적 자리에서 그 적의 경로(pathIdx 기준)를 거꾸로
        dash.EnableAfterimage(swingColor); // (2026-12-11 사용자) 달리는 동안 잔상
        SoundManager.Play(SFXType.SwordmasterDash); // (2026-12-11 사용자) 출발 소리 (발동 소리와 같이)
        Fx(EffectType.SmallExplosion, dash.Position); // 임시 이펙트
        return true;
    }

    // 검기 질주 매 프레임 (HeroPathAvatar): 닿은 적 (같은 적 dashHitInterval초마다)
    void DashTick(Vector2 pos)
    {
        float now = Time.time;
        foreach (Enemy e in EnemiesInRange(pos, dashRadius))
        {
            if (dashLastHit.TryGetValue(e, out float t) && now - t < dashHitInterval)
                continue;
            dashLastHit[e] = now;
            if (dash != null)
                dash.LockToEnemyRoute(e); // (이미 고정됐으면 무시)
            DamageEnemy(e, SlimeAttackPower * DashDamage, true, false, default, TAG_SKILL1, StanceCrit(e));
            if (e != null && e.CurHp > 0 && Random.value < dashBleedChance)
                ApplyStatus(e, new BleedEffect(DashBleedDuration, Mathf.Max(1f, Mathf.Ceil(SlimeAttackPower * DashBleedDamage)), slime));
            Fx(EffectType.Hit, e.transform.position);
            // (2026-12-08) 닿을 때마다 그 적 쪽으로 빠른 칼 휘두르기 + 소리
            Vector2 slashDir = (Vector2)e.transform.position - pos;
            if (slashDir.sqrMagnitude < 0.0001f) slashDir = Vector2.left;
            HeroSkillVisual.PlaySwing(pos, slashDir.normalized, dashSlashRadius, swingAngle, swingColor, dashSlashTime);
            if (e != null)
                e.PlayVisualKnock(slashDir, HeroImpact.KNOCK_LIGHT, HeroImpact.KNOCK_LIGHT_TIME); // (2026-12-11 사용자) 칼에 맞을 때마다 그림만 아주 살짝 밀림
            SoundManager.Play(SFXType.SwordmasterSkill1); // (2026-12-11 사용자) 닿을 때마다 검기 질주 소리 (이전: SwordSlash)
            DashHitCount++;
        }
    }

    bool StartStance()
    {
        EndStance();
        stanceTimer = StanceDuration;
        // (2026-11-30) 자세 동안 슬라임에 노란 빛 (치명타 버프 표시, 자세가 끝나면 같이 꺼짐)
        stanceBuffs.Add(new Buff(StatType.AttackRange, StanceRangeAdd, StatOpType.Add) { effectType = EffectType.CritChanceUp });
        foreach (Buff b in stanceBuffs)
            slime.AddBuff(b);
        HeroSkillVisual.PlayRing(slime.transform.position, slime.statMgr.AttackRange, swingColor, 0.4f, 0.08f);
        HeroSkillVisual.PlayRing(slime.transform.position, 0.8f, swingColor, 0.3f, 0.1f);
        Fx(EffectType.Hit, slime.transform.position);
        PlaySkillStartSfx(SFXType.SwordmasterSkill2); // (2026-12-11 사용자) 검성의 자세 소리 (루프면 Update에서 자세 동안)
        return true;
    }

    void EndStance()
    {
        stanceTimer = 0f;
        if (slime != null)
            foreach (Buff b in stanceBuffs)
                slime.RemoveBuff(b);
        stanceBuffs.Clear();
    }

    protected override void Update()
    {
        base.Update();
        if (stanceTimer > 0f)
        {
            stanceTimer -= Time.deltaTime;
            if (stanceTimer <= 0f)
                EndStance();
        }
        UpdateSkillLoopSfx(SFXType.SwordmasterSkill2, stanceTimer > 0f);
    }

    protected override void OnHeroUnequip()
    {
        StopSkillLoopSfx();
        EndStance();
        if (dash != null)
            Destroy(dash.gameObject);
        dash = null;
    }
}
