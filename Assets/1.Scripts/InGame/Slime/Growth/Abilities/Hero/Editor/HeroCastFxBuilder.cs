using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-10 사용자) 용사가 스킬을 쓸 때마다 용사를 강조하는 반짝임 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Hero Cast Effect Candidates (EffectMaker): 3.Prefabs/Effect/HeroCast 에 후보 6개(다시 실행하면 새로 만듦)
//   + EffectMaker 설정(용도 "용사 스킬 발동 반짝임", 시전자 = 슬라임, 칸 1~6 = Caster 따라다님)
// - 메뉴 Tools/Hero/Use Hero Cast Effect/N: 고른 후보를 Resources/Effect/HeroCastEffect 로 복사 (EffectType.HeroCast)
//   → HeroSlimeAbility.FinishUse가 스킬을 쓸 때마다 용사 몸을 따라다니며 재생, 색 = 용사 에너지 색(FxTint, 가운데 빛은 흰빛 유지)
// 루트 = FxEffect(나타남·유지·사라짐 시간) + FxTint, 부품 = FxPart(한 번 터짐/반복) + 파티클. 값은 프리팹 인스펙터에서 직접 고쳐도 됨
public static class HeroCastFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/HeroCast";
    const string MATERIAL_PATH = DIR + "/HeroCastParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string RES_PATH = "Assets/Resources/Effect/HeroCastEffect.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const int SIZE = 256;

    // 미리보기 색 (게임에선 용사 에너지 색으로 덮어씀)
    static readonly Color PREVIEW = new Color(1f, 0.85f, 0.4f, 1f);
    static readonly Color WHITE = Color.white;

    public static readonly string[] NAMES = { "Cast_1_Gleam", "Cast_2_Halo", "Cast_3_Pillar", "Cast_4_Twinkle", "Cast_5_Rays", "Cast_6_StarBurst" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite gleam, coreGlow, ray, ring, softRing, dot, spark, star5, burst8;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Hero Cast Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform, FxTint>[] builds ={ Gleam1, Halo2, Pillar3, Twinkle4, Rays5, StarBurst6 };
        for (int i = 0; i < NAMES.Length; i++)
            Save(NAMES[i], builds[i]);
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RES_PATH) == null)
            Use(0); // 아직 고른 게 없으면 1번으로 우선 연결 (게임에서 바로 보임)
        Debug.Log($"[HeroCastFxBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Hero/Use Hero Cast Effect/N");
    }

    [MenuItem("Tools/Hero/Setup EffectMaker For Hero Cast Effect")]
    static void SetupOnly() => SetupEffectMaker();

    [MenuItem("Tools/Hero/Use Hero Cast Effect/1 Gleam")] static void U1() => Use(0);
    [MenuItem("Tools/Hero/Use Hero Cast Effect/2 Halo")] static void U2() => Use(1);
    [MenuItem("Tools/Hero/Use Hero Cast Effect/3 Pillar")] static void U3() => Use(2);
    [MenuItem("Tools/Hero/Use Hero Cast Effect/4 Twinkle")] static void U4() => Use(3);
    [MenuItem("Tools/Hero/Use Hero Cast Effect/5 Rays")] static void U5() => Use(4);
    [MenuItem("Tools/Hero/Use Hero Cast Effect/6 StarBurst")] static void U6() => Use(5);

    public static void Use(int i)
    {
        string src = PathOf(NAMES[i]);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[HeroCastFxBuilder] 후보 없음: {src} → Create Hero Cast Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(RES_PATH);
        AssetDatabase.CopyAsset(src, RES_PATH);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroCastFxBuilder] 용사 스킬 발동 반짝임 = {NAMES[i]} → {RES_PATH}");
    }
    #endregion

    #region 후보 1~6 (한 번, 약 0.8초)
    // 1 Gleam: 큰 4갈래 반짝(애니 "반짝!") + 45° 작은 반짝이 뒤따라 + 뒤 빛 번쩍 + 알갱이 사방으로
    static void Gleam1(Transform b, FxTint tint)
    {
        Burst(b, "Flash", coreGlow, PREVIEW, 0.85f, BACK, 20, time: 0.4f, from: 0.6f, to: 2.2f, fade: 0.25f);
        var main = Burst(b, "Gleam", gleam, WHITE, 1f, FRONT, 12, time: 0.45f, from: 0.2f, to: 2.0f, fade: 0.45f);
        main.GetComponent<FxPart>().spinSpeed = 60f;
        var sub = Burst(b, "Gleam45", gleam, PREVIEW, 0.9f, FRONT, 11, time: 0.4f, from: 0.2f, to: 1.2f, fade: 0.4f);
        sub.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        sub.GetComponent<FxPart>().delay = 0.06f;
        sub.GetComponent<FxPart>().spinSpeed = -90f;
        Sparks(b, "Sparks", spark, count: 12, speed: 4.5f, size: 0.22f, life: 0.5f);
        tint.lightParts = new[] { main.transform };
    }

    // 2 Halo: 몸 뒤 둥근 후광이 부풀고 + 빛 고리 2겹이 퍼짐 + 몸 둘레에 반짝이가 톡톡
    static void Halo2(Transform b, FxTint tint)
    {
        var halo = Burst(b, "Halo", coreGlow, PREVIEW, 0.9f, BACK, 20, time: 0.55f, from: 0.8f, to: 1.9f, fade: 0.45f);
        Burst(b, "Ring1", softRing, WHITE, 1f, FRONT, 10, time: 0.35f, from: 0.3f, to: 2.0f, fade: 0.3f);
        var r2 = Burst(b, "Ring2", softRing, PREVIEW, 0.85f, FRONT, 10, time: 0.4f, from: 0.3f, to: 2.6f, fade: 0.3f);
        r2.GetComponent<FxPart>().delay = 0.1f;
        Twinkles(b, "Twinkles", gleam, count: 9, radius: 0.65f, size: 0.4f, life: 0.35f, over: 0.5f);
        tint.lightParts = new[] { b.Find("Ring1") };
    }

    // 3 Pillar: 발밑에서 위로 빛기둥 + 위로 솟는 빛 알갱이 + 머리 위 반짝
    static void Pillar3(Transform b, FxTint tint)
    {
        var beam = Burst(b, "Beam", ray, PREVIEW, 0.9f, BACK, 20, time: 0.6f, from: 0.3f, to: 1f, fade: 0.35f);
        beam.transform.localScale = new Vector3(0.9f, 3.2f, 1f);
        beam.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        var core = Burst(b, "BeamCore", ray, WHITE, 0.9f, FRONT, 8, time: 0.45f, from: 0.2f, to: 1f, fade: 0.3f);
        core.transform.localScale = new Vector3(0.35f, 3f, 1f);
        core.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        Burst(b, "Foot", softRing, PREVIEW, 0.9f, BACK, 21, time: 0.45f, from: 0.4f, to: 1.6f, fade: 0.3f).transform.localPosition = new Vector3(0f, -0.35f, 0f);
        var top = Burst(b, "TopGleam", gleam, WHITE, 1f, FRONT, 12, time: 0.4f, from: 0.2f, to: 1.1f, fade: 0.45f);
        top.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        top.GetComponent<FxPart>().delay = 0.12f;
        Rising(b, "Rising", dot, count: 16, radius: 0.45f, size: 0.13f, life: 0.6f);
        tint.lightParts = new[] { core.transform, top.transform };
    }

    // 4 Twinkle: 몸 둘레 여기저기서 작은 반짝이가 차례로 톡톡 (번쩍임은 약하게) + 은은한 뒤 빛
    static void Twinkle4(Transform b, FxTint tint)
    {
        Burst(b, "Glow", coreGlow, PREVIEW, 0.85f, BACK, 20, time: 0.6f, from: 0.9f, to: 1.7f, fade: 0.4f);
        Twinkles(b, "TwinklesBig", gleam, count: 10, radius: 0.7f, size: 0.85f, life: 0.4f, over: 0.55f);
        Twinkles(b, "TwinklesSmall", spark, count: 18, radius: 0.85f, size: 0.32f, life: 0.3f, over: 0.6f);
    }

    // 5 Rays: 몸 뒤로 빛줄기 8개가 돌며 퍼짐(후광) + 앞 반짝 + 고리
    static void Rays5(Transform b, FxTint tint)
    {
        var spinner = new GameObject("Rays").transform;
        spinner.SetParent(b, false);
        var sp = spinner.gameObject.AddComponent<FxPart>();
        sp.spinSpeed = 70f;
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 45f;
            var holder = new GameObject($"Ray{i}").transform;
            holder.SetParent(spinner, false);
            holder.localRotation = Quaternion.Euler(0, 0, ang);
            var r = Burst(holder, "Ray", ray, i % 2 == 0 ? PREVIEW : WHITE, i % 2 == 0 ? 0.85f : 0.6f, BACK, 20, time: 0.55f, from: 0.2f, to: 1f, fade: 0.35f);
            r.transform.localScale = new Vector3(0.35f, i % 2 == 0 ? 2.4f : 1.7f, 1f);
            r.transform.localPosition = new Vector3(0f, i % 2 == 0 ? 1.0f : 0.75f, 0f);
        }
        Burst(b, "Glow", coreGlow, PREVIEW, 0.7f, BACK, 21, time: 0.45f, from: 0.6f, to: 1.5f, fade: 0.3f);
        Burst(b, "Ring", softRing, WHITE, 0.9f, FRONT, 10, time: 0.35f, from: 0.4f, to: 2.2f, fade: 0.3f);
        var g = Burst(b, "Gleam", gleam, WHITE, 1f, FRONT, 12, time: 0.35f, from: 0.2f, to: 1.4f, fade: 0.4f);
        tint.lightParts = new[] { g.transform, b.Find("Ring") };
    }

    // 6 StarBurst: 뾰족한 별빛 번쩍 + 별 조각이 사방으로 튐 + 가운데 반짝
    static void StarBurst6(Transform b, FxTint tint)
    {
        var flash = Burst(b, "Burst", burst8, PREVIEW, 0.8f, BACK, 20, time: 0.3f, from: 0.4f, to: 2.0f, fade: 0.2f);
        flash.GetComponent<FxPart>().spinSpeed = 120f;
        Burst(b, "Glow", coreGlow, WHITE, 0.7f, BACK, 21, time: 0.35f, from: 0.6f, to: 1.6f, fade: 0.2f);
        var g = Burst(b, "Gleam", gleam, WHITE, 1f, FRONT, 12, time: 0.4f, from: 0.3f, to: 1.6f, fade: 0.45f);
        g.GetComponent<FxPart>().spinSpeed = 45f;
        Sparks(b, "Stars", star5, count: 10, speed: 5f, size: 0.28f, life: 0.55f, spin: true);
        Sparks(b, "Dots", dot, count: 12, speed: 3.5f, size: 0.12f, life: 0.45f);
        tint.lightParts = new[] { g.transform, b.Find("Glow") };
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform, FxTint> build)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = PREVIEW;
            tint.lightAmount = 0.25f;
            build(body, tint);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.HeroCast;
            fx.fadeIn = 0.06f; // 짧게 커지며 나타남 (Body appearFrom → 1)
            fx.hold = 0.55f;
            fx.fadeOut = 0.3f;
            fx.body = body;
            fx.appearFrom = 0.7f;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        go.AddComponent<FxPart>();
        return sr;
    }

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float time, float from, float to, float fade)
    {
        var sr = Part(parent, name, sprite, color, alpha, layer, order);
        var p = sr.GetComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // 용사가 움직여도 튄 알갱이는 제자리
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = color;
        main.maxParticles = 60;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 13;
        return ps;
    }

    static void FadeColor(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 한 번에 사방으로 튀는 알갱이
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, bool spin = false)
    {
        var ps = NewParticles(parent, name, sprite, WHITE);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        if (spin)
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.2f;
        lim.limit = speed * 0.25f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        if (spin)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        }
        FadeColor(ps, WHITE, PREVIEW);
    }

    // 몸 둘레 여기저기서 커졌다 작아지는 반짝이 (over초 동안 count개)
    static void Twinkles(Transform parent, string name, Sprite sprite, int count, float radius, float size, float life, float over)
    {
        var ps = NewParticles(parent, name, sprite, WHITE);
        var main = ps.main;
        main.duration = over;
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // 몸에 붙어 있음
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        var em = ps.emission;
        em.rateOverTime = count / over;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) }); // 첫 순간부터 보이게
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.6f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0f), new Keyframe(0.3f, 1f), new Keyframe(1, 0f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        FadeColor(ps, WHITE, PREVIEW);
    }

    // 아래에서 위로 솟는 알갱이
    static void Rising(Transform parent, string name, Sprite sprite, int count, float radius, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, WHITE);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count / 2)), new ParticleSystem.Burst(0.15f, (short)(count - count / 2)) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.position = new Vector3(0f, -0.3f, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.2f)));
        FadeColor(ps, WHITE, PREVIEW);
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

    #region 그림 (흰색, 지름 1 유닛. 새 그림 3개는 없을 때만 만듦)
    static void LoadSprites()
    {
        gleam = EnsureSprite("FxGleam", GleamPixel);
        coreGlow = EnsureSprite("FxCoreGlow", CoreGlowPixel);
        ray = EnsureSprite("FxRay", RayPixel);
        ring = Load("ImmuneRing");
        softRing = Load("FxSoftRing") ?? ring;
        dot = Load("ImmuneDot");
        spark = Load("ImmuneSpark");
        star5 = Load("FxStar5") ?? spark;
        burst8 = Load("FxBurst8") ?? coreGlow;
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    // 날카로운 4갈래 반짝 (가로·세로로 가늘고 긴 빛 + 밝은 가운데)
    static Color GleamPixel(float x, float y)
    {
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        float h = Mathf.Clamp01(1f - ay / Mathf.Lerp(0.09f, 0.005f, ax)) * (1f - ax);
        float v = Mathf.Clamp01(1f - ax / Mathf.Lerp(0.09f, 0.005f, ay)) * (1f - ay);
        float core = Mathf.Clamp01(1f - R(x, y) / 0.22f);
        float a = Mathf.Max(Mathf.Max(h, v), core * core);
        return new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.3f));
    }

    // 가운데가 가장 밝고 바깥으로 부드럽게 사라지는 빛
    static Color CoreGlowPixel(float x, float y)
    {
        float r = R(x, y);
        if (r >= 1f) return Color.clear;
        float a = Mathf.Pow(1f - r, 2.2f);
        return new Color(1f, 1f, 1f, a);
    }

    // 세로 빛줄기 (가로 가운데가 밝고, 위·아래 끝으로 흐려짐)
    static Color RayPixel(float x, float y)
    {
        float w = Mathf.Clamp01(1f - Mathf.Abs(x) / 0.5f);
        float l = Mathf.Clamp01(1f - Mathf.Abs(y));
        return new Color(1f, 1f, 1f, Mathf.Pow(w, 1.8f) * Mathf.Pow(l, 0.7f));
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
            Debug.LogWarning($"[HeroCastFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[HeroCastFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        int caster = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "Caster");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < NAMES.Length ? PathOf(NAMES[i]) : "";
            targets[i] = caster;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "용사 스킬 발동 반짝임");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 1.5f);
        Set("loopTime", 1f);
        Set("maxLife", 1.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
