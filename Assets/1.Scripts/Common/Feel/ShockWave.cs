using System.Collections.Generic;
using UnityEngine;

// (2026-12-04) 쇼크웨이브: 중심에서 고리가 퍼지며 고리 부분 화면이 일그러짐 (셰이더 Resources/Feel/ShockWave, 용사 센 스킬에만 = HeroImpact)
// - 화면 = 2D Renderer의 카메라 정렬 레이어 텍스처 (Assets/Settings/Renderer2D: Camera Sorting Layer Texture 켬, Foremost = OverDefault)
//   → 쇼크웨이브는 그 다음 레이어(UI)에 그려야 화면을 읽을 수 있음. 정렬 레이어 텍스처를 끄면 고리가 검게 보임
// - 실제 시간으로 퍼짐 (히트스톱 중에도 퍼지게, 배속과 무관)
// - 작은 효과라 실행 중 코드로 생성·풀링 (사각형 스프라이트 하나)
public class ShockWave : MonoBehaviour
{
    public static bool globalEnabled = true;

    public const string SORTING_LAYER = "UI";
    public const int SORTING_ORDER = -500;

    static readonly int RADIUS_ID = Shader.PropertyToID("_Radius");
    static readonly int WIDTH_ID = Shader.PropertyToID("_Width");
    static readonly int STRENGTH_ID = Shader.PropertyToID("_Strength");
    static readonly int BRIGHTNESS_ID = Shader.PropertyToID("_Brightness");
    static readonly int TINT_ID = Shader.PropertyToID("_TintColor");

    static Material material;
    static Sprite quadSprite;
    static readonly List<ShockWave> pool = new List<ShockWave>();

    SpriteRenderer sr;
    MaterialPropertyBlock mpb;
    float duration, strength, width, brightness, timer;
    Color tint;

    // pos = 중심(월드), maxRadius = 최대 반경(월드), strength = 밀어내는 정도(화면 높이 비율, 0.02~0.05), duration = 실제 시간(초)
    // width = 고리 두께(크기 1 기준 비율, 기본 0.18), brightness = 고리 밝기(기본 0.18) (2026-12-09 파동 후보용)
    public static void Play(Vector2 pos, float maxRadius, float strength = 0.035f, float duration = 0.45f, Color? tint = null, float width = 0.18f, float brightness = 0.18f)
    {
        if (!globalEnabled || maxRadius <= 0f || !Application.isPlaying)
            return;
        if (!EnsureAssets())
            return;
        ShockWave w = GetFromPool();
        w.transform.position = new Vector3(pos.x, pos.y, 0f);
        w.transform.localScale = Vector3.one * (maxRadius * 2f);
        w.duration = Mathf.Max(0.05f, duration);
        w.strength = strength;
        w.width = width;
        w.brightness = brightness;
        w.tint = tint ?? Color.white;
        w.timer = 0f;
        w.gameObject.SetActive(true);
        w.Apply(0f);
    }

    // (2026-12-08) 게임 시작 때 미리 준비 (FeelWarmup): 셰이더·머티리얼 + 풀 count개 → 처음 쓸 때 멈춤 방지
    public static void Prewarm(int count)
    {
        if (!globalEnabled || !Application.isPlaying || !EnsureAssets())
            return;
        int have = 0;
        foreach (var w in pool)
            if (w != null)
                have++;
        for (int i = have; i < count; i++)
            CreatePooled().gameObject.SetActive(false);
    }

    static bool EnsureAssets()
    {
        if (material == null)
        {
            Shader shader = Resources.Load<Shader>("Feel/ShockWave");
            if (shader == null)
            {
                Debug.LogWarning("[ShockWave] Resources/Feel/ShockWave 셰이더 없음");
                globalEnabled = false;
                return false;
            }
            material = new Material(shader) { name = "ShockWave (runtime)" };
        }
        if (quadSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            quadSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width); // 1 x 1 월드 단위
            quadSprite.name = "ShockWaveQuad";
        }
        return true;
    }

    static ShockWave GetFromPool()
    {
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i); // 씬이 바뀌어 사라진 것
                continue;
            }
            if (!pool[i].gameObject.activeSelf)
                return pool[i];
        }
        return CreatePooled();
    }

    static ShockWave CreatePooled()
    {
        var go = new GameObject("ShockWave");
        var w = go.AddComponent<ShockWave>();
        w.sr = go.AddComponent<SpriteRenderer>();
        w.sr.sprite = quadSprite;
        w.sr.sharedMaterial = material;
        w.sr.sortingLayerName = SORTING_LAYER;
        w.sr.sortingOrder = SORTING_ORDER;
        w.mpb = new MaterialPropertyBlock();
        pool.Add(w);
        return w;
    }

    void Update()
    {
        timer += Time.unscaledDeltaTime;
        float t = timer / duration;
        if (t >= 1f)
        {
            gameObject.SetActive(false);
            return;
        }
        Apply(t);
    }

    void Apply(float t)
    {
        float ease = 1f - (1f - t) * (1f - t) * (1f - t); // 처음에 빠르게 퍼지고 끝에서 느려짐
        float fade = 1f - t;
        sr.GetPropertyBlock(mpb);
        mpb.SetFloat(RADIUS_ID, Mathf.Lerp(0.05f, 0.92f, ease));
        mpb.SetFloat(WIDTH_ID, Mathf.Lerp(width * 0.6f, width * 1.3f, t));
        mpb.SetFloat(STRENGTH_ID, strength * fade);
        mpb.SetFloat(BRIGHTNESS_ID, brightness * fade);
        mpb.SetColor(TINT_ID, tint);
        sr.SetPropertyBlock(mpb);
    }
}
