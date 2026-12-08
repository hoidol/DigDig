using UnityEngine;

// (2026-12-05 사용자) 속박(RootEffect, 잎새) 표시 = 적 발밑에서 덩굴 몇 가닥이 살짝 자라 올라와 흔들림 (이전: 발밑 초록 고리 SlowFeetView)
// 덩굴 = 코드로 그리는 LineRenderer (아래 굵고 위로 가늘게 + 살짝 휨). 몸 앞 가닥 = OverDefault, 뒤 가닥 = UnderDefault → 감싸는 느낌
// 켜질 때마다 GROW_TIME 동안 자라 오름 → 이후 살랑살랑. 적 프리팹에 "Root" 표시가 있으면 그걸 씀 (StatusEffectHandler)
public class RootVineView : StatusEffectView
{
    public static readonly Color VINE_COLOR = new Color(0.35f, 0.78f, 0.25f, 1f);
    public static readonly Color VINE_DARK = new Color(0.16f, 0.45f, 0.12f, 1f);
    public const string EFFECT_RESOURCE = "Effect/RootVineEffect";
    const int STRANDS = 5;
    const int POINTS = 8;
    const float GROW_TIME = 0.25f;
    const float RADIUS = 0.32f;      // 발밑 둘레
    const float FLATTEN = 0.38f;     // 바닥 타원 세로 비율
    const float HEIGHT = 0.45f;      // 덩굴 높이 (몸 아래쪽이 살짝 덮일 정도)
    const float WIDTH = 0.07f;

    class Strand
    {
        public LineRenderer lr;
        public Vector2 root;
        public float height, bend, phase;
    }
    Strand[] strands;
    float t;

    public static RootVineView Create(Transform enemyRoot, string key)
    {
        var go = new GameObject(key + "VineView");
        go.transform.SetParent(enemyRoot, false);
        var view = go.AddComponent<RootVineView>();
        view.effectKey = key;
        // (2026-12-08 사용자) EffectMaker로 고른 속박 이펙트(Resources/Effect/RootVineEffect, 넝쿨 그림 + 가시 반짝)가 있으면 그걸 씀
        GameObject fx = Resources.Load<GameObject>(EFFECT_RESOURCE);
        if (fx != null)
            Instantiate(fx, go.transform, false);
        else
            view.Build();
        view.PlaceAtFeet(enemyRoot);
        go.SetActive(false);
        return view;
    }

    void Build()
    {
        strands = new Strand[STRANDS];
        for (int i = 0; i < STRANDS; i++)
        {
            // 둘레에 고르게 + 살짝 흔들어서. 아래쪽(앞) 반원 = 몸 앞, 위쪽(뒤) = 몸 뒤
            float a = (i + 0.5f) / STRANDS * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
            Vector2 root = new Vector2(Mathf.Cos(a) * RADIUS, Mathf.Sin(a) * RADIUS * FLATTEN);
            bool front = root.y < 0f;
            var go = new GameObject("Vine" + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = HeroSkillVisual.Mat;
            lr.useWorldSpace = false;
            lr.positionCount = POINTS;
            lr.numCapVertices = 2;
            lr.widthMultiplier = WIDTH;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
            lr.colorGradient = MakeGradient();
            lr.sortingLayerName = front ? HeroSkillVisual.SORTING_LAYER : SlowFeetView.FEET_SORTING_LAYER;
            lr.sortingOrder = front ? 0 : 1;
            strands[i] = new Strand
            {
                lr = lr,
                root = root,
                height = HEIGHT * Random.Range(0.75f, 1.1f),
                bend = Random.Range(-0.18f, 0.18f) + (root.x > 0f ? 0.08f : -0.08f), // 바깥으로 살짝 휨
                phase = Random.Range(0f, Mathf.PI * 2f),
            };
        }
    }

    static Gradient MakeGradient()
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(VINE_DARK, 0f), new GradientColorKey(VINE_COLOR, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    // 발밑 = 몸 그림 아래 끝 (SlowFeetView와 같은 기준)
    void PlaceAtFeet(Transform enemyRoot)
    {
        SpriteRenderer body = null;
        foreach (var sr in enemyRoot.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.sprite != null && (body == null || sr.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude))
                body = sr;
        float y = body != null ? body.bounds.min.y - enemyRoot.position.y + 0.08f : -0.3f;
        transform.localPosition = new Vector3(0f, y / Mathf.Max(0.0001f, enemyRoot.lossyScale.y), 0f);
    }

    public override void Play()
    {
        bool wasActive = gameObject.activeSelf;
        base.Play();
        if (!wasActive)
            t = 0f; // 새로 걸릴 때만 다시 자라 오름 (속박 갱신 땐 그대로)
        Tick();
    }

    void Update()
    {
        t += Time.deltaTime;
        Tick();
    }

    void Tick()
    {
        if (strands == null)
            return;
        float grow = Mathf.Clamp01(t / GROW_TIME);
        grow = 1f - (1f - grow) * (1f - grow); // 빠르게 솟았다 천천히 멈춤
        for (int i = 0; i < strands.Length; i++)
        {
            Strand s = strands[i];
            float sway = Mathf.Sin(t * 3f + s.phase) * 0.05f;
            float h = s.height * grow;
            for (int k = 0; k < POINTS; k++)
            {
                float u = k / (POINTS - 1f);
                float x = s.root.x + (s.bend + sway) * u * u + Mathf.Sin(u * Mathf.PI * 2f + s.phase) * 0.025f * u;
                float y = s.root.y + h * u;
                s.lr.SetPosition(k, new Vector3(x, y, 0f));
            }
        }
    }
}
