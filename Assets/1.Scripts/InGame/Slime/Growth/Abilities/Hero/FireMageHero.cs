using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 화염술사: 불꽃을 다루는 새족 마법사. 에너지 = 마나(빨강). 정예 버프 = 스킬 충전 속도 +% (StatType.SkillCooldownSpeed)
//   기본 공격 = 마법 원거리 단일 (일반 탄, 빠르고 약함) + 맞은 적 burnChance 확률로 화상 (burnDuration초, 초당 슬라임 공격력 × burnDpsMul, FlameEffect 3중첩 규칙)
//   1단계 "불길" (위치 지정) = 누른 곳(zoneRadius)에 {0}초 동안 불길, zoneTickInterval초마다 슬라임 공격력 {1}% 피해 + 화상 (HeroFireZone)
//   2단계 "화염 폭발" = 필드의 화상에 걸린 모든 적이 폭발: 화상 중첩 1개당 슬라임 공격력 {0}% 피해 + 화상 소모(없어짐, 2026-11-28 사용자 확정)
//                      + 주변 {1} 안의 터지지 않은 적에게 화상을 옮김. 화상에 걸린 적이 없으면 발동 안 함
//   1단계로 화상을 깔고 2단계로 터뜨리는 흐름 (불똥이 등 화상 미니언과도 이어짐)
public class FireMageHero : HeroSlimeAbility
{
    [Header("기본 공격: 확률 화상")]
    [Tooltip("탄이 맞은 적에게 화상을 걸 확률 (0.15 = 15%)")]
    public float burnChance = 0.15f;
    public float burnDuration = 3f;
    [Tooltip("화상 초당 피해 = 슬라임 공격력 × 이 값")]
    public float burnDpsMul = 0.3f;

    [Header("1단계: 불길")]
    public float zoneDuration = 5f;
    public float zoneRadius = 1.5f;
    public float zoneDamageMul = 0.8f;
    public float zoneTickInterval = 0.5f;

    [Header("2단계: 화염 폭발")]
    public float explodeDamageMul = 3f;
    public float spreadRadius = 1f;
    public Color fireColor = new Color(1f, 0.35f, 0.2f, 0.9f);

    float ZoneDuration => SkillValue(0, 0, zoneDuration);
    float ZoneDamage => SkillValue(0, 1, zoneDamageMul);
    float ExplodeDamage => SkillValue(1, 0, explodeDamageMul);
    float SpreadRadius => SkillValue(1, 1, spreadRadius);
    float BurnDps => SlimeAttackPower * burnDpsMul;

    public int ExplodeCount { get; private set; } // 테스트용: 마지막 화염 폭발로 터진 적 수

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.FireMage"), Num(burnChance * 100f));

    protected override string GetSkillText(int idx) => idx == 0
        ? $"누른 곳에 {Num(ZoneDuration)}초 동안 불길, {Num(zoneTickInterval)}초마다 슬라임 공격력 {Num(ZoneDamage * 100f)}% 피해 + 화상"
        : $"화상에 걸린 모든 적이 폭발, 화상 중첩 1개당 슬라임 공격력 {Num(ExplodeDamage * 100f)}% 피해 + 주변 {Num(SpreadRadius)} 안 적에게 화상";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override float GetTargetRadius(int idx) => idx == 0 ? zoneRadius : 0f;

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
        HeroFireZone.Spawn(this, pos, zoneRadius, ZoneDuration, zoneTickInterval, fireColor);
        return true;
    }

    // 불길 1회 (HeroFireZone)
    public void ZoneTick(Vector2 pos, float radius)
    {
        foreach (Enemy e in DamageArea(pos, radius, SlimeAttackPower * ZoneDamage, TAG_SKILL1))
            Burn(e);
    }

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

    bool Explode()
    {
        // 터지기 전에 대상·중첩을 정해 둠 (옮겨 붙은 화상이 같은 폭발에서 다시 터지지 않게)
        var burning = new List<(Enemy enemy, int stack, Vector2 pos)>();
        foreach (Enemy e in AliveEnemies())
        {
            int stack = GetBurnStack(e);
            if (stack > 0)
                burning.Add((e, stack, e.transform.position));
        }
        ExplodeCount = burning.Count;
        if (burning.Count == 0)
            return false;
        float radius = SpreadRadius;
        var exploded = new HashSet<Enemy>();
        foreach (var (enemy, stack, pos) in burning)
        {
            exploded.Add(enemy);
            FlameEffect burn = GetBurn(enemy);
            if (burn != null && enemy.statusEffectHandler != null)
                enemy.statusEffectHandler.RemoveEffect(burn); // 화상 소모
            Fx(EffectType.SmallExplosion, pos); // 임시 이펙트
            HeroSkillVisual.PlayRing(pos, radius, fireColor, 0.3f);
            DamageEnemy(enemy, SlimeAttackPower * ExplodeDamage * stack, false, false, default, TAG_SKILL2);
        }
        // 옮겨 붙기는 다 터진 뒤에 (터진 적은 다시 안 붙음)
        foreach (var (_, _, pos) in burning)
            foreach (Enemy near in EnemiesInRange(pos, radius))
                if (!exploded.Contains(near))
                    Burn(near);
        return true;
    }
}
