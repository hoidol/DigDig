using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 코어 풍 초월 "폭풍"(AwakenStormHeroCore) 이펙트 → EffectMaker로 비교해서 고름
// - 메뉴 Tools/Item/Create Wind Storm Effect Candidates (EffectMaker): 3.Prefabs/Effect/WindStorm 에 후보 5개(다시 실행하면 새로 만듦)
//   + EffectMaker 설정(용도 "코어 풍 초월 폭풍", 시전자 = 슬라임, 칸 1~5 = 시전자 따라다님, 반복)
// - 메뉴 Tools/Item/Use Wind Storm Effect/N: 고른 후보를 Resources/Effect/WindStormEffect 로 복사 (EffectType.WindStorm)
//   → 용사가 될거야! 동안 용사를 따라다님, 크기 = 용사 공격 범위 (프리팹 반경 1 = 크기 1), 색 = FxTint(바람 색)
// (2026-12-20 사용자) 태풍(AwakenTyphoonHeroCore)도 같은 메뉴: 후보 4개 = EffectMaker 칸 6~9(가까운 적을 따라다님)
//   고르기 = Tools/Item/Use Wind Typhoon Effect/N → Resources/Effect/WindTyphoonEffect (EffectType.WindTyphoon), 게임 크기 = 태풍 반경
// 루트 = FxEffect(hold 0 = 끝날 때까지 유지) + FxTint, 부품 = FxPart(회전·맥박) + 파티클(Local, 용사와 같이 움직임). 값은 프리팹 인스펙터에서 직접 고쳐도 됨
public static class WindStormEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/WindStorm";
    const string MATERIAL_PATH = DIR + "/WindStormParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string RES_PATH = "Assets/Resources/Effect/WindStormEffect.prefab";
    const string TYPHOON_RES_PATH = "Assets/Resources/Effect/WindTyphoonEffect.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const float D = 2f; // 그림 지름 1 유닛 → 반경 1 = 크기 2

    static readonly Color WIND = new Color(0.7f, 1f, 0.8f, 1f); // ElementHeroCores.WIND_COLOR
    static readonly Color WHITE = Color.white;

    public static readonly string[] NAMES = { "Storm_1_Vortex", "Storm_2_Gale", "Storm_3_Wall", "Storm_4_Dust", "Storm_5_Blades" };
    public static readonly string[] TYPHOON_NAMES = { "Typhoon_6_Funnel", "Typhoon_7_Cyclone", "Typhoon_8_Gust", "Typhoon_9_DustDevil" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite spiral, disc, softRing, arc, dashRing, puff, dot;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Item/Create Wind Storm Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform, FxTint>[] builds = { Vortex1, Gale2, Wall3, Dust4, Blades5 };
        for (int i = 0; i < NAMES.Length; i++)
            Save(NAMES[i], builds[i], EffectType.WindStorm);
        System.Action<Transform, FxTint>[] typhoons = { Funnel6, Cyclone7, Gust8, DustDevil9 };
        for (int i = 0; i < TYPHOON_NAMES.Length; i++)
            Save(TYPHOON_NAMES[i], typhoons[i], EffectType.WindTyphoon);
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RES_PATH) == null)
            Use(0); // 아직 고른 게 없으면 1번으로 우선 연결 (게임에서 바로 보임)
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TYPHOON_RES_PATH) == null)
            UseTyphoon(0);
        Debug.Log($"[WindStormEffectBuilder] 폭풍 후보 {NAMES.Length}개(칸 1~5) + 태풍 후보 {TYPHOON_NAMES.Length}개(칸 6~9) → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Item/Use Wind Storm Effect/N · Use Wind Typhoon Effect/N");
    }

    [MenuItem("Tools/Item/Setup EffectMaker For Wind Storm Effect")]
    static void SetupOnly() => SetupEffectMaker();

    [MenuItem("Tools/Item/Use Wind Storm Effect/1 Vortex")] static void U1() => Use(0);
    [MenuItem("Tools/Item/Use Wind Storm Effect/2 Gale")] static void U2() => Use(1);
    [MenuItem("Tools/Item/Use Wind Storm Effect/3 Wall")] static void U3() => Use(2);
    [MenuItem("Tools/Item/Use Wind Storm Effect/4 Dust")] static void U4() => Use(3);
    [MenuItem("Tools/Item/Use Wind Storm Effect/5 Blades")] static void U5() => Use(4);

    [MenuItem("Tools/Item/Use Wind Typhoon Effect/6 Funnel")] static void T6() => UseTyphoon(0);
    [MenuItem("Tools/Item/Use Wind Typhoon Effect/7 Cyclone")] static void T7() => UseTyphoon(1);
    [MenuItem("Tools/Item/Use Wind Typhoon Effect/8 Gust")] static void T8() => UseTyphoon(2);
    [MenuItem("Tools/Item/Use Wind Typhoon Effect/9 DustDevil")] static void T9() => UseTyphoon(3);

    public static void Use(int i) => CopyTo(PathOf(NAMES[i]), RES_PATH);
    public static void UseTyphoon(int i) => CopyTo(PathOf(TYPHOON_NAMES[i]), TYPHOON_RES_PATH);

    static void CopyTo(string src, string dst)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[WindStormEffectBuilder] 후보 없음: {src} → Create Wind Storm Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        AssetDatabase.SaveAssets();
        Debug.Log($"[WindStormEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst}");
    }
    #endregion

    #region 후보 1~5 (반복, 반경 1)
    // 1 Vortex: 바닥에 큰 소용돌이(나선)가 빠르게 돎 + 옅은 바닥 원 + 바깥 점선 고리 반대로 돎 + 안쪽으로 빨려드는 바람 알갱이
    static void Vortex1(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.18f, BACK, 20, D, alphaPulse: 0.3f);
        Loop(b, "Spiral", spiral, WIND, 0.55f, BACK, 21, D * 0.95f, spin: 260f);
        Loop(b, "SpiralCore", spiral, WHITE, 0.35f, BACK, 22, D * 0.55f, spin: 380f);
        Loop(b, "Edge", dashRing, WIND, 0.5f, BACK, 23, D, spin: -90f);
        Streaks(b, "Wind", dot, rate: 30f, radius: 1f, orbit: 4f, inward: -0.8f, size: 0.09f, life: 0.8f, stretch: true);
        tint.lightParts = new[] { b.Find("SpiralCore") };
    }

    // 2 Gale: 꼬리 달린 바람 줄기(호) 3겹이 서로 다른 반경·속도로 휘몰아침 + 줄기 따라 도는 알갱이
    static void Gale2(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.12f, BACK, 20, D);
        Loop(b, "Arc1", arc, WHITE, 0.85f, FRONT, 10, D * 1f, spin: 420f);
        var a2 = Loop(b, "Arc2", arc, WIND, 0.75f, FRONT, 9, D * 0.72f, spin: 540f);
        a2.transform.localRotation = Quaternion.Euler(0, 0, 60f);
        var a3 = Loop(b, "Arc3", arc, WIND, 0.6f, FRONT, 8, D * 0.45f, spin: 680f);
        a3.transform.localRotation = Quaternion.Euler(0, 0, 120f);
        Streaks(b, "Wind", dot, rate: 40f, radius: 0.95f, orbit: 7f, inward: 0f, size: 0.08f, life: 0.5f, stretch: true);
        tint.lightParts = new[] { b.Find("Arc1") };
    }

    // 3 Wall: 범위 끝에 바람 벽(부드러운 고리가 숨쉬듯 + 점선 고리 2겹 반대로) + 테두리 따라 빠르게 도는 바람 줄
    static void Wall3(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.15f, BACK, 20, D, alphaPulse: 0.25f);
        Loop(b, "Wall", softRing, WIND, 0.7f, BACK, 21, D, scalePulse: 0.04f, alphaPulse: 0.3f);
        Loop(b, "Dash1", dashRing, WHITE, 0.55f, FRONT, 9, D * 0.97f, spin: 200f);
        Loop(b, "Dash2", dashRing, WIND, 0.45f, FRONT, 8, D * 0.88f, spin: -150f);
        Streaks(b, "Wind", dot, rate: 50f, radius: 1f, orbit: 6f, inward: 0f, size: 0.1f, life: 0.45f, stretch: true, thickness: 0.1f);
        tint.lightParts = new[] { b.Find("Dash1") };
    }

    // 4 Dust: 흙먼지 구름이 범위 안을 휘돌며 흩날림 (만화풍 동글 먼지) + 옅은 소용돌이
    static void Dust4(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.12f, BACK, 20, D);
        Loop(b, "Spiral", spiral, WIND, 0.3f, BACK, 21, D * 0.9f, spin: 200f);
        var ps = Streaks(b, "Dust", puff, rate: 18f, radius: 0.85f, orbit: 3.5f, inward: 0f, size: 0.32f, life: 1.1f, stretch: false);
        var col = ps.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WIND, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.25f), new GradientAlphaKey(0.4f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        Streaks(b, "Wind", dot, rate: 25f, radius: 0.9f, orbit: 5f, inward: 0f, size: 0.07f, life: 0.5f, stretch: true);
    }

    // 5 Blades: 예전 코드 회오리(4갈래 팔)처럼 꼬리 호 4개가 범위 끝을 빠르게 돎 + 가운데 작은 소용돌이
    static void Blades5(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.12f, BACK, 20, D);
        var spinner = new GameObject("Arms").transform;
        spinner.SetParent(b, false);
        spinner.gameObject.AddComponent<FxPart>().spinSpeed = 420f;
        for (int i = 0; i < 2; i++) // ImmuneArc = 마주 보는 호 2개 → 2장을 90° 엇갈려 4갈래
        {
            var arm = Part(spinner, $"Arm{i}", arc, i == 0 ? WHITE : WIND, 0.85f, FRONT, 10 - i, D);
            arm.transform.localRotation = Quaternion.Euler(0, 0, 90f * i);
        }
        Loop(b, "Core", spiral, WHITE, 0.45f, BACK, 21, D * 0.4f, spin: 500f);
        Streaks(b, "Wind", dot, rate: 30f, radius: 1f, orbit: 7f, inward: 0f, size: 0.08f, life: 0.4f, stretch: true, thickness: 0.15f);
        tint.lightParts = new[] { spinner.Find("Arm0") };
    }
    #endregion

    #region 태풍 후보 6~9 (반복, 반경 1, 경로를 따라 움직임 → 알갱이는 Local)
    // 납작한 타원 고리를 위로 갈수록 크게 쌓아 깔때기(회오리) 모양 + 고리마다 다른 속도로 돎
    static void FunnelRings(Transform b, int count, float spinBase, float alpha)
    {
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            var holder = new GameObject($"Ring{i}").transform;
            holder.SetParent(b, false);
            holder.localPosition = new Vector3(0f, Mathf.Lerp(-0.35f, 0.9f, t), 0f);
            holder.localScale = new Vector3(1f, 0.38f, 1f); // 눕힌 고리 = 타원
            var r = Loop(holder, "Arc", arc, i % 2 == 0 ? WHITE : WIND, Mathf.Lerp(alpha, alpha * 0.6f, t), FRONT, 10 + i, D * Mathf.Lerp(0.35f, 1f, t),
                spin: spinBase * Mathf.Lerp(1.4f, 0.8f, t));
            r.transform.localRotation = Quaternion.Euler(0, 0, i * 37f);
        }
    }

    // 6 Funnel: 위로 넓어지는 회오리 깔때기(타원 호 5겹) + 발밑 소용돌이 + 위로 솟는 바람 알갱이
    static void Funnel6(Transform b, FxTint tint)
    {
        var foot = Loop(b, "Foot", spiral, WIND, 0.5f, BACK, 21, D * 0.8f, spin: 500f);
        foot.transform.localScale = new Vector3(D * 0.8f, D * 0.8f * 0.45f, 1f);
        foot.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        FunnelRings(b, 5, 600f, 0.85f);
        var ps = Streaks(b, "Rising", dot, rate: 30f, radius: 0.5f, orbit: 8f, inward: 0.2f, size: 0.08f, life: 0.6f, stretch: true);
        var vel = ps.velocityOverLifetime;
        vel.y = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
        tint.lightParts = new[] { b.Find("Ring0/Arc") };
    }

    // 7 Cyclone: 바닥에서 보는 큰 소용돌이(나선 2겹 빠르게) + 꼬리 호 + 안으로 빨려드는 바람 줄
    static void Cyclone7(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.2f, BACK, 20, D, alphaPulse: 0.3f);
        Loop(b, "Spiral", spiral, WIND, 0.7f, BACK, 21, D, spin: 520f);
        Loop(b, "SpiralCore", spiral, WHITE, 0.5f, BACK, 22, D * 0.55f, spin: 760f);
        Loop(b, "Arc", arc, WHITE, 0.8f, FRONT, 10, D * 0.9f, spin: 640f);
        Streaks(b, "Suck", dot, rate: 45f, radius: 1.05f, orbit: 9f, inward: -1.5f, size: 0.09f, life: 0.55f, stretch: true, thickness: 0.2f);
        tint.lightParts = new[] { b.Find("SpiralCore") };
    }

    // 8 Gust: 꼬리 호 3겹이 엇갈려 아주 빠르게 돎(맥박) + 점선 고리 + 바람 줄
    static void Gust8(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.15f, BACK, 20, D);
        Loop(b, "Arc1", arc, WHITE, 0.9f, FRONT, 10, D, spin: 720f, scalePulse: 0.06f);
        var a2 = Loop(b, "Arc2", arc, WIND, 0.8f, FRONT, 9, D * 0.7f, spin: -560f, scalePulse: 0.06f);
        a2.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        var a3 = Loop(b, "Arc3", arc, WIND, 0.7f, FRONT, 8, D * 0.42f, spin: 900f);
        a3.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        Loop(b, "Dash", dashRing, WIND, 0.45f, BACK, 21, D, spin: 240f);
        Streaks(b, "Wind", dot, rate: 50f, radius: 1f, orbit: 10f, inward: 0f, size: 0.09f, life: 0.4f, stretch: true);
        tint.lightParts = new[] { b.Find("Arc1") };
    }

    // 9 DustDevil: 흙먼지 회오리 = 깔때기 고리 4겹 + 먼지 구름이 휘돌며 솟음
    static void DustDevil9(Transform b, FxTint tint)
    {
        Loop(b, "Floor", disc, WIND, 0.15f, BACK, 20, D * 0.8f);
        FunnelRings(b, 4, 520f, 0.7f);
        var dust = Streaks(b, "Dust", puff, rate: 22f, radius: 0.6f, orbit: 6f, inward: 0.3f, size: 0.3f, life: 0.9f, stretch: false);
        var dv = dust.velocityOverLifetime;
        dv.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        var col = dust.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WIND, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        Streaks(b, "Wind", dot, rate: 30f, radius: 0.8f, orbit: 9f, inward: 0f, size: 0.07f, life: 0.45f, stretch: true);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform, FxTint> build, EffectType type)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = WIND;
            tint.lightAmount = 0.3f;
            build(body, tint);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = type;
            fx.fadeIn = 0.2f;   // 범위 밖에서 휘감아 들듯 커지며 나타남
            fx.hold = 0f;       // 용사가 될거야!가 끝날 때(Stop)까지
            fx.fadeOut = 0.35f;
            fx.body = body;
            fx.appearFrom = 0.6f;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size)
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

    // 반복 부품 (회전·맥박)
    static SpriteRenderer Loop(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size,
        float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f)
    {
        var sr = Part(parent, name, sprite, color, alpha, layer, order, size);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.spinSpeed = spin;
        p.scalePulse = scalePulse;
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = 3f;
        return sr;
    }

    // 범위 안을 돌며 흩날리는 알갱이 (반복, Local = 용사와 같이 움직임). orbit = 회전 속도(라디안/초), inward = 안쪽(-)·바깥(+)으로
    static ParticleSystem Streaks(Transform parent, string name, Sprite sprite, float rate, float radius, float orbit, float inward,
        float size, float life, bool stretch, float thickness = 0.8f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = WHITE;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = thickness;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f); // 궤도 x·y·z는 같은 방식(두 값 사이)이어야 함
        vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(orbit * 0.8f, orbit);
        vel.radial = new ParticleSystem.MinMaxCurve(inward);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1, 0f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WIND, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 12;
        if (stretch)
        {
            rend.renderMode = ParticleSystemRenderMode.Stretch; // 도는 방향으로 길게 = 바람 줄
            rend.velocityScale = 0.08f;
            rend.lengthScale = 1.5f;
        }
        return ps;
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

    static void LoadSprites()
    {
        spiral = Load("FxSpiral");
        disc = Load("FxSoftDisc");
        softRing = Load("FxSoftRing");
        arc = Load("ImmuneArc");
        dashRing = Load("ImmuneDashRing");
        puff = Load("FxPuff");
        dot = Load("ImmuneDot");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[WindStormEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[WindStormEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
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
            int t = i - NAMES.Length;
            cells[i] = i < NAMES.Length ? PathOf(NAMES[i]) : t < TYPHOON_NAMES.Length ? PathOf(TYPHOON_NAMES[t]) : "";
            targets[i] = i < NAMES.Length ? caster : enemy; // 폭풍 = 용사, 태풍 = 가까운 적을 따라다님
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "코어 풍 초월 폭풍(칸 1~5, 용사) · 태풍(칸 6~9, 적)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 4f);
        Set("loopTime", 3f);
        Set("maxLife", 4f);
        Set("effectScale", 2f); // 용사 공격 범위 약 2 기준
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
