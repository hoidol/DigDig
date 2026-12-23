using System.Collections.Generic;
using UnityEngine;

// (2026-12-03) 아군(미니언·용사·슬라임) 공격이 적에게 맞을 때마다 공용 적중 이펙트. 호출 = Enemy.TakeDamage 한 곳
// → 미니언 기본 공격·스킬·진화·용사 기본 공격·스킬·상태이상 지속 피해까지 피해 경로와 상관없이 전부 이펙트가 남.
// - 직접 공격(AllyUnitDamageData) = HitEffect(공격 타입 색) + 치명타·큰 한 방(최대 체력 비율)이면 SmallExplosion 추가
// - 그 밖의 피해(화상·출혈·속박 틱, 번개 연쇄 등 DamageData) = 작은 HitEffect, 같은 적은 간격을 길게
// - 같은 적에게 너무 자주 겹치지 않게 적마다 간격, 한 프레임 이펙트 수 상한(번개 연쇄·범위 공격으로 수십 마리 동시 적중 대비)
public static class EnemyHitFx
{
    public static bool enabled = true;

    // 같은 적에게 다시 나오는 최소 간격(초, 게임 시간)
    public const float DIRECT_INTERVAL = 0.07f;
    public const float INDIRECT_INTERVAL = 0.3f;
    public const float BIG_INTERVAL = 0.15f;
    // 한 프레임 이펙트 수 상한
    public const int MAX_HIT_PER_FRAME = 30;
    public const int MAX_BIG_PER_FRAME = 8;
    // 크기 배율 (HitEffect 프리팹 크기 기준)
    public const float DIRECT_SCALE = 1f;
    public const float INDIRECT_SCALE = 0.65f;
    public const float CRIT_SCALE = 1.35f;
    public const float BIG_ENEMY_SCALE_MUL = 1.3f; // 엘리트·보스는 몸이 커서 조금 크게
    // 공격 타입 색을 섞는 정도 (0 = 프리팹 색 그대로)
    public const float TINT_AMOUNT = 0.55f;
    // 이 비율 이상(최대 체력 대비) 피해면 큰 한 방 연출
    public const float BIG_HIT_HP_RATIO = 0.12f;
    // 맞는 위치 흩뿌림 (같은 자리에 겹쳐 보이지 않게)
    public const float JITTER = 0.18f;

    static int frame = -1;
    static int hitCount, bigCount;
    static readonly Dictionary<AttackType, Color> colorCache = new Dictionary<AttackType, Color>();

    // (2026-12-23 사용자) 약점 적중 이펙트: 직접 공격만, 같은 적은 간격을 두고, 한 프레임 상한 (일반 적중 이펙트와 따로 겹쳐 나옴)
    public const float WEAK_INTERVAL = 0.25f;
    public const int MAX_WEAK_PER_FRAME = 8;
    public const float WEAK_SCALE = 1f;
    static int weakCount;

    public static void OnHit(Enemy enemy, DamageData damage, float dealt, float typeMultiplier = 1f)
    {
        if (!enabled || enemy == null || damage == null || dealt <= 0f || EffectManager.Instance == null)
            return;
        if (frame != Time.frameCount)
        {
            frame = Time.frameCount;
            hitCount = 0;
            bigCount = 0;
            weakCount = 0;
        }

        float now = Time.time;
        bool direct = damage is AllyUnitDamageData;
        bool crit = damage is AllyUnitDamageData ad && ad.lastHitCrit;
        bool bigEnemy = enemy.enemyType != EnemyType.Normal;
        float hpRatio = enemy.MaxHp > 0 ? dealt / enemy.MaxHp : 0f;
        bool bigHit = direct && (crit || hpRatio >= BIG_HIT_HP_RATIO);

        Vector2 pos = (Vector2)enemy.HitPosition + Random.insideUnitCircle * JITTER;

        if (direct && typeMultiplier > 1.001f)
            PlayWeak(enemy, crit, bigEnemy, now);

        // (2026-12-05 사용자) 미니언마다 적중 이펙트 종류 (HitFxStyle) — 기본이 아니면 폭발 없음
        HitFxStyle style = damage is AllyUnitDamageData own ? own.hitFxStyle : HitFxStyle.Default;
        if (style == HitFxStyle.None)
            return;
        if (style != HitFxStyle.Default)
        {
            if (!crit && now - enemy.lastHitFxTime < DIRECT_INTERVAL)
                return;
            if (hitCount >= MAX_HIT_PER_FRAME)
                return;
            enemy.lastHitFxTime = now;
            hitCount++;
            PlayStyle(style, pos, damage.attackType, crit, bigEnemy);
            return;
        }

        // (2026-12-09 사용자) 치명타·큰 한 방 작은 폭발(SmallExplosion) 안 씀

        float interval = direct ? DIRECT_INTERVAL : INDIRECT_INTERVAL;
        if (!crit && now - enemy.lastHitFxTime < interval)
            return;
        if (hitCount >= MAX_HIT_PER_FRAME)
            return;
        enemy.lastHitFxTime = now;
        hitCount++;

        float scale = direct ? (crit ? CRIT_SCALE : DIRECT_SCALE) : INDIRECT_SCALE;
        if (bigEnemy)
            scale *= BIG_ENEMY_SCALE_MUL;
        Effect e = EffectManager.Instance.GetEffect(EffectType.Hit);
        if (e is HitEffect hit)
            hit.PlayHit(pos, GetColor(damage.attackType), TINT_AMOUNT, scale);
        else if (e != null)
            e.Play(pos);
    }

    static void PlayWeak(Enemy enemy, bool crit, bool bigEnemy, float now)
    {
        if (now - enemy.lastWeakFxTime < WEAK_INTERVAL || weakCount >= MAX_WEAK_PER_FRAME || !EffectManager.Instance.HasEffect(EffectType.WeakHit))
            return;
        enemy.lastWeakFxTime = now;
        weakCount++;
        float scale = WEAK_SCALE * (crit ? 1.2f : 1f) * (bigEnemy ? BIG_ENEMY_SCALE_MUL : 1f);
        EffectManager.Instance.Play(EffectType.WeakHit, enemy.HitPosition, scale);
    }

    public const float SPARK_SCALE = 0.9f;
    public const float PLAIN_SPARK_SCALE = 1.4f; // (2026-12-12 사용자) 레이(Ray) 적중 스파크 40% 크게 (이전 1)
    public const float SPARK_CRIT_SCALE = 1.2f;
    public const float GLOW_SCALE = 1f;
    public const float DEBRIS_SCALE = 0.45f;
    public const float SNOW_SCALE = 1f;
    public const float SNOW_CRIT_SCALE = 1.3f;
    public static readonly Color GLOW_COLOR = new Color(1f, 0.97f, 0.75f, 1f); // 처럴 빛 (흰빛 노랑)

    static void PlayStyle(HitFxStyle style, Vector2 pos, AttackType attackType, bool crit, bool bigEnemy)
    {
        float mul = bigEnemy ? BIG_ENEMY_SCALE_MUL : 1f;
        switch (style)
        {
            case HitFxStyle.OrbitHit:
                EffectManager.Instance.Play(EffectType.MinionOrbitHit, pos, (crit ? 1.25f : 1f) * mul);
                break;
            case HitFxStyle.Debris:
                EffectManager.Instance.Play(EffectType.StoneBreak, pos, DEBRIS_SCALE * mul);
                break;
            case HitFxStyle.Snow:
                EffectManager.Instance.Play(EffectType.SnowBurst, pos, (crit ? SNOW_CRIT_SCALE : SNOW_SCALE) * mul);
                break;
            case HitFxStyle.GreenHit:
                if (EffectManager.Instance.GetEffect(EffectType.Hit) is HitEffect green)
                    green.PlayHit(pos, TORY_GREEN, 0.8f, (crit ? CRIT_SCALE : DIRECT_SCALE) * mul);
                break;
            case HitFxStyle.BounceRing:
                EffectManager.Instance.Play(EffectType.BounceHit, pos, (crit ? 1.3f : 1f) * mul, null); // 흰 고리 (첫 타격의 초록 고리는 BounceMinion.FirstHitRing)
                break;
            case HitFxStyle.PlainSpark:
                if (EffectManager.Instance.GetEffect(EffectType.HitSpark) is HitEffect plain)
                    plain.PlayHit(pos, Color.white, 0f, (crit ? SPARK_CRIT_SCALE / SPARK_SCALE : 1f) * PLAIN_SPARK_SCALE * mul);
                break;
            case HitFxStyle.YellowHit:
                PlayYellowHit(pos, (crit ? CRIT_SCALE : DIRECT_SCALE) * mul);
                break;
            case HitFxStyle.Spark:
            case HitFxStyle.SparkLight:
                if (EffectManager.Instance.GetEffect(EffectType.HitSpark) is HitEffect spark)
                    spark.PlayHit(pos, GetColor(attackType), TINT_AMOUNT, (crit ? SPARK_CRIT_SCALE : SPARK_SCALE) * mul);
                if (style == HitFxStyle.SparkLight && EffectManager.Instance.GetEffect(EffectType.HitGlow) is HitEffect glow)
                    glow.PlayHit(pos, GLOW_COLOR, 1f, (crit ? 1.3f : 1f) * GLOW_SCALE * mul);
                break;
        }
    }

    public static readonly Color TORY_GREEN = new Color(0.45f, 0.9f, 0.35f, 1f); // 토리 적중 초록 (2026-12-09 사용자)
    public static readonly Color LIGHTNING_YELLOW = new Color(1f, 0.92f, 0.3f, 1f);
    const float YELLOW_TINT = 0.85f;
    public static readonly Color LIGHTNING_SPARK_YELLOW = new Color(1f, 0.85f, 0.1f, 1f); // 튀는 불꽃은 더 진한 노랑 (2026-12-09 사용자)

    // 전디: 공용 적중 이펙트를 노랗게 (전도니 번개 선 피해도 같이 씀)
    public static void PlayYellowHit(Vector2 pos, float scale)
    {
        if (EffectManager.Instance == null)
            return;
        Effect e = EffectManager.Instance.GetEffect(EffectType.Hit);
        if (e is HitEffect hit)
            hit.PlayHit(pos, LIGHTNING_YELLOW, YELLOW_TINT, scale, LIGHTNING_SPARK_YELLOW, 1f);
        else if (e != null)
            e.Play(pos);
    }

    // (2026-12-20 사용자) 용사 번개(뢰 코어) = 전디 노란 적중의 파란색판
    public static readonly Color LIGHTNING_BLUE = new Color(0.45f, 0.78f, 1f, 1f);
    public static readonly Color LIGHTNING_SPARK_BLUE = new Color(0.25f, 0.6f, 1f, 1f);
    public static void PlayBlueHit(Vector2 pos, float scale)
    {
        if (EffectManager.Instance == null)
            return;
        Effect e = EffectManager.Instance.GetEffect(EffectType.Hit);
        if (e is HitEffect hit)
            hit.PlayHit(pos, LIGHTNING_BLUE, YELLOW_TINT, scale, LIGHTNING_SPARK_BLUE, 1f);
        else if (e != null)
            e.Play(pos);
    }

    static Color GetColor(AttackType type)
    {
        if (colorCache.TryGetValue(type, out Color c))
            return c;
        if (!ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(type), out c))
            c = Color.white;
        colorCache[type] = c;
        return c;
    }
}
