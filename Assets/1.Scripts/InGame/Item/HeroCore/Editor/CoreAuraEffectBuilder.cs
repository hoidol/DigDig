using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-23 사용자) 코어 1단계를 받으면 용사 몸 주위에 속성 입자가 늘 떠다님 → 후보를 EffectMaker로 비교
// - 메뉴 Tools/Item/Create Core Aura Candidates (EffectMaker): 3.Prefabs/Effect/CoreAura 후보 12개 (속성 6 × 모양 2, 다시 실행하면 새로)
//   A = 둥실 (몸 주위에서 생겨 천천히 떠오르거나 내려앉음) · B = 둘레 (몸 둘레를 빙빙 돎 + 발밑 은은한 빛)
//   EffectMaker 칸: Setup … A = 칸 1~6 불·바람·대지·얼음·번개·금 (A), Setup … B = 같은 순서 (B)
// - 고르면 Use Core Aura Effects (A/B) → Resources/Effect/CoreAura{속성}Effect (EffectType.CoreAura*) → 게임에서 HeroCoreEnergyBar가 용사에 붙임
//   크기 1 = 용사 몸 둘레 반경 약 0.5 (파티클 Local = 용사를 따라다님), 발동 중(7초)엔 게임에서 크게
public static class CoreAuraEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/CoreAura";
    const string MATERIAL_PATH = DIR + "/CoreAuraParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    public static readonly string[] ELEMENTS = { "Fire", "Wind", "Earth", "Ice", "Lightning", "Metal" };
    static readonly EffectType[] TYPES =
    {
        EffectType.CoreAuraFire, EffectType.CoreAuraWind, EffectType.CoreAuraEarth,
        EffectType.CoreAuraIce, EffectType.CoreAuraLightning, EffectType.CoreAuraMetal,
    };

    static readonly Color FIRE = new Color(1f, 0.55f, 0.18f), FIRE_HOT = new Color(1f, 0.85f, 0.35f);
    static readonly Color WIND = new Color(0.65f, 1f, 0.75f);
    static readonly Color EARTH = new Color(0.78f, 0.55f, 0.3f);
    static readonly Color ICE = new Color(0.65f, 0.92f, 1f);
    static readonly Color BOLT = new Color(0.5f, 0.8f, 1f);
    static readonly Color METAL = new Color(1f, 0.85f, 0.35f);

    // (2026-12-23) 첫 후보가 게임 화면에서 너무 작고 드물어서 크기·개수 키움
    const float SIZE_MUL = 2.6f, RATE_MUL = 1.6f;

    static string NameOf(string element, char style) => $"CoreAura_{style}_{element}";
    static string PathOf(string element, char style) => $"{DIR}/{NameOf(element, style)}.prefab";

    static Sprite glow, softDisc, flame, curl, rock, snow, iceShard, spark, gleam, shard;
    static Material mat;

    [MenuItem("Tools/Item/Create Core Aura Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        for (int i = 0; i < ELEMENTS.Length; i++)
        {
            Random.InitState(2300 + i);
            int idx = i;
            Save(NameOf(ELEMENTS[i], 'A'), b => BuildFloat(b, idx));
            Save(NameOf(ELEMENTS[i], 'B'), b => BuildOrbit(b, idx));
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker('A');
        Debug.Log($"[CoreAuraEffectBuilder] 후보 12개 → {DIR}. EffectMaker 씬 플레이 (B 모양은 Setup EffectMaker For Core Aura B)");
    }

    [MenuItem("Tools/Item/Setup EffectMaker For Core Aura A (둥실)")]
    static void SetupA() => SetupEffectMaker('A');

    [MenuItem("Tools/Item/Setup EffectMaker For Core Aura B (둘레)")]
    static void SetupB() => SetupEffectMaker('B');

    [MenuItem("Tools/Item/Use Core Aura Effects (A 둥실)")]
    static void UseA() => Use('A');

    [MenuItem("Tools/Item/Use Core Aura Effects (B 둘레)")]
    static void UseB() => Use('B');

    static void Use(char style)
    {
        for (int i = 0; i < ELEMENTS.Length; i++)
        {
            string src = PathOf(ELEMENTS[i], style);
            string dst = $"Assets/Resources/Effect/CoreAura{ELEMENTS[i]}Effect.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
            {
                Debug.LogWarning($"[CoreAuraEffectBuilder] 후보 없음: {src} → Create Core Aura Candidates 먼저");
                continue;
            }
            AssetDatabase.DeleteAsset(dst);
            AssetDatabase.CopyAsset(src, dst);
            var root = PrefabUtility.LoadPrefabContents(dst);
            root.GetComponent<FxEffect>().effectType = TYPES[i];
            PrefabUtility.SaveAsPrefabAsset(root, dst);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[CoreAuraEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst} ({TYPES[i]})");
        }
        AssetDatabase.SaveAssets();
    }

    #region 후보
    // A 둥실: 몸 둘레(반경 0.45)에서 생겨 천천히 떠오름(얼음은 내려앉음), 커졌다가 사라짐
    static void BuildFloat(Transform b, int i)
    {
        switch (ELEMENTS[i])
        {
            case "Fire":
                Floaters(b, "Embers", glow, FIRE, rate: 10f, size: (0.06f, 0.12f), life: (0.7f, 1.1f), up: (0.4f, 0.8f), spin: 0f);
                Floaters(b, "Flames", flame, FIRE_HOT, rate: 3f, size: (0.12f, 0.2f), life: (0.5f, 0.8f), up: (0.5f, 0.9f), spin: 0f, order: 14);
                break;
            case "Wind":
                Floaters(b, "Curls", curl, WIND, rate: 5f, size: (0.14f, 0.22f), life: (0.8f, 1.2f), up: (0.15f, 0.35f), spin: 180f, orbital: 1.2f);
                Floaters(b, "Motes", glow, WIND, rate: 6f, size: (0.04f, 0.08f), life: (0.6f, 1f), up: (0.2f, 0.4f), spin: 0f, orbital: 1.5f);
                break;
            case "Earth":
                Floaters(b, "Rocks", rock, EARTH, rate: 4f, size: (0.08f, 0.15f), life: (1f, 1.4f), up: (0.15f, 0.3f), spin: 90f);
                Floaters(b, "Dust", glow, EARTH, rate: 6f, size: (0.05f, 0.09f), life: (0.6f, 1f), up: (0.1f, 0.25f), spin: 0f);
                break;
            case "Ice":
                Floaters(b, "Snow", snow, ICE, rate: 5f, size: (0.1f, 0.17f), life: (1f, 1.4f), up: (-0.3f, -0.12f), spin: 60f, startY: 0.35f);
                Floaters(b, "Glints", gleam, Color.white, rate: 4f, size: (0.06f, 0.1f), life: (0.4f, 0.7f), up: (0f, 0.1f), spin: 120f);
                break;
            case "Lightning":
                Floaters(b, "Sparks", spark, BOLT, rate: 9f, size: (0.12f, 0.2f), life: (0.12f, 0.25f), up: (0f, 0.15f), spin: 0f, randomRot: true);
                Floaters(b, "Motes", glow, BOLT, rate: 6f, size: (0.05f, 0.09f), life: (0.5f, 0.8f), up: (0.2f, 0.4f), spin: 0f);
                break;
            case "Metal":
                Floaters(b, "Gleams", gleam, METAL, rate: 5f, size: (0.08f, 0.14f), life: (0.5f, 0.8f), up: (0.1f, 0.25f), spin: 150f);
                Floaters(b, "Shards", shard, METAL, rate: 3f, size: (0.07f, 0.11f), life: (0.8f, 1.2f), up: (0.2f, 0.35f), spin: 120f, randomRot: true);
                break;
        }
    }

    // B 둘레: 입자가 몸 둘레(반경 0.5)를 빙빙 돎 + 발밑 은은한 빛
    static void BuildOrbit(Transform b, int i)
    {
        Color c = ColorOf(i);
        var disc = Sprite(b, "FootGlow", softDisc, c, 0.4f, BACK, 5, 1.1f);
        disc.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        disc.transform.localScale = new Vector3(1.1f, 0.45f, 1f);
        switch (ELEMENTS[i])
        {
            case "Fire":
                Orbiters(b, "Embers", glow, FIRE, rate: 12f, size: (0.07f, 0.12f), speed: 2.2f, rise: 0.25f);
                Orbiters(b, "Flames", flame, FIRE_HOT, rate: 4f, size: (0.12f, 0.18f), speed: 2.2f, rise: 0.4f, order: 14);
                break;
            case "Wind":
                Orbiters(b, "Curls", curl, WIND, rate: 6f, size: (0.15f, 0.22f), speed: 3f, rise: 0.1f, spin: 200f);
                Orbiters(b, "Motes", glow, WIND, rate: 8f, size: (0.04f, 0.07f), speed: 3f, rise: 0.1f);
                break;
            case "Earth":
                Orbiters(b, "Rocks", rock, EARTH, rate: 4f, size: (0.09f, 0.15f), speed: 1.4f, rise: 0f, spin: 90f, life: 1.6f);
                Orbiters(b, "Dust", glow, EARTH, rate: 6f, size: (0.05f, 0.08f), speed: 1.4f, rise: 0.05f);
                break;
            case "Ice":
                Orbiters(b, "Snow", snow, ICE, rate: 5f, size: (0.1f, 0.16f), speed: 1.8f, rise: -0.1f, spin: 60f);
                Orbiters(b, "Shards", iceShard, ICE, rate: 3f, size: (0.08f, 0.12f), speed: 1.8f, rise: 0f, spin: 90f);
                break;
            case "Lightning":
                Orbiters(b, "Sparks", spark, BOLT, rate: 10f, size: (0.12f, 0.2f), speed: 3.5f, rise: 0f, life: 0.25f);
                Orbiters(b, "Motes", glow, BOLT, rate: 8f, size: (0.05f, 0.08f), speed: 3.5f, rise: 0.05f);
                break;
            case "Metal":
                Orbiters(b, "Shards", shard, METAL, rate: 5f, size: (0.08f, 0.12f), speed: 2.5f, rise: 0f, spin: 150f);
                Orbiters(b, "Gleams", gleam, METAL, rate: 4f, size: (0.08f, 0.13f), speed: 2.5f, rise: 0.05f, spin: 150f, life: 0.6f);
                break;
        }
    }

    static Color ColorOf(int i) => ELEMENTS[i] switch
    {
        "Fire" => FIRE,
        "Wind" => WIND,
        "Earth" => EARTH,
        "Ice" => ICE,
        "Lightning" => BOLT,
        _ => METAL,
    };
    #endregion

    #region 부품
    static ParticleSystem Floaters(Transform b, string name, Sprite sprite, Color color, float rate, (float, float) size, (float, float) life,
        (float, float) up, float spin, float orbital = 0f, float startY = 0f, bool randomRot = false, int order = 13)
    {
        var ps = NewParticles(b, name, sprite, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.Item1, life.Item2);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.Item1 * SIZE_MUL, size.Item2 * SIZE_MUL);
        main.startColor = color;
        if (randomRot)
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate * RATE_MUL;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.45f;
        shape.radiusThickness = 0.6f;
        shape.position = new Vector3(0f, startY, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        vel.y = new ParticleSystem.MinMaxCurve(up.Item1, up.Item2);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        if (orbital != 0f)
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(orbital);
        if (spin != 0f)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin * Mathf.Deg2Rad, spin * Mathf.Deg2Rad);
        }
        Grow(ps);
        return ps;
    }

    static ParticleSystem Orbiters(Transform b, string name, Sprite sprite, Color color, float rate, (float, float) size, float speed, float rise,
        float spin = 0f, float life = 1f, int order = 13)
    {
        var ps = NewParticles(b, name, sprite, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.Item1 * SIZE_MUL, size.Item2 * SIZE_MUL);
        main.startColor = color;
        var em = ps.emission;
        em.rateOverTime = rate * RATE_MUL;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.5f;
        shape.radiusThickness = 0f; // 둘레에서만
        shape.scale = new Vector3(1f, 0.55f, 1f); // 납작한 고리 (앞뒤로 도는 느낌)
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(speed);
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(rise, rise); // x·y·z 같은 모드여야 함
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        if (spin != 0f)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin * Mathf.Deg2Rad, spin * Mathf.Deg2Rad);
        }
        Grow(ps);
        return ps;
    }

    // 생길 때 커지고 사라질 때 작아짐 + 투명해짐
    static void Grow(ParticleSystem ps)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.3f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void Save(string name, System.Action<Transform> build)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = Color.white;
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.HitSpark; // 후보용 (Use 메뉴가 CoreAura*로 바꿈)
            fx.fadeIn = 0.2f;
            fx.hold = 0f; // Stop까지 유지
            fx.fadeOut = 0.4f;
            fx.body = body;
            fx.appearFrom = 0.6f;
            PrefabUtility.SaveAsPrefabAsset(root, $"{DIR}/{name}.prefab");
        }
        finally { Object.DestroyImmediate(root); }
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

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.duration = 2f;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // 용사를 따라다님
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 50;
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
        glow = Load("FxCoreGlow");
        softDisc = Load("FxSoftDisc");
        flame = Load("FxToonFlame");
        curl = Load("FxToonCurl");
        rock = Load("FxRockChunk");
        snow = Load("FxSnowflake");
        iceShard = Load("FxIceShard");
        spark = Load("FxSpark1_White");
        gleam = Load("FxGleam");
        shard = Load("FxMetalShard");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[CoreAuraEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker(char style)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[CoreAuraEffectBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type target = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(target, "Caster");
        int n = ((string[])type.GetField("cellPaths").GetValue(s)).Length;
        var cells = new string[n];
        var targets = new int[n];
        for (int i = 0; i < n; i++)
        {
            cells[i] = i < ELEMENTS.Length ? PathOf(ELEMENTS[i], style) : "";
            targets[i] = caster;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", style == 'A'
            ? "코어 몸 주위 입자 A 둥실 (1 불 · 2 바람 · 3 대지 · 4 얼음 · 5 번개 · 6 금)"
            : "코어 몸 주위 입자 B 둘레 (1 불 · 2 바람 · 3 대지 · 4 얼음 · 5 번개 · 6 금)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 4f);
        Set("loopTime", 3.6f);
        Set("maxLife", 4.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0.3f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
