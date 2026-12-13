using System;
using UnityEngine;

// (2026-11-25) 용사 공격·스킬의 임시 그림 (프리팹 없이 실행 중 생성: 선·스프라이트)
// 이펙트가 정해지면 여기 대신 EffectManager 이펙트로 바꿀 것
public static class HeroSkillVisual
{
    public const string SORTING_LAYER = "OverDefault";
    public const int SORTING_ORDER = 50;

    static Material mat;
    public static Material Mat => mat != null ? mat : (mat = new Material(Shader.Find("Sprites/Default")) { name = "HeroSkillVisual", hideFlags = HideFlags.HideAndDontSave });

    public static LineRenderer CreateLine(string name, Color color, float width, bool loop = false, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.material = Mat;
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.startWidth = lr.endWidth = width;
        lr.startColor = lr.endColor = color;
        lr.numCapVertices = 3;
        lr.numCornerVertices = 2;
        lr.sortingLayerName = SORTING_LAYER;
        lr.sortingOrder = SORTING_ORDER;
        return lr;
    }

    public static void SetArc(LineRenderer lr, Vector2 center, float radius, float startDeg, float endDeg, int segments = 20)
    {
        lr.positionCount = segments + 1;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(startDeg, endDeg, i / (float)segments) * Mathf.Deg2Rad;
            lr.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
    }

    public static void SetCircle(LineRenderer lr, Vector2 center, float radius, int segments = 40)
    {
        lr.loop = true;
        lr.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            lr.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
    }

    public static void SetAlpha(LineRenderer lr, Color baseColor, float alpha)
    {
        Color c = baseColor;
        c.a = baseColor.a * alpha;
        lr.startColor = lr.endColor = c;
    }

    public static SpriteRenderer CreateSprite(string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerName = SORTING_LAYER;
        sr.sortingOrder = SORTING_ORDER + 1;
        return sr;
    }

    // 일정 시간 동안 매 프레임 update(0→1) 후 삭제
    public static HeroTimedVisual Run(GameObject go, float life, Action<float> update)
    {
        var v = go.AddComponent<HeroTimedVisual>();
        v.life = Mathf.Max(0.01f, life);
        v.update = update;
        update?.Invoke(0f);
        return v;
    }

    // 칼 휘두르기: 부채꼴 호가 dir 쪽으로 훑고 사라짐
    // (2026-12-12) width = 호 굵기 (기본 0.22), arcRadiusMul = 호를 그리는 반경 비율 (기본 0.9)
    public static void PlaySwing(Vector2 center, Vector2 dir, float radius, float angle, Color color, float time = 0.18f, float width = 0.22f, float arcRadiusMul = 0.9f)
    {
        float mid = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float from = mid + angle * 0.5f, to = mid - angle * 0.5f;
        var outer = CreateLine("HeroSwing", color, width);
        outer.widthCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.1f));
        Run(outer.gameObject, time, t =>
        {
            float sweep = Mathf.Clamp01(t * 1.6f);
            SetArc(outer, center, radius * arcRadiusMul, from, Mathf.Lerp(from, to, sweep), 16);
            SetAlpha(outer, color, 1f - Mathf.Clamp01((t - 0.55f) / 0.45f));
        });
    }

    // (2026-11-26) 손톱 할퀴기: 휘두르기(PlaySwing)를 얇게 3줄 → 맞은 자리에 대각선으로 빠르게 그어지고 사라짐 (버서커 공격)
    // dir = 공격 방향, 줄은 dir을 CLAW_TILT도 기울인 방향, 가운데 줄이 조금 길고 줄마다 살짝 늦게 그어짐
    const float CLAW_TILT = 55f;
    public static void PlayClaw(Vector2 center, Vector2 dir, Color color, float length = 0.75f, float width = 0.07f, float time = 0.2f)
        => PlayClaw(center, dir, color, length, width, time, -CLAW_TILT);

    // tilt = dir에서 줄을 기울이는 각도 (도). 반대 각도로 한 번 더 그으면 X자로 교차
    // realtime = 배속(timeScale)과 상관없이 실제 시간으로 (x3·x5에서도 보이게, 버서커 기본 공격)
    public static void PlayClaw(Vector2 center, Vector2 dir, Color color, float length, float width, float time, float tilt, bool realtime = false)
    {
        if (dir.sqrMagnitude < 0.0001f)
            dir = Vector2.right;
        Vector2 along = (Vector2)(Quaternion.Euler(0f, 0f, tilt) * dir.normalized);
        Vector2 side = new Vector2(-along.y, along.x);
        const float GAP = 0.15f;
        for (int k = -1; k <= 1; k++)
        {
            float len = length * (k == 0 ? 1f : 0.82f);
            Vector2 c = center + side * (GAP * k);
            Vector2 from = c - along * (len * 0.5f), to = c + along * (len * 0.5f);
            Vector2 bow = side * (len * 0.12f); // 손톱처럼 휘게
            // (2026-12-05) 빠르게 다 긋고(~36%) 잠깐 그대로 보인 뒤(~55%) 사라짐. 이전엔 마지막 줄이 다 그어지기 전에 앞 줄이 사라지기 시작해 3줄이 한꺼번에 안 보였음
            float delay = (k + 1) * 0.07f;      // 0 → 1 시간 중 줄마다 살짝 늦게 시작
            var lr = CreateLine("Claw", color, width);
            lr.numCapVertices = 0;
            // (2026-12-05) 손톱 자국처럼 양 끝이 뾰족하게 (가운데 조금 앞이 가장 굵음)
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0f));
            lr.positionCount = 6;
            var visual = Run(lr.gameObject, time, t =>
            {
                float draw = Mathf.Clamp01((t - delay) / 0.15f);
                for (int i = 0; i < 6; i++)
                {
                    float u = draw * i / 5f;
                    lr.SetPosition(i, Vector2.Lerp(from, to, u) + bow * Mathf.Sin(u * Mathf.PI));
                }
                SetAlpha(lr, color, draw <= 0f ? 0f : 1f - Mathf.Clamp01((t - 0.55f) / 0.45f));
            });
            visual.unscaled = realtime;
        }
    }

    // (2026-12-12 사용자) 칼자국 일섬: center를 가로지르는 긴 선 하나가 아주 빠르게 그어지고(전체의 20%) 잠깐 남았다 가늘어지며 사라짐 (제일검 검기 질주 칼에 맞을 때)
    //   바깥 = color 굵은 선, 안쪽 = 흰 얇은 심. 양 끝 뾰족. angleDeg = 선 방향(도)
    public static void PlaySlashMark(Vector2 center, float angleDeg, Color color, float length = 1.1f, float width = 0.14f, float time = 0.18f)
    {
        Vector2 along = new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad));
        Vector2 from = center - along * (length * 0.5f), to = center + along * (length * 0.5f);
        SlashLine(from, to, color, width, time, 0);
        SlashLine(from, to, Color.white, width * 0.4f, time * 0.85f, 1);
    }

    // (2026-12-12) seconds초 뒤(게임 시간) action 한 번
    public static void Delay(float seconds, Action action)
    {
        if (seconds <= 0f) { action?.Invoke(); return; }
        bool done = false;
        Run(new GameObject("HeroDelay"), seconds, t =>
        {
            if (done || t < 1f) return;
            done = true;
            action?.Invoke();
        });
    }

    static void SlashLine(Vector2 from, Vector2 to, Color color, float width, float time, int orderAdd)
    {
        var lr = CreateLine("SlashMark", color, width);
        lr.numCapVertices = 0;
        lr.sortingOrder += orderAdd;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
        lr.positionCount = 2;
        Run(lr.gameObject, time, t =>
        {
            float draw = Mathf.Clamp01(t / 0.2f);
            lr.SetPosition(0, from);
            lr.SetPosition(1, Vector2.Lerp(from, to, draw));
            float fade = Mathf.Clamp01((t - 0.35f) / 0.65f);
            lr.widthMultiplier = width * (1f - fade * 0.7f);
            SetAlpha(lr, color, 1f - fade);
        });
    }

    // 착탄 경고·범위 원 → 사라짐
    // (2026-12-09 사용자) 딱딱한 선 대신 공용 부드러운 범위 원 Resources/Effect/CommonRange (Set3 Range_1_Soft, 반경 1 = 크기 1, 색 = color)
    //   time 동안 보임(나타남·사라짐 시간은 프리팹 FxEffect), 프리팹이 없으면 예전 선
    // (2026-12-09 사용자) 스킬 위치 표시 = 용사 위치 지정 스킬 조준 원(HeroSkillHud.aimRing)과 같은 모양: 선 굵기 0.06 · 투명도 0.8 원, time초 동안 보이고 끝에 살짝 흐려짐
    public const float AIM_RING_WIDTH = 0.06f;
    public const float AIM_RING_ALPHA = 0.8f;
    public static void PlayAimRing(Vector2 center, float radius, Color color, float time)
    {
        color.a = AIM_RING_ALPHA;
        var ring = CreateLine("AimRing", color, AIM_RING_WIDTH, true);
        SetCircle(ring, center, radius);
        Run(ring.gameObject, Mathf.Max(0.05f, time), t => SetAlpha(ring, color, t < 0.8f ? 1f : (1f - t) / 0.2f));
    }

    public static void PlayRing(Vector2 center, float radius, Color color, float time = 0.35f, float width = 0.08f)
    {
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.CommonRange) is FxEffect range)
        {
            range.transform.localScale = Vector3.one * radius;
            range.SetColor(color);
            range.PlayFor(center, Mathf.Max(0.01f, time - range.fadeIn - range.fadeOut)); // hold 0 = 계속 유지라 최소 0.01
            return;
        }

        var ring = CreateLine("HeroRing", color, width, true);
        Run(ring.gameObject, time, t =>
        {
            SetCircle(ring, center, radius * Mathf.Lerp(0.6f, 1.05f, t));
            SetAlpha(ring, color, 1f - t);
        });
    }
}

// 정해진 시간 동안 콜백을 부르고 스스로 삭제 (게임 일시정지 중엔 멈춤 = Time.deltaTime)
public class HeroTimedVisual : MonoBehaviour
{
    public float life;
    public Action<float> update;
    public bool unscaled; // 배속과 상관없이 실제 시간으로 (일시정지 중에도 흐름)
    float t;

    void Update()
    {
        t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        update?.Invoke(Mathf.Clamp01(t / life));
        if (t >= life)
            Destroy(gameObject);
    }
}
