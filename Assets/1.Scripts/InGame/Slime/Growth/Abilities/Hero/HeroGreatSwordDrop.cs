using UnityEngine;

// (2026-11-25) 기사 "심판의 대검": 누른 곳에 경고 원 → 대검이 위에서 떨어져 꽂힘 → 착탄(KnightHero.GreatswordImpact) → 잠깐 남았다 사라짐
// (2026-12-02) 착탄 후 STAY_TIME초 동안 흐려지며 사라짐 (꽂혀 남아 둔화하던 것 삭제)
// (2026-12-13 사용자) 착탄 후 남는 시간 = 스턴 시간(KnightHero.GreatswordStunDuration, 강화 반영) → 스턴이 끝날 때 같이 사라짐. 끝 FADE_TIME초만 흐려짐
// (2026-12-20 사용자) 꽂히는 느낌 강화 + 프리팹화 (3.Prefabs/Hero/Skill/Knight/GreatswordDrop, KnightGreatswordSkill.dropPrefab)
//   떨어지는 동안: 칼이 세로로 늘어남 + 그림자가 점점 커짐
//   꽂힐 때: 칼이 더 깊이 박혔다 살짝 올라옴 + 납작해졌다 돌아옴 + 칼끝 기준으로 흔들리다 멈춤 + 땅 갈라짐(Crack) 튀어나옴 + 이펙트(impactEffects)
//   프리팹 구조: 루트(이 컴포넌트) / Shadow · Crack(UnderDefault) / Sword(칼끝 = 위치, 늘어남·흔들림 기준) / Sword/Sprite(그림, 칼끝이 Sword 위치에 오게)
//   크기는 프리팹 = designRadius 기준 → 실제 반경(강화·룬 반영) 비율만큼 Shadow·Crack·Sword 크기를 키움
//   떨어지는 높이·가속·색 = 스킬 프리팹(KnightGreatswordSkill), 여기 값 = 연출만. 프리팹이 없으면 코드로 같은 구조를 만듦
// (2026-12-20 사용자) SwordPivot(Sword 하위)이 있으면 그 점 기준으로 칼이 움직이고(늘어남·납작·흔들림), 그 점이 Crack 위치에 꽂힘
//   꽂히자마자 Crack이 아주 빠르게 퍼지고(crackSpreadTime) ImpactFx(먼지 파티클, Tools/Hero/Add Greatsword Dust)가 Crack 위치에서 켜짐
public class HeroGreatSwordDrop : MonoBehaviour
{
    [Header("연결 (프리팹 안, 비우면 그 연출만 생략)")]
    [Tooltip("칼끝 위치 = 이 Transform 위치. 늘어남·납작·흔들림이 여기 적용")] public Transform sword;
    [Tooltip("칼이 움직이는 기준점 (Sword 하위, 칼 그림은 이 아래). 이 점이 Crack 위치에 꽂힘. 비우면 Sword 위치 = 칼끝")] public Transform swordPivot;
    [Tooltip("칼 그림 (Sword 하위). 그림이 비어 있으면 스킬 프리팹의 greatswordSprite")] public SpriteRenderer swordSprite;
    [Tooltip("착탄 때 나타나는 땅 갈라짐 (UnderDefault)")] public SpriteRenderer crack;
    [Tooltip("떨어지는 동안 커지는 그림자 (UnderDefault)")] public SpriteRenderer shadow;
    [Tooltip("착탄 때 켜지는 오브젝트 (파티클 등을 넣어 두면 착탄 때 켜짐, 처음엔 꺼 둠)")] public GameObject impactFxRoot;

    [Header("크기")]
    [Tooltip("프리팹 그림을 맞춘 기준 반경. 실제 반경 / 이 값만큼 Shadow·Crack·Sword 크기 조절")] public float designRadius = 1.725f;
    [Tooltip("SwordPivot이 없을 때: 꽂힌 뒤 칼끝 높이 (반경 배율, 음수 = 목표 지점보다 아래)")] public float tipRestHeight = -0.15f;
    [Tooltip("SwordPivot이 있을 때: 꽂힌 뒤 Pivot 높이 (Crack 위치 기준, 반경 배율. 0 = 딱 Crack 위치)")] public float pivotRestHeight = 0f;

    [Header("떨어지는 동안")]
    [Tooltip("땅에 닿기 직전 세로 늘어남 (1 = 없음)")] public float fallStretch = 1.35f;
    [Tooltip("그림자 처음 크기 (1 = 다 큰 크기)")] public float shadowStartScale = 0.25f;
    [Tooltip("그림자 최대 불투명도")] [Range(0f, 1f)] public float shadowAlpha = 0.45f;
    [Tooltip("착탄 뒤 그림자가 사라지는 시간(초)")] public float shadowFadeTime = 0.12f;

    [Header("꽂힐 때")]
    [Tooltip("더 깊이 박히는 거리 (반경 배율)")] public float sinkDepth = 0.18f;
    [Tooltip("박히는 데 걸리는 시간(초)")] public float sinkTime = 0.04f;
    [Tooltip("박혔다 다시 올라오는 시간(초)")] public float reboundTime = 0.14f;
    [Tooltip("납작해질 때 가로 배율")] public float squashX = 1.25f;
    [Tooltip("납작해질 때 세로 배율")] public float squashY = 0.75f;
    [Tooltip("납작함이 돌아오는 속도 (클수록 빨리)")] public float squashRecover = 14f;
    [Tooltip("흔들림 최대 각도(도)")] public float wobbleAngle = 7f;
    [Tooltip("흔들림 횟수(초당)")] public float wobbleFreq = 9f;
    [Tooltip("흔들림이 줄어드는 속도 (클수록 빨리 멈춤)")] public float wobbleDecay = 6f;
    [Tooltip("땅 갈라짐 처음 크기 (꽂히는 순간)")] public float crackStartScale = 0.05f;
    [Tooltip("땅 갈라짐이 최대 크기까지 퍼지는 시간(초, 작을수록 빠름)")] public float crackSpreadTime = 0.05f;
    [Tooltip("땅 갈라짐 최대 배율 (퍼진 직전 살짝 넘침)")] public float crackPunch = 1.12f;
    [Tooltip("최대 크기에서 제 크기로 돌아오는 시간(초)")] public float crackPunchTime = 0.12f;
    [Tooltip("땅 갈라짐 방향 랜덤")] public bool crackRandomRotation = true;
    [Tooltip("착탄 이펙트 (EffectManager, 위치 = 목표 지점)")]
    public EffectType[] impactEffects = { EffectType.RobExplosion, EffectType.Explosion, EffectType.StoneBreak };
    [Tooltip("착탄 이펙트 크기 (반경 비율과 곱함)")] public float impactEffectScale = 1f;
    [Tooltip("착탄 원 퍼짐")] public bool playRing = true;
    public Color ringColor = new Color(1f, 0.9f, 0.6f, 0.9f);
    public float ringTime = 0.4f;

    [Header("사라질 때")]
    [Tooltip("남는 시간 끝에서 흐려지는 시간(초)")] public float fadeTime = 0.3f;

    // 스킬 프리팹 값 (KnightGreatswordSkill)
    float fallHeight = 12f;
    float fallPower = 2.6f; // 위치 = 높이 × (1 - k^POWER): 처음엔 천천히, 땅에 가까울수록 빨라짐
    float stayTime = 0.5f;
    Color areaColor = new Color(0.55f, 0.8f, 1f, 0.6f);
    Color warnColor = new Color(1f, 0.35f, 0.25f, 0.8f);

    KnightHero owner;
    Vector2 target;
    float radius, fallTime, t, slowTimer, sizeMul = 1f;
    bool impacted;
    LineRenderer warn;
    Transform mover; // 움직이는 Transform = swordPivot ?? sword
    Vector3 swordScale = Vector3.one, crackScale = Vector3.one, shadowScale = Vector3.one;
    Color swordColor = Color.white, crackColor = Color.white, shadowColor = Color.black;

    public static HeroGreatSwordDrop Spawn(KnightHero owner, Vector2 pos, float radius, float fallTime, Sprite sprite)
    {
        KnightGreatswordSkill cfg = owner != null ? owner.greatswordSkill : null;
        HeroGreatSwordDrop d;
        if (cfg != null && cfg.dropPrefab != null)
            d = Instantiate(cfg.dropPrefab, pos, Quaternion.identity);
        else
        {
            var go = new GameObject("HeroGreatSword");
            go.transform.position = pos;
            d = go.AddComponent<HeroGreatSwordDrop>();
            d.BuildDefaultParts(sprite, null, null);
        }
        d.name = "HeroGreatSword";
        d.owner = owner;
        d.target = pos;
        d.radius = radius;
        d.fallTime = Mathf.Max(0.05f, fallTime);
        if (cfg != null)
        {
            d.fallHeight = cfg.fallHeight;
            d.fallPower = cfg.fallPower;
            d.stayTime = Mathf.Max(0.01f, cfg.stayTime); // 스턴 시간을 모를 때만 (아래에서 스턴 시간으로 덮음)
            d.areaColor = cfg.areaColor;
            d.warnColor = cfg.warnColor;
        }
        if (owner != null && owner.GreatswordStunDuration > 0f)
            d.stayTime = owner.GreatswordStunDuration;
        if (d.swordSprite != null && d.swordSprite.sprite == null)
            d.swordSprite.sprite = sprite;
        d.Init();
        return d;
    }

    // 프리팹 기본 구조 (에디터 빌더 GreatswordDropBuilder · 프리팹이 없을 때 공용)
    public void BuildDefaultParts(Sprite swordImage, Sprite crackImage, Sprite shadowImage)
    {
        if (shadowImage != null)
        {
            shadow = MakeSprite("Shadow", shadowImage, new Color(0f, 0f, 0f, 1f), "UnderDefault", 0);
            float s = designRadius * 1.0f / Mathf.Max(0.01f, Mathf.Max(shadowImage.bounds.size.x, shadowImage.bounds.size.y));
            shadow.transform.localScale = new Vector3(s, s * 0.5f, 1f);
        }
        if (crackImage != null)
        {
            crack = MakeSprite("Crack", crackImage, new Color(0.85f, 0.78f, 0.7f, 1f), "UnderDefault", 1);
            float s = designRadius * 1.4f / Mathf.Max(0.01f, Mathf.Max(crackImage.bounds.size.x, crackImage.bounds.size.y));
            crack.transform.localScale = new Vector3(s, s * 0.75f, 1f);
        }

        sword = new GameObject("Sword").transform;
        sword.SetParent(transform, false);
        if (swordImage != null)
        {
            swordSprite = MakeSprite("Sprite", swordImage, Color.white, HeroSkillVisual.SORTING_LAYER, HeroSkillVisual.SORTING_ORDER + 1);
            Transform img = swordSprite.transform;
            img.SetParent(sword, false);
            img.localRotation = Quaternion.Euler(0, 0, -90f); // 칼끝이 아래 (그림은 칼끝이 오른쪽)
            Bounds b = swordImage.bounds;
            float s = designRadius * 1.6f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
            img.localScale = Vector3.one * s;
            // 칼끝(그림 오른쪽 끝)이 Sword 위치에 오게: 회전 -90 → (x, y) → (y, -x)
            img.localPosition = new Vector3(-b.center.y * s, b.max.x * s, 0f);
        }
    }

    SpriteRenderer MakeSprite(string n, Sprite s, Color c, string layer, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = c;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    void Init()
    {
        sizeMul = radius / Mathf.Max(0.01f, designRadius);
        if (swordPivot != null)
        {
            mover = swordPivot;
            if (sword != null && sword != swordPivot)
                sword.localScale *= sizeMul; // Pivot 위치·그림 크기가 같이 커지게 부모를 키움
            swordScale = swordPivot.localScale;
        }
        else if (sword != null)
        {
            mover = sword;
            swordScale = sword.localScale * sizeMul;
        }
        if (swordSprite != null) swordColor = swordSprite.color;
        if (crack != null)
        {
            crackScale = crack.transform.localScale * sizeMul;
            crackColor = crack.color;
            crack.gameObject.SetActive(false);
            if (crackRandomRotation)
                crack.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        }
        if (shadow != null)
        {
            shadowScale = shadow.transform.localScale * sizeMul;
            shadowColor = shadow.color;
        }
        if (impactFxRoot != null)
        {
            impactFxRoot.SetActive(false);
            impactFxRoot.transform.localScale *= sizeMul;
        }

        warn = HeroSkillVisual.CreateLine("Warn", warnColor, 0.07f, true, transform);
        HeroSkillVisual.SetCircle(warn, target, radius);
        UpdateFall(0f);
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        t += Time.deltaTime;
        if (!impacted)
        {
            float k = Mathf.Clamp01(t / fallTime);
            UpdateFall(k);
            HeroSkillVisual.SetAlpha(warn, warnColor, 0.5f + 0.5f * Mathf.PingPong(t * 8f, 1f));
            if (k >= 1f)
                Impact();
            return;
        }
        // (2026-12-15 사용자) 꽂혀 있는 동안 범위 안 적 슬로우
        slowTimer -= Time.deltaTime;
        if (slowTimer <= 0f && owner != null && owner.greatswordSkill != null)
        {
            slowTimer = Mathf.Max(0.05f, owner.greatswordSkill.areaSlowTick);
            owner.GreatswordAreaSlow(target, radius);
        }
        UpdateStuck(t);
        if (t >= stayTime)
            Destroy(gameObject);
    }

    float RestY => radius * (swordPivot != null ? pivotRestHeight : tipRestHeight);
    // 꽂히는 지점 (월드) = Crack 위치 (없으면 목표 지점)
    Vector3 Landing => crack != null ? crack.transform.position : transform.position;

    void PlaceMover(float y)
    {
        Vector3 p = Landing;
        p.y += y;
        p.z = mover.position.z;
        mover.position = p;
    }

    void UpdateFall(float k)
    {
        float e = Mathf.Pow(k, fallPower);
        if (mover != null)
        {
            PlaceMover(Mathf.Lerp(fallHeight, RestY, e));
            float st = Mathf.Lerp(1f, fallStretch, e);
            mover.localScale = Vector3.Scale(swordScale, new Vector3(1f / Mathf.Sqrt(Mathf.Max(0.01f, st)), st, 1f));
            mover.localRotation = Quaternion.identity;
        }
        if (shadow != null)
        {
            shadow.transform.localScale = shadowScale * Mathf.Lerp(shadowStartScale, 1f, e);
            SetAlpha(shadow, shadowColor, shadowAlpha * Mathf.Lerp(0.2f, 1f, e));
        }
    }

    void Impact()
    {
        impacted = true;
        t = 0f;
        if (owner != null)
            owner.GreatswordImpact(target);
        Vector2 land = Landing;
        if (EffectManager.Instance != null && impactEffects != null)
            foreach (EffectType fx in impactEffects)
                EffectManager.Instance.Play(fx, land, impactEffectScale * sizeMul);
        KnightGreatswordSkill cfg = owner != null ? owner.greatswordSkill : null;
        if (cfg != null && cfg.impactFxPrefab != null) // (2026-12-22 사용자) 착탄 강화 이펙트 (EffectMaker에서 고름)
        {
            GameObject fx = Instantiate(cfg.impactFxPrefab, (Vector3)land, Quaternion.identity);
            fx.transform.localScale *= sizeMul;
            Destroy(fx, Mathf.Max(0.1f, cfg.impactFxLife));
        }
        if (playRing)
            HeroSkillVisual.PlayRing(target, radius, ringColor, ringTime, 0.12f);
        if (crack != null)
            crack.gameObject.SetActive(true);
        if (impactFxRoot != null)
        {
            Vector3 fp = Landing;
            fp.z = impactFxRoot.transform.position.z;
            impactFxRoot.transform.position = fp;
            impactFxRoot.SetActive(true); // 하위 파티클(playOnAwake)이 이때 재생
        }
        warn.startColor = warn.endColor = areaColor;
        UpdateStuck(0f);
    }

    void UpdateStuck(float time)
    {
        // 스턴 동안 그대로 꽂혀 있다가 마지막 fadeTime초에 흐려짐
        float ft = Mathf.Min(fadeTime, stayTime);
        float fade = ft <= 0f ? 1f : 1f - Mathf.Clamp01((time - (stayTime - ft)) / ft);
        HeroSkillVisual.SetAlpha(warn, areaColor, fade * (0.75f + 0.25f * Mathf.PingPong(time * 2f, 1f)));

        if (mover != null)
        {
            // 박힘: sinkTime 동안 내려갔다 reboundTime 동안 돌아옴
            float sink = time < sinkTime
                ? (sinkTime <= 0f ? 1f : time / sinkTime)
                : Mathf.Exp(-(time - sinkTime) / Mathf.Max(0.01f, reboundTime) * 3f);
            PlaceMover(RestY - radius * sinkDepth * sink);
            float sq = Mathf.Exp(-time * squashRecover);
            mover.localScale = Vector3.Scale(swordScale, new Vector3(Mathf.Lerp(1f, squashX, sq), Mathf.Lerp(1f, squashY, sq), 1f));
            float wob = wobbleAngle * Mathf.Exp(-time * wobbleDecay) * Mathf.Sin(time * wobbleFreq * Mathf.PI * 2f);
            mover.localRotation = Quaternion.Euler(0f, 0f, wob);
        }
        if (swordSprite != null)
            SetAlpha(swordSprite, swordColor, swordColor.a * fade);
        if (crack != null)
        {
            // 꽂히자마자 crackSpreadTime 동안 확 퍼짐(감속) → crackPunchTime 동안 제 크기로
            float punch;
            if (time < crackSpreadTime)
            {
                float a = time / crackSpreadTime;
                punch = Mathf.Lerp(crackStartScale, crackPunch, 1f - (1f - a) * (1f - a));
            }
            else
                punch = crackPunchTime <= 0f ? 1f : Mathf.Lerp(crackPunch, 1f, Mathf.Clamp01((time - crackSpreadTime) / crackPunchTime));
            crack.transform.localScale = crackScale * punch;
            SetAlpha(crack, crackColor, crackColor.a * fade);
        }
        if (shadow != null)
        {
            float sf = shadowFadeTime <= 0f ? 0f : 1f - Mathf.Clamp01(time / shadowFadeTime);
            SetAlpha(shadow, shadowColor, shadowAlpha * sf);
        }
    }

    static void SetAlpha(SpriteRenderer sr, Color c, float a)
    {
        c.a = a;
        sr.color = c;
    }
}
