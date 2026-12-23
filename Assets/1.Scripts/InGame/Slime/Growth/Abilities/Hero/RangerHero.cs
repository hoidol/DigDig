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
//   (2026-12-16 사용자, 최신) 2단계 "매의 눈" 다시 = 즉시 발동. 공격 범위 × eyeRangeMul(1.5) 안 적 가까운 순 최대 eyeMaxTargets(10)기에게
//     관통 화살(관통 +1) 1발씩, 슬라임 공격력 × {0}, 맞은 적 {1} 확률로 {2}초 스턴. 범위에 적이 없으면 발동 안 함 (이전: 누른 방향 부채꼴 × 횟수)
//   (2026-12-17 사용자, 최신) 2단계 "매의 눈" = 발동 순간 공격 범위 × 1.5 안 적 전부를 목록에 담아 가까운 순으로 차례차례,
//     적마다 따라가는 화살 2발(0.1초 간격), 다음 적 = 슬라임 공격 간격 ÷ 2 (공속 2배). 화살마다 슬라임 공격력 × {0}, 적마다 1번 {1} 확률로 {2}초 스턴
//     (이전 2026-12-16: 최대 10기에게 관통 화살 1발씩 동시에)
//   (2026-12-17 사용자, 같은 날 다시 - 최신) 차례차례 말고 한꺼번에: 발동 순간 범위 안 가까운 적 최대 12기에게 동시에 화살 1발씩, eyeShotGap(0.1)초 뒤 한 번 더 (적마다 2발)
public class RangerHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 화살비 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger)")] public RangerArrowRainSkill arrowRainSkill;
    [Tooltip("(2026-12-10) 2단계: 매의 눈 수치 프리팹 (3.Prefabs/Hero/Skill/Ranger)")] public RangerHawkEyeSkill hawkEyeSkill;

    public int bonusTargets = 1;

    public float rainDuration => arrowRainSkill.rainDuration; // 수치 = RangerArrowRainSkill 프리팹
    public float rainRadius => arrowRainSkill.rainRadius * SkillRangeMul; // 수치 = RangerArrowRainSkill 프리팹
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

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.Ranger"), 1 + bonusTargets);

    // (2026-11-25) 수치 = HeroData.csv (Skill1Value: 지속 시간, 피해 / Skill2Value: 지속 시간, 공격 범위 증가 비율(0.5 = +50%)), 스킬 강화 카드 = 강화 값
    float RainDuration => SkillValue(0, 0, rainDuration);
    float RainDamage => SkillValue(0, 1, rainDamageMul);
    // (2026-12-16 사용자 시트) 매의 눈 = {0} 화살 피해 배율 · {1} 스턴 확률 · {2} 스턴 시간
    float EyeArrowDamage => SkillValue(1, 0, hawkEyeSkill.eyeArrowDamageMul);
    float EyeStunChance => SkillValue(1, 1, hawkEyeSkill.eyeStunChance);
    float EyeStunDuration => SkillValue(1, 2, hawkEyeSkill.eyeStunDuration);
    int EyeMaxTargets => Mathf.Max(1, Mathf.RoundToInt(SkillValue(1, 3, hawkEyeSkill.eyeMaxTargets))); // (2026-12-17 사용자 시트) {3} 최대 타겟 12 (강화 16)
    float EyeRange => slime != null && slime.statMgr != null ? slime.statMgr.AttackRange * hawkEyeSkill.eyeRangeMul * SkillRangeMul : 0f;

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳에 {Num(RainDuration)}초간 화살비, 1초마다 슬라임 공격력 {Num(RainDamage * 100f)}% 범위 피해"
        : $"공격 범위의 {Num(hawkEyeSkill.eyeRangeMul)}배 안 적(최대 {EyeMaxTargets}기)에게 한꺼번에 {hawkEyeSkill.eyeShotsPerTarget}발씩(화살마다 슬라임 공격력 {Num(EyeArrowDamage * 100f)}%), {Num(EyeStunChance * 100f)}% 확률로 {Num(EyeStunDuration)}초 스턴";

    // (2026-12-17) 서버 값에 {3}(최대 타겟)이 아직 없으면 설명에 프리팹 값(12)
    protected override float ParamFallback(int idx, int n, bool enhanced) => idx == 1 && n == 3 ? hawkEyeSkill.eyeMaxTargets : 0f;

    public override bool NeedsTargetPosition(int idx) => idx == 0; // (2026-12-16) 매의 눈 = 즉시 발동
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
        if (eyeRoutine != null)
        {
            StopCoroutine(eyeRoutine);
            eyeRoutine = null;
        }
    }

    protected override float GetSkillRunTime(int idx) => idx == 0 ? RainDuration : 0f; // 화살비 (매의 눈 = 즉시형, 쿨타임만)

    protected override bool CastSkill(int idx) => idx == 1 && FireHawkEye(); // 1단계 = 위치 지정 (CastSkillAt)

    protected override bool CastSkillAt(int idx, Vector2 pos)
    {
        if (idx != 0)
            return CastSkill(idx);
        HeroArrowRain.Spawn(this, pos, rainRadius, RainDuration, rainTickInterval);
        return true;
    }

    // (2026-12-17 사용자) 매의 눈: 발동 순간 공격 범위 × eyeRangeMul 안 적 전부를 가까운 순 목록으로 → 차례차례 적마다 eyeShotsPerTarget발 (범위에 적이 없으면 false = 발동 안 함)
    readonly System.Collections.Generic.HashSet<Enemy> eyeStunRolled = new System.Collections.Generic.HashSet<Enemy>();
    Coroutine eyeRoutine;

    bool FireHawkEye()
    {
        if (slime == null)
            return false;
        Vector2 center = slime.transform.position;
        float range = EyeRange;
        System.Collections.Generic.List<Enemy> targets = LimitClosest(EnemiesInRange(center, range), center, EyeMaxTargets); // (2026-12-17 사용자) 가까운 적 최대 12기 (강화 16)
        if (targets.Count == 0)
            return false;
        if (eyeRoutine != null)
            StopCoroutine(eyeRoutine);
        eyeStunRolled.Clear();
        eyeRoutine = StartCoroutine(HawkEyeRoutine(targets));
        HeroSkillVisual.PlayRing(center, range, eyeColor, 0.3f);
        PlayGreenBurst(EyeShotFrom, 1.1f);
        return true;
    }

    Vector2 EyeShotFrom => slime.bodyCenterTr != null ? (Vector2)slime.bodyCenterTr.position : (Vector2)slime.transform.position;

    System.Collections.IEnumerator HawkEyeRoutine(System.Collections.Generic.List<Enemy> targets)
    {
        // (2026-12-17 사용자) 한꺼번에: 한 번에 범위 안 적 전부에게 1발씩, eyeShotGap초 뒤 다시 (eyeShotsPerTarget번)
        RangerHawkEyeSkill cfg = hawkEyeSkill;
        int shots = Mathf.Max(1, cfg.eyeShotsPerTarget);
        for (int i = 0; i < shots; i++)
        {
            if (i > 0)
                yield return new WaitForSeconds(Mathf.Max(0f, cfg.eyeShotGap));
            if (slime == null || GameManager.Instance == null || !GameManager.Instance.isPlaying || GameManager.Instance.isBreakTime)
                break;
            bool any = false;
            foreach (Enemy e in targets)
            {
                if (!EyeCanShoot(e))
                    continue; // 죽은 적은 건너뜀
                HeroPierceArrow.SpawnHoming(this, EyeShotFrom, e, cfg.eyeArrowSpeed, cfg.eyeArrowHitRadius, arrowSprite, eyeColor, cfg.eyeArrowScale, cfg.eyeArrowFxPrefab);
                any = true;
            }
            if (any)
                SoundManager.Play(SFXType.RangerSkill2); // 매의 눈 발사 (Sound Picker "레인저 스킬", 한 번 쏠 때 1번)
        }
        eyeRoutine = null;
    }

    static bool EyeCanShoot(Enemy e) => e != null && e.CurHp > 0 && e.gameObject.activeInHierarchy;

    // 매의 눈 화살 적중 (HeroPierceArrow): 화살마다 슬라임 공격력 × {0} + 초록 스플래시 그림, 스턴 {1} 확률은 적마다 1번만 굴림
    public void EyeArrowHit(Enemy e, Vector2 dir, bool playSplash = true)
    {
        if (e == null || e.CurHp <= 0)
            return;
        DamageEnemy(e, SlimeAttackPower * EyeArrowDamage, false, false, dir, TAG_SKILL2);
        if (playSplash) // (2026-12-22) 화살 이펙트 Impact가 터졌으면 예전 적중 그림은 생략
            PlayHitSplash(e.transform.position);
        else if (hawkEyeSkill.eyeHitGlowScale > 0f) // (2026-12-24 사용자) Impact와 함께 초록 빛도 터뜨려 잘 보이게
            PlayGreenBurst(e.transform.position, hawkEyeSkill.eyeHitGlowScale);
        // (2026-12-24 사용자) 맞은 적: 흰 번쩍임 + 몸 찌그러짐 + 화살 방향으로 살짝 밀림 (그림만)
        if (hawkEyeSkill.eyeHitFlashBrighten > 0f)
            e.FlashStrong(hawkEyeSkill.eyeHitFlashBrighten, hawkEyeSkill.eyeHitFlashTime);
        if (hawkEyeSkill.eyeHitPunchMul > 0f)
            e.PlayHitPunch(HeroImpact.HIT_PUNCH * hawkEyeSkill.eyeHitPunchMul, HeroImpact.HIT_PUNCH_TIME);
        e.PlayVisualKnock(dir, HeroImpact.KNOCK_LIGHT, HeroImpact.KNOCK_LIGHT_TIME);
        if (eyeStunRolled.Add(e))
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

    // (2026-12-16 사용자 시트) 매의 눈 화살에 맞은 적 {1} 확률로 {2}초 스턴 (엘리트·보스 절반 = StunEffect 기본)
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
        PlayGreenBurst(pos, 1.1f); // (2026-12-19 사용자) 얇은 선 원(PlayRing) 뺌
    }
}
