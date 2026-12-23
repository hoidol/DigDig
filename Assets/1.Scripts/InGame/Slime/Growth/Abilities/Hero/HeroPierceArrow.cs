using System.Collections.Generic;
using UnityEngine;

// (2026-12-15 사용자) 레인저 "매의 눈" 관통 화살: 레인저에서 정한 방향으로 곧게 날아가며 닿은 적마다 1번씩 피해 (RangerHero.EyeArrowHit)
//   maxHits명(= 1 + 관통 수)을 맞히거나 range만큼 날아가면 사라짐. 그림 = 레인저 화살 그림(가로, 화살촉 오른쪽)
// (2026-12-17 사용자) SpawnHoming = 정한 적을 따라가 그 적만 맞히는 화살 (매의 눈 순차 2연발). 적이 먼저 죽으면 마지막 자리까지 날아가 사라짐
public class HeroPierceArrow : MonoBehaviour
{
    RangerHero owner;
    Vector2 dir;
    float speed, remain, hitRadius;
    int hitsLeft;
    Enemy homingTarget;
    bool homing;
    Vector2 homingLastPos;
    readonly HashSet<Enemy> hit = new HashSet<Enemy>();

    GameObject fx; // (2026-12-22 사용자) 화살 이펙트 프리팹 (있으면 그림 대신, 맞으면 Impact)

    public static HeroPierceArrow Spawn(RangerHero owner, Vector2 pos, Vector2 dir, float speed, float range, float hitRadius, int maxHits, Sprite sprite, Color color, float scale, GameObject fxPrefab = null)
    {
        var go = new GameObject("HeroPierceArrow");
        go.transform.position = pos;
        var a = go.AddComponent<HeroPierceArrow>();
        a.owner = owner;
        a.dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        a.speed = speed;
        a.remain = range;
        a.hitRadius = hitRadius;
        a.hitsLeft = Mathf.Max(1, maxHits);
        go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(a.dir.y, a.dir.x) * Mathf.Rad2Deg);
        if (fxPrefab != null)
        {
            a.fx = FxProjectile.Attach(fxPrefab, go.transform);
            if (a.fx != null)
                a.fx.transform.localScale *= scale;
        }
        else if (sprite != null)
        {
            SpriteRenderer sr = HeroSkillVisual.CreateSprite("Arrow", sprite, Color.white);
            sr.transform.SetParent(go.transform, false);
            sr.transform.localScale = Vector3.one * scale;
        }
        else
        {
            LineRenderer lr = HeroSkillVisual.CreateLine("Arrow", color, 0.08f, false, go.transform);
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(-0.5f, 0f));
            lr.SetPosition(1, Vector3.zero);
        }
        return a;
    }

    public static HeroPierceArrow SpawnHoming(RangerHero owner, Vector2 pos, Enemy target, float speed, float hitRadius, Sprite sprite, Color color, float scale, GameObject fxPrefab = null)
    {
        Vector2 to = (Vector2)target.transform.position - pos;
        HeroPierceArrow a = Spawn(owner, pos, to, speed, float.MaxValue, hitRadius, 1, sprite, color, scale, fxPrefab);
        a.homing = true;
        a.homingTarget = target;
        a.homingLastPos = target.transform.position;
        return a;
    }

    void UpdateHoming()
    {
        if (homingTarget != null && homingTarget.CurHp > 0 && homingTarget.gameObject.activeInHierarchy)
            homingLastPos = homingTarget.transform.position;
        else
            homingTarget = null;
        Vector2 cur = transform.position;
        Vector2 to = homingLastPos - cur;
        float dist = to.magnitude;
        float step = speed * Time.deltaTime;
        if (dist > 0.0001f)
        {
            dir = to / dist;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
        if (step + hitRadius >= dist)
        {
            // (2026-12-22 사용자) 화살 이펙트가 있으면 맞은 자리에 Impact (그땐 예전 적중 그림 eyeHitPrefab은 안 씀)
            bool impact = FxProjectile.Arrive(fx, homingLastPos, homingTarget != null);
            if (impact && fx != null) // (2026-12-24 사용자) 맞는 Impact를 크게 (RangerHawkEyeSkill.eyeImpactScale)
            {
                Transform imp = fx.transform.Find(FxProjectile.IMPACT_CHILD);
                if (imp != null)
                    imp.localScale *= owner.hawkEyeSkill.eyeImpactScale;
            }
            fx = null;
            if (homingTarget != null)
                owner.EyeArrowHit(homingTarget, dir, !impact);
            Destroy(gameObject);
            return;
        }
        transform.position = cur + dir * step;
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        if (homing)
        {
            if (owner == null)
                Destroy(gameObject);
            else
                UpdateHoming();
            return;
        }
        if (owner == null || remain <= 0f || hitsLeft <= 0)
        {
            FxProjectile.Arrive(fx, transform.position, false);
            fx = null;
            Destroy(gameObject);
            return;
        }
        float step = Mathf.Min(speed * Time.deltaTime, remain);
        Vector2 pos = (Vector2)transform.position + dir * step;
        remain -= step;
        transform.position = pos;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, hitRadius))
        {
            if (hitsLeft <= 0)
                break;
            if (e == null || e.CurHp <= 0 || !hit.Add(e))
                continue;
            hitsLeft--;
            owner.EyeArrowHit(e, dir);
        }
    }
}
