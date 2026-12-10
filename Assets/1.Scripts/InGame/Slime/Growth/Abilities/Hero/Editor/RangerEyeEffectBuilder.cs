using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-08 사용자) 레인저 2단계 "매의 눈" 이펙트 후보 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Ranger Eye Effect Candidates (EffectMaker): 3.Prefabs/Effect/RangerEye 에 후보 8개(다시 실행하면 새로 만듦)
//     1~4 = 용사(레인저)에게 붙는 오라 (반복, 시전자를 따라다님) / 5~8 = 화살에 맞은 적에게 터지는 초록 스플래시 (한 번, 빠르게 0.2~0.3초)
//   + EffectMaker 설정(용도 "레인저 매의 눈", 시전자 = 슬라임, 칸 1~4 = Caster, 5~8 = NearestEnemy)
// - 메뉴 Tools/Hero/Use Ranger Eye Aura/N · Use Ranger Eye Hit/N: 고른 후보를 HeroRanger 프리팹 eyeAuraPrefab / eyeHitPrefab 칸에 연결
// 그림 = 면역 쉴드 흰색 그림(2.Sprites/Effect/Immune*.png)을 초록으로 칠해서 씀
public static class RangerEyeEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/RangerEye";
    const string MATERIAL_PATH = DIR + "/RangerEyeParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string HERO_PREFAB = "Assets/3.Prefabs/Hero/Skill/Ranger/2_HawkEye.prefab"; // (2026-12-10) 매의 눈 스킬 프리팹
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color GREEN = new Color(0.35f, 1f, 0.45f, 1f);
    static readonly Color LIGHT = new Color(0.8f, 1f, 0.82f, 1f);
    static readonly Color DEEP = new Color(0.12f, 0.8f, 0.3f, 1f);

    public static readonly string[] AURA_NAMES = { "Aura_1_Rune", "Aura_2_TwinArc", "Aura_3_Pulse", "Aura_4_Leaf" };
    public static readonly string[] HIT_NAMES = { "Hit_5_Ring", "Hit_6_Star", "Hit_7_Shards", "Hit_8_Double" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite glow, ring, dash, arc, dot, spark, shard, bubble;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Ranger Eye Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] auras = { Aura1, Aura2, Aura3, Aura4 };
        System.Action<Transform>[] hits = { Hit5, Hit6, Hit7, Hit8 };
        for (int i = 0; i < 4; i++)
        {
            Save(AURA_NAMES[i], auras[i]);
            Save(HIT_NAMES[i], hits[i]);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[RangerEyeEffectBuilder] 후보 8개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Hero/Use Ranger Eye Aura/N · Use Ranger Eye Hit/N");
    }

    [MenuItem("Tools/Hero/Use Ranger Eye Aura/1 Rune")] static void UA1() => Use(true, 0);
    [MenuItem("Tools/Hero/Use Ranger Eye Aura/2 TwinArc")] static void UA2() => Use(true, 1);
    [MenuItem("Tools/Hero/Use Ranger Eye Aura/3 Pulse")] static void UA3() => Use(true, 2);
    [MenuItem("Tools/Hero/Use Ranger Eye Aura/4 Leaf")] static void UA4() => Use(true, 3);
    [MenuItem("Tools/Hero/Use Ranger Eye Hit/5 Ring")] static void UH5() => Use(false, 0);
    [MenuItem("Tools/Hero/Use Ranger Eye Hit/6 Star")] static void UH6() => Use(false, 1);
    [MenuItem("Tools/Hero/Use Ranger Eye Hit/7 Shards")] static void UH7() => Use(false, 2);
    [MenuItem("Tools/Hero/Use Ranger Eye Hit/8 Double")] static void UH8() => Use(false, 3);

    public static void Use(bool aura, int i)
    {
        string path = PathOf(aura ? AURA_NAMES[i] : HIT_NAMES[i]);
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (fx == null)
        {
            Debug.LogWarning($"[RangerEyeEffectBuilder] 후보 없음: {path} → Create Ranger Eye Effect Candidates 먼저");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(HERO_PREFAB);
        try
        {
            var ranger = root.GetComponent<RangerHawkEyeSkill>();
            if (aura) ranger.eyeAuraPrefab = fx;
            else ranger.eyeHitPrefab = fx;
            PrefabUtility.SaveAsPrefabAsset(root, HERO_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[RangerEyeEffectBuilder] 레인저 매의 눈 {(aura ? "오라" : "적중")} = {fx.name}");
    }
    #endregion

    #region 오라 1~4 (반복, 레인저를 따라다님)
    // 1 Rune: 뒤 초록 빛(맥박) + 점선 링(회전) + 안쪽 링 반대로 + 떠오르는 빛 알갱이
    static void Aura1(Transform r)
    {
        Part(r, "Glow", glow, GREEN, 0.45f, BACK, 0, scale: 1.7f, alphaPulse: 0.4f, speed: 5f);
        Part(r, "Dash", dash, GREEN, 0.95f, FRONT, 5, scale: 1.5f, spin: 90f);
        Part(r, "Inner", ring, LIGHT, 0.7f, FRONT, 6, scale: 1.15f, spin: -60f, scalePulse: 0.05f, speed: 6f);
        Rising(r, "Rising", dot, rate: 16f, radius: 0.55f, size: 0.09f, life: 0.8f);
    }

    // 2 TwinArc: 원호 2개가 서로 반대로 빠르게 + 테두리 반짝이 + 옅은 구체
    static void Aura2(Transform r)
    {
        Part(r, "Bubble", bubble, GREEN, 0.25f, BACK, 0, scale: 1.4f, alphaPulse: 0.3f, speed: 4f);
        Part(r, "ArcA", arc, GREEN, 1f, FRONT, 5, scale: 1.5f, spin: 260f);
        Part(r, "ArcB", arc, LIGHT, 0.85f, FRONT, 5, scale: 1.25f, spin: -200f);
        Sparkles(r, "Sparkle", spark, rate: 14f, radius: 0.72f, size: 0.16f, life: 0.45f);
    }

    // 3 Pulse: 맥박 치는 빛 + 바깥으로 퍼지는 고리 파동 + 위로 솟는 줄기
    static void Aura3(Transform r)
    {
        Part(r, "Glow", glow, GREEN, 0.55f, BACK, 0, scale: 1.6f, scalePulse: 0.08f, alphaPulse: 0.35f, speed: 7f);
        Part(r, "Ring", ring, GREEN, 0.9f, FRONT, 5, scale: 1.3f, scalePulse: 0.04f, speed: 7f);
        Waves(r, "Wave", ring, rate: 3f, life: 0.7f, from: 1.1f, to: 2.2f);
        Rising(r, "Rising", spark, rate: 10f, radius: 0.5f, size: 0.12f, life: 0.6f);
    }

    // 4 Leaf: 결정(잎) 4개가 돌며 반짝 + 빛 구슬이 궤도를 돎 + 바닥 빛
    static void Aura4(Transform r)
    {
        Part(r, "Glow", glow, DEEP, 0.4f, BACK, 0, scale: 1.6f, alphaPulse: 0.3f, speed: 3f);
        var spinner = new GameObject("Leaves").transform;
        spinner.SetParent(r, false);
        spinner.gameObject.AddComponent<FxPart>().spinSpeed = 150f;
        for (int i = 0; i < 4; i++)
        {
            float ang = i * 90f;
            var s = Part(spinner, $"Leaf{i}", shard, GREEN, 1f, FRONT, 6, scale: 0.4f, alphaPulse: 0.4f, speed: 6f, phase: i * 1.5f);
            s.transform.localPosition = Quaternion.Euler(0, 0, ang) * Vector3.up * 0.72f;
            s.transform.localRotation = Quaternion.Euler(0, 0, ang);
        }
        Orbiters(r, "Orbiters", dot, count: 10, radius: 0.55f, size: 0.1f, orbit: -5f);
    }
    #endregion

    #region 적중 5~8 (한 번, 빠르게)
    // 5 Ring: 순간 빛 + 고리가 빠르게 퍼짐 + 스파크 8방향
    static void Hit5(Transform r)
    {
        Burst(r, "Flash", glow, LIGHT, 0.9f, BACK, 0, time: 0.12f, from: 0.6f, to: 1.4f, fade: 0f);
        Burst(r, "Ring", ring, GREEN, 1f, FRONT, 5, time: 0.22f, from: 0.2f, to: 1.4f, fade: 0.3f);
        Sparks(r, "Sparks", spark, count: 8, speed: 7f, size: 0.18f, life: 0.2f);
    }

    // 6 Star: 별 두 개(45° 엇갈림)가 번쩍 + 작은 점 흩어짐
    static void Hit6(Transform r)
    {
        Burst(r, "StarA", spark, LIGHT, 1f, FRONT, 6, time: 0.18f, from: 0.3f, to: 1.3f, fade: 0.35f);
        var b = Burst(r, "StarB", spark, GREEN, 1f, FRONT, 5, time: 0.22f, from: 0.3f, to: 1.0f, fade: 0.3f);
        b.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        b.GetComponent<FxPart>().spinSpeed = 360f;
        Burst(r, "Glow", glow, GREEN, 0.7f, BACK, 0, time: 0.2f, from: 0.5f, to: 1.2f, fade: 0.2f);
        Sparks(r, "Dots", dot, count: 10, speed: 5f, size: 0.1f, life: 0.22f);
    }

    // 7 Shards: 잎 조각이 사방으로 튐 + 점선 고리 + 순간 빛
    static void Hit7(Transform r)
    {
        Burst(r, "Flash", glow, GREEN, 0.85f, BACK, 0, time: 0.15f, from: 0.5f, to: 1.3f, fade: 0.1f);
        Burst(r, "Dash", dash, LIGHT, 0.9f, FRONT, 5, time: 0.25f, from: 0.3f, to: 1.2f, fade: 0.4f).GetComponent<FxPart>().spinSpeed = 300f;
        Sparks(r, "Shards", shard, count: 9, speed: 6f, size: 0.22f, life: 0.25f, alignToVelocity: true);
    }

    // 8 Double: 고리 두 개가 차례로 (0.06초 차이) + 구체 번쩍 + 스파크
    static void Hit8(Transform r)
    {
        Burst(r, "Bubble", bubble, GREEN, 0.6f, BACK, 0, time: 0.16f, from: 0.4f, to: 1.1f, fade: 0.2f);
        Burst(r, "Ring1", ring, LIGHT, 1f, FRONT, 5, time: 0.2f, from: 0.2f, to: 1.1f, fade: 0.3f);
        var r2 = Burst(r, "Ring2", ring, GREEN, 0.9f, FRONT, 5, time: 0.2f, from: 0.3f, to: 1.6f, fade: 0.3f);
        r2.GetComponent<FxPart>().delay = 0.06f;
        Sparks(r, "Sparks", spark, count: 6, speed: 5f, size: 0.14f, life: 0.18f);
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

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float scale = 1f, float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 4f, float phase = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.spinSpeed = spin;
        p.scalePulse = scalePulse;
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = speed;
        p.pulsePhase = phase;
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

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = loop;
        main.duration = loop ? 1f : 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = color;
        main.maxParticles = 60;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(loop ? 0f : 1f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 9;
        return ps;
    }

    // 한 번에 사방으로 튀는 알갱이 (적중)
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, bool alignToVelocity = false)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, false);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = speed * 0.3f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        var col = ps.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(GREEN, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        if (alignToVelocity)
            ps.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Velocity;
    }

    // 테두리 근처에 생겼다 사라지는 반짝이
    static void Sparkles(Transform parent, string name, Sprite sprite, float rate, float radius, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.15f;
    }

    // 궤도를 도는 빛 구슬
    static void Orbiters(Transform parent, string name, Sprite sprite, int count, float radius, float size, float orbit)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, true);
        var main = ps.main;
        main.startLifetime = 1f;
        main.startSize = size;
        var em = ps.emission;
        em.rateOverTime = count;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = vel.y = vel.z = 0f;
        vel.orbitalZ = orbit;
    }

    // 바깥으로 퍼지는 고리
    static void Waves(Transform parent, string name, Sprite sprite, float rate, float life, float from, float to)
    {
        var ps = NewParticles(parent, name, sprite, GREEN, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = 1f;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
        var col = ps.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 아래에서 위로 떠오르는 알갱이
    static void Rising(Transform parent, string name, Sprite sprite, float rate, float radius, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
    }

    static void LoadSprites()
    {
        glow = Load("ImmuneGlow");
        ring = Load("ImmuneRing");
        dash = Load("ImmuneDashRing");
        arc = Load("ImmuneArc");
        dot = Load("ImmuneDot");
        spark = Load("ImmuneSpark");
        shard = Load("ImmuneShard");
        bubble = Load("ImmuneBubble");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[RangerEyeEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png (Tools/Enemy/Create Immune Shield Candidates로 생성)");
        return s;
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

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[RangerEyeEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        int caster = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "Caster");
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < 4 ? PathOf(AURA_NAMES[i]) : i < 8 ? PathOf(HIT_NAMES[i - 4]) : "";
            targets[i] = i < 4 ? caster : enemy;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "레인저 매의 눈");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 1.2f);   // 적중이 빠르게 자주 보이게
        Set("loopTime", 1f);     // 오라는 1초 켜 두고 다시
        Set("maxLife", 2f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
