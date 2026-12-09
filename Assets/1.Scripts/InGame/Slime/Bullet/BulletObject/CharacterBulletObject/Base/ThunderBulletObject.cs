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
        EffectManager.Instance.Play(EffectType.ThunderBlue, strikePos, EFFECT_SCALE);
        PlaySplashFx(strikePos, thunderBulletSpec.strikeRadius);
        SoundManager.Play(SFXType.Thunder);

        IHittable[] targets = Physics2D.OverlapCircleAll(strikePos, thunderBulletSpec.strikeRadius, thunderBulletSpec.hitLayerMask)
            .Select(c => c.GetComponent<IHittable>())
            .Where(h => h != null)
            .OrderBy(h => Vector2.Distance(strikePos, h.Transform.position))
            .Take(thunderBulletSpec.maxHitCount)
            .ToArray();

        foreach (IHittable hit in targets)
        {
            EffectManager.Instance.Play(EffectType.ThunderBlue, hit.Transform.position, EFFECT_SCALE);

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
    public const float SPLASH_FX_SCALE = 0.4f;
    public static readonly Color SPLASH_FX_COLOR = new Color(0.35f, 0.65f, 1f, 1f);

    static void PlaySplashFx(Vector2 pos, float radius)
    {
        EffectManager.Instance.Play(EffectType.CommonSplash, pos, SPLASH_FX_SCALE, SPLASH_FX_COLOR);
    }
}
