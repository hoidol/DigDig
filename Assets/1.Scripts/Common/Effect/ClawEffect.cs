using System.Collections.Generic;
using UnityEngine;

// (2026-12-05) 할퀴기 이펙트 (프리팹으로 모양을 고르기 위해: EffectMaker에서 비교, Assets/3.Prefabs/Effect/Claw)
// 손톱 줄 lineCount개가 transform.right 방향을 tilt도 기울여 차례로 그어짐 → 잠깐 그대로 → 사라짐
// 줄마다 잔상(trail, 뒤에 굵게) + 손톱(위에 가늘게). crossX면 반대 기울기로 한 번 더 = X자
// 선은 자식 LineRenderer(로컬 좌표) → 오브젝트 위치·회전·크기를 따라감
public class ClawEffect : Effect
{
    [Header("모양")]
    [Min(1)] public int lineCount = 3;
    public float length = 1.05f;
    public float width = 0.06f;
    public float gap = 0.15f;              // 줄 사이 간격
    [Range(0f, 0.3f)] public float bow = 0.12f; // 휘는 정도 (길이 비율)
    public float tilt = 35f;               // 진행 방향에서 기울인 각도
    public bool crossX;                    // 반대 기울기로 한 번 더 (X자)
    [Range(0.3f, 1f)] public float sideLengthMul = 0.82f; // 바깥 줄 길이 비율
    public AnimationCurve widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0f));

    [Header("색")]
    public Color color = new Color(1f, 0.95f, 0.9f, 1f);
    public Color trailColor = new Color(1f, 0.2f, 0.15f, 0.55f); // 알파 0 = 잔상 없음
    public float trailWidthMul = 1.35f;
    public float trailLengthMul = 1.08f;

    [Header("시간")]
    public float time = 0.35f;
    [Range(0f, 0.3f)] public float lineDelay = 0.07f; // 줄마다 늦게 시작 (시간 비율)
    [Range(0.02f, 0.6f)] public float drawRatio = 0.15f; // 한 줄을 긋는 데 걸리는 시간 비율
    [Range(0f, 1f)] public float fadeStart = 0.55f;    // 이 비율부터 사라짐
    public bool realtime = true;           // 배속과 상관없이 실제 시간

    [Header("랜덤 (PlayClaw로 부를 때)")]
    public float randomOffset = 0.3f;      // 맞은 자리에서 이 반경 안 아무 곳
    public float randomAngle = 25f;        // 방향을 ± 이만큼 흔듦

    [Header("정렬")]
    public string sortingLayer = "OverDefault";
    public int sortingOrder = 50;

    const int POINTS = 8;
    static Material mat;

    class Stroke
    {
        public LineRenderer lr;
        public Vector2 from, to, bow;
        public float delay;
        public Color color;
    }
    readonly List<Stroke> strokes = new List<Stroke>();
    float t;
    bool playing;

    public override void Play()
    {
        base.Play();
        Build();
        t = 0f;
        playing = true;
        Tick();
    }

    public override void Play(Vector2 point)
    {
        transform.position = point;
        Play();
    }

    public override void Play(Vector2 point, Vector2 dir)
    {
        transform.position = point;
        if (dir.sqrMagnitude > 0.0001f)
            transform.right = dir;
        Play();
    }

    // 게임에서 부를 때: 맞은 자리·공격 방향, 기울기 좌우(flip), X자(cross), 크기 배율
    public void PlayClaw(Vector2 point, Vector2 dir, bool flip, bool cross, float scale = 1f)
    {
        RecordBase();
        color = baseColor;
        trailColor = baseTrailColor;
        PlayClawInner(point, dir, flip, cross, scale);
    }

    // (2026-12-11) 색만 바꿔서 (네크로멘서 망령 = 보라). 풀에서 재사용되므로 다음 PlayClaw 때 프리팹 색으로 돌아감
    public void PlayClaw(Vector2 point, Vector2 dir, bool flip, bool cross, float scale, Color clawColor, Color clawTrailColor)
    {
        RecordBase();
        color = clawColor;
        trailColor = clawTrailColor;
        PlayClawInner(point, dir, flip, cross, scale);
    }

    void RecordBase()
    {
        if (baseTiltRecorded)
            return;
        baseTilt = Mathf.Abs(tilt);
        baseCross = crossX;
        baseScale = transform.localScale;
        baseColor = color;
        baseTrailColor = trailColor;
        baseTiltRecorded = true;
    }

    void PlayClawInner(Vector2 point, Vector2 dir, bool flip, bool cross, float scale)
    {
        tilt = flip ? -baseTilt : baseTilt;
        crossX = baseCross || cross;
        transform.localScale = baseScale * scale;
        // (2026-12-05 사용자) 위치 랜덤: 때릴 때마다 같은 자리에 겹치지 않게
        point += Random.insideUnitCircle * randomOffset;
        if (dir.sqrMagnitude < 0.0001f)
            dir = Vector2.right;
        dir = Quaternion.Euler(0f, 0f, Random.Range(-randomAngle, randomAngle)) * dir;
        Play(point, dir);
    }
    float baseTilt;
    bool baseCross;
    Vector3 baseScale;
    Color baseColor, baseTrailColor;
    bool baseTiltRecorded;

    void Update()
    {
        if (!playing)
            return;
        t += (realtime ? Time.unscaledDeltaTime : Time.deltaTime) / Mathf.Max(0.01f, time);
        Tick();
        if (t >= 1f)
        {
            playing = false;
            EndEffect();
        }
    }

    void Tick()
    {
        float alpha = 1f - Mathf.Clamp01((t - fadeStart) / Mathf.Max(0.01f, 1f - fadeStart));
        foreach (Stroke s in strokes)
        {
            float draw = Mathf.Clamp01((t - s.delay) / drawRatio);
            for (int i = 0; i < POINTS; i++)
            {
                float u = draw * i / (POINTS - 1f);
                s.lr.SetPosition(i, Vector2.Lerp(s.from, s.to, u) + s.bow * Mathf.Sin(u * Mathf.PI));
            }
            Color c = s.color;
            c.a *= draw <= 0f ? 0f : alpha;
            s.lr.startColor = s.lr.endColor = c;
        }
    }

    // 줄 구성 (켤 때마다 인스펙터 값으로 다시: 실행 중 값을 바꿔도 다음 재생에 반영)
    void Build()
    {
        int need = lineCount * (crossX ? 2 : 1) * (trailColor.a > 0f ? 2 : 1);
        while (strokes.Count < need)
            strokes.Add(new Stroke { lr = CreateLine() });
        for (int i = 0; i < strokes.Count; i++)
            strokes[i].lr.gameObject.SetActive(i < need);
        strokes.RemoveRange(need, strokes.Count - need);

        int idx = 0;
        int passes = crossX ? 2 : 1;
        for (int p = 0; p < passes; p++)
        {
            float tl = p == 0 ? tilt : -tilt;
            if (trailColor.a > 0f) // 잔상 먼저(뒤)
                for (int k = 0; k < lineCount; k++)
                    Setup(strokes[idx++], k, tl, length * trailLengthMul, width * trailWidthMul, trailColor, sortingOrder);
            for (int k = 0; k < lineCount; k++)
                Setup(strokes[idx++], k, tl, length, width, color, sortingOrder + 1);
        }
    }

    void Setup(Stroke s, int k, float tl, float len, float w, Color c, int order)
    {
        Vector2 along = Quaternion.Euler(0f, 0f, tl) * Vector2.right;
        Vector2 side = new Vector2(-along.y, along.x);
        float centerIdx = (lineCount - 1) * 0.5f;
        float offset = k - centerIdx;
        float l = len * (Mathf.Abs(offset) < 0.01f || lineCount <= 2 ? 1f : sideLengthMul);
        Vector2 center = side * (gap * offset);
        s.from = center - along * (l * 0.5f);
        s.to = center + along * (l * 0.5f);
        s.bow = side * (l * bow);
        s.delay = k * lineDelay;
        s.color = c;
        s.lr.widthMultiplier = w;
        s.lr.widthCurve = widthCurve;
        s.lr.sortingLayerName = sortingLayer;
        s.lr.sortingOrder = order;
    }

    LineRenderer CreateLine()
    {
        if (mat == null)
            mat = new Material(Shader.Find("Sprites/Default")) { name = "ClawEffect", hideFlags = HideFlags.HideAndDontSave };
        var go = new GameObject("Line");
        go.hideFlags = HideFlags.DontSave; // 프리팹·씬에 저장 안 함 (켤 때마다 만듦)
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = false;
        lr.positionCount = POINTS;
        lr.numCapVertices = 0;
        lr.numCornerVertices = 2;
        return lr;
    }

    public override void EndEffect()
    {
        playing = false;
        gameObject.SetActive(false);
    }
}
