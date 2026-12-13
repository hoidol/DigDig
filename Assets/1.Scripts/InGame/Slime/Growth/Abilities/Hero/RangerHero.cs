using UnityEngine;

// (2026-11-23) 레인저: 정예병 칸 미니언 탄 20% 확률로 2발(DoubleShotChance). 에너지 = 집중
// (2026-11-25) 개편
//   기본 공격 = 물리 · 다중 타겟 2 (1 + bonusTargets)
//   1단계 "화살비" (위치 지정) = 누른 곳(rainRadius)에 rainDuration초 동안 화살비, 1초마다 슬라임 공격력 × rainDamageMul 범위 피해 (발동 즉시 1번 → rainDuration번)
//     (2026-12-11 사용자) + 화살비 안 적 이동속도 50% 감소 (rainSlowRate, 벗어나면 rainSlowLinger초 뒤 풀림)
//   2단계 "매의 눈" = eyeDuration초 동안 필드의 모든 미니언·슬라임 공격 범위 ×eyeRangeMul + 모두 체력이 가장 높은 적을 노림
//   (2026-11-26 사용자 변경: 공속 증가 삭제, 공격 범위 +50% / 강화 +100% = HeroData.csv Skill2Value 0.5/1)
//   (2026-12-08 사용자, 최신) 2단계 "매의 눈" 다시 = eyeDuration초 동안 레인저 기본 공격이 eyeTargetCount(3)중 타겟 + 공격 범위 안 적 중 랜덤으로 노림
//     + 화살에 맞은 적 eyeSlowDuration(3)초 동안 eyeSlowAmount(50%) 고정 둔화. Skill2Value = 지속 · 슬로우 시간 · 느려지는 양
//     (이전: 모든 미니언·슬라임 공격 범위 증가 + 체력 최고 적 노림)
public class RangerHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 화살비 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger)")] public RangerArrowRainSkill arrowRainSkill;
    [Tooltip("(2026-12-10) 2단계: 매의 눈 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger)")] public RangerHawkEyeSkill hawkEyeSkill;

    public int bonusTargets = 1;

    public float rainDuration => arrowRainSkill.rainDuration; // 수치 = RangerArrowRainSkill 프리팹
    public float rainRadius => arrowRainSkill.rainRadius; // 수치 = RangerArrowRainSkill 프리팹
    public float rainDamageMul => arrowRainSkill.rainDamageMul; // 수치 = RangerArrowRainSkill 프리팹
    public float rainTickInterval => arrowRainSkill.rainTickInterval; // 수치 = RangerArrowRainSkill 프리팹
    public float rainSlowRate => arrowRainSkill.rainSlowRate; // 수치 = RangerArrowRainSkill 프리팹
    public float rainSlowLinger => arrowRainSkill.rainSlowLinger; // 수치 = RangerArrowRainSkill 프리팹

    public float eyeDuration => hawkEyeSkill.eyeDuration; // 수치 = RangerHawkEyeSkill 프리팹
    public int eyeTargetCount => hawkEyeSkill.eyeTargetCount; // 수치 = RangerHawkEyeSkill 프리팹
    public float eyeSlowDuration => hawkEyeSkill.eyeSlowDuration; // 수치 = RangerHawkEyeSkill 프리팹
    public float eyeSlowAmount => hawkEyeSkill.eyeSlowAmount; // 수치 = RangerHawkEyeSkill 프리팹

    [Header("화살 그림 (2026-12-08 사용자: 2.Sprites/Hero/Weapon/Ranger_Arrow, 가로 그림·피봇 = 오른쪽 화살촉, (2026-12-11) 탄 프리팹 Ranger_Bullet 만들 때 씀)")]
    public Sprite arrowSprite;
    public float eyePulseInterval => hawkEyeSkill.eyePulseInterval; // 수치 = RangerHawkEyeSkill 프리팹
    public Color eyeColor => hawkEyeSkill.eyeColor; // 수치 = RangerHawkEyeSkill 프리팹
    public float eyeAuraRadius => hawkEyeSkill.eyeAuraRadius; // 수치 = RangerHawkEyeSkill 프리팹
    public float eyeHitSplashRadius => hawkEyeSkill.eyeHitSplashRadius; // 수치 = RangerHawkEyeSkill 프리팹
    public float eyeSplashRadius => hawkEyeSkill.eyeSplashRadius; // 수치 = RangerHawkEyeSkill 프리팹
    public float eyeSplashDamageMul => hawkEyeSkill.eyeSplashDamageMul; // 수치 = RangerHawkEyeSkill 프리팹
    public GameObject eyeAuraPrefab => hawkEyeSkill.eyeAuraPrefab; // 수치 = RangerHawkEyeSkill 프리팹
    public GameObject eyeHitPrefab => hawkEyeSkill.eyeHitPrefab; // 수치 = RangerHawkEyeSkill 프리팹
    const float EYE_HIT_FX_LIFE = 1f;

    // (2026-12-11) 기본 공격 탄 = 화살 프리팹 (bulletPrefab = 3.Prefabs/Hero/Projectile/Ranger_Bullet, arrowSprite는 프리팹 만들 때 그림으로 씀)

    int addedTargets;
    float eyePulseTimer;
    GameObject eyeAura;
    LineRenderer eyeAuraRing, eyeAuraArcA, eyeAuraArcB;
    float eyeAuraAngle;
    int eyeAddedTargets;
    float eyeTimer;
    public bool IsEyeActive => eyeTimer > 0f;

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.Ranger"), 1 + bonusTargets);

    // (2026-11-25) 수치 = HeroData.csv (Skill1Value: 지속 시간, 피해 / Skill2Value: 지속 시간, 공격 범위 증가 비율(0.5 = +50%)), 스킬 강화 카드 = 강화 값
    float RainDuration => SkillValue(0, 0, rainDuration);
    float RainDamage => SkillValue(0, 1, rainDamageMul);
    float EyeDuration => SkillValue(1, 0, eyeDuration);
    // (2026-12-12 사용자 시트) 매의 눈 = {0} 지속, {1} 스턴 시간 (화살에 맞은 적 eyeStunChance 확률). 이전 슬로우·스플래시 피해는 시트에서 빠짐
    float EyeStunDuration => SkillValue(1, 1, hawkEyeSkill.eyeStunDuration);
    float EyeSplashDamage => hawkEyeSkill.eyeSplashDamageMul; // 프리팹 값 (기본 0 = 없음)

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳에 {Num(RainDuration)}초간 화살비, 1초마다 슬라임 공격력 {Num(RainDamage * 100f)}% 범위 피해"
        : $"{Num(EyeDuration)}초 동안 {eyeTargetCount}중 타겟으로 공격 범위 안 적에게 랜덤하게 화살, 맞은 적 {Num(hawkEyeSkill.eyeStunChance * 100f)}% 확률로 {Num(EyeStunDuration)}초 스턴";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override float GetTargetRadius(int idx) => idx == 0 ? rainRadius : 0f;

    protected override void OnHeroEquip()
    {
        slime.shotModifier.bonusShootCount += bonusTargets;
        addedTargets = bonusTargets;
    }

    protected override void OnHeroUnequip()
    {
        slime.shotModifier.bonusShootCount -= addedTargets;
        addedTargets = 0;
        EndEye();
    }

    public override bool IsSkillRunning(int idx) => (idx == 1 && IsEyeActive) || base.IsSkillRunning(idx); // (2026-12-06) 매의 눈 중
    protected override float GetSkillRunTime(int idx) => idx == 0 ? RainDuration : 0f; // 화살비

    protected override bool CastSkill(int idx)
    {
        if (idx == 0)
            return false; // 위치 지정 (CastSkillAt)
        EndEye();
        eyeTimer = EyeDuration;
        int total = 1 + addedTargets;
        eyeAddedTargets = Mathf.Max(0, eyeTargetCount - total);
        slime.shotModifier.bonusShootCount += eyeAddedTargets;
        SetForcedSlimeFindTarget(FindTargetType.Random); // 공격 범위 안 적 중 랜덤 (서로 다른 적)
        // (2026-12-08 사용자) 매의 눈 동안 레인저 자리에 초록빛 이펙트: 도는 오라(고리 + 호 2개) + 주기적 초록 빛·고리
        CreateEyeAura();
        SoundManager.Play(SFXType.RangerSkill2); // (2026-12-11 사용자) 매의 눈 켤 때 (Sound Picker "레인저 스킬")
        PlayGreenBurst(slime.transform.position, 1.6f);
        HeroSkillVisual.PlayRing(slime.transform.position, 1.4f, eyeColor, 0.45f, 0.12f);
        eyePulseTimer = 0f;
        HeroSkillVisual.PlayRing(slime.transform.position, slime.statMgr.AttackRange, eyeColor, 0.4f, 0.08f); // 노리는 범위
        return true;
    }

    // 매의 눈 동안 화살(슬라임 탄)에 맞은 적 고정 둔화
    public override void OnSlimeFired(AllyBulletObject bullet)
    {
        base.OnSlimeFired(bullet);
        if (!IsEyeActive)
            return;
        bullet.AddBehavior(new GreenSplashFxBehavior(this)); // 맞은 적 초록 스플래시 그림
    }

    protected override bool CastSkillAt(int idx, Vector2 pos)
    {
        if (idx != 0)
            return CastSkill(idx);
        HeroArrowRain.Spawn(this, pos, rainRadius, RainDuration, rainTickInterval);
        return true;
    }

    // 화살비 1회 (HeroArrowRain)
    public void RainTick(Vector2 pos)
    {
        for (int i = 0; i < 3; i++) // 임시 이펙트: 범위 안 랜덤 3곳 + 맞은 적
            Fx(EffectType.Hit, pos + Random.insideUnitCircle * rainRadius);
        foreach (Enemy e in DamageArea(pos, rainRadius, SlimeAttackPower * RainDamage, TAG_SKILL1))
            Fx(EffectType.Hit, e.transform.position);
    }

    // (2026-12-11 사용자) 화살비 안 적 감속 (HeroArrowRain이 화살비가 있는 동안 짧은 간격으로 부름 → 벗어나면 rainSlowLinger초 뒤 풀림)
    public void RainSlow(Vector2 pos)
    {
        if (rainSlowRate >= 1f || rainSlowLinger <= 0f)
            return;
        foreach (Enemy e in EnemiesInRange(pos, rainRadius))
            ApplyStatus(e, new FixedSlowEffect(rainSlowLinger, rainSlowRate));
    }

    protected override void Update()
    {
        base.Update();
        if (eyeTimer > 0f)
        {
            eyeTimer -= Time.deltaTime;
            eyePulseTimer -= Time.deltaTime;
            UpdateEyeAura();
            if (eyePulseTimer <= 0f && slime != null)
            {
                eyePulseTimer = eyePulseInterval;
                HeroSkillVisual.PlayRing(slime.transform.position, eyeAuraRadius * 1.5f, eyeColor, 0.4f, 0.08f);
                PlayGreenBurst(slime.transform.position, 0.9f);
            }
            if (eyeTimer <= 0f)
                EndEye();
        }
    }

    void EndEye()
    {
        eyeTimer = 0f;
        if (eyeAddedTargets != 0 && slime != null)
            slime.shotModifier.bonusShootCount -= eyeAddedTargets;
        eyeAddedTargets = 0;
        if (eyeAura != null)
            Destroy(eyeAura);
        eyeAura = null;
        if (ForcedSlimeFindTarget == FindTargetType.Random)
            SetForcedSlimeFindTarget(null);
    }

    // ---- 매의 눈 초록 이펙트 (2026-12-08 사용자)
    // 초록 빛 (공용 HitGlow/HitSpark를 초록으로 칠함)
    public void PlayGreenBurst(Vector2 pos, float scale)
    {
        if (EffectManager.Instance == null)
            return;
        if (EffectManager.Instance.GetEffect(EffectType.HitGlow) is HitEffect glow)
            glow.PlayHit(pos, eyeColor, 1f, scale);
        if (EffectManager.Instance.GetEffect(EffectType.HitSpark) is HitEffect spark)
            spark.PlayHit(pos, eyeColor, 1f, scale);
    }

    // (2026-12-08 시트) 맞은 적 주변(eyeSplashRadius) 다른 적에게 슬라임 공격력 × {3}
    public void SplashDamage(Enemy center)
    {
        float mul = EyeSplashDamage;
        if (mul <= 0f || center == null)
            return;
        foreach (Enemy e in EnemiesInRange(center.transform.position, eyeSplashRadius))
            if (e != center)
                DamageEnemy(e, SlimeAttackPower * mul, false, false, default, TAG_SKILL2);
    }

    // (2026-12-12 사용자 시트) 매의 눈 화살에 맞은 적 eyeStunChance 확률로 {1}초 스턴 (엘리트·보스 절반 = StunEffect 기본)
    public void TryEyeStun(Enemy e)
    {
        if (e != null && e.CurHp > 0 && Random.value < hawkEyeSkill.eyeStunChance)
            ApplyStatus(e, new StunEffect(EyeStunDuration));
    }

    // 맞은 적 자리 초록 스플래시 그림
    public void PlayHitSplash(Vector2 pos)
    {
        if (eyeHitPrefab != null)
        {
            Destroy(Instantiate(eyeHitPrefab, pos, Quaternion.identity), EYE_HIT_FX_LIFE);
            return;
        }
        PlayGreenBurst(pos, 1.1f);
        HeroSkillVisual.PlayRing(pos, eyeHitSplashRadius, eyeColor, 0.3f, 0.07f);
    }

    void CreateEyeAura()
    {
        if (eyeAura != null)
            Destroy(eyeAura);
        eyeAuraRing = null;
        if (eyeAuraPrefab != null)
        {
            eyeAura = Instantiate(eyeAuraPrefab, slime.transform.position, Quaternion.identity);
            return;
        }
        eyeAura = new GameObject("RangerEyeAura");
        eyeAuraRing = HeroSkillVisual.CreateLine("Ring", eyeColor, 0.05f, true, eyeAura.transform);
        eyeAuraArcA = HeroSkillVisual.CreateLine("ArcA", eyeColor, 0.09f, false, eyeAura.transform);
        eyeAuraArcB = HeroSkillVisual.CreateLine("ArcB", eyeColor, 0.09f, false, eyeAura.transform);
        eyeAuraAngle = 0f;
        UpdateEyeAura();
    }

    void UpdateEyeAura()
    {
        if (eyeAura == null || slime == null)
            return;
        Vector2 c = slime.transform.position;
        if (eyeAuraRing == null) // 프리팹 오라 = 따라다니기만
        {
            eyeAura.transform.position = c;
            return;
        }
        float t = Time.time;
        eyeAuraAngle += 240f * Time.deltaTime;
        float r = eyeAuraRadius * (1f + 0.06f * Mathf.Sin(t * 8f));
        HeroSkillVisual.SetCircle(eyeAuraRing, c, r);
        HeroSkillVisual.SetAlpha(eyeAuraRing, eyeColor, 0.45f + 0.25f * Mathf.Sin(t * 10f));
        HeroSkillVisual.SetArc(eyeAuraArcA, c, r * 1.18f, eyeAuraAngle, eyeAuraAngle + 70f);
        HeroSkillVisual.SetArc(eyeAuraArcB, c, r * 1.18f, eyeAuraAngle + 180f, eyeAuraAngle + 250f);
    }

    protected virtual void OnDisable()
    {
        if (eyeAura != null)
            Destroy(eyeAura);
        eyeAura = null;
    }

    // 매의 눈 화살 적중 → 초록 스플래시 그림 + 주변 스플래시 피해
    class GreenSplashFxBehavior : IBulletBehavior
    {
        readonly RangerHero owner;
        public GreenSplashFxBehavior(RangerHero owner) { this.owner = owner; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (owner != null && hit is Enemy enemy)
            {
                owner.PlayHitSplash(enemy.transform.position);
                owner.SplashDamage(enemy);
                owner.TryEyeStun(enemy); // (2026-12-12 사용자 시트)
            }
            return true;
        }
    }
}
