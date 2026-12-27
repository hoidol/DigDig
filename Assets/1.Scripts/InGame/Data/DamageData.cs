using UnityEngine;
[System.Serializable]
public class DamageData
{
    public float damage;
    public AttackType attackType;
    // 피해를 준 아군 (피해 집계 DamageMeterSystem용). AllyUnitDamageData가 아닌 피해(화상·번개 연쇄 등)는 여기에 넣는다
    public IAllyUnit source;
    public virtual IAllyUnit Attacker => source;
    // 방어 타입 배율 무시 여부 (Enemy.TakeDamage에서 확인). (2026-11-21) 카오스(Chaos)도 배율표를 따름 → 무시는 만능 공격 타일(ignoreDefence)만
    public virtual bool IgnoreDefence => false;
    // typeMultiplier = 방어 타입 표 배율(약점·내성 표시용), targetMaxHp = 맞은 대상 최대 체력(피해 숫자 크기용, 0이면 기본 크기)
    public virtual float ApplyDamage(Vector2 pos, float multiplier = 1f, float typeMultiplier = 1f, float targetMaxHp = 0f)
    {
        float damage = this.damage * multiplier;
        if (damage < 1)
            damage = 0;

        string dText = $"{(int)damage}";
        DamageText.SetText(pos, dText, ColorSetting.enemyDamageColor);
        return damage;
    }
}

[System.Serializable]
public class EnemyDamageData : DamageData
{
    public override float ApplyDamage(Vector2 pos, float multiplier = 1f, float typeMultiplier = 1f, float targetMaxHp = 0f)
    {
        float damage = this.damage * multiplier;
        if (damage < 1)
            damage = 1;

        string dText = $"{(int)damage}";
        SlimeTakeDamageText.SetText(pos, dText);
        return damage;
    }
}

[System.Serializable]
public class AllyUnitDamageData : DamageData
{
    public IAllyUnit allyUnit;
    public override IAllyUnit Attacker => allyUnit ?? source;
    // (2026-11-25) 슬라임 피해 집계 구분 (HeroSlimeAbility.TAG_*, null = 기본 공격). DamageMeterSystem.Record
    public string meterTag;
    // (2026-12-17) 슬라임 기본 공격 번호 (Weapon.CurrentAttackId, 0 = 기본 공격 순간이 아님). 한 번 공격으로 여러 적을 맞혀도 같은 번호 → 공격 횟수 기준 아이템(일곱 번째 일격)
    [System.NonSerialized] public int slimeAttackId;

    // 발사 시 설정 (캐릭터 탄: 캐릭터 치명타 스탯, 타일 아이템: TileRune.ModifyDamageData)
    public float critChance;    // % 단위, 적중마다 판정
    public float critPower = 2f;
    // (2026-12-02) 엘리트·보스를 맞힐 때 치명타 확률 배율 (처럴 = 2). hitBigEnemy는 Enemy.TakeDamage가 ApplyDamage 직전에 넣음
    public float bigEnemyCritChanceMul = 1f;
    // (2026-12-03) 엘리트·보스에게 치명타가 터질 때 치명타 배율 (0 = 평소 critPower 그대로, 처령 = 3)
    public float bigEnemyCritPower;
    [System.NonSerialized] public float lastHitDamage; // 마지막 적중에 실제로 들어간 피해 (방어 배율·치명타 포함, 처령 스플래시용)
    [System.NonSerialized] public bool hitBigEnemy;
    public bool lastHitCrit; // 마지막 적중이 치명타였는지 (ApplyDamage에서 설정, 적중 후 효과용: 엘프 정밀 사격 등)
    // (2026-12-05) 맞을 때 이펙트 종류 (EnemyHitFx). Init에서 공격한 미니언의 Minion.HitFxStyle로 정함
    public HitFxStyle hitFxStyle;
    public bool skipCommonHitFx { get => hitFxStyle == HitFxStyle.None; set => hitFxStyle = value ? HitFxStyle.None : HitFxStyle.Default; }
    public bool ignoreDefence;  // 만능 공격 타일: 원래 속성과 상관없이 방어 타입 배율 무시
    public float eliteBossDamageMul = 1f; // 엘리트/보스에게 주는 데미지 배율 (거인 사냥 타일, EnemyDefence에서 적용). 강철 슬라임은 BigEnemyDamageForce
    // (2026-11-21) 방어 타입별 주는 피해 +% (종족 버프 등, StatType.DamageTo*). EnemyDefence에서 맞은 적의 방어 타입 것만 곱함
    public float lightDamageMul = 1f, normalDamageMul = 1f, armoredDamageMul = 1f, etherealDamageMul = 1f;

    public float GetDefenceDamageMul(DefenceType defenceType)
    {
        switch (defenceType)
        {
            case DefenceType.Light: return lightDamageMul;
            case DefenceType.Normal: return normalDamageMul;
            case DefenceType.Armored: return armoredDamageMul;
            case DefenceType.Ethereal: return etherealDamageMul;
            default: return 1f;
        }
    }

    // 방어 타입 → 그 타입 상대 피해 +% 스탯
    public static StatType GetDefenceDamageStat(DefenceType defenceType)
    {
        switch (defenceType)
        {
            case DefenceType.Light: return StatType.DamageToLight;
            case DefenceType.Armored: return StatType.DamageToArmored;
            case DefenceType.Ethereal: return StatType.DamageToEthereal;
            default: return StatType.DamageToNormal;
        }
    }

    public override bool IgnoreDefence => ignoreDefence || base.IgnoreDefence;

    public const float MIN_DAMAGE = 1f;
    public static float GetMinGuaranteedDamage(float baseDamage, float finalDamage)
    {
        if (baseDamage <= 0f)
            return 0f;
        return Mathf.Max(MIN_DAMAGE, finalDamage);
    }

    public void Init(IAllyUnit allyUnit)
    {
        this.allyUnit = allyUnit;
        hitFxStyle = allyUnit is Minion hitFxMinion ? hitFxMinion.HitFxStyle : HitFxStyle.Default;
        // 슬라임 치명타 확률 스탯(설의 버프 등). 연발 탄도 SetBullet → Init을 거치므로 같이 적용됨. 캐릭터 탄은 SlimeBulletObject에서 덮어씀
        critChance = allyUnit is Minion minion ? minion.CritChance : 0;
        critPower = allyUnit is Minion ? GameSetting.INIT_CRIT_POWER : 2f; // 슬라임 치명타 배율 (캐릭터 탄은 발사 시 캐릭터 스탯으로 덮어씀)
        if (allyUnit is Minion cm && cm.CritPowerBonus != 0f)
            critPower *= 1f + cm.CritPowerBonus / 100f; // (2026-11-28) 치명타 피해 +% 버프 (제일검 정예 버프)
        bigEnemyCritChanceMul = allyUnit is Minion bm ? bm.BigEnemyCritChanceMul : 1f;
        bigEnemyCritPower = allyUnit is Minion bp ? bp.BigEnemyCritPower : 0f;
        ignoreDefence = false;
        // 엘리트·보스 피해 +% 스탯 (미니언 = 버프, 슬라임 = 스탯). 거인 사냥 타일은 OnFired에서 여기에 곱함
        float eliteBossBonus = allyUnit is Minion m ? m.EliteBossDamage
            : allyUnit is Slime k && k.statMgr != null ? k.statMgr.GetValue(StatType.EliteBossDamage) : 0f;
        eliteBossDamageMul = 1f + eliteBossBonus / 100f;
        lightDamageMul = 1f + GetBonusStat(allyUnit, StatType.DamageToLight) / 100f;
        normalDamageMul = 1f + GetBonusStat(allyUnit, StatType.DamageToNormal) / 100f;
        armoredDamageMul = 1f + GetBonusStat(allyUnit, StatType.DamageToArmored) / 100f;
        etherealDamageMul = 1f + GetBonusStat(allyUnit, StatType.DamageToEthereal) / 100f;
    }

    // 버프로만 오르는 % 스탯 (미니언 = statDic, 슬라임 = statMgr). 없으면 0
    static float GetBonusStat(IAllyUnit allyUnit, StatType statType)
    {
        if (allyUnit is Minion m)
            return m.statDic.TryGetValue(statType, out float v) ? v : 0f;
        if (allyUnit is Slime k && k.statMgr != null)
            return k.statMgr.GetValue(statType);
        return 0f;
    }

    public override float ApplyDamage(Vector2 pos, float multiplier = 1f, float typeMultiplier = 1f, float targetMaxHp = 0f)
    {
        float damage = this.damage * multiplier;

        // 탄 하나가 여러 번 맞을 수 있어 적중마다 판정
        float chance = hitBigEnemy ? critChance * bigEnemyCritChanceMul : critChance;
        bool crt = chance > 0 && Random.Range(0f, 100f) <= chance; // 100이면 확정
        lastHitCrit = crt;
        if (crt)
            damage *= hitBigEnemy && bigEnemyCritPower > 0f ? bigEnemyCritPower : critPower;

        // 최소 피해 보장: 내성·배율로 1 미만이 돼도 1 (원래 피해가 0인 공격은 그대로 0)
        damage = GetMinGuaranteedDamage(this.damage, damage);
        string dText = $"{(int)damage}";

        float size = GetDamageTextSize(damage, targetMaxHp);
        if (meterTag == HeroSlimeAbility.TAG_SKILL1 || meterTag == HeroSlimeAbility.TAG_SKILL2)
            size *= HERO_SKILL_TEXT_SCALE; // (2026-12-23 사용자) 용사 스킬 피해 숫자는 기본 공격보다 크게
        DamageTextType type = GetDamageTextType(typeMultiplier);
#if UNITY_EDITOR
        adTextStyle?.Invoke(this, ref size, ref type);
#endif
        if (!crt)
            DamageText.SetText(pos, dText, size, type);
        else
            CRTDamageText.SetText(pos, dText, size, type);
        lastHitDamage = damage;
        return damage;
    }

#if UNITY_EDITOR
    // (2026-12-27) 광고 녹화(Ad1) 전용: 피해 숫자의 크기·종류만 바꿈 (피해량은 그대로). 빌드엔 없음
    public delegate void AdTextStyle(AllyUnitDamageData damage, ref float size, ref DamageTextType type);
    public static AdTextStyle adTextStyle;
#endif

    // 피해 숫자 크기: 대상 최대 체력 대비 피해 비율로 1 ~ 1.5배 (최대 체력의 절반 이상이면 1.5배). 최대 체력을 모르면 1
    public const float DAMAGE_TEXT_MAX_SIZE = 1.5f;
    public const float HERO_SKILL_TEXT_SCALE = 1.3f; // 용사 스킬(1·2단계) 피해 숫자 크기 배율
    public static float GetDamageTextSize(float damage, float targetMaxHp)
    {
        if (targetMaxHp <= 0f)
            return 1f;
        float ratio = Mathf.Clamp01(damage / targetMaxHp * 2f);
        return Mathf.Lerp(1f, DAMAGE_TEXT_MAX_SIZE, ratio);
    }

    // 방어 타입 표 배율 > 1 = 약점, < 1 = 내성
    public static DamageTextType GetDamageTextType(float typeMultiplier)
    {
        if (typeMultiplier > 1.001f)
            return DamageTextType.Weak;
        if (typeMultiplier < 0.999f)
            return DamageTextType.Resist;
        return DamageTextType.Normal;
    }
}

// (2026-12-05 사용자) 적이 맞을 때 공용 이펙트 종류 (EnemyHitFx)
public enum HitFxStyle
{
    Default,    // 적중 이펙트(공격 타입 색) + 치명타·큰 한 방이면 작은 폭발
    None,       // 없음 (자기 타격 이펙트가 있음: 버서커 할퀴기, 불똥이)
    Spark,      // 스파크만 작게 빠르게 (Resources/Effect/HitSpark) — 뭉치
    SparkLight, // 스파크 + 빛 (HitSpark + HitGlow) — 처럴
    Debris,     // 파편만 (StoneBreak 작게) — 도나·깨모
    Snow,       // (2026-12-06) 흰 눈송이 터짐 (SnowBurst) — 예찌(Ice)
    YellowHit,  // (2026-12-09) 공용 적중(HitEffect)을 노란색으로, 폭발 없음 — 전디(Lightning)
    PlainSpark, // (2026-12-09) HitSpark 그대로(색 섞지 않음, 크기 1), 폭발 없음 — 처럴(Ray)
    BounceRing, // (2026-12-09) 아주 작은 흰 고리 하나 (BounceHit), 폭발 없음 — 기니(Bounce)
    GreenHit,   // (2026-12-09) 공용 적중(HitEffect)을 초록으로(80%) — 토리(Snap)
    OrbitHit,   // (2026-12-22 사용자) 회전체 부딪힘 (Resources/Effect/MinionOrbitHitEffect) — 도나(Orbit)
}
