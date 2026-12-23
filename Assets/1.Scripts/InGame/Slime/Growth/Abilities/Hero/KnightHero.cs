using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 기사: 정예병 칸 미니언 공격력 +10%. 에너지 = 투지
// (2026-11-25) 개편
//   기본 공격 = 근거리 범위 공격(칼 휘두르기): 타겟 방향 부채꼴(swingAngle도, 반경 = 슬라임 공격 범위) 안 적 전부 슬라임 공격력 × swingDamageMul (치명타 적용, 탄 없음)
//   (2026-11-26) 1·2단계 순서 바꿈 (이전: 1 = 칼날 회오리, 2 = 심판의 대검)
//   1단계 "심판의 대검" (위치 지정) = 누른 곳에 대검이 떨어져 반경 greatswordRadius 안 적에게 슬라임 공격력 × greatswordDamageMul + greatswordStun초 스턴 (엘리트·보스는 스턴 절반)
//     (2026-12-02) 꽂혀 남아 둔화하던 것 삭제 → 피해 + 스턴만
//   2단계 "칼날 회오리" = spinDuration초 동안 슬라임 주변(spinRadius)을 칼이 빠르게 돌며 닿은 적에게 슬라임 공격력 × spinDamageMul (같은 적 spinHitInterval초마다 = 1초, 2026-12-23) + 둔화
public class KnightHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 심판의 대검 수치 프리팹 (3.Prefabs/Hero/Skill/Knight)")] public KnightGreatswordSkill greatswordSkill;
    [Tooltip("(2026-12-10) 2단계: 칼날 회오리 수치 프리팹 (3.Prefabs/Hero/Skill/Knight)")] public KnightSpinSkill spinSkill;

    [Header("기본 공격: 칼 휘두르기")]
    public int swingMaxHits = 3; // (2026-12-08 시트 Attack) 기본 공격 최대 3기 (가까운 적부터)
    public float swingAngle = 170f; // (2026-12-01) 150 → 170
    [Tooltip("(2026-12-01) 타격 판정 반경 = 그림 반경 + 이 값. 타겟은 적 충돌 범위(몸통)까지 쳐서 찾는데 판정은 적 중심이라 끝에 있는 적이 빗나가던 것 보정")]
    public float swingHitPadding = 0.15f; // (2026-12-01) 판정이 적 몸통(충돌 범위) 기준이 되어 0.6 → 0.15 (타겟 탐색 범위와 거의 같게)
    public float swingDamageMul = 1f;
    public Color swingColor = new Color(1f, 0.95f, 0.75f, 0.9f);

    public float spinDuration => spinSkill.spinDuration; // 수치 = KnightSpinSkill 프리팹
    public float spinRadius => spinSkill.spinRadius * SkillRangeMul; // 수치 = KnightSpinSkill 프리팹
    public float spinDamageMul => spinSkill.spinDamageMul; // 수치 = KnightSpinSkill 프리팹
    public float spinHitInterval => spinSkill.spinHitInterval; // 수치 = KnightSpinSkill 프리팹
    public float spinSlowTime => spinSkill.spinSlowTime; // 수치 = KnightSpinSkill 프리팹
    public float spinSlowRate => spinSkill.spinSlowRate; // 수치 = KnightSpinSkill 프리팹
    public float spinRotateSpeed => spinSkill.spinRotateSpeed; // 수치 = KnightSpinSkill 프리팹
    public Sprite swordSprite => spinSkill.swordSprite; // 수치 = KnightSpinSkill 프리팹
    public Sprite greatswordSprite => greatswordSkill.greatswordSprite; // 수치 = KnightGreatswordSkill 프리팹

    public float greatswordRadius => greatswordSkill.greatswordRadius * SkillRangeMul; // 수치 = KnightGreatswordSkill 프리팹
    public float greatswordDamageMul => greatswordSkill.greatswordDamageMul; // 수치 = KnightGreatswordSkill 프리팹
    public float greatswordStun => greatswordSkill.greatswordStun; // 수치 = KnightGreatswordSkill 프리팹
    public float greatswordFallTime => greatswordSkill.greatswordFallTime; // 수치 = KnightGreatswordSkill 프리팹

    public bool IsSpinActive => spin != null;
    public override bool BlocksSlimeMove => IsSpinActive; // (2026-12-02) 칼날 회오리 중엔 기사를 옮길 수 없음
    HeroSpinBlade spin;

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.Knight"), swingMaxHits);

    // (2026-11-26) 수치 = HeroData.csv (Skill1Value: 대검 피해, 스턴 / Skill2Value: 회오리 지속 시간, 피해), 스킬 강화 카드 = 강화 값
    float SpinDuration => SkillValue(1, 0, spinDuration);
    float SpinDamage => SkillValue(1, 1, spinDamageMul);
    float GreatswordDamage => SkillValue(0, 0, greatswordDamageMul);
    float GreatswordStun => SkillValue(0, 1, greatswordStun);
    public float GreatswordStunDuration => GreatswordStun; // (2026-12-13 사용자) 대검이 남아 있는 시간 = 스턴 시간 (HeroGreatSwordDrop)
    // (2026-12-15 사용자) 1단계 스킬 강화 = 범위 +25% (KnightGreatswordSkill.enhancedRadiusMul)
    float GreatswordRadius => greatswordRadius * (IsSkillEnhanced(0) ? greatswordSkill.enhancedRadiusMul : 1f);

    // (2026-12-15 사용자) 대검이 꽂혀 있는 동안 범위 안 적 40% 슬로우 (HeroGreatSwordDrop이 areaSlowTick마다 부름, 반경 = 꽂힐 때 반경)
    public void GreatswordAreaSlow(Vector2 pos, float radius)
    {
        foreach (Enemy e in EnemiesInRange(pos, radius))
            ApplyStatus(e, new FixedSlowEffect(greatswordSkill.areaSlowLinger, greatswordSkill.areaSlowRate));
    }

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳에 대검이 떨어져 슬라임 공격력 {Num(GreatswordDamage * 100f)}% 범위 피해 + {Num(GreatswordStun)}초 스턴"
        : $"{Num(SpinDuration)}초간 슬라임 주변을 칼이 빠르게 돌며 닿은 적에게 슬라임 공격력 {Num(SpinDamage * 100f)}% 피해 + 둔화";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override float GetTargetRadius(int idx) => idx == 0 ? GreatswordRadius : 0f;

    // 기본 공격: 부채꼴 휘두르기. (2026-11-25) 슬라임 칸 룬 적용 (다중 타겟 제외: 휘두르기 한 번이 범위 공격), 연발 = 휘두르기 반복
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
        foreach (Enemy e in LimitClosest(EnemiesInSwing(center, dir, radius + swingHitPadding, swingAngle), center, SwingMaxHits(swingMaxHits)))
        {
            DamageEnemy(e, SlimeAttackPower * swingDamageMul, true, true, dir);
            Fx(EffectType.Hit, e.transform.position);
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, swingAngle, swingColor);
    }

    public override bool IsSkillRunning(int idx) => (idx == 1 && IsSpinActive) || base.IsSkillRunning(idx); // (2026-12-06) 칼날 회오리 중

    // (2026-12-11 사용자) 발동 소리는 공용 HeroSkillCast, 스킬 특징 소리는 타이밍마다 따로: 대검 착탄 KnightSkill1(GreatswordImpact) · 회오리 도는 동안 KnightSkill2 루프 + 부딪힘(HeroSpinBlade)

    protected override bool CastSkill(int idx)
    {
        if (idx != 1)
            return false;
        if (AliveEnemies().Count == 0)
            return false;
        if (spin != null)
            Destroy(spin.gameObject);
        Fx(EffectType.SmallExplosion, slime.transform.position);
        spin = HeroSpinBlade.Spawn(this, SpinDuration, spinRadius, spinHitInterval, spinRotateSpeed, swordSprite);
        return true;
    }

    protected override bool CastSkillAt(int idx, Vector2 pos)
    {
        if (idx != 0)
            return CastSkill(idx);
        HeroGreatSwordDrop.Spawn(this, pos, GreatswordRadius, greatswordFallTime, greatswordSprite != null ? greatswordSprite : swordSprite);
        return true;
    }

    // 칼날 회오리 1회 타격 (HeroSpinBlade)
    public void SpinHit(Enemy e)
    {
        DamageEnemy(e, SlimeAttackPower * SpinDamage, false, false, default, TAG_SKILL2);
        if (spinSkill != null && spinSkill.spinHitFxPrefab != null) // (2026-12-22 사용자) 칼날 적중 이펙트
            Destroy(Instantiate(spinSkill.spinHitFxPrefab, e.transform.position, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))), 1f);
        else
            Fx(EffectType.Hit, e.transform.position);
        ApplyStatus(e, new FixedSlowEffect(spinSlowTime, spinSlowRate));
    }

    // 대검 착탄 (HeroGreatSwordDrop)
    public void GreatswordImpact(Vector2 pos)
    {
        SoundManager.Play(SFXType.KnightSkill1); // (2026-12-11 사용자) 대검이 땅에 꽂힐 때 (Sound Picker 기사 스킬 4번, 볼륨 0.6 · 피치 1.45)
        // (2026-12-20 사용자) 착탄 이펙트는 대검 프리팹(HeroGreatSwordDrop.impactEffects)에서 재생
        List<Enemy> hit = DamageArea(pos, GreatswordRadius, SlimeAttackPower * GreatswordDamage, TAG_SKILL1);
        foreach (Enemy e in hit)
            ApplyStatus(e, new StunEffect(GreatswordStun));
        // (2026-12-04) 타격감: 히트스톱 + 흔들림 (2026-12-06 사용자: 쇼크웨이브(화면 왜곡) 뺌 = 반경 0) (2026-12-11 사용자: 히트스톱은 맞은 적만)
        HeroImpact.Play(HeroImpact.Kind.Heavy, pos, 0f, null, hit);
        HeroImpact.KnockAway(hit, pos, HeroImpact.KNOCK_HEAVY, HeroImpact.KNOCK_HEAVY_TIME); // (2026-12-11 사용자) 떨어진 곳 반대쪽으로 그림만 살짝 밀림
    }

    protected override void OnHeroUnequip()
    {
        if (spin != null)
            Destroy(spin.gameObject);
        spin = null;
    }
}
