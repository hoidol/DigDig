using System.Collections.Generic;
using UnityEngine;

// (2026-12-12 사용자) 범위 표시(미니언 rangeTr · 슬라임 rangeIndicatorTr · 손잡이 rangeTr = "Range")를 점으로 그림
//   Range 루트 크기 = 반지름(코드가 localScale로 맞춤). 보이는 반지름 = radius × 루트 크기
//   (radius 1.28 = 예전 RangeIndicator_256 그림 가장자리와 같음 → 적 몸 크기만큼 여유, 보이는 범위가 예전과 같음)
//   layout: Ring = 둘레에만 점 / Grid = 범위 안을 바둑판 점으로 채움 / Hex = 엇갈린(벌집) 점으로 채움
//           Rings = 바깥 둘레부터 안쪽으로 동심원 점 (채우면서 가장자리가 깔끔한 원)
//   점 = dotTemplate 복사(같은 이름 형제를 점으로 씀). 점 크기·간격은 범위 크기와 상관없이 화면에서 일정 (월드 단위)
//   채움: centerAlpha·edgePower = 가운데 흐리고 가장자리 진하게, wave* = 가운데서 바깥으로 퍼지는 물결 밝기
//   모양·색·정렬은 프리팹에서 (후보 = Tools/UI/UI Picker "범위 표시", 빌더 RangeIndicatorCandidates)
public class RangeIndicatorView : MonoBehaviour
{
    public enum Layout { Ring, Grid, Hex, Rings } // 맨 뒤에만 추가 (프리팹에 번호로 저장)

    [Tooltip("점 그림 (복사해서 놓음, 색은 dotColor로 덮어씀)")] public SpriteRenderer dotTemplate;
    [Tooltip("점들의 부모 (돌릴 때 이걸 돌림). 비우면 dotTemplate 부모")] public Transform ring;
    public Layout layout = Layout.Hex;
    [Tooltip("루트 크기 1일 때 보이는 반지름 (월드)")] public float radius = 1.28f;
    public Color dotColor = Color.white;
    [Tooltip("점 지름 (월드, 범위 크기와 상관없이 일정)")] public float dotSize = 0.1f;
    [Tooltip("대시 길이 (Ring 전용, 월드, 0 = 동그란 점)")] public float dotLength;
    [Tooltip("점 사이 간격 (월드)")] public float dotSpacing = 0.3f;
    [Tooltip("Ring: 범위가 작아도 최소 점 개수")] public int minDots = 12;
    [Tooltip("채움: 점이 너무 많으면 간격을 넓혀 이 개수 안으로")] public int maxDots = 600;
    [Tooltip("채움: 가운데 점 밝기 비율 (1 = 전부 같은 밝기)")] [Range(0f, 1f)] public float centerAlpha = 1f;
    [Tooltip("채움: 가장자리 쪽으로 진해지는 정도 (클수록 가장자리에만 몰림)")] public float edgePower = 2f;
    [Tooltip("채움: 가장자리 점 크기 배율 (1 = 전부 같은 크기)")] public float edgeSizeMul = 1f;
    [Tooltip("물결 속도 (초당 바퀴, 0 = 없음)")] public float waveSpeed;
    [Tooltip("물결 개수 (가운데~가장자리 사이)")] public float waveCount = 1.5f;
    [Tooltip("물결 밝기 깊이 (0~1)")] [Range(0f, 1f)] public float waveDepth = 0.6f;
    [Tooltip("회전 속도 (도/초, 0 = 안 돎)")] public float spinSpeed;

    readonly List<SpriteRenderer> dots = new();
    readonly List<float> dotT = new();     // 점마다 가운데 0 ~ 가장자리 1
    readonly List<float> dotAlpha = new(); // 물결 전 밝기
    int activeCount;
    float builtScale = -1f;

    float CurrentScale => Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));

    void OnEnable() => Refresh();

    void LateUpdate()
    {
        if (!Mathf.Approximately(CurrentScale, builtScale))
            Refresh();
        Transform r = ring != null ? ring : dotTemplate != null ? dotTemplate.transform.parent : null;
        if (spinSpeed != 0f && r != null && r != transform)
            r.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        if (waveSpeed != 0f)
            ApplyWave(Time.time);
    }

    // 지금 크기에 맞춰 점 개수·자리·크기 다시 (에디터 미리보기에서도 직접 부름)
    public void Refresh()
    {
        if (dotTemplate == null || dotTemplate.sprite == null)
            return;
        float scale = CurrentScale;
        builtScale = scale;
        Transform parent = dotTemplate.transform.parent;
        CollectDots(parent);

        var points = new List<(Vector2 pos, float angle)>();
        float worldR = radius * scale;
        if (layout == Layout.Ring)
        {
            int n = Mathf.Max(minDots, Mathf.RoundToInt(2f * Mathf.PI * worldR / Mathf.Max(0.01f, dotSpacing)));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                points.Add((new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * worldR, a * Mathf.Rad2Deg + 90f));
            }
        }
        else
            FillPoints(points, worldR);

        while (dots.Count < points.Count)
        {
            SpriteRenderer d = Instantiate(dotTemplate, parent);
            d.name = dotTemplate.name;
            dots.Add(d);
        }

        // 부모(ring)가 루트와 같은 크기라고 보고 1/scale로 되돌림
        Vector2 spriteSize = dotTemplate.sprite.bounds.size;
        float sx = (layout == Layout.Ring && dotLength > 0f ? dotLength : dotSize) / Mathf.Max(0.0001f, spriteSize.x * scale);
        float sy = dotSize / Mathf.Max(0.0001f, spriteSize.y * scale);
        dotT.Clear();
        dotAlpha.Clear();
        activeCount = points.Count;
        for (int i = 0; i < dots.Count; i++)
        {
            SpriteRenderer d = dots[i];
            bool on = i < points.Count;
            if (d.gameObject.activeSelf != on)
                d.gameObject.SetActive(on);
            if (!on)
                continue;
            var (pos, angle) = points[i];
            float t = layout == Layout.Ring ? 1f : Mathf.Clamp01(pos.magnitude / Mathf.Max(0.0001f, worldR));
            float alpha = layout == Layout.Ring ? 1f : Mathf.Lerp(centerAlpha, 1f, Mathf.Pow(t, Mathf.Max(0.01f, edgePower)));
            float size = layout == Layout.Ring ? 1f : Mathf.Lerp(1f, edgeSizeMul, t);
            Transform tr = d.transform;
            tr.localPosition = new Vector3(pos.x / scale, pos.y / scale, 0f);
            tr.localRotation = Quaternion.Euler(0f, 0f, angle);
            tr.localScale = new Vector3(sx * size, sy * size, 1f);
            dotT.Add(t);
            dotAlpha.Add(alpha);
            Color c = dotColor;
            c.a *= alpha;
            d.color = c;
        }
        if (waveSpeed != 0f)
            ApplyWave(Application.isPlaying ? Time.time : 0f);
    }

    // 범위 안을 점으로 채움 (가운데 기준 대칭, 가장자리에서 점 반지름만큼 안쪽까지)
    void FillPoints(List<(Vector2, float)> points, float worldR)
    {
        bool hex = layout == Layout.Hex;
        float rowH = hex ? 0.866f : 1f;
        float s = Mathf.Max(0.02f, dotSpacing);
        float estimate = Mathf.PI * worldR * worldR / (s * s * rowH);
        if (estimate > maxDots && maxDots > 0)
            s *= Mathf.Sqrt(estimate / maxDots);
        float limit = Mathf.Max(0f, worldR - dotSize * Mathf.Max(1f, edgeSizeMul) * 0.5f);
        if (layout == Layout.Rings)
        {
            float rs = Mathf.Max(0.02f, dotSpacing);
            float est = Mathf.PI * limit * limit / (rs * rs);
            if (est > maxDots && maxDots > 0)
                rs *= Mathf.Sqrt(est / maxDots);
            int k = 0;
            for (float r = limit; r > rs * 0.5f; r -= rs, k++)
            {
                int n = Mathf.Max(3, Mathf.RoundToInt(2f * Mathf.PI * r / rs));
                float start = (k & 1) * Mathf.PI / n; // 줄마다 반 칸 엇갈림 (바퀴살 줄무늬 방지)
                for (int i = 0; i < n; i++)
                {
                    float a = start + i * Mathf.PI * 2f / n;
                    points.Add((new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 0f));
                }
            }
            points.Add((Vector2.zero, 0f));
            return;
        }
        int rows = Mathf.CeilToInt(limit / (s * rowH));
        int cols = Mathf.CeilToInt(limit / s) + 1;
        for (int iy = -rows; iy <= rows; iy++)
        {
            float off = hex && (iy & 1) != 0 ? s * 0.5f : 0f;
            for (int ix = -cols; ix <= cols; ix++)
            {
                var p = new Vector2(ix * s + off, iy * s * rowH);
                if (p.sqrMagnitude <= limit * limit)
                    points.Add((p, 0f));
            }
        }
    }

    // 가운데서 바깥으로 퍼지는 밝기 물결
    void ApplyWave(float time)
    {
        for (int i = 0; i < activeCount && i < dots.Count && i < dotT.Count; i++)
        {
            float w = 0.5f + 0.5f * Mathf.Sin((dotT[i] * waveCount - time * waveSpeed) * Mathf.PI * 2f);
            Color c = dotColor;
            c.a *= dotAlpha[i] * (1f - waveDepth + waveDepth * w);
            dots[i].color = c;
        }
    }

    void CollectDots(Transform parent)
    {
        dots.Clear();
        dots.Add(dotTemplate);
        if (parent == null)
            return;
        foreach (Transform c in parent)
            if (c != dotTemplate.transform && c.name == dotTemplate.name && c.TryGetComponent(out SpriteRenderer sr))
                dots.Add(sr);
    }
}
