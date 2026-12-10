using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-08 사용자) 화염술사 1단계 "불길" 이펙트 후보 → EffectMaker 칸 1~4로 비교
// - 메뉴 Tools/Hero/Create Fire Zone Effect Candidates (EffectMaker): 3.Prefabs/Effect/FireZone 에 후보 4개(다시 실행하면 새로 만듦)
//     반경 1 기준으로 만듦 → 게임에서는 불길 반경(FireMageHero.zoneRadius)만큼 키움. 반복 이펙트(불길이 사라질 때 방출을 멈추고 흐려짐)
//   + EffectMaker 설정(용도 "화염술사 불길", 칸 1~4 = 타일 가운데, 5~9 비움)
// - 메뉴 Tools/Hero/Use Fire Zone Effect/N: 고른 후보를 HeroFireMage 프리팹 zoneEffectPrefab 칸에 연결 (비우면 예전 선 그림)
// 재질 = 로비 모닥불·FlameEffect와 같은 CartoonVFX 재질(Smoke2_White_Sheet 불꽃 · Glow_White3 빛), 바닥 그림 = 면역 쉴드 흰 그림을 주황으로
public static class FireZoneEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/FireZone";
    const string HERO_PREFAB = "Assets/3.Prefabs/Hero/Skill/FireMage/1_FireTrail.prefab"; // (2026-12-10) 불길 스킬 프리팹
    const string SMOKE_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Smoke2_White_Sheet.mat";
    const string GLOW_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Glow_White3.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color ORANGE = new Color(1f, 0.5f, 0.12f, 1f);
    static readonly Color YELLOW = new Color(1f, 0.85f, 0.35f, 1f);
    static readonly Color RED = new Color(0.95f, 0.22f, 0.08f, 1f);

    public static readonly string[] NAMES = { "Zone_1_Blaze", "Zone_2_RingFire", "Zone_3_Inferno", "Zone_4_MagicCircle" };
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Material smoke, glowMat;
    static Sprite glow, ring, dash, arc;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Fire Zone Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        System.Action<Transform>[] builders = { Zone1, Zone2, Zone3, Zone4 };
        for (int i = 0; i < NAMES.Length; i++)
            Save(NAMES[i], builders[i]);
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[FireZoneEffectBuilder] 후보 4개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Hero/Use Fire Zone Effect/N");
    }

    // (2026-12-10) 다른 빌더(DragonSlayerFireMageFxBuilder)도 부품을 같이 씀
    internal static void LoadAssets()
    {
        smoke = AssetDatabase.LoadAssetAtPath<Material>(SMOKE_MAT);
        glowMat = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MAT);
        if (smoke == null || glowMat == null)
            Debug.LogWarning("[FireZoneEffectBuilder] CartoonVFX 재질이 없음 → 파티클 재질을 직접 넣을 것");
        glow = Load("ImmuneGlow");
        ring = Load("ImmuneRing");
        dash = Load("ImmuneDashRing");
        arc = Load("ImmuneArc");
    }

    internal static Material SmokeMat => smoke;
    internal static Material GlowMat => glowMat;
    internal static Sprite GlowSprite => glow;
    internal static Sprite RingSprite => ring;

    [MenuItem("Tools/Hero/Use Fire Zone Effect/1 Blaze")] static void U1() => Use(0);
    [MenuItem("Tools/Hero/Use Fire Zone Effect/2 RingFire")] static void U2() => Use(1);
    [MenuItem("Tools/Hero/Use Fire Zone Effect/3 Inferno")] static void U3() => Use(2);
    [MenuItem("Tools/Hero/Use Fire Zone Effect/4 MagicCircle")] static void U4() => Use(3);

    public static void Use(int i)
    {
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(NAMES[i]));
        if (fx == null)
        {
            Debug.LogWarning($"[FireZoneEffectBuilder] 후보 없음 → Create Fire Zone Effect Candidates 먼저");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(HERO_PREFAB);
        try
        {
            root.GetComponent<FireMageTrailSkill>().zoneEffectPrefab = fx;
            PrefabUtility.SaveAsPrefabAsset(root, HERO_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[FireZoneEffectBuilder] 화염술사 불길 = {fx.name}");
    }
    #endregion

    #region 후보 (반경 1 기준)
    // 1 Blaze: 바닥 주황 빛(맥박) + 원 안 전체에서 불꽃이 솟음 + 불씨
    static void Zone1(Transform r)
    {
        Disc(r, "Ground", glow, ORANGE, 0.55f, 2.2f, alphaPulse: 0.3f, speed: 6f);
        Disc(r, "Edge", ring, RED, 0.6f, 2f, scalePulse: 0.02f, speed: 6f);
        Flames(r, "Flames", rate: 38f, radius: 0.85f, thickness: 1f, size: 0.55f, rise: 1.3f);
        Embers(r, "Embers", rate: 10f, radius: 0.9f);
    }

    // 2 RingFire: 테두리를 따라 불꽃 벽 + 안쪽은 옅은 빛 + 테두리 점선이 돔
    static void Zone2(Transform r)
    {
        Disc(r, "Ground", glow, ORANGE, 0.3f, 2.1f, alphaPulse: 0.25f, speed: 4f);
        Disc(r, "Dash", dash, YELLOW, 0.75f, 2.05f, spin: 40f);
        Flames(r, "WallFlames", rate: 55f, radius: 1f, thickness: 0f, size: 0.5f, rise: 1.5f);
        Flames(r, "InnerFlames", rate: 8f, radius: 0.6f, thickness: 1f, size: 0.35f, rise: 0.9f);
        Embers(r, "Embers", rate: 8f, radius: 1f);
    }

    // 3 Inferno: 크고 빽빽한 불꽃 + 가운데 빛 덩어리 + 위로 오르는 검은 연기 + 바닥 열기 고리 파동
    static void Zone3(Transform r)
    {
        Disc(r, "Ground", glow, RED, 0.6f, 2.3f, alphaPulse: 0.35f, speed: 8f);
        Core(r, "Core", radius: 0.6f);
        Flames(r, "Flames", rate: 60f, radius: 0.9f, thickness: 1f, size: 0.75f, rise: 1.7f);
        Smoke(r, "Smoke", rate: 10f, radius: 0.8f);
        Disc(r, "Heat", ring, ORANGE, 0.5f, 1.6f, scalePulse: 0.12f, alphaPulse: 0.5f, speed: 5f);
        Embers(r, "Embers", rate: 16f, radius: 0.9f);
    }

    // 4 MagicCircle: 주황 마법진(점선·원호가 반대로 돎) + 군데군데 작은 불꽃 + 불티
    static void Zone4(Transform r)
    {
        Disc(r, "Ground", glow, ORANGE, 0.35f, 2.1f, alphaPulse: 0.3f, speed: 3f);
        Disc(r, "Dash", dash, ORANGE, 0.95f, 2.05f, spin: 30f);
        Disc(r, "Arc", arc, YELLOW, 0.9f, 1.7f, spin: -70f);
        Disc(r, "Inner", ring, RED, 0.7f, 1.1f, spin: 0f, scalePulse: 0.05f, alphaPulse: 0.4f, speed: 5f);
        Flames(r, "Flames", rate: 22f, radius: 0.8f, thickness: 1f, size: 0.4f, rise: 1.1f);
        Embers(r, "Embers", rate: 14f, radius: 0.85f);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    // 바닥 그림 (지름 = size, 그림 원본이 지름 1)
    static void Disc(Transform parent, string name, Sprite sprite, Color color, float alpha, float size,
        float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 4f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = BACK;
        sr.sortingOrder = 5;
        var p = go.AddComponent<FxPart>();
        p.spinSpeed = spin;
        p.scalePulse = scalePulse;
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = speed;
    }

    internal static ParticleSystem NewSystem(Transform parent, string name, Material mat, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.maxParticles = 120;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingLayerName = FRONT;
        r.sortingOrder = order;
        return ps;
    }

    // 불꽃: 연기 퍼프 시트(3×2)를 노랑 → 주황 → 빨강으로, 위로 오르며 작아지고 사라짐 (thickness 0 = 테두리에서만)
    internal static void Flames(Transform parent, string name, float rate, float radius, float thickness, float size, float rise)
    {
        var ps = NewSystem(parent, name, smoke, 10);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = thickness;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        vel.y = new ParticleSystem.MinMaxCurve(rise * 0.7f, rise);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); // 모두 같은 방식 (y가 범위값)
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Grad(new[] { (new Color(1f, 0.95f, 0.55f), 0f), (new Color(1f, 0.6f, 0.15f), 0.35f), (new Color(0.95f, 0.25f, 0.08f), 0.75f), (new Color(0.5f, 0.1f, 0.05f), 1f) },
            new[] { (0f, 0f), (1f, 0.08f), (0.9f, 0.6f), (0f, 1f) });
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.15f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 1.2f;
        noise.scrollSpeed = 0.8f;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 3;
        sheet.numTilesY = 2;
    }

    // 가운데 큰 빛 덩어리
    internal static void Core(Transform parent, string name, float radius)
    {
        var ps = NewSystem(parent, name, glowMat, 9);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
        var em = ps.emission;
        em.rateOverTime = 16f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Grad(new[] { (new Color(1f, 0.75f, 0.3f), 0f), (new Color(1f, 0.45f, 0.12f), 1f) },
            new[] { (0f, 0f), (0.5f, 0.3f), (0f, 1f) });
    }

    // 위로 오르는 검은 연기
    internal static void Smoke(Transform parent, string name, float rate, float radius)
    {
        var ps = NewSystem(parent, name, smoke, 8);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.4f, 2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Grad(new[] { (new Color(0.35f, 0.2f, 0.15f), 0f), (new Color(0.12f, 0.1f, 0.1f), 1f) },
            new[] { (0f, 0f), (0.45f, 0.3f), (0f, 1f) });
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.4f)));
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 3;
        sheet.numTilesY = 2;
    }

    // 불씨: 작게 튀어 올라 흔들리며 사라짐
    internal static void Embers(Transform parent, string name, float rate, float radius)
    {
        var ps = NewSystem(parent, name, glowMat, 11);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(1f, 2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Grad(new[] { (new Color(1f, 0.9f, 0.5f), 0f), (new Color(1f, 0.45f, 0.1f), 1f) },
            new[] { (1f, 0f), (1f, 0.6f), (0f, 1f) });
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.8f;
    }

    internal static Gradient Grad((Color c, float t)[] colors, (float a, float t)[] alphas)
    {
        var g = new Gradient();
        g.SetKeys(global::System.Array.ConvertAll(colors, k => new GradientColorKey(k.c, k.t)),
            global::System.Array.ConvertAll(alphas, k => new GradientAlphaKey(k.a, k.t)));
        return g;
    }

    internal static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[FireZoneEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }

    static void SetupEffectMaker()
    {
        global::System.Type type = global::System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[FireZoneEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        global::System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int tile = (int)global::System.Enum.Parse(targetType, "TileCenter");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < NAMES.Length ? PathOf(NAMES[i]) : "";
            targets[i] = i < NAMES.Length ? tile : -1;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "화염술사 불길");
        Set("nameFilter", "");
        Set("casterType", global::System.Enum.Parse(type.GetField("casterType").FieldType, "Slime"));
        Set("spawnTarget", global::System.Enum.Parse(targetType, "TileCenter"));
        Set("followTarget", false);
        Set("interval", 4f);
        Set("loopTime", 3f);   // 불길 유지(실제는 4~7초) 대신 3초 켜 두고 다시
        Set("maxLife", 4f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
