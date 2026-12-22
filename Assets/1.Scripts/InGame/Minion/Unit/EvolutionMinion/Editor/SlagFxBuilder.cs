using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자 "진화형들 1개씩 가보자 슬래그부터") 슬래그(불똥이 진화, FlameEvolution) 이펙트 후보 → EffectMaker로 비교
//   빈 곳 3군데: ① 마그마탄 폭발 (지금 = 부리 스킬 불꽃 0.5) ② 마그마 길 스킬 발동 (지금 = 공용 원 두 개) ③ 마그마 길이 생기는 순간 (지금 = 없음)
//   게임 연결 = Resources/Effect로 복사 + EffectType(SlagSplash · SlagCast · SlagRoad), 없으면 예전 그대로
// - 메뉴 Tools/Minion/Create Slag Fx Candidates (EffectMaker): 3.Prefabs/Effect/Slag 에 후보 9개
//     1~3 폭발 (적 자리, 스플래시 반경 1.1 기준) · 4~6 발동 (미니언 자리) · 7~9 길 분출 (+x = 길 방향, 길이 3 기준)
// - 메뉴 Tools/Minion/Use Slag Fx/N
public static class SlagFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Slag";
    const string RES = "Assets/Resources/Effect";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string QUAD_PATH = "Assets/3.Prefabs/Effect/Swordmaster/AuraQuad.png";
    const string FIRE_PILLAR_MAT = "Assets/3.Prefabs/Effect/FireMage/FirePillar.mat";
    const string ACTION = "Assets/CartoonVFX9X/ActionGameVFX/Particles/";
    const string EXPLO2D = "Assets/CartoonVFX9X/2D Explosion VFX/Prefabs/";
    const string HOVL = "Assets/Hovl Studio/Toon Projectiles 2/Prefabs/";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const float ROAD_LEN = 3f;

    static readonly Color LIGHT = new Color(1f, 0.95f, 0.7f, 1f);
    static readonly Color YELLOW = new Color(1f, 0.82f, 0.3f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.45f, 0.1f, 1f);
    static readonly Color RED = new Color(0.85f, 0.15f, 0.05f, 1f);
    static readonly Color CRUST = new Color(0.25f, 0.06f, 0.03f, 1f);

    public static readonly string[] NAMES =
    {
        "Splash_1_Magma", "Splash_2_Lava", "Splash_3_Sun",
        "Cast_4_Flare", "Cast_5_Ring", "Cast_6_Heat",
        "Road_7_Erupt", "Road_8_Crack", "Road_9_Pillars",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.SlagSplash : i < 6 ? EffectType.SlagCast : EffectType.SlagRoad;
    static string ResOf(EffectType t) => $"{RES}/{t}Effect.prefab";
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite quad, glow, ring, spark, disc, crack;
    static Material particleMat, pillarMat;

    #region 메뉴
    [MenuItem("Tools/Minion/Create Slag Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        Save(NAMES[0], Splash1, 0.8f);
        Save(NAMES[1], Splash2, 0.7f);
        Save(NAMES[2], Splash3, 0.8f);
        Save(NAMES[3], Cast4, 0.8f);
        Save(NAMES[4], Cast5, 0.5f);
        Save(NAMES[5], Cast6, 0.6f);
        Save(NAMES[6], Road7, 0.9f);
        Save(NAMES[7], Road8, 1f);
        Save(NAMES[8], Road9, 1f);
        AssetDatabase.SaveAssets();
        SetupCandidateCells();
        Debug.Log($"[SlagFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 폭발 · 4~6 발동 · 7~9 길 분출");
    }

    [MenuItem("Tools/Minion/Show Slag Fx Candidates (EffectMaker)")]
    public static void SetupCandidateCells()
    {
        var paths = new string[9];
        var targets = new string[9];
        for (int i = 0; i < 9; i++)
        {
            paths[i] = PathOf(NAMES[i]);
            targets[i] = i < 3 ? "NearestEnemy" : i < 6 ? "Caster" : "NearestEnemy";
        }
        SetCells(paths, targets, "슬래그 (1~3 마그마탄 폭발 · 4~6 마그마 길 발동 · 7~9 길 분출, 길이 3)");
    }

    // (2026-12-22 사용자 확정) 폭발 1 마그마 폭발 · 발동 4 불꽃 솟음 · 길 8 균열 불꽃
    [MenuItem("Tools/Minion/Create & Apply Slag Fx (Magma · Flare · Crack)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(3);
        Use(7);
    }

    [MenuItem("Tools/Minion/Use Slag Fx/1 Magma")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Slag Fx/2 Lava")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Slag Fx/3 Sun")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Slag Fx/4 Flare")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Slag Fx/5 Ring")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Slag Fx/6 Heat")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Slag Fx/7 Erupt")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Slag Fx/8 Crack")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Slag Fx/9 Pillars")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Slag Fx/None Splash")] static void N1() => Remove(EffectType.SlagSplash);
    [MenuItem("Tools/Minion/Use Slag Fx/None Cast")] static void N2() => Remove(EffectType.SlagCast);
    [MenuItem("Tools/Minion/Use Slag Fx/None Road")] static void N3() => Remove(EffectType.SlagRoad);

    public static void Use(int i)
    {
        string src = PathOf(NAMES[i]);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[SlagFxBuilder] 후보 없음: {src} → Create Slag Fx Candidates 먼저");
            return;
        }
        EffectType type = TypeOf(i);
        string dst = ResOf(type);
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        GameObject root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            root.name = Path.GetFileNameWithoutExtension(dst);
            root.GetComponent<FxEffect>().effectType = type;
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[SlagFxBuilder] {type} = {NAMES[i]}");
    }

    static void Remove(EffectType type)
    {
        AssetDatabase.DeleteAsset(ResOf(type));
        Debug.Log($"[SlagFxBuilder] {type} = 없음");
    }

    static void SetCells(string[] paths, string[] targetNames, string usage)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[SlagFxBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < paths.Length && paths[i] != null ? paths[i] : "";
            targets[i] = (int)System.Enum.Parse(targetType, i < targetNames.Length && targetNames[i] != null ? targetNames[i] : "Caster");
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", usage);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Minion"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", false);
        Set("interval", 1.2f);
        Set("loopTime", 1.5f);
        Set("maxLife", 1.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region ① 마그마탄 폭발 1~3 (적 자리, 반경 1.1)
    // 1 마그마 폭발: 만화풍 주황 폭발 + 검은 연기 (2D Explosion 3, 화염술사 후보 1을 작게)
    static void Splash1(Transform r) => Pack(r, EXPLO2D + "Explosion3.prefab", "Magma", 0.34f);

    // 2 용암 튐: 주황 번쩍 + 납작한 불 고리 + 용암 덩어리가 튀어 올랐다 떨어지며 검붉게 식음
    static void Splash2(Transform r)
    {
        Pop(r, "Flash", glow, ORANGE, 1.4f, 0.14f, 0.4f, 6, Vector3.zero, Vector3.one);
        Pop(r, "Ring", ring, ORANGE, 2.2f, 0.22f, 0.25f, 4, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        Blobs(r, "Lava", 9, 0f, new Vector3(0.15f, 0.05f, 1f), 45f, 3f, 4.5f, 0.12f, 0.2f);
    }

    // 3 노란 태양: 노란 불꽃 폭발 + 초승달 충격 (ActionGameVFX Explosion_Yellow_2, 화염술사 적 폭발을 작게)
    static void Splash3(Transform r) => Pack(r, ACTION + "Explosion_Yellow_2.prefab", "Sun", 0.28f);
    #endregion

    #region ② 마그마 길 발동 4~6 (미니언 자리)
    // 4 불꽃 솟음: 미니언에서 불 오로라 기둥이 솟았다 사라짐 + 불티가 위로
    static void Cast4(Transform r)
    {
        var pillar = Quad(r, "Pillar", pillarMat, new Vector3(1f, 2f, 1f), new Vector3(0f, 0.8f, 0f), FRONT, 4);
        var p = pillar.gameObject.AddComponent<FxPart>();
        p.burstTime = 0.7f;
        p.startScale = 0.5f;
        p.endScale = 1.1f;
        p.fadeFrom = 0.4f;
        Rising(r, "Embers", 14, 0.4f, 2f, 3.2f);
        Pop(r, "Flash", glow, YELLOW, 1f, 0.15f, 0.4f, 6, Vector3.zero, Vector3.one);
    }

    // 5 마그마 고리: 발밑에서 납작한 불 고리 두 겹이 퍼짐 + 불티
    static void Cast5(Transform r)
    {
        Pop(r, "Ring", ring, ORANGE, 2.4f, 0.3f, 0.15f, 3, new Vector3(0f, -0.2f, 0f), new Vector3(1f, 0.45f, 1f));
        var r2 = Pop(r, "Ring2", ring, YELLOW, 1.6f, 0.26f, 0.15f, 4, new Vector3(0f, -0.2f, 0f), new Vector3(1f, 0.45f, 1f));
        r2.GetComponent<FxPart>().delay = 0.06f;
        Rising(r, "Embers", 10, 0.5f, 1.5f, 2.5f);
    }

    // 6 열기: 붉은 별 불꽃이 터짐 (Hovl Hit 4) + 번쩍
    static void Cast6(Transform r)
    {
        Pack(r, HOVL + "Hit 4.prefab", "Heat", 0.6f);
        Pop(r, "Flash", glow, ORANGE, 1.1f, 0.15f, 0.4f, 6, Vector3.zero, Vector3.one);
    }
    #endregion

    #region ③ 길 분출 7~9 (+x = 길 방향, 길이 3)
    // 7 용암 분출: 길을 따라 용암 덩어리가 줄줄이 튀어 오름 + 길 모양 번쩍
    static void Road7(Transform r)
    {
        Pop(r, "Flash", glow, ORANGE, 1f, 0.2f, 0.5f, 5, Vector3.zero, new Vector3(ROAD_LEN * 1.1f, 0.8f, 1f));
        Blobs(r, "Lava", 22, 0f, new Vector3(ROAD_LEN, 0.15f, 1f), 30f, 2.6f, 4f, 0.1f, 0.18f, true);
    }

    // 8 균열 불꽃: 길을 따라 불빛 갈라짐이 번쩍 + 갈라진 틈에서 불티가 솟음
    static void Road8(Transform r)
    {
        var c = Pop(r, "Crack", crack, ORANGE, 1f, 0.6f, 0.85f, 3, Vector3.zero, new Vector3(ROAD_LEN, 0.6f, 1f));
        c.GetComponent<FxPart>().fadeFrom = 0.5f;
        Pop(r, "Glow", glow, YELLOW, 1f, 0.25f, 0.6f, 4, Vector3.zero, new Vector3(ROAD_LEN * 1.1f, 0.6f, 1f));
        var ps = Rising(r, "Embers", 26, 0.6f, 1.6f, 3f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(ROAD_LEN, 0.15f, 0.1f);
    }

    // 9 불기둥 줄: 길을 따라 작은 불기둥 5개가 차례로 솟았다 사라짐
    static void Road9(Transform r)
    {
        for (int i = 0; i < 5; i++)
        {
            float x = Mathf.Lerp(-ROAD_LEN * 0.45f, ROAD_LEN * 0.45f, i / 4f);
            var pillar = Quad(r, "Pillar" + i, pillarMat, new Vector3(0.7f, 1.4f, 1f), new Vector3(x, 0.55f, 0f), FRONT, 4);
            pillar.transform.localRotation = Quaternion.identity;
            pillar.gameObject.AddComponent<FxUpright>(); // 세로 길이어도 기둥은 위로
            var p = pillar.gameObject.AddComponent<FxPart>();
            p.delay = i * 0.06f;
            p.burstTime = 0.55f;
            p.startScale = 0.4f;
            p.endScale = 1.1f;
            p.fadeFrom = 0.4f;
        }
        Pop(r, "Glow", glow, ORANGE, 1f, 0.3f, 0.6f, 3, Vector3.zero, new Vector3(ROAD_LEN * 1.1f, 0.6f, 1f));
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build, float hold)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.HitSpark; // 후보용 (고르면 Use가 자리 EffectType으로 바꿈)
            fx.fadeIn = 0f;
            fx.hold = hold;
            fx.fadeOut = 0.1f;
            fx.body = body;
            fx.appearFrom = 1f;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

    static void Pack(Transform parent, string path, string name, float scale)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogWarning($"[SlagFxBuilder] 팩 이펙트 없음: {path}");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        go.transform.localScale = Vector3.one * scale;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = true;
            ps.GetComponent<ParticleSystemRenderer>().sortingLayerName = FRONT;
        }
    }

    static SpriteRenderer Quad(Transform parent, string name, Material m, Vector3 size, Vector3 pos, string layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.Scale(size, Vector3.one * UnitOf(quad));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sharedMaterial = m;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    // 한 번 커지며 사라지는 그림 (size = 지름, shape = 가로·세로 비율)
    static SpriteRenderer Pop(Transform parent, string name, Sprite sprite, Color color, float size, float time, float from, int order, Vector3 pos, Vector3 shape)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.Scale(shape, Vector3.one * UnitOf(sprite) * size);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = 1f;
        p.fadeFrom = 0.3f;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = color;
        main.maxParticles = 60;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = particleMat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = order;
        return ps;
    }

    // 용암 덩어리: 위로 튀었다가 떨어지며 주황 → 검붉게 식음 (box = 나오는 범위, 길이면 길 따라)
    static ParticleSystem Blobs(Transform r, string name, int count, float delay, Vector3 box, float arc, float speedMin, float speedMax, float sizeMin, float sizeMax, bool road = false)
    {
        var ps = NewParticles(r, name, disc, YELLOW, 5);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.gravityModifier = 1.6f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        if (road)
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count / 2)), new ParticleSystem.Burst(0.08f, (short)(count - count / 2)) });
        else
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = arc;
        shape.radius = Mathf.Max(0.01f, box.x * 0.5f);
        shape.radiusThickness = 1f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 원뿔 +z → +y (위로)
        shape.scale = new Vector3(1f, 0.05f, 1f);
        if (road)
        {
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(box.x, box.y, 0.1f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            vel.y = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            main.startSpeed = 0f;
        }
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(ORANGE, 0.3f), new GradientColorKey(RED, 0.7f), new GradientColorKey(CRUST, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.6f)));
        return ps;
    }

    // 위로 길게 솟는 불티
    static ParticleSystem Rising(Transform r, string name, int count, float radius, float speedMin, float speedMax)
    {
        var ps = NewParticles(r, name, spark, YELLOW, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        main.startSpeed = 0f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.scale = new Vector3(1f, 0.45f, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        vel.y = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(ORANGE, 0.5f), new GradientColorKey(RED, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.1f;
        rend.lengthScale = 1.5f;
        return ps;
    }

    static void LoadAssets()
    {
        quad = AssetDatabase.LoadAssetAtPath<Sprite>(QUAD_PATH);
        glow = Load("FxSpark1_White");
        ring = Load("ImmuneRing");
        spark = Load("ImmuneSpark");
        disc = Load("FxSoftDisc");
        crack = Load("FxCrack");
        pillarMat = AssetDatabase.LoadAssetAtPath<Material>(FIRE_PILLAR_MAT);
        if (pillarMat == null)
            Debug.LogWarning($"[SlagFxBuilder] 불기둥 머티리얼 없음: {FIRE_PILLAR_MAT} (화염술사 후보 먼저)");
        string matPath = DIR + "/SlagParticle.mat";
        particleMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (particleMat == null)
        {
            particleMat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(particleMat, matPath);
        }
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[SlagFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion
}
