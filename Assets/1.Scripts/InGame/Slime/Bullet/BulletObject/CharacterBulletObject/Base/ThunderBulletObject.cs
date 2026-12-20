using UnityEngine;
using System.Collections;
using System.Linq;

// 천둥 슬라임 낙뢰: 날아가지 않고 발사 방향의 첫 적 위치에 떨어져 주변 범위 피해
// (2026-12-04) 즉시 적중: 발사한 그 프레임의 LateUpdate에서 피해 (OnFired에서 타일 효과가 붙은 뒤, 이전 = 0.1초 뒤)
public class ThunderBulletObject : AllyBulletObject
{
    ThunderBulletSpec thunderBulletSpec;

    bool pendingStrike;
    Transform strikeTarget;
    Vector2 strikeFallbackPos;
    const float SHOW_DURATION = 0.15f; // 낙뢰 표시 유지 시간
    // (2026-12-05 사용자) 공격이 잘 보이게: 낙뢰 이펙트 1.5배 + 범위(스플래시) 고리
    // (2026-12-05 사용자) 낙뢰 이펙트 = 이전(1.5배)의 70% 크기 + 파란색 (Resources/Effect/ThunderBlue·ThunderBlueExplosion, 모양은 그대로)
    const float SIZE_MUL = 0.7f;
    const float EFFECT_SCALE = 1.5f * SIZE_MUL;
    const float BOLT_GROW_PER_RADIUS = 0.5f; // (2026-12-12 사용자) 범위 1 늘 때마다 번개 50% 커짐
    static readonly Color SPLASH_COLOR = new Color(0.4f, 0.7f, 1f, 0.9f);
    static readonly Color SPLASH_COLOR_OUTER = new Color(0.75f, 0.9f, 1f, 0.7f);

    public override void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        base.SetBullet(bullet, allyUnit);
        thunderBulletSpec = bullet as ThunderBulletSpec;
    }

    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage); // 발사 정보 저장 (연발 타일이 같은 탄을 다시 쏠 때 사용)
        strikeTarget = FindStrikeTarget(shootPos, dir);
        strikeFallbackPos = shootPos + dir * thunderBulletSpec.maxDistance;
        pendingStrike = true;
    }

    // 이동/수명 처리 없음 (낙뢰 후 Release)
    public override void Update()
    {
    }

    void LateUpdate()
    {
        if (!pendingStrike)
            return;
        pendingStrike = false;
        Strike(strikeTarget, strikeFallbackPos);
        StartCoroutine(ReleaseAfterShow());
    }

    void OnDisable() => pendingStrike = false;

    IEnumerator ReleaseAfterShow()
    {
        yield return new WaitForSeconds(SHOW_DURATION);
        Release();
    }

    // 발사 방향으로 사거리 안 첫 적
    Transform FindStrikeTarget(Vector2 origin, Vector2 dir)
    {
        RaycastHit2D hit = Physics2D.Raycast(origin, dir, thunderBulletSpec.maxDistance, thunderBulletSpec.hitLayerMask);
        return hit ? hit.collider.transform : null;
    }

    void Strike(Transform target, Vector2 fallbackPos)
    {
        // 타겟 위치에 떨어짐 (없으면 사거리 끝)
        Vector2 strikePos = target != null && target.gameObject.activeInHierarchy ? (Vector2)target.position : fallbackPos;
        transform.position = strikePos;
        // (2026-12-12 사용자) 범위(strikeRadiuses)가 넓어지는 만큼 번개도 조금씩 커짐: 범위 1 = 그대로, 범위 +0.1마다 ×(+BOLT_GROW_PER_RADIUS×0.1) (1.8 → 1.4배)
        float r = thunderBulletSpec.strikeRadius;
        PlayStrikeFx(strikePos, r);
        SoundManager.Play(SFXType.Thunder);

        IHittable[] targets = Physics2D.OverlapCircleAll(strikePos, thunderBulletSpec.strikeRadius, thunderBulletSpec.hitLayerMask)
            .Select(c => c.GetComponent<IHittable>())
            .Where(h => h != null)
            .OrderBy(h => Vector2.Distance(strikePos, h.Transform.position))
            .Take(thunderBulletSpec.maxHitCount)
            .ToArray();

        foreach (IHittable hit in targets)
        {
            // (2026-12-12 사용자) 번개는 떨어진 자리 1개만 (이전: 맞은 적마다 번개) → 범위 피해는 가운데 폭발(PlaySplashFx)로 표시

            float finalDamage = damage * damageMultiplier;
            for (int j = 0; j < forces.Count; j++)
                finalDamage += forces[j].GetMultiDamage(this, hit, default, direction);
            if (finalDamage < 1f)
                finalDamage = 1f;

            // Init은 하지 않음: OnFired에서 넣은 타일 효과(치명타, 만능, 거인 사냥 등)가 지워짐
            allyUnit.AccumulateDamage(finalDamage);
            allyUnitDamageData.damage = finalDamage;
            hit.TakeDamage(allyUnitDamageData);

            // 적중 후 효과 (타일의 둔화/스턴/처치 코인 등). 범위 피해라 Release 여부는 무시
            foreach (var b in behaviors)
                b.OnHit(this, hit, default, direction);
        }
    }

    // 스플래시 범위 표시: 퍼지는 파란 고리 2개(굵은 것 빠르게 + 얇은 것 바깥까지) + 가운데 작은 폭발 (모두 SIZE_MUL 크기)
    // (2026-12-09 사용자) 번개 떨어지는 자리 = 공용 폭발형 스플래시(CommonSplash) 파란색 크기 0.4 (이전: 고리 2개 + ThunderBlueExplosion)
    // (2026-12-12 사용자) 크랙: 폭발 크기 = 범위(strikeRadius)에 비례 (범위 1 = 0.4, 머지 레벨로 범위가 커지면 폭발도 커짐) → 폭발로 스플래시 범위가 보이게
    public const float SPLASH_FX_SCALE = 0.4f; // 아크 등 다른 곳 기준값
    const float SPLASH_FX_SCALE_PER_RADIUS = 0.4f;
    public static readonly Color SPLASH_FX_COLOR = new Color(0.35f, 0.65f, 1f, 1f);

    // (2026-12-20 사용자) 크랙 번개 떨어지는 모양 (번개 + 폭발, 소리 없음) — 용사 코어 낙뢰·뇌신도 같은 모양으로 씀
    //   boltMul = 떨어지는 번개만 키움 (폭발은 범위 그대로)
    public static void PlayStrikeFx(Vector2 pos, float radius, float boltMul = 1f)
    {
        if (EffectManager.Instance == null)
            return;
        EffectManager.Instance.Play(EffectType.ThunderBlue, pos, boltMul * EFFECT_SCALE * (1f + Mathf.Max(0f, radius - 1f) * BOLT_GROW_PER_RADIUS));
        PlaySplashFx(pos, radius); // 폭발 = 범위에 비례 (범위 1 = 0.4)
    }

    static void PlaySplashFx(Vector2 pos, float radius)
    {
        EffectManager.Instance.Play(EffectType.CommonSplash, pos, SPLASH_FX_SCALE_PER_RADIUS * Mathf.Max(0.5f, radius), SPLASH_FX_COLOR);
    }
}
