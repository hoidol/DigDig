using UnityEngine;

// (2026-11-25) 기사 "심판의 대검": 누른 곳에 경고 원 → 대검이 위에서 떨어져 꽂힘 → 착탄(KnightHero.GreatswordImpact) → 잠깐 남았다 사라짐
// (2026-12-02) 착탄 후 STAY_TIME초 동안 흐려지며 사라짐 (꽂혀 남아 둔화하던 것 삭제)
public class HeroGreatSwordDrop : MonoBehaviour
{
    // (2026-12-08 사용자) 3배 높은 곳(4 → 12)에서 가속 받아 빠르게 떨어짐 (떨어지는 시간 = KnightHero.greatswordFallTime 그대로 → 3배 빠름)
    // (2026-12-10) 수치 = 심판의 대검 스킬 프리팹(KnightGreatswordSkill: fallHeight·fallPower·stayTime·색)
    float FALL_HEIGHT = 12f;
    float FALL_POWER = 2.6f; // 위치 = 높이 × (1 - k^POWER): 처음엔 천천히, 땅에 가까울수록 빨라짐
    float STAY_TIME = 0.5f;
    Color AREA_COLOR = new Color(0.55f, 0.8f, 1f, 0.6f);
    Color WARN_COLOR = new Color(1f, 0.35f, 0.25f, 0.8f);

    KnightHero owner;
    Vector2 target;
    float radius, fallTime, t;
    bool impacted;
    Transform sword;
    SpriteRenderer swordSprite;
    LineRenderer warn;

    public static HeroGreatSwordDrop Spawn(KnightHero owner, Vector2 pos, float radius, float fallTime, Sprite sprite)
    {
        var go = new GameObject("HeroGreatSword");
        go.transform.position = pos;
        var d = go.AddComponent<HeroGreatSwordDrop>();
        d.owner = owner;
        d.target = pos;
        d.radius = radius;
        d.fallTime = Mathf.Max(0.05f, fallTime);
        KnightGreatswordSkill cfg = owner != null ? owner.greatswordSkill : null;
        if (cfg != null)
        {
            d.FALL_HEIGHT = cfg.fallHeight;
            d.FALL_POWER = cfg.fallPower;
            d.STAY_TIME = Mathf.Max(0.01f, cfg.stayTime);
            d.AREA_COLOR = cfg.areaColor;
            d.WARN_COLOR = cfg.warnColor;
        }

        d.warn = HeroSkillVisual.CreateLine("Warn", cfg != null ? cfg.warnColor : d.WARN_COLOR, 0.07f, true, go.transform);
        HeroSkillVisual.SetCircle(d.warn, pos, radius);

        if (sprite != null)
        {
            d.swordSprite = HeroSkillVisual.CreateSprite("Sword", sprite, Color.white);
            d.sword = d.swordSprite.transform;
            d.sword.SetParent(go.transform, false);
            d.sword.localRotation = Quaternion.Euler(0, 0, -90f); // 칼끝이 아래 (그림은 칼끝이 오른쪽)
            float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            d.sword.localScale = Vector3.one * (radius * 1.6f / Mathf.Max(0.01f, size));
        }
        else
        {
            LineRenderer lr = HeroSkillVisual.CreateLine("Sword", Color.white, 0.3f, false, go.transform);
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(0, radius * 0.1f));
            lr.SetPosition(1, new Vector3(0, radius * 1.6f));
            d.sword = lr.transform;
        }
        d.sword.localPosition = new Vector3(0, d.FALL_HEIGHT);
        return d;
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        t += Time.deltaTime;
        if (!impacted)
        {
            float k = Mathf.Clamp01(t / fallTime);
            sword.localPosition = new Vector3(0, Mathf.Lerp(FALL_HEIGHT, radius * 0.35f, Mathf.Pow(k, FALL_POWER)));
            HeroSkillVisual.SetAlpha(warn, WARN_COLOR, 0.5f + 0.5f * Mathf.PingPong(t * 8f, 1f));
            if (k >= 1f)
            {
                impacted = true;
                t = 0f;
                if (owner != null)
                    owner.GreatswordImpact(target);
                HeroSkillVisual.PlayRing(target, radius, new Color(1f, 0.9f, 0.6f, 0.9f), 0.4f, 0.12f);
                warn.startColor = warn.endColor = AREA_COLOR;
            }
            return;
        }
        float fade = 1f - Mathf.Clamp01(t / STAY_TIME);
        HeroSkillVisual.SetAlpha(warn, AREA_COLOR, fade * (0.75f + 0.25f * Mathf.PingPong(t * 2f, 1f)));
        if (swordSprite != null)
        {
            Color c = swordSprite.color;
            c.a = fade;
            swordSprite.color = c;
        }
        if (t >= STAY_TIME)
            Destroy(gameObject);
    }
}
