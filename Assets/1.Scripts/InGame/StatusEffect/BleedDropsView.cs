using UnityEngine;

// (2026-11-30) 출혈 표시: 적 몸 가운데에서 빨간 핏방울 3개가 차례로 떨어지며 사라짐 (임시 그림 = 둥근 끝 짧은 선)
// 적 프리팹(StatusEffect 하위)에 effectKey "Bleed"인 표시가 없으면 StatusEffectHandler.Init이 실행 중에 이걸 붙임
// → 프리팹에 "Bleed" 표시를 직접 만들면 그쪽을 씀 (모양 교체는 프리팹에서)
public class BleedDropsView : StatusEffectView
{
    public static readonly Color COLOR = new Color(0.9f, 0.08f, 0.12f, 0.95f);
    const int DROP_COUNT = 3;
    const float CYCLE = 0.9f;     // 한 방울이 떨어지는 시간
    const float FALL = 0.45f;     // 떨어지는 거리
    const float SPREAD = 0.22f;   // 좌우 퍼짐

    LineRenderer[] drops;
    float[] xs;
    float t;

    public static BleedDropsView Create(Transform enemyRoot)
    {
        var go = new GameObject("BleedDropsView");
        go.transform.SetParent(enemyRoot, false);
        var view = go.AddComponent<BleedDropsView>();
        view.effectKey = BleedEffect.EFFECT_KEY;
        view.drops = new LineRenderer[DROP_COUNT];
        view.xs = new float[DROP_COUNT];
        for (int i = 0; i < DROP_COUNT; i++)
            view.drops[i] = NewDrop(go.transform);
        view.PlaceAtBody(enemyRoot);
        go.SetActive(false);
        return view;
    }

    static LineRenderer NewDrop(Transform parent)
    {
        var go = new GameObject("Drop");
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = HeroSkillVisual.Mat;
        lr.useWorldSpace = false;
        lr.positionCount = 2;
        lr.numCapVertices = 4;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(1f, 0.08f)); // 위가 가늘고 아래가 둥근 핏방울
        lr.startColor = lr.endColor = COLOR;
        return lr;
    }

    // 몸 가운데 위쪽에서 떨어짐, 정렬은 몸 바로 앞
    void PlaceAtBody(Transform enemyRoot)
    {
        SpriteRenderer body = null;
        foreach (var sr in enemyRoot.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.sprite != null && (body == null || sr.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude))
                body = sr;
        float y = body != null ? body.bounds.center.y - enemyRoot.position.y + body.bounds.extents.y * 0.3f : 0.3f;
        transform.localPosition = new Vector3(0f, y / Mathf.Max(0.0001f, enemyRoot.lossyScale.y), 0f);
        foreach (var lr in drops)
            if (body != null)
            {
                lr.sortingLayerID = body.sortingLayerID;
                lr.sortingOrder = body.sortingOrder + 1;
            }
    }

    public override void Play()
    {
        base.Play();
        t = 0f;
        for (int i = 0; i < DROP_COUNT; i++)
            xs[i] = Random.Range(-SPREAD, SPREAD);
    }

    void Update()
    {
        t += Time.deltaTime;
        for (int i = 0; i < DROP_COUNT; i++)
        {
            float p = (t / CYCLE + (float)i / DROP_COUNT) % 1f; // 방울마다 시작을 엇갈림
            if (p < 0.02f)
                xs[i] = Random.Range(-SPREAD, SPREAD); // 새 방울은 다른 자리
            float y = -FALL * p * p; // 점점 빨라짐
            drops[i].SetPosition(0, new Vector3(xs[i], y + 0.09f, 0f));
            drops[i].SetPosition(1, new Vector3(xs[i], y, 0f));
            Color c = COLOR;
            c.a = COLOR.a * (1f - p);
            drops[i].startColor = drops[i].endColor = c;
        }
    }
}
