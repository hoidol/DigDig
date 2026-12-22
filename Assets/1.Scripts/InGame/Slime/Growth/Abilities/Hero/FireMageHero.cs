using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 화염술사: 불꽃을 다루는 새족 마법사. 에너지 = 마나(빨강). 정예 버프 = 스킬 충전 속도 +% (StatType.SkillCooldownSpeed)
//   기본 공격 = 마법 원거리 단일 (일반 탄, 빠르고 약함) + 맞은 적 burnChance 확률로 화상 (burnDuration초, 초당 슬라임 공격력 × burnDpsMul, FlameEffect 3중첩 규칙)
//   1단계 "불길" (적 선택) = (2026-12-10 사용자 시트) 누른 곳 selectRadius 안 가장 가까운 적을 골라, 그 적 자리에서 그 적의 경로를 거꾸로 올라가는 불길 (HeroFireTrail)
//        (2026-12-11 사용자) trailMoveTime초 동안 trailSpeed로 올라가며 지나간 자리에 불길을 깔고, 끝점 도착 뒤 {0}초 유지
//        깔린 구간 trailRadius 안 적 = 화상(초당 슬라임 공격력 {1}%) + 이동속도 40% 감소 (같은 적 trailHitInterval초마다, 벗어나면 zoneSlowLinger초 뒤 풀림)
//        고를 적이 없으면 토스트·에너지 그대로. 직접 피해 없음 (이전: 누른 곳 원 안에 불길 HeroFireZone)
//   2단계 "화염 폭발" = (2026-12-01) 슬라임 공격 범위 × explodeRangeMul(2) 안의 화상 걸린 적만 폭발: 화상 중첩 1개당 슬라임 공격력 {0}% 피해 + {1}초 스턴
//                      + 화상 소모(없어짐, 2026-11-28 사용자 확정). 화상 옮기기 삭제. 범위 안에 화상 걸린 적이 없으면 발동 안 함
//   1단계로 화상을 깔고 2단계로 터뜨리는 흐름 (불똥이 등 화상 미니언과도 이어짐)
public class FireMageHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 불길 수치 프리팹 (3.Prefabs/Hero/Skill/FireMage)")] public FireMageTrailSkill fireTrailSkill;
    [Tooltip("(2026-12-10) 2단계: 화염 폭발 수치 프리팹 (3.Prefabs/Hero/Skill/FireMage)")] public FireMageExplodeSkill explodeSkill;

    [Header("기본 공격: 확률 화상")]
    [Tooltip("탄이 맞은 적에게 화상을 걸 확률 (0.15 = 15%)")]
    public float burnChance = 1f; // (2026-12-08 시트 Attack) 20 → 25% → (2026-12-12 사용자 시트) 맞으면 항상 화상
    public float burnDuration = 3f;
    [Tooltip("화상 초당 피해 = 슬라임 공격력 × 이 값")]
    public float burnDpsMul = 0.2f; // (2026-12-08 시트) 초당 100% → (2026-12-12 사용자 시트) 3초간 초당 공격력 20%

    public float zoneDuration => fireTrailSkill.zoneDuration; // 수치 = FireMageTrailSkill 프리팹
    public float zoneBurnDpsMul => fireTrailSkill.zoneBurnDpsMul; // 수치 = FireMageTrailSkill 프리팹
    public float zoneInsideSlowRate => fireTrailSkill.zoneInsideSlowRate; // 수치 = FireMageTrailSkill 프리팹
    public float zoneSlowLinger => fireTrailSkill.zoneSlowLinger; // 수치 = FireMageTrailSkill 프리팹
    public float trailSpeed => fireTrailSkill.trailSpeed; // 수치 = FireMageTrailSkill 프리팹
    public float trailRadius => fireTrailSkill.trailRadius; // 수치 = FireMageTrailSkill 프리팹
    public float trailHitInterval => fireTrailSkill.trailHitInterval; // 수치 = FireMageTrailSkill 프리팹
    public float selectRadius => fireTrailSkill.selectRadius; // 수치 = FireMageTrailSkill 프리팹
    public GameObject trailEffectPrefab => fireTrailSkill.trailEffectPrefab; // 수치 = FireMageTrailSkill 프리팹
    public GameObject zoneEffectPrefab => fireTrailSkill.zoneEffectPrefab; // 수치 = FireMageTrailSkill 프리팹
    public float trailMoveTime => fireTrailSkill.trailMoveTime; // 수치 = FireMageTrailSkill 프리팹
    public float groundSpacing => fireTrailSkill.groundSpacing; // 수치 = FireMageTrailSkill 프리팹
    public float groundScaleMul => fireTrailSkill.groundScaleMul; // 수치 = FireMageTrailSkill 프리팹

    public float explodeDamageMul => explodeSkill.explodeDamageMul; // 수치 = FireMageExplodeSkill 프리팹
    public float explodeStun => explodeSkill.explodeStun; // 수치 = FireMageExplodeSkill 프리팹
    public float explodeRangeMul => explodeSkill.explodeRangeMul; // 수치 = FireMageExplodeSkill 프리팹
    public Color fireColor = new Color(1f, 0.35f, 0.2f, 0.9f);

    float ZoneDuration => SkillValue(0, 0, zoneDuration);
    float ZoneBurnDps => SlimeAttackPower * SkillValue(0, 1, zoneBurnDpsMul);
    float ExplodeDamage => SkillValue(1, 0, explodeDamageMul);
    float ExplodeStun => SkillValue(1, 1, explodeStun);
    public float ExplodeRange => slime != null && slime.statMgr != null ? slime.statMgr.AttackRange * explodeRangeMul * SkillRangeMul : 0f;
    float BurnDps => SlimeAttackPower * burnDpsMul;

    public int ExplodeCount { get; private set; } // 테스트용: 마지막 화염 폭발로 터진 적 수

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.FireMage"), Num(burnChance * 100f), Num(burnDpsMul * FlameEffect.TICK_INTERVAL * 100f)); // {1} = 초당 데미지의 %

    protected override string GetSkillText(int idx) => idx == 0
        ? $"고른 적의 경로를 거꾸로 올라가는 불길, 지나간 자리 {Num(ZoneDuration)}초 유지, 닿은 적에게 초당 슬라임 공격력 {Num(SkillValue(0, 1, zoneBurnDpsMul) * 100f)}% 화상 + 이동속도 {Num((1f - zoneInsideSlowRate) * 100f)}% 감소"
        : $"공격 범위 {Num(explodeRangeMul)}배 안의 화상에 걸린 적이 폭발, 화상 중첩 1개당 슬라임 공격력 {Num(ExplodeDamage * 100f)}% 피해 + {Num(ExplodeStun)}초 스턴";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override string GetTargetPickTextKey(int idx) => idx == 0 ? "HeroHud_TapEnemy" : base.GetTargetPickTextKey(idx); // (2026-12-10) 불길 = 적을 고름
    public override float GetTargetRadius(int idx) => idx == 0 ? selectRadius : 0f;

    // 기본 공격 탄에 확률 화상 (화상 확률은 맞을 때 판정)
    public override void OnSlimeFired(AllyBulletObject bullet)
    {
        if (bullet != null && burnChance > 0f)
            bullet.AddBehavior(new ChanceBurnBehavior(this));
    }

    class ChanceBurnBehavior : IBulletBehavior
    {
        readonly FireMageHero owner;
        public ChanceBurnBehavior(FireMageHero owner) => this.owner = owner;
        public int ApplyOrder => 0;

        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (owner != null && hit is Enemy e && Random.value < owner.burnChance)
                owner.Burn(e);
            return true;
        }
    }

    public void Burn(Enemy e)
    {
        if (e != null && e.CurHp > 0 && slime != null)
            ApplyStatus(e, new FlameEffect(burnDuration, BurnDps, slime));
    }

    protected override float GetSkillRunTime(int idx) => idx == 0 ? trailMoveTime + ZoneDuration : 0f; // (2026-12-06) 불길이 남아 있는 동안 (2026-12-11: 올라가는 시간 + 유지 시간)

    protected override bool CastSkill(int idx)
    {
        if (idx == 0)
            return false; // 위치 지정 (CastSkillAt)
        return Explode();
    }

    protected override bool CastSkillAt(int idx, Vector2 pos)
    {
        if (idx != 0)
            return CastSkill(idx);
        Enemy target = PickEnemyNear(pos, selectRadius);
        if (target == null)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Hero_SelectEnemy"));
            return false; // 에너지 그대로
        }
        HeroFireTrail trail = HeroFireTrail.Spawn(this, target, trailMoveTime, ZoneDuration, trailSpeed, trailRadius, trailHitInterval, fireColor,
            trailEffectPrefab, zoneEffectPrefab, groundSpacing, trailRadius * groundScaleMul);
        if (trail == null)
            return false;
        if (fireTrailSkill.igniteFxPrefab != null) // (2026-12-22 사용자) 불길이 붙는 순간 효과
            Destroy(Instantiate(fireTrailSkill.igniteFxPrefab, Enemy.GetHitPosition(target), Quaternion.identity), FX_LIFE);
        else
            Fx(EffectType.SmallExplosion, target.transform.position); // 불길이 붙는 순간
        SoundManager.Play(SFXType.FireMageTrail); // (2026-12-11 사용자) 불길 소리 (Sound Picker "화염 마법사 불길")
        return true;
    }

    // 불길에 닿은 적 (HeroFireTrail, 같은 적 trailHitInterval초마다): 화상 + 감속 (직접 피해 없음)
    public void TrailHit(Enemy e)
    {
        if (slime == null || e == null || e.CurHp <= 0)
            return;
        float dps = ZoneBurnDps;
        if (dps > 0f)
            ApplyStatus(e, new FlameEffect(burnDuration, dps, slime));
        ApplyStatus(e, new FixedSlowEffect(zoneSlowLinger, zoneInsideSlowRate));
        TrailHitCount++;
    }

    public int TrailHitCount { get; private set; } // 테스트용

    public static FlameEffect GetBurn(Enemy e)
    {
        StatusEffectHandler h = e != null ? e.statusEffectHandler : null;
        if (h == null)
            return null;
        foreach (StatusEffect s in h.Effects)
            if (s is FlameEffect f && f.StackCount > 0)
                return f;
        return null;
    }

    public static int GetBurnStack(Enemy e) => GetBurn(e)?.StackCount ?? 0;

    const float FX_LIFE = 2.5f; // (2026-12-22) 효과 프리팹 삭제까지 (팩 폭발 연기가 사라질 때까지)

    bool Explode()
    {
        // 범위(슬라임 공격 범위 × 2) 안의 화상 걸린 적만, 터지기 전에 대상·중첩을 정해 둠
        Vector2 center = slime.transform.position;
        float range = ExplodeRange;
        var burning = new List<(Enemy enemy, int stack, Vector2 pos)>();
        foreach (Enemy e in EnemiesInRange(center, range))
        {
            int stack = GetBurnStack(e);
            if (stack > 0)
                burning.Add((e, stack, e.transform.position));
        }
        ExplodeCount = burning.Count;
        if (burning.Count == 0)
            return false;
        HeroSkillVisual.PlayRing(center, range, fireColor, 0.35f);
        if (explodeSkill.castFxPrefab != null) // (2026-12-22 사용자) 시전 효과 (폭발 범위에 맞춰 크기)
        {
            GameObject cast = Instantiate(explodeSkill.castFxPrefab, center, Quaternion.identity);
            cast.transform.localScale *= range / Mathf.Max(0.01f, explodeSkill.castFxDesignRadius);
            Destroy(cast, FX_LIFE);
        }
        SoundManager.Play(SFXType.FireMageExplode); // (2026-12-11 사용자) 화염 폭발 소리 (Sound Picker "화염 마법사 스킬")
        HeroImpact.Play(HeroImpact.Kind.Heavy, center, range, fireColor, burning.ConvertAll(b => b.enemy)); // (2026-12-04) 타격감: 히트스톱 + 흔들림 + 쇼크웨이브 (2026-12-11 사용자: 히트스톱은 터지는 적만)
        float stun = ExplodeStun;
        foreach (var (enemy, stack, pos) in burning)
        {
            FlameEffect burn = GetBurn(enemy);
            if (burn != null && enemy.statusEffectHandler != null)
                enemy.statusEffectHandler.RemoveEffect(burn); // 화상 소모
            if (explodeSkill.explodeFxPrefab != null) // (2026-12-22 사용자) 적마다 터지는 효과, 화상 중첩이 많을수록 큼
            {
                GameObject fx = Instantiate(explodeSkill.explodeFxPrefab, pos, Quaternion.identity);
                fx.transform.localScale *= explodeSkill.explodeFxScale * (1f + Mathf.Max(0, stack - 1) * explodeSkill.explodeFxStackScale);
                Destroy(fx, FX_LIFE);
            }
            else
                Fx(EffectType.SmallExplosion, pos); // 임시 이펙트
            DamageEnemy(enemy, SlimeAttackPower * ExplodeDamage * stack, false, false, default, TAG_SKILL2);
            if (stun > 0f)
                ApplyStatus(enemy, new StunEffect(stun));
        }
        return true;
    }
}
