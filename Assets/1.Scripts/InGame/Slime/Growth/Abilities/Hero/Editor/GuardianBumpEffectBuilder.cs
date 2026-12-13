using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-12 사용자) 가디언 쉴드 "방패 돌진"이 적에 부딪힐 때마다 나오는 작은 이펙트(쇼크웨이브·충격) 후보 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Guardian Bump Effect Candidates (EffectMaker): 3.Prefabs/Effect/GuardianBump 에 후보 8개 (다시 실행하면 새로 만듦)
//   + EffectMaker 설정(용도 "가디언 방패 돌진 부딪힘", 시전자 = 슬라임, 9칸 중 1~8 = 가장 가까운 적 자리, 0.6초마다)
//   → Tools/Effect Maker 창에서 [▶ 플레이] (지금 열린 씬은 그대로, 플레이만 EffectMaker 씬으로)
// - 메뉴 Tools/Hero/Use Guardian Bump Effect/N: 고른 후보를 방패 돌진 스킬 프리팹(2_ShieldCharge) bumpEffectPrefab 칸에 연결
// 그림 = 면역 쉴드 흰색 그림(2.Sprites/Effect/Immune*.png)을 방패 색(황토·금빛)으로 칠해서 씀. 움직임 = 공용 FxPart · 파티클 · FxShockWave
public static class GuardianBumpEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/GuardianBump";
    const string MATERIAL_PATH = DIR + "/GuardianBumpParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string SKILL_PREFAB = "Assets/3.Prefabs/Hero/Skill/OrcGuardian/2_ShieldCharge.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color GOLD = new Color(1f, 0.82f, 0.45f, 1f);
    static readonly Color LIGHT = new Color(1f, 0.96f, 0.85f, 1f);
    static readonly Color DUST = new Color(0.72f, 0.56f, 0.38f, 1f);
    static readonly Color DEEP = new Color(0.85f, 0.55f, 0.25f, 1f);

    public static readonly string[] NAMES =
    {
        "Bump_1_Ring", "Bump_2_Shock", "Bump_3_Star", "Bump_4_Dust",
        "Bump_5_Shards", "Bump_6_Clang", "Bump_7_Double", "Bump_8_Crack",
    };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite glow, ring, dash, dot, spark, shard;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Guardian Bump Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { B1, B2, B3, B4, B5, B6, B7, B8 };
        for (int i = 0; i < builds.Length; i++)
            Save(NAMES[i], builds[i]);
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[GuardianBumpEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. Tools/Effect Maker → ▶ 플레이로 비교 → Tools/Hero/Use Guardian Bump Effect/N");
    }

    [MenuItem("Tools/Hero/Use Guardian Bump Effect/1 Ring")] static void U1() => Use(0);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/2 Shock")] static void U2() => Use(1);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/3 Star")] static void U3() => Use(2);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/4 Dust")] static void U4() => Use(3);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/5 Shards")] static void U5() => Use(4);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/6 Clang")] static void U6() => Use(5);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/7 Double")] static void U7() => Use(6);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/8 Crack")] static void U8() => Use(7);
    [MenuItem("Tools/Hero/Use Guardian Bump Effect/없음 (이펙트 끔)")] static void U0() => Use(-1);

    public static void Use(int i)
    {
        GameObject fx = null;
        if (i >= 0)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(NAMES[i]));
            if (fx == null)
            {
                Debug.LogWarning($"[GuardianBumpEffectBuilder] 후보 없음: {PathOf(NAMES[i])} → Create Guardian Bump Effect Candidates 먼저");
                return;
            }
        }
        GameObject root = PrefabUtility.LoadPrefabContents(SKILL_PREFAB);
        try
        {
            root.GetComponent<OrcGuardianChargeSkill>().bumpEffectPrefab = fx;
            PrefabUtility.SaveAsPrefabAsset(root, SKILL_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[GuardianBumpEffectBuilder] 방패 돌진 부딪힘 이펙트 = {(fx != null ? fx.name : "없음")}");
    }
    #endregion

    #region 후보 1~8 (한 번, 빠르게 0.2~0.35초)
    // 1 Ring: 순간 빛 + 금빛 고리가 빠르게 퍼짐
    static void B1(Transform r)
    {
        Burst(r, "Flash", glow, LIGHT, 0.8f, BACK, 0, time: 0.12f, from: 0.4f, to: 0.9f, fade: 0f);
        Burst(r, "Ring", ring, GOLD, 1f, FRONT, 5, time: 0.22f, from: 0.2f, to: 1.0f, fade: 0.3f);
    }

    // 2 Shock: (2026-12-12 사용자) 작은 쇼크웨이브만 (화면 일그러짐 + 쇼크웨이브 자체의 옅은 빛 고리, 다른 그림 없음)
    static void B2(Transform r)
    {
        var sw = new GameObject("ShockWave").AddComponent<FxShockWave>();
        sw.transform.SetParent(r, false);
        sw.radius = 0.9f;
        sw.strength = 0.02f;
        sw.duration = 0.3f;
        sw.tint = GOLD;
        sw.width = 0.15f;
        sw.brightness = 0.15f;
    }

    // 3 Star: 충격 별 번쩍 + 스파크 6방향
    static void B3(Transform r)
    {
        Burst(r, "Star", spark, LIGHT, 1f, FRONT, 6, time: 0.15f, from: 0.3f, to: 1.0f, fade: 0.3f);
        Burst(r, "Glow", glow, GOLD, 0.6f, BACK, 0, time: 0.18f, from: 0.4f, to: 0.9f, fade: 0.2f);
        Sparks(r, "Sparks", spark, LIGHT, GOLD, count: 6, speed: 5f, size: 0.14f, life: 0.18f);
    }

    // 4 Dust: 흙먼지 뭉치가 둥글게 퍼짐 + 옅은 고리 (방패가 땅을 긁는 느낌)
    static void B4(Transform r)
    {
        Burst(r, "Ring", ring, DUST, 0.7f, BACK, 0, time: 0.3f, from: 0.3f, to: 1.0f, fade: 0.2f);
        Sparks(r, "Dust", glow, DUST, DUST, count: 8, speed: 2.2f, size: 0.4f, life: 0.35f, grow: true);
    }

    // 5 Shards: 돌 조각이 튐 + 순간 빛
    static void B5(Transform r)
    {
        Burst(r, "Flash", glow, LIGHT, 0.7f, BACK, 0, time: 0.12f, from: 0.4f, to: 0.8f, fade: 0f);
        Sparks(r, "Shards", shard, DEEP, DUST, count: 7, speed: 5f, size: 0.2f, life: 0.25f, alignToVelocity: true);
    }

    // 6 Clang: 쇠 부딪힘 = 하얀 번쩍(가로로 길게) + 금빛 스파크 빠르게
    static void B6(Transform r)
    {
        var f = Burst(r, "Flash", spark, LIGHT, 1f, FRONT, 6, time: 0.1f, from: 0.5f, to: 1.1f, fade: 0.2f);
        f.transform.localScale = new Vector3(1.6f, 0.6f, 1f);
        Sparks(r, "Sparks", dot, LIGHT, GOLD, count: 10, speed: 7f, size: 0.08f, life: 0.16f, alignToVelocity: true);
    }

    // 7 Double: 고리 두 개가 차례로 (0.05초 차이)
    static void B7(Transform r)
    {
        Burst(r, "Ring1", ring, LIGHT, 1f, FRONT, 5, time: 0.18f, from: 0.2f, to: 0.8f, fade: 0.3f);
        var r2 = Burst(r, "Ring2", ring, GOLD, 0.9f, FRONT, 5, time: 0.22f, from: 0.3f, to: 1.2f, fade: 0.3f);
        r2.GetComponent<FxPart>().delay = 0.05f;
    }

    // 8 Crack: 점선 고리가 돌며 퍼짐 + 흙 조각
    static void B8(Transform r)
    {
        Burst(r, "Dash", dash, GOLD, 0.9f, FRONT, 5, time: 0.25f, from: 0.3f, to: 1.0f, fade: 0.4f).GetComponent<FxPart>().spinSpeed = 300f;
        Burst(r, "Glow", glow, DUST, 0.5f, BACK, 0, time: 0.2f, from: 0.4f, to: 0.9f, fade: 0.2f);
        Sparks(r, "Bits", shard, DUST, DEEP, count: 5, speed: 3.5f, size: 0.14f, life: 0.25f, alignToVelocity: true);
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

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float time, float from, float to, float fade)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    // 한 번에 사방으로 튀는 알갱이
    static void Sparks(Transform parent, string name, Sprite sprite, Color from, Color to, int count, float speed, float size, float life,
        bool alignToVelocity = false, bool grow = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = Color.white;
        main.maxParticles = 30;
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
        sol.size = new ParticleSystem.MinMaxCurve(1f, grow
            ? new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.3f))
            : new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(grow ? 0.8f : 1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 9;
        if (alignToVelocity)
            rend.alignment = ParticleSystemRenderSpace.Velocity;
    }

    static void LoadSprites()
    {
        glow = Load("ImmuneGlow");
        ring = Load("ImmuneRing");
        dash = Load("ImmuneDashRing");
        dot = Load("ImmuneDot");
        spark = Load("ImmuneSpark");
        shard = Load("ImmuneShard");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[GuardianBumpEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png (Tools/Enemy/Create Immune Shield Candidates로 생성)");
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
            Debug.LogWarning("[GuardianBumpEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < NAMES.Length ? PathOf(NAMES[i]) : "";
            targets[i] = enemy;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "가디언 방패 돌진 부딪힘");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", false);
        Set("interval", 0.6f);   // 부딪힘은 자주 나오니 짧게 반복
        Set("maxLife", 1f);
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
