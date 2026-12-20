using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 참고 영상(민트색 만화풍 터짐) 비슷하게: 흰 테두리 민트 구름 덩어리가 위로 피어오름 + 말려 올라가는 물결 초승달
//   + 바닥에 눕힌 소용돌이 고리 + 4갈래 반짝이 + 빠른 불티 줄 → EffectMaker로 비교
// - 메뉴 Tools/Item/Create Wind Burst Effect Candidates (EffectMaker): 3.Prefabs/Effect/WindBurst 후보 4개(다시 실행하면 새로)
//   칸 1~4 = 시전자(용사) · 칸 5~7 = 1~3을 적에게(적중 이펙트로 볼 때)
//   1 Bloom(구름 꽃 피듯) · 2 Curl(물결 초승달 위주) · 3 Wide(낮고 넓게) · 4 Pulse(0.5초마다 다시 터지는 반복판 = 폭풍용)
// - 고르기: Tools/Item/Use Wind Burst Effect/N → Resources/Effect/WindBurstEffect (EffectType.WindBurst, 아직 게임 연결 없음)
//           4 Pulse를 폭풍으로 = Tools/Item/Use Wind Storm Effect/6 Burst Pulse (Resources/Effect/WindStormEffect)
// 그림 = 새 그림 2.Sprites/Effect/FxToonCloud(구름 덩어리)·FxToonCurl(초승달), 민트 채움 + 흰 테두리를 그림에 넣음(색 입히기 없이 흰색 FxTint)
public static class WindBurstEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/WindBurst";
    const string MATERIAL_PATH = DIR + "/WindBurstParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string RES_PATH = "Assets/Resources/Effect/WindBurstEffect.prefab";
    const string STORM_RES_PATH = "Assets/Resources/Effect/WindStormEffect.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const int SIZE = 256;

    static readonly Color MINT = new Color(0.45f, 0.95f, 0.78f, 1f);
    static readonly Color DEEP = new Color(0.2f, 0.7f, 0.55f, 1f);
    static readonly Color WHITE = Color.white;

    public static readonly string[] NAMES = { "Burst_1_Bloom", "Burst_2_Curl", "Burst_3_Wide", "Burst_4_Pulse" };
    // (2026-12-20 사용자) 2 Curl 느낌으로 폭풍·태풍 (반복) → 만들 때 게임에 바로 연결
    const string STORM_CURL = "Storm_Curl", TYPHOON_CURL = "Typhoon_Curl";
    const string TYPHOON_RES_PATH = "Assets/Resources/Effect/WindTyphoonEffect.prefab";
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite cloud, curl, spiral, arc, glow, gleam, dot;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Item/Create Wind Burst Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        Save(NAMES[0], Bloom1, EffectType.WindBurst, loop: false);
        Save(NAMES[1], Curl2, EffectType.WindBurst, loop: false);
        Save(NAMES[2], Wide3, EffectType.WindBurst, loop: false);
        Save(NAMES[3], Pulse4, EffectType.WindStorm, loop: true); // 폭풍(용사가 될거야! 동안 반복)에 바로 쓸 수 있게
        Save(STORM_CURL, StormCurl, EffectType.WindStorm, loop: true);
        Save(TYPHOON_CURL, TyphoonCurl, EffectType.WindTyphoon, loop: true);
        AssetDatabase.SaveAssets();
        CopyTo(PathOf(STORM_CURL), STORM_RES_PATH);     // (2026-12-20 사용자) 폭풍 = 2 Curl 느낌
        CopyTo(PathOf(TYPHOON_CURL), TYPHOON_RES_PATH); // (2026-12-20 사용자) 태풍 = 2 Curl 느낌
        SetupEffectMaker();
        Debug.Log($"[WindBurstEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교 (칸 1~4 용사, 5~7 적)");
    }

    [MenuItem("Tools/Item/Setup EffectMaker For Wind Burst Effect")]
    static void SetupOnly() => SetupEffectMaker();

    [MenuItem("Tools/Item/Use Wind Burst Effect/1 Bloom")] static void U1() => CopyTo(PathOf(NAMES[0]), RES_PATH);
    [MenuItem("Tools/Item/Use Wind Burst Effect/2 Curl")] static void U2() => CopyTo(PathOf(NAMES[1]), RES_PATH);
    [MenuItem("Tools/Item/Use Wind Burst Effect/3 Wide")] static void U3() => CopyTo(PathOf(NAMES[2]), RES_PATH);
    [MenuItem("Tools/Item/Use Wind Storm Effect/6 Burst Pulse")] static void U4() => CopyTo(PathOf(NAMES[3]), STORM_RES_PATH);
    [MenuItem("Tools/Item/Use Wind Storm Effect/7 Curl")] static void U5() => CopyTo(PathOf(STORM_CURL), STORM_RES_PATH);
    [MenuItem("Tools/Item/Use Wind Typhoon Effect/10 Curl")] static void U6() => CopyTo(PathOf(TYPHOON_CURL), TYPHOON_RES_PATH);

    static void CopyTo(string src, string dst)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[WindBurstEffectBuilder] 후보 없음: {src} → Create Wind Burst Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        AssetDatabase.SaveAssets();
        Debug.Log($"[WindBurstEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst}");
    }
    #endregion

    #region 후보 (반경 약 1)
    // 1 Bloom: 가운데 번쩍 → 구름 덩어리 7개가 위·옆으로 피어오르며 커짐 + 초승달 3개 말려 올라감 + 바닥 소용돌이 + 반짝이·불티
    static void Bloom1(Transform b)
    {
        Ground(b, 1f, once: true);
        Flash(b, 2.2f);
        Clouds(b, "Clouds", count: 7, speed: 2.2f, size: 0.85f, life: 0.75f, arc: 200f, loop: false);
        Curls(b, "Curls", count: 3, speed: 2.6f, size: 0.8f, life: 0.6f, loop: false);
        Sparkles(b, count: 10, loop: false);
        Streaks(b, count: 10, loop: false);
    }

    // 2 Curl: 물결 초승달이 위로 크게 말려 올라감(5개) + 구름은 작게 + 바닥 소용돌이
    static void Curl2(Transform b)
    {
        Ground(b, 1f, once: true);
        Flash(b, 1.8f);
        Curls(b, "Curls", count: 5, speed: 3f, size: 1.05f, life: 0.65f, loop: false);
        Clouds(b, "Clouds", count: 4, speed: 1.6f, size: 0.6f, life: 0.6f, arc: 180f, loop: false);
        Sparkles(b, count: 8, loop: false);
        Streaks(b, count: 12, loop: false);
    }

    // 3 Wide: 낮고 넓게 = 구름이 바닥 둘레(타원)로 퍼짐 + 큰 바닥 소용돌이 2겹
    static void Wide3(Transform b)
    {
        Ground(b, 1.25f, once: true);
        Flash(b, 2.6f);
        var ps = Clouds(b, "Clouds", count: 9, speed: 2.6f, size: 0.75f, life: 0.7f, arc: 360f, loop: false);
        ps.transform.localScale = new Vector3(1f, 0.55f, 1f); // 납작한 타원으로 퍼짐
        Curls(b, "Curls", count: 2, speed: 2f, size: 0.7f, life: 0.55f, loop: false);
        Sparkles(b, count: 12, loop: false);
        Streaks(b, count: 14, loop: false);
    }

    // 4 Pulse: 0.5초마다 다시 터짐(폭풍 피해 간격) + 바닥 소용돌이는 계속 돎 (반복, Stop 때까지)
    static void Pulse4(Transform b)
    {
        Ground(b, 1f, once: false);
        Clouds(b, "Clouds", count: 5, speed: 2f, size: 0.7f, life: 0.6f, arc: 200f, loop: true);
        Curls(b, "Curls", count: 2, speed: 2.4f, size: 0.7f, life: 0.5f, loop: true);
        Sparkles(b, count: 4, loop: true);
        Streaks(b, count: 5, loop: true);
    }
    #endregion

    // (2026-12-20 사용자) 폭풍 = 4 Pulse 구조(가운데서 0.5초마다 피어나 느려지며 퍼짐 + 계속 도는 바닥 소용돌이) + 2 Curl 초승달 더 많이
    //   (2026-12-20 사용자) 크기 = 공격 범위: 바닥 소용돌이 = 반경 1 원(게임 크기 = 공격 범위), 구름·초승달 = 용사 둘레(반경 0.45)에서 사방으로 범위 끝까지
    static void StormCurl(Transform b)
    {
        Ground(b, 1f, once: false, round: true);
        var cl = Clouds(b, "Clouds", count: 7, speed: 2.4f, size: 0.6f, life: 0.6f, arc: 360f, loop: true);
        Ring(cl, 0.45f);
        var c = Curls(b, "Curls", count: 5, speed: 2.6f, size: 0.7f, life: 0.55f, loop: true);
        Ring(c, 0.4f);
        Sparkles(b, count: 5, loop: true);
        Streaks(b, count: 6, loop: true);
    }

    // (2026-12-20 사용자) 태풍 = 칼날(초승달·꼬리 호) 느낌 빼고 바람 느낌: 바닥 나선 + 구름이 가운데로 빨려들며 휘돎 + 휘어진 바람 줄기 + 반짝이
    //   크기 = 반경 1 원 (게임에서 태풍 반경 × 1.6)
    static void TyphoonCurl(Transform b)
    {
        Ground(b, 1f, once: false, round: true);
        Object.DestroyImmediate(b.Find("Ground/Arc").gameObject); // 칼날 같은 꼬리 호 뺌
        foreach (var p in b.Find("Ground").GetComponentsInChildren<FxPart>())
            p.spinSpeed *= 1.8f; // 태풍 = 더 빠르게 휘돎
        Swirl(b, "SwirlClouds", cloud, rate: 16f, life: 0.9f, size: 0.55f, orbit: 5f, pull: -0.5f, radius: 0.9f, order: 10, color: WHITE, stretch: false);
        Swirl(b, "InnerClouds", cloud, rate: 10f, life: 0.6f, size: 0.4f, orbit: 8f, pull: -0.3f, radius: 0.45f, order: 11, color: MINT, stretch: false);
        Swirl(b, "WindLines", dot, rate: 34f, life: 0.45f, size: 0.06f, orbit: 9f, pull: -0.6f, radius: 0.95f, order: 12, color: new Color(0.9f, 1f, 0.97f, 1f), stretch: true);
        Sparkles(b, count: 3, loop: true);
    }

    // 가운데를 휘돌며 빨려드는 파티클 (orbit = 초당 라디안, pull = 가운데로 당김, stretch = 바람 줄기처럼 늘임)
    static ParticleSystem Swirl(Transform b, string name, Sprite sprite, float rate, float life, float size, float orbit, float pull, float radius, int order, Color color, bool stretch)
    {
        var ps = NewParticles(b, name, sprite, true, order);
        var main = ps.main;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = color;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.35f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(orbit);
        vel.radial = new ParticleSystem.MinMaxCurve(pull);
        if (stretch)
        {
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.1f;
            rend.lengthScale = 1f;
        }
        else
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(2f, 4f);
        }
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        return ps;
    }

    // 사방(360°)으로, 반경 r 둘레에서 생겨 바깥으로
    static void Ring(ParticleSystem ps, float r)
    {
        var shape = ps.shape;
        shape.arc = 360f;
        shape.rotation = Vector3.zero;
        shape.radius = r;
        shape.radiusThickness = 0.3f;
    }

    static void Cycle(ParticleSystem ps, float sec)
    {
        var main = ps.main;
        main.duration = sec;
    }

    #region 부품
    static void Save(string name, System.Action<Transform> build, EffectType type, bool loop)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = WHITE; // 색은 그림에 들어 있음
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = type;
            fx.fadeIn = loop ? 0.15f : 0f;
            fx.hold = loop ? 0f : 0.75f;
            fx.fadeOut = 0.25f;
            fx.body = body;
            fx.appearFrom = loop ? 0.6f : 1f;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    // 바닥에 눕힌 소용돌이 (나선 + 꼬리 호), once = 커지며 한 번 / 아니면 계속 돎
    static void Ground(Transform b, float size, bool once, bool round = false)
    {
        var holder = new GameObject("Ground").transform;
        holder.SetParent(b, false);
        holder.localPosition = round ? Vector3.zero : new Vector3(0f, -0.15f, 0f);
        holder.localScale = new Vector3(1f, round ? 1f : 0.4f, 1f); // round = 공격 범위 원과 같게 (반경 1)
        var sp = Sprite(holder, "Spiral", spiral, DEEP, 0.75f, BACK, 20, 2f * size);
        var p1 = sp.gameObject.AddComponent<FxPart>();
        p1.spinSpeed = 360f;
        var ar = Sprite(holder, "Arc", arc, MINT, 0.9f, BACK, 21, 2.1f * size);
        var p2 = ar.gameObject.AddComponent<FxPart>();
        p2.spinSpeed = 520f;
        if (once)
        {
            foreach (var p in new[] { p1, p2 })
            {
                p.burstTime = 0.8f;
                p.startScale = 0.3f;
                p.endScale = 1f;
                p.fadeFrom = 0.45f;
            }
        }
        else
        {
            p1.alphaPulse = 0.3f;
            p2.scalePulse = 0.05f;
            p2.pulseSpeed = Mathf.PI * 4f; // 0.5초 주기
        }
    }

    static void Flash(Transform b, float to)
    {
        var f = Sprite(b, "Flash", glow, WHITE, 0.85f, FRONT, 14, 1f);
        var p = f.gameObject.AddComponent<FxPart>();
        p.burstTime = 0.25f;
        p.startScale = 0.4f;
        p.endScale = to;
        p.fadeFrom = 0.2f;
    }

    static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, bool loop, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = loop;
        main.duration = loop ? 0.5f : 1f; // 반복판 = 0.5초마다 다시 터짐
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = WHITE;
        main.maxParticles = 80;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = order;
        return ps;
    }

    static void Alpha(ParticleSystem ps, float holdUntil)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 위쪽(arc°, 가운데 = 위)으로 튀어나가 느려지며 커지는 구름 덩어리
    static ParticleSystem Clouds(Transform b, string name, int count, float speed, float size, float life, float arc, bool loop)
    {
        var ps = NewParticles(b, name, cloud, loop, 10);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        shape.arc = arc;
        shape.rotation = new Vector3(0f, 0f, 90f - arc * 0.5f); // 호 가운데가 위를 봄
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = speed * 0.15f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.25f), new Keyframe(0.35f, 1f), new Keyframe(1, 1.15f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        Alpha(ps, 0.55f);
        return ps;
    }

    // 말려 올라가는 물결 초승달 (위쪽으로, 돌면서)
    static ParticleSystem Curls(Transform b, string name, int count, float speed, float size, float life, bool loop)
    {
        var ps = NewParticles(b, name, curl, loop, 11);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        shape.arc = 120f;
        shape.rotation = new Vector3(0f, 0f, 30f);
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.3f;
        lim.limit = speed * 0.15f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.4f, 1f), new Keyframe(1, 1.1f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(1.5f, 3f); // 말리듯 돎
        Alpha(ps, 0.5f);
        return ps;
    }

    // 4갈래 반짝이 (위로 떠오르며 깜빡)
    static void Sparkles(Transform b, int count, bool loop)
    {
        var ps = NewParticles(b, "Sparkles", gleam, loop, 13);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startColor = new Color(0.9f, 1f, 0.95f, 1f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.05f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;
        shape.arc = 180f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.5f, 0.5f), new Keyframe(0.7f, 1f), new Keyframe(1, 0f)));
        Alpha(ps, 0.7f);
    }

    // 사방으로 빠르게 튀는 가는 불티 줄
    static void Streaks(Transform b, int count, bool loop)
    {
        var ps = NewParticles(b, "Streaks", dot, loop, 12);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
        main.startColor = new Color(0.85f, 1f, 0.95f, 1f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.15f;
        lim.limit = 1.5f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.06f;
        rend.lengthScale = 2f;
        Alpha(ps, 0.4f);
    }

    static Material EnsureMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (m != null)
            return m;
        m = new Material(Shader.Find("Sprites/Default"));
        AssetDatabase.CreateAsset(m, MATERIAL_PATH);
        return m;
    }
    #endregion

    #region 그림 (지름 1 유닛, 색 들어 있음. 없을 때만 만듦 → 다시 그리려면 png 지우고 메뉴)
    static void LoadSprites()
    {
        cloud = EnsureSprite("FxToonCloud", CloudPixel);
        curl = EnsureSprite("FxToonCurl", CurlPixel);
        spiral = Load("FxSpiral");
        arc = Load("ImmuneArc");
        glow = Load("FxCoreGlow");
        gleam = Load("FxGleam");
        dot = Load("ImmuneDot");
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    static readonly Vector3[] LOBES =
    {
        new Vector3(0f, -0.12f, 0.5f), new Vector3(-0.42f, -0.28f, 0.36f), new Vector3(0.42f, -0.3f, 0.34f),
        new Vector3(-0.2f, 0.28f, 0.42f), new Vector3(0.28f, 0.24f, 0.38f), new Vector3(0.02f, 0.5f, 0.3f),
    };

    // 만화풍 구름 덩어리: 동그라미 여러 개를 합친 모양, 안 = 민트(가운데 진하게 → 가장자리 밝게), 테두리 = 흰빛 + 바깥 은은한 번짐
    static Color CloudPixel(float x, float y)
    {
        float d = float.MaxValue;
        foreach (var l in LOBES)
            d = Mathf.Min(d, R(x - l.x, y - l.y) - l.z);
        return Toon(d, y);
    }

    // 물결 초승달: 큰 원에서 오른쪽 아래로 비낀 원을 뺀 모양 (양 끝이 가늘어짐)
    static Color CurlPixel(float x, float y)
    {
        float d1 = R(x, y) - 0.85f;
        float d2 = 0.7f - R(x - 0.28f, y + 0.22f);
        return Toon(Mathf.Max(d1, d2), y);
    }

    // d < 0 = 안쪽. 테두리(안쪽 0.09) 흰빛, 안 = 민트 채움, 바깥 0.07 = 번짐
    static Color Toon(float d, float y)
    {
        const float RIM = 0.09f, GLOW = 0.07f;
        if (d > GLOW)
            return Color.clear;
        if (d > 0f)
        {
            float a = 1f - d / GLOW;
            return new Color(0.85f, 1f, 0.95f, a * a * 0.6f);
        }
        if (d > -RIM)
        {
            float k = 1f - (-d / RIM); // 가장자리 1 → 안쪽 0
            Color rim = Color.Lerp(new Color(0.75f, 1f, 0.92f), Color.white, k);
            return new Color(rim.r, rim.g, rim.b, Mathf.Lerp(0.85f, 1f, k));
        }
        float inner = Mathf.Clamp01(-d / 0.45f);                       // 0 가장자리 → 1 가운데
        Color fill = Color.Lerp(MINT, DEEP, inner * 0.8f);
        fill = Color.Lerp(fill, Color.white, Mathf.Clamp01(y) * 0.25f); // 위쪽은 조금 밝게
        return new Color(fill.r, fill.g, fill.b, Mathf.Lerp(0.8f, 0.5f, inner));
    }

    static Sprite EnsureSprite(string name, System.Func<float, float, Color> pixel)
    {
        string path = $"{SPRITE_DIR}/{name}.png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
            for (int py = 0; py < SIZE; py++)
                for (int px = 0; px < SIZE; px++)
                    tex.SetPixel(px, py, pixel((px + 0.5f) / SIZE * 2f - 1f, (py + 0.5f) / SIZE * 2f - 1f));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = SIZE;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[WindBurstEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[WindBurstEffectBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type target = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(target, "Caster");
        int enemy = (int)System.Enum.Parse(target, "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < 4 ? PathOf(NAMES[i]) : i < 7 ? PathOf(NAMES[i - 4]) : i == 7 ? PathOf(STORM_CURL) : PathOf(TYPHOON_CURL);
            targets[i] = i < 4 || i == 7 ? caster : enemy; // 칸 8 = 폭풍(용사), 칸 9 = 태풍(적)
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "민트 만화풍 터짐 (칸 1~4 용사, 5~7 적에게, 8 폭풍 Curl, 9 태풍 Curl)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 1.3f);
        Set("loopTime", 2.5f);
        Set("maxLife", 3f);
        Set("effectScale", 1.2f);
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
