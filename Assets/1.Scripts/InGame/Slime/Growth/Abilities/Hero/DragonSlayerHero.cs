using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 드래곤 슬라이어: 처음으로 화염 드래곤을 잡은 용사, 엘리트·보스에게 강함. 에너지 = 용혈(진홍). 정예 버프 = 강적 피해 +% (StatType.EliteBossDamage)
//   기본 공격 = 카오스 근거리 검 (기사처럼 타겟 방향 부채꼴 휘두르기, 탄 없음, 슬라임 칸 룬 적용)
//     맞은 적 burnChance 확률로 화상 + 화상 걸린 적을 때리면 치명타 확률 +burningCritChance% (그 타격만)
//   1단계 "드래곤 베기" = 체력이 가장 높은 적(엘리트·보스 우선, 필드 전체)에게 거대한 검기: 슬라임 공격력 {0}% + 화상 slashBurnStacks중첩
//   2단계 "화염 폭발" = 필드의 화상에 걸린 모든 적 {0}초 스턴(엘리트·보스도 시간 그대로) + {1}초 동안 받는 피해 +{2}% (CurseEffect, 낙인 표시)
//                      화상은 그대로 남음(화염술사 화염 폭발과 다름). 화상 걸린 적이 없으면 발동 안 함
public class DragonSlayerHero : HeroSlimeAbility
{
    [Header("기본 공격: 근거리 검")]
    public float swingAngle = 140f;
    public float swingDamageMul = 1f;
    [Tooltip("맞은 적에게 화상을 걸 확률 (0.2 = 20%)")]
    public float burnChance = 0.2f;
    public float burnDuration = 3f;
    [Tooltip("화상 초당 피해 = 슬라임 공격력 × 이 값")]
    public float burnDpsMul = 0.3f;
    [Tooltip("화상 걸린 적을 때릴 때 치명타 확률 +% (40 = +40%)")]
    public float burningCritChance = 40f;
    public Color swingColor = new Color(1f, 0.45f, 0.5f, 0.9f);

    [Header("1단계: 드래곤 베기")]
    public float slashDamageMul = 20f;
    public int slashBurnStacks = 3;

    [Header("2단계: 화염 폭발 (스턴)")]
    public float roarStun = 2f;
    public float roarCurseDuration = 4f;
    public float roarDamageBonus = 0.3f;

    float SlashDamage => SkillValue(0, 0, slashDamageMul);
    float RoarStun => SkillValue(1, 0, roarStun);
    float RoarCurseDuration => SkillValue(1, 1, roarCurseDuration);
    float RoarDamageBonus => SkillValue(1, 2, roarDamageBonus);
    float BurnDps => SlimeAttackPower * burnDpsMul;

    public Enemy LastSlashTarget { get; private set; } // 테스트용
    public int LastRoarCount { get; private set; }

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.DragonSlayer"), Num(burnChance * 100f), Num(burningCritChance));

    protected override string GetSkillText(int idx) => idx == 0
        ? $"체력이 가장 높은 적(엘리트·보스 우선)에게 슬라임 공격력 {Num(SlashDamage * 100f)}% + 화상 {slashBurnStacks}중첩"
        : $"화상에 걸린 모든 적 {Num(RoarStun)}초 스턴 + {Num(RoarCurseDuration)}초 동안 받는 피해 +{Num(RoarDamageBonus * 100f)}%";

    public override bool TrySlimeAttack(Vector2 dir)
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
        float radius = slime.statMgr.AttackRange + 0.3f;
        float cos = Mathf.Cos(swingAngle * 0.5f * Mathf.Deg2Rad);
        foreach (Enemy e in EnemiesInRange(center, radius))
        {
            Vector2 to = (Vector2)e.transform.position - center;
            if (to.sqrMagnitude > 0.0001f && Vector2.Dot(to.normalized, dir) < cos)
                continue;
            float crit = FireMageHero.GetBurnStack(e) > 0 ? burningCritChance : 0f; // 맞기 전 화상 기준
            DamageEnemy(e, SlimeAttackPower * swingDamageMul, true, true, dir, null, crit);
            Fx(EffectType.Hit, e.transform.position);
            if (e != null && e.CurHp > 0 && Random.value < burnChance)
                Burn(e, 1);
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, swingAngle, swingColor);
    }

    void Burn(Enemy e, int stacks)
    {
        for (int i = 0; i < stacks && e != null && e.CurHp > 0; i++)
            ApplyStatus(e, new FlameEffect(burnDuration, BurnDps, slime));
    }

    protected override bool CastSkill(int idx) => idx == 0 ? DragonSlash() : Roar();

    // 엘리트·보스 우선, 그다음 체력이 가장 높은 적
    Enemy FindSlashTarget()
    {
        Enemy best = null;
        foreach (Enemy e in AliveEnemies())
        {
            if (e == null || e.CurHp <= 0)
                continue;
            if (best == null || (e.IsEliteOrBoss && !best.IsEliteOrBoss)
                || (e.IsEliteOrBoss == best.IsEliteOrBoss && e.CurHp > best.CurHp))
                best = e;
        }
        return best;
    }

    bool DragonSlash()
    {
        Enemy target = FindSlashTarget();
        LastSlashTarget = target;
        if (target == null)
            return false;
        Vector2 from = slime.transform.position;
        Vector2 to = target.transform.position;
        PlaySlashLine(from, to);
        Fx(EffectType.Explosion, to); // 임시 이펙트
        DamageEnemy(target, SlimeAttackPower * SlashDamage, true, false, (to - from).normalized, TAG_SKILL1,
            FireMageHero.GetBurnStack(target) > 0 ? burningCritChance : 0f);
        Burn(target, slashBurnStacks);
        return true;
    }

    bool Roar()
    {
        var burning = new List<Enemy>();
        foreach (Enemy e in AliveEnemies())
            if (FireMageHero.GetBurnStack(e) > 0)
                burning.Add(e);
        LastRoarCount = burning.Count;
        if (burning.Count == 0)
            return false;
        Fx(EffectType.Flame, slime.transform.position); // 임시 이펙트
        HeroSkillVisual.PlayRing(slime.transform.position, 1.2f, swingColor, 0.4f, 0.1f);
        foreach (Enemy e in burning)
        {
            Fx(EffectType.SmallExplosion, e.transform.position);
            ApplyStatus(e, new StunEffect(RoarStun, true));
            ApplyStatus(e, new CurseEffect(RoarCurseDuration, RoarDamageBonus));
        }
        return true;
    }

    // 거대한 검기 그림 (슬라임 → 대상, 굵은 선이 빠르게 뻗었다 사라짐)
    void PlaySlashLine(Vector2 from, Vector2 to)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("DragonSlash", swingColor, 0.35f);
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
