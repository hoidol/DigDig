using UnityEngine;

// (2026-11-25) 둔화 표시: 적 발밑에 납작한 노란색 고리가 천천히 출렁임 (얼음 표시 X)
// 적 프리팹(StatusEffect 하위)에 effectKey "Slow"인 표시가 없으면 StatusEffectHandler.Init이 실행 중에 이걸 붙임
// → 프리팹에 "Slow" 표시를 직접 만들면 그쪽을 씀 (모양 교체는 프리팹에서)
// (2026-12-05 사용자) 둔화 = 고리 대신 소용돌이 그림(Resources/Icons/Stat/Stun)이 발밑에 눕혀져 빙글빙글 (노란색)
//   속박(RootEffect, 초록)은 고리 그대로 → 둘이 겹쳐도 구분됨
public class SlowFeetView : StatusEffectView
{
    public const string SPIRAL_SPRITE_PATH = "Icons/Stat/Stun";
    const float SPIRAL_SIZE = 0.8f;       // 소용돌이 지름 (월드)
    const float SPIRAL_SPIN_SPEED = 240f; // 초당 회전 (도)
    Transform spiral;
    SpriteRenderer spiralRenderer;
    public static readonly Color COLOR = new Color(1f, 0.85f, 0.25f, 0.9f);
    const int SEGMENTS = 32;
    const float RADIUS = 0.42f;
    const float FLATTEN = 0.38f;

    LineRenderer outer, inner;
    float t;
    Color color = COLOR;

    // (2026-12-02) key·색을 바꿔 다른 발밑 표시에도 씀 (속박 RootEffect = 초록 고리)
    public static SlowFeetView Create(Transform enemyRoot) => Create(enemyRoot, SlowEffect.EFFECT_KEY, COLOR, true);

    // (2026-12-09 사용자 확정) 모든 둔화 표시 = 프리팹 Resources/Effect/SlowDisplay (아래 꺾쇠가 떨어짐 + 발밑 작은 소용돌이가 천천히 돎)
    //   프리팹이 없으면 예전 노란 소용돌이. 모양·크기·색은 프리팹에서
    public const string DISPLAY_PREFAB_PATH = "Effect/SlowDisplay";
    static GameObject displayPrefab;
    static bool displayLoaded;
    GameObject display;

    public static SlowFeetView Create(Transform enemyRoot, string key, Color color, bool useSpiral = false)
    {
        var go = new GameObject(key + "FeetView");
        go.transform.SetParent(enemyRoot, false);
        var view = go.AddComponent<SlowFeetView>();
        view.effectKey = key;
        view.color = color;
        if (useSpiral && !displayLoaded)
        {
            displayLoaded = true;
            displayPrefab = Resources.Load<GameObject>(DISPLAY_PREFAB_PATH);
        }
        Sprite spiralSprite = useSpiral && displayPrefab == null ? Resources.Load<Sprite>(SPIRAL_SPRITE_PATH) : null;
        if (useSpiral && displayPrefab != null)
            view.display = Instantiate(displayPrefab, go.transform, false);
        else if (spiralSprite != null)
            view.CreateSpiral(spiralSprite);
        else
        {
            view.outer = NewRing("Outer", go.transform, 0.07f, color);
            view.inner = NewRing("Inner", go.transform, 0.04f, color);
        }
        view.PlaceAtFeet(enemyRoot);
        go.SetActive(false);
        return view;
    }

    // 납작한 부모(세로 FLATTEN) 아래에서 그림이 z축으로 돌면 바닥에 눕힌 소용돌이가 도는 것처럼 보임
    void CreateSpiral(Sprite sprite)
    {
        var floor = new GameObject("SpiralFloor").transform;
        floor.SetParent(transform, false);
        floor.localScale = new Vector3(1f, FLATTEN + 0.12f, 1f);
        spiral = new GameObject("Spiral").transform;
        spiral.SetParent(floor, false);
        float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        spiral.localScale = Vector3.one * (size > 0f ? SPIRAL_SIZE / size : 1f);
        spiralRenderer = spiral.gameObject.AddComponent<SpriteRenderer>();
        spiralRenderer.sprite = sprite;
        spiralRenderer.color = color;
    }

    static LineRenderer NewRing(string name, Transform parent, float width, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = HeroSkillVisual.Mat;
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = SEGMENTS;
        lr.widthMultiplier = width;
        lr.startColor = lr.endColor = color;
        lr.numCapVertices = 2;
        return lr;
    }

    public const string FEET_SORTING_LAYER = "UnderDefault";
    // 발밑 = 몸 그림 아래 끝
    void PlaceAtFeet(Transform enemyRoot)
    {
        SpriteRenderer body = null;
        foreach (var sr in enemyRoot.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.sprite != null && (body == null || sr.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude))
                body = sr;
        float y = body != null ? body.bounds.min.y - enemyRoot.position.y + 0.08f : -0.3f;
        transform.localPosition = new Vector3(0f, y / Mathf.Max(0.0001f, enemyRoot.lossyScale.y), 0f);
        // (2026-12-05 사용자) 발밑 표시 = UnderDefault (유닛·적보다 아래, 타일보다 위)
        if (spiralRenderer != null)
        {
            spiralRenderer.sortingLayerName = FEET_SORTING_LAYER;
            spiralRenderer.sortingOrder = 0;
        }
        foreach (var lr in new[] { outer, inner })
        {
            if (lr == null)
                continue;
            lr.sortingLayerName = FEET_SORTING_LAYER;
            lr.sortingOrder = 0;
        }
    }

    public override void Play()
    {
        base.Play();
        t = 0f;
    }

    void Update()
    {
        t += Time.deltaTime;
        if (display != null || (spiral == null && outer == null))
            return;
        if (spiral != null)
        {
            spiral.localRotation = Quaternion.Euler(0f, 0f, -t * SPIRAL_SPIN_SPEED); // 시계 방향
            float s = 1f + Mathf.Sin(t * 5f) * 0.06f;
            spiral.parent.localScale = new Vector3(s, (FLATTEN + 0.12f) * s, 1f);
            Color sc = color;
            sc.a = color.a * (0.8f + 0.2f * Mathf.Sin(t * 5f + 1f));
            spiralRenderer.color = sc;
            return;
        }
        float pulse = 1f + Mathf.Sin(t * 5f) * 0.08f;
        SetEllipse(outer, RADIUS * pulse);
        SetEllipse(inner, RADIUS * 0.6f * (2f - pulse));
        Color c = color;
        c.a = color.a * (0.7f + 0.3f * Mathf.Sin(t * 5f + 1f));
        outer.startColor = outer.endColor = c;
        c.a *= 0.6f;
        inner.startColor = inner.endColor = c;
    }

    static void SetEllipse(LineRenderer lr, float radius)
    {
        for (int i = 0; i < SEGMENTS; i++)
        {
            float a = i * Mathf.PI * 2f / SEGMENTS;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * FLATTEN, 0f));
        }
    }
}
