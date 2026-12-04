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

    public static void OnHit(Enemy enemy, DamageData damage, float dealt)
    {
        if (!enabled || enemy == null || damage == null || dealt <= 0f || EffectManager.Instance == null)
            return;
        if (frame != Time.frameCount)
        {
            frame = Time.frameCount;
            hitCount = 0;
            bigCount = 0;
        }

        float now = Time.time;
        bool direct = damage is AllyUnitDamageData;
        bool crit = damage is AllyUnitDamageData ad && ad.lastHitCrit;
        bool bigEnemy = enemy.enemyType != EnemyType.Normal;
        float hpRatio = enemy.MaxHp > 0 ? dealt / enemy.MaxHp : 0f;
        bool bigHit = direct && (crit || hpRatio >= BIG_HIT_HP_RATIO);

        Vector2 pos = (Vector2)enemy.HitPosition + Random.insideUnitCircle * JITTER;

        // 큰 한 방(치명타·큰 피해): 작은 폭발 추가
        if (bigHit && bigCount < MAX_BIG_PER_FRAME && now - enemy.lastBigHitFxTime >= BIG_INTERVAL)
        {
            enemy.lastBigHitFxTime = now;
            bigCount++;
            EffectManager.Instance.Play(EffectType.SmallExplosion, pos);
        }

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
