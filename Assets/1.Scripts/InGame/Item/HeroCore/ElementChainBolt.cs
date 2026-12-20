using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-20 사용자) 용사 번개(뢰 코어) 연쇄 = Lightning 미니언 일반 공격(LightningBulletObject.ShowBolt)과 같은 모양, 색만 파랑
//   점에서 점으로 선이 빠르게 뻗어 나감(SPEED) → 닿는 순간 onReach(i) (피해·적중 이펙트) → 다 뻗은 뒤 HOLD초 지글지글 → 사라짐
//   선 가운데 점들을 매 프레임 흔듦 (SEGMENT마다 꺾임, JITTER 폭), 꺾이는 점(적 위치)은 고정
public class ElementChainBolt : MonoBehaviour
{
    const float SPEED = 40f;       // LightningBulletObject.LASER_SPEED
    const float HOLD = 0.15f;      // LIGHTNING_LINE_DURATION
    const float SEGMENT = 0.3f;    // BOLT_SEGMENT_LENGTH
    const float JITTER = 0.12f;    // BOLT_JITTER
    public const float WIDTH = 0.09f; // boltWidth

    LineRenderer line;
    List<Vector2> pts;
    Action<int> onReach;
    readonly List<Vector2> drawn = new List<Vector2>();
    int seg = 1;      // 지금 뻗는 구간 (pts[seg-1] → pts[seg])
    float segT, hold;

    public static void Play(List<Vector2> points, Color color, Action<int> onReach, float width = WIDTH)
    {
        if (points == null || points.Count < 2)
            return;
        var go = new GameObject("ElementChainBolt");
        var b = go.AddComponent<ElementChainBolt>();
        b.line = HeroSkillVisual.CreateLine("Bolt", color, width, false, go.transform);
        b.pts = new List<Vector2>(points);
        b.onReach = onReach;
        b.drawn.Add(points[0]);
        b.drawn.Add(points[0]);
        b.Draw();
    }

    void Update()
    {
        if (seg < pts.Count)
        {
            Vector2 from = pts[seg - 1], to = pts[seg];
            float dur = Mathf.Max(Vector2.Distance(from, to) / SPEED, 0.01f);
            segT += Time.deltaTime;
            drawn[drawn.Count - 1] = Vector2.Lerp(from, to, Mathf.Clamp01(segT / dur));
            if (segT >= dur)
            {
                drawn[drawn.Count - 1] = to;
                try { onReach?.Invoke(seg - 1); }
                catch (Exception e) { Debug.LogException(e); }
                seg++;
                segT = 0f;
                if (seg < pts.Count)
                    drawn.Add(to);
            }
        }
        else
        {
            hold += Time.deltaTime;
            if (hold >= HOLD)
            {
                Destroy(gameObject);
                return;
            }
        }
        Draw();
    }

    void Draw()
    {
        int count = 1;
        for (int i = 1; i < drawn.Count; i++)
            count += Steps(drawn[i - 1], drawn[i]);
        line.positionCount = count;
        int idx = 0;
        line.SetPosition(idx++, drawn[0]);
        for (int i = 1; i < drawn.Count; i++)
        {
            Vector2 from = drawn[i - 1], to = drawn[i], d = to - from;
            Vector2 side = d.sqrMagnitude > 0.0001f ? new Vector2(-d.y, d.x).normalized : Vector2.zero;
            int steps = Steps(from, to);
            for (int k = 1; k <= steps; k++)
            {
                float j = k == steps ? 0f : UnityEngine.Random.Range(-JITTER, JITTER);
                line.SetPosition(idx++, Vector2.Lerp(from, to, k / (float)steps) + side * j);
            }
        }
    }

    static int Steps(Vector2 a, Vector2 b) => Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / SEGMENT), 2, 24);
}
