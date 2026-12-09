using UnityEngine;

// (2026-12-06 사용자) 빙결(FreezeEffect = 얼음 스턴) 표시 = 어는 것처럼: 발밑부터 얼음 결정(뾰족한 조각)이 빠르게 솟아 몸 아래쪽을 감싸고
// 처음 걸릴 때 눈송이가 터짐(SnowBurst) + 결정 끝이 반짝. effectKey "Freeze"
// 결정 = 코드로 그리는 LineRenderer (아래 굵고 위로 뾰족). 몸 앞 조각 = OverDefault, 뒤 조각 = UnderDefault → 감싸는 느낌
public class FrostEncaseView : StatusEffectView
{
    public static readonly Color ICE_DEEP = new Color(0.45f, 0.75f, 1f, 0.85f);
    public static readonly Color ICE_LIGHT = new Color(0.88f, 0.97f, 1f, 0.95f);
    const int SHARDS = 9;
    const float GROW_TIME = 0.18f;
    const float RADIUS = 0.34f;     // 발밑 둘레
    const float FLATTEN = 0.4f;     // 바닥 타원 세로 비율
    const float BODY_COVER = 0.55f; // 몸 높이 대비 결정 높이
    const float WIDTH = 0.16f;
    const float BURST_SCALE = 0.8f;

    class Shard
    {
        public LineRenderer lr;
        public Vector2 root;
        public float height, lean, delay;
    }
    Shard[] shards;
    float t;
    float bodyHeight = 0.8f;

    // (2026-12-09 사용자) 속박(RootEffect) = 같은 모양을 초록 넝쿨처럼: 초록 · 끝이 연두, 가닥이 구불구불 흔들림, 눈송이 터짐 없음
    public static readonly Color VINE_DEEP = new Color(0.16f, 0.5f, 0.14f, 0.95f);
    public static readonly Color VINE_LIGHT = new Color(0.5f, 0.9f, 0.35f, 0.95f);
    const int VINE_POINTS = 8;      // 넝쿨 = 점 여러 개로 구불구불
    const float VINE_WAVE = 0.05f;  // 구불거리는 폭
    const float VINE_CLOSE = 0.75f; // (2026-12-09 사용자) 넝쿨 끝이 안쪽으로 모이는 정도 (1 = 가운데까지)
    bool vine;
    Color deep = ICE_DEEP, lightTip = ICE_LIGHT;

    public static FrostEncaseView Create(Transform enemyRoot, string key) => Create(enemyRoot, key, false);

    public static FrostEncaseView Create(Transform enemyRoot, string key, bool vine)
    {
        var go = new GameObject(key + (vine ? "VineView" : "FrostView"));
        go.transform.SetParent(enemyRoot, false);
        var view = go.AddComponent<FrostEncaseView>();
        view.effectKey = key;
        view.vine = vine;
        if (vine)
        {
            view.deep = VINE_DEEP;
            view.lightTip = VINE_LIGHT;
        }
        view.PlaceAtFeet(enemyRoot);
        view.Build();
        go.SetActive(false);
        return view;
    }

    void Build()
    {
        shards = new Shard[SHARDS];
        for (int i = 0; i < SHARDS; i++)
        {
            float a = (i + 0.5f) / SHARDS * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            Vector2 root = new Vector2(Mathf.Cos(a) * RADIUS, Mathf.Sin(a) * RADIUS * FLATTEN);
            bool front = root.y < 0f;
            var go = new GameObject("Shard" + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = HeroSkillVisual.Mat;
            lr.useWorldSpace = false;
            lr.positionCount = vine ? VINE_POINTS : 2;
            lr.numCapVertices = 0;
            lr.widthMultiplier = WIDTH * Random.Range(0.75f, 1.15f) * (vine ? 0.6f : 1f);
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.55f), new Keyframe(1f, 0f)); // 끝이 뾰족
            lr.colorGradient = MakeGradient(front, deep, lightTip);
            lr.sortingLayerName = front ? HeroSkillVisual.SORTING_LAYER : SlowFeetView.FEET_SORTING_LAYER;
            lr.sortingOrder = front ? 1 : 2;
            float center = 1f - Mathf.Abs(root.x) / RADIUS; // 가운데일수록 높게
            shards[i] = new Shard
            {
                lr = lr,
                root = root,
                height = bodyHeight * BODY_COVER * Mathf.Lerp(0.55f, 1f, center) * Random.Range(0.85f, 1.1f),
                lean = (vine ? -root.x * VINE_CLOSE : root.x * 0.6f) + Random.Range(-0.05f, 0.05f), // 결정 = 바깥으로 살짝 기울어 솟음 / 넝쿨 = 위로 갈수록 안쪽으로 오므라듦
                delay = Random.Range(0f, 0.06f),
            };
        }
    }

    static Gradient MakeGradient(bool front, Color deep, Color lightTip)
    {
        var g = new Gradient();
        float a = front ? 0.8f : 0.95f; // 앞 조각은 살짝 투명 → 몸이 비쳐 보임
        g.SetKeys(new[] { new GradientColorKey(deep, 0f), new GradientColorKey(lightTip, 0.75f), new GradientColorKey(Color.Lerp(lightTip, Color.white, 0.5f), 1f) },
            new[] { new GradientAlphaKey(a, 0f), new GradientAlphaKey(a, 1f) });
        return g;
    }

    // 발밑 = 몸 그림 아래 끝, 결정 높이 = 몸 그림 높이 기준 (SlowFeetView·RootVineView와 같은 기준)
    void PlaceAtFeet(Transform enemyRoot)
    {
        SpriteRenderer body = null;
        foreach (var sr in enemyRoot.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.sprite != null && (body == null || sr.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude))
                body = sr;
        float sy = Mathf.Max(0.0001f, enemyRoot.lossyScale.y);
        float y = body != null ? body.bounds.min.y - enemyRoot.position.y + 0.05f : -0.3f;
        if (body != null)
            bodyHeight = Mathf.Clamp(body.bounds.size.y / sy, 0.4f, 2f);
        transform.localPosition = new Vector3(0f, y / sy, 0f);
    }

    public override void Play()
    {
        bool wasActive = gameObject.activeSelf;
        if (!wasActive && transform.parent != null)
            PlaceAtFeet(transform.parent); // wave마다 몸 그림이 바뀌므로 얼 때마다 발밑을 다시 잡음
        base.Play();
        if (!wasActive)
        {
            t = 0f; // 새로 얼 때만 다시 솟음 (빙결 갱신 땐 그대로)
            if (!vine && EffectManager.Instance != null)
                EffectManager.Instance.Play(EffectType.SnowBurst, transform.position + Vector3.up * bodyHeight * 0.35f * transform.lossyScale.y, BURST_SCALE);
        }
        Tick();
    }

    void Update()
    {
        t += Time.deltaTime;
        Tick();
    }

    void Tick()
    {
        if (shards == null)
            return;
        float shimmer = 0.5f + 0.5f * Mathf.Sin(t * 5f);
        for (int i = 0; i < shards.Length; i++)
        {
            Shard s = shards[i];
            float g = Mathf.Clamp01((t - s.delay) / GROW_TIME);
            g = g < 1f ? 1f + 0.15f * Mathf.Sin(g * Mathf.PI) * (1f - g) - Mathf.Pow(1f - g, 3f) : 1f; // 빠르게 솟았다 살짝 넘쳤다 멈춤
            float h = s.height * Mathf.Max(0f, g);
            if (vine)
            {
                // 넝쿨: 아래에서 위로 구불구불 (시간에 따라 살짝 흔들림)
                for (int k = 0; k < VINE_POINTS; k++)
                {
                    float u = k / (float)(VINE_POINTS - 1);
                    float wave = Mathf.Sin(u * 7f + i * 1.7f + t * 3f) * VINE_WAVE * u;
                    s.lr.SetPosition(k, new Vector3(s.root.x + s.lean * Mathf.Max(0f, g) * u + wave, s.root.y + h * u, 0f));
                }
            }
            else
            {
                s.lr.SetPosition(0, new Vector3(s.root.x, s.root.y, 0f));
                s.lr.SetPosition(1, new Vector3(s.root.x + s.lean * Mathf.Max(0f, g), s.root.y + h, 0f));
            }
            // 결정 끝이 은은하게 반짝
            Color end = Color.Lerp(lightTip, Color.white, shimmer * ((i % 3 == 0) ? (vine ? 0.3f : 1f) : (vine ? 0.1f : 0.4f)));
            s.lr.endColor = new Color(end.r, end.g, end.b, s.lr.startColor.a);
        }
    }
}
