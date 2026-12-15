using System.Collections.Generic;
using UnityEngine;

// (2026-12-15 사용자) 레인저 "매의 눈" 관통 화살: 레인저에서 정한 방향으로 곧게 날아가며 닿은 적마다 1번씩 피해 (RangerHero.EyeArrowHit)
//   maxHits명(= 1 + 관통 수)을 맞히거나 range만큼 날아가면 사라짐. 그림 = 레인저 화살 그림(가로, 화살촉 오른쪽)
public class HeroPierceArrow : MonoBehaviour
{
    RangerHero owner;
    Vector2 dir;
    float speed, remain, hitRadius;
    int hitsLeft;
    readonly HashSet<Enemy> hit = new HashSet<Enemy>();

    public static HeroPierceArrow Spawn(RangerHero owner, Vector2 pos, Vector2 dir, float speed, float range, float hitRadius, int maxHits, Sprite sprite, Color color, float scale)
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
        if (sprite != null)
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

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        if (owner == null || remain <= 0f || hitsLeft <= 0)
        {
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
