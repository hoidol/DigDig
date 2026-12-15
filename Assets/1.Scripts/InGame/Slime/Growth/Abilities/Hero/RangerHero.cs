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
//   (2026-12-15 사용자, 최신) 2단계 "매의 눈" 다시 = 누른 방향(레인저 → 누른 곳)으로 부채꼴 관통 화살 eyeArrowCount(5)발을 {1}회 발사
//     발사 1회 = 1번 누름 (3회면 3번 누름, HUD "매의 눈을 사용할 위치를 선택해주세요. (3/3)"), 화살 = 관통 eyePierce(2), 슬라임 공격력 × {0}
//     맞은 적 {2} 확률로 {3}초 스턴. 첫 누름에 에너지·쿨타임, 조준을 취소하면 남은 횟수는 마지막 방향으로 자동 발사 (wave가 끝나면 버림)
//     (이전 지속형 매의 눈 = 기본 공격 다중 타겟·랜덤 타겟·초록 오라는 삭제)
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
    int eyeShotsLeft; // (2026-12-15) 매의 눈 남은 발사 횟수 (HUD가 다시 위치를 받음)
    Vector2 eyeLastDir = Vector2.right;
    Coroutine eyeAutoRoutine;
    public bool IsEyeActive => eyeShotsLeft > 0;

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.Ranger"), 1 + bonusTargets);

    // (2026-11-25) 수치 = HeroData.csv (Skill1Value: 지속 시간, 피해 / Skill2Value: 지속 시간, 공격 범위 증가 비율(0.5 = +50%)), 스킬 강화 카드 = 강화 값
    float RainDuration => SkillValue(0, 0, rainDuration);
    float RainDamage => SkillValue(0, 1, rainDamageMul);
    // (2026-12-15 사용자 시트) 매의 눈 = {0} 화살 피해 배율 · {1} 발사 횟수 · {2} 스턴 확률 · {3} 스턴 시간
    float EyeArrowDamage => SkillValue(1, 0, hawkEyeSkill.eyeArrowDamageMul);
    int EyeShots => Mathf.Max(1, Mathf.RoundToInt(SkillValue(1, 1, hawkEyeSkill.eyeShots)));
    float EyeStunChance => SkillValue(1, 2, hawkEyeSkill.eyeStunChance);
    float EyeStunDuration => SkillValue(1, 3, hawkEyeSkill.eyeStunDuration);

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳에 {Num(RainDuration)}초간 화살비, 1초마다 슬라임 공격력 {Num(RainDamage * 100f)}% 범위 피해"
        : $"누른 방향으로 부채꼴 관통 화살 {hawkEyeSkill.eyeArrowCount}발(슬라임 공격력 {Num(EyeArrowDamage * 100f)}%)을 {EyeShots}회 발사, 맞은 적 {Num(EyeStunChance * 100f)}% 확률로 {Num(EyeStunDuration)}초 스턴";

    public override bool NeedsTargetPosition(int idx) => idx == 0 || idx == 1; // (2026-12-15) 매의 눈도 누른 방향
    public override float GetTargetRadius(int idx) => idx == 0 ? rainRadius : 0f;
    public override bool AimsDirection(int idx) => idx == 1;
    public override int GetTargetPickTotal(int idx) => idx == 1 ? EyeShots : 1;
    public override int GetPendingPicks(int idx) => idx == 1 ? eyeShotsLeft : 0;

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

    protected override bool CastSkill(int idx) => false; // 1·2단계 모두 위치 지정 (CastSkillAt)

    protected override bool CastSkillAt(int idx, Vector2 pos)
    {
        if (idx == 1)
        {
            // (2026-12-15) 매의 눈 첫 발사 (에너지·쿨타임은 이때), 남은 횟수는 HUD가 다시 위치를 받아 ContinueSkillAt
            StopEyeAuto();
            eyeShotsLeft = EyeShots;
            FireEyeVolley(pos);
            return true;
        }
        if (idx != 0)
            return CastSkill(idx);
        HeroArrowRain.Spawn(this, pos, rainRadius, RainDuration, rainTickInterval);
        return true;
    }

    public override void ContinueSkillAt(int idx, Vector2 pos)
    {
        if (idx == 1 && eyeShotsLeft > 0)
            FireEyeVolley(pos);
    }

    // 조준 취소: wave 중이면 남은 횟수를 마지막 방향으로 차례로, 아니면 버림
    public override void EndPendingPicks(int idx, bool fireRemaining)
    {
        if (idx != 1 || eyeShotsLeft <= 0)
            return;
        if (!fireRemaining || !isActiveAndEnabled)
        {
            eyeShotsLeft = 0;
            return;
        }
        StopEyeAuto();
        eyeAutoRoutine = StartCoroutine(EyeAutoFire());
    }

    System.Collections.IEnumerator EyeAutoFire()
    {
        var wait = new WaitForSeconds(Mathf.Max(0.02f, hawkEyeSkill.eyeAutoShotInterval));
        while (eyeShotsLeft > 0 && slime != null)
        {
            if (!IsCharging)
            {
                eyeShotsLeft = 0;
                break;
            }
            FireEyeVolley((Vector2)slime.transform.position + eyeLastDir);
            yield return wait;
        }
        eyeAutoRoutine = null;
    }

    void StopEyeAuto()
    {
        if (eyeAutoRoutine != null)
            StopCoroutine(eyeAutoRoutine);
        eyeAutoRoutine = null;
    }

    // 레인저 → pos 방향으로 부채꼴 관통 화살 1회
    void FireEyeVolley(Vector2 pos)
    {
        if (slime == null)
            return;
        eyeShotsLeft = Mathf.Max(0, eyeShotsLeft - 1);
        Vector2 from = slime.bodyCenterTr != null ? (Vector2)slime.bodyCenterTr.position : (Vector2)slime.transform.position;
        Vector2 dir = pos - (Vector2)slime.transform.position;
        if (dir.sqrMagnitude < 0.0001f)
            dir = eyeLastDir;
        dir.Normalize();
        eyeLastDir = dir;
        RangerHawkEyeSkill cfg = hawkEyeSkill;
        int count = Mathf.Max(1, cfg.eyeArrowCount);
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + (count == 1 ? 0f : Mathf.Lerp(-cfg.eyeFanAngle * 0.5f, cfg.eyeFanAngle * 0.5f, i / (float)(count - 1)))) * Mathf.Deg2Rad;
            HeroPierceArrow.Spawn(this, from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), cfg.eyeArrowSpeed, cfg.eyeArrowRange,
                cfg.eyeArrowHitRadius, 1 + Mathf.Max(0, cfg.eyePierce), arrowSprite, eyeColor, cfg.eyeArrowScale);
        }
        SoundManager.Play(SFXType.RangerSkill2); // (2026-12-15) 매의 눈 발사마다 (Sound Picker "레인저 스킬")
        PlayGreenBurst(from, 1.1f);
    }

    // 관통 화살 적중 (HeroPierceArrow): 슬라임 공격력 × {0} + 초록 스플래시 그림 + {2} 확률 스턴
    public void EyeArrowHit(Enemy e, Vector2 dir)
    {
        if (e == null || e.CurHp <= 0)
            return;
        DamageEnemy(e, SlimeAttackPower * EyeArrowDamage, false, false, dir, TAG_SKILL2);
        PlayHitSplash(e.transform.position);
        TryEyeStun(e);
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
        if (eyeShotsLeft > 0 && !IsCharging && eyeAutoRoutine == null) // wave가 끝나면 남은 횟수 버림
            eyeShotsLeft = 0;
    }

    void EndEye()
    {
        StopEyeAuto();
        eyeShotsLeft = 0;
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

    // (2026-12-15 사용자 시트) 매의 눈 화살에 맞은 적 {2} 확률로 {3}초 스턴 (엘리트·보스 절반 = StunEffect 기본)
    public void TryEyeStun(Enemy e)
    {
        if (e != null && e.CurHp > 0 && Random.value < EyeStunChance)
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

    protected virtual void OnDisable()
    {
        StopEyeAuto();
        eyeShotsLeft = 0;
    }
}
