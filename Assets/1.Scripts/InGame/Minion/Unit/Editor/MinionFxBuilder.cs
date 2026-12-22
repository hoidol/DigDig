using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자 "미니언들도 이펙트 가보자, 짧고 간결하게") 미니언 공용 이펙트 후보 → EffectMaker로 비교
//   ① 공용 발사 (탄이 나가는 FirePoint, +x = 쏘는 방향) ② 오빗 회전체 부딪힘 ③ 피어 관통 (+x = 탄 방향) ④ 플릭 돌이 맞고 튕김
//   전부 0.2초 안팎으로 짧게. 게임 연결 = Resources/Effect로 복사 + EffectType(MinionMuzzle·MinionOrbitHit·MinionPierceHit·MinionBounceHit)
//   (Resources/Effect에 없으면 게임에서 안 나옴 / 오빗·피어는 예전 파편, 플릭은 예전 흰 고리만)
// - 메뉴 Tools/Minion/Create Minion Fx Candidates (EffectMaker): 3.Prefabs/Effect/MinionFx 에 후보 9개
//     1~3 발사 · 4~5 오빗 부딪힘 · 6~7 피어 관통 · 8~9 플릭 튕김
// - 메뉴 Tools/Minion/Use Minion Fx/N (같은 자리 다른 후보로 바꿈) · None
public static class MinionFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/MinionFx";
    const string RES = "Assets/Resources/Effect";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";

    static readonly Color WHITE = Color.white;
    static readonly Color WARM = new Color(1f, 0.95f, 0.7f, 1f);
    static readonly Color YELLOW = new Color(1f, 0.85f, 0.35f, 1f);
    static readonly Color SKY = new Color(0.7f, 0.85f, 1f, 1f);
    static readonly Color MINT = new Color(0.6f, 1f, 0.65f, 1f);
    // (2026-12-22 사용자) 처음 만든 크기·색으로 되돌림 (1.6배·진한 색 버전은 아님). 크기·시간 배율
    const float SIZE = 1f;
    const float TIME = 1f;

    public static readonly string[] NAMES =
    {
        "Muzzle_1_Flash", "Muzzle_2_Ring", "Muzzle_3_Gleam",
        "Orbit_4_Spark", "Orbit_5_Ring",
        "Pierce_6_Streak", "Pierce_7_Cone",
        "Bounce_8_Ripple", "Bounce_9_Pop",
        // (2026-12-22 사용자 "8번 더 고민해보자") 8 물결 변형
        "Bounce_10_Double", "Bounce_11_Spray", "Bounce_12_Skim", "Bounce_13_Bold",
    };
    // 후보 번호 → 어느 자리(EffectType · Resources 이름)
    static EffectType TypeOf(int i) => i < 3 ? EffectType.MinionMuzzle : i < 5 ? EffectType.MinionOrbitHit : i < 7 ? EffectType.MinionPierceHit : EffectType.MinionBounceHit;
    static string ResOf(EffectType t) => $"{RES}/{t}Effect.prefab";

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite glow, ring, softRing, spark, gleam, ray, impact, star;
    static Material particleMat;

    #region 메뉴
    [MenuItem("Tools/Minion/Create Minion Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        System.Action<Transform>[] builds = { Muzzle1, Muzzle2, Muzzle3, Orbit4, Orbit5, Pierce6, Pierce7, Bounce8, Bounce9, Bounce10, Bounce11, Bounce12, Bounce13 };
        for (int i = 0; i < builds.Length; i++)
            Save(NAMES[i], builds[i]);
        AssetDatabase.SaveAssets();
        SetupCandidateCells();
        Debug.Log($"[MinionFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발사 · 4~5 오빗 · 6~7 피어 · 8~9 플릭");
    }

    [MenuItem("Tools/Minion/Show Minion Fx Candidates (EffectMaker)")]
    public static void SetupCandidateCells()
    {
        var paths = new string[9];
        var targets = new string[9];
        for (int i = 0; i < 9; i++)
        {
            paths[i] = PathOf(NAMES[i]);
            targets[i] = i < 3 ? "CasterToEnemy" : "NearestEnemy";
        }
        SetCells(paths, targets, "미니언 (1~3 공용 발사 · 4~5 오빗 부딪힘 · 6~7 피어 관통 · 8~9 플릭 튕김)");
    }

    // (2026-12-22 사용자 확정) 발사 1 섬광 · 오빗 4 불티 · 피어 7 꿰뚫는 불티 · 플릭 11 물보라
    [MenuItem("Tools/Minion/Create & Apply Minion Fx (Flash · Spark · Cone · Spray)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(3);
        Use(6);
        Use(10);
        ShowApplied();
    }

    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/6 Minion")]
    public static void ShowApplied() =>
        SetCells(new[] { PathOf(NAMES[0]), PathOf(NAMES[3]), PathOf(NAMES[6]), PathOf(NAMES[10]) },
            new[] { "CasterToEnemy", "NearestEnemy", "NearestEnemy", "NearestEnemy" },
            "적용된 이펙트 6: 미니언(발사 섬광 · 오빗 불티 · 피어 꿰뚫는 불티 · 플릭 물보라)");

    [MenuItem("Tools/Minion/Show Bounce Fx Candidates (EffectMaker)")]
    public static void ShowBounceCandidates()
    {
        int[] idx = { 7, 9, 10, 11, 12 };
        var paths = new string[idx.Length];
        var targets = new string[idx.Length];
        for (int i = 0; i < idx.Length; i++)
        {
            paths[i] = PathOf(NAMES[idx[i]]);
            targets[i] = "NearestEnemy";
        }
        SetCells(paths, targets, "플릭 튕김 (1 = 8 물결 · 2 두 겹 물결 · 3 물보라 · 4 물수제비 · 5 진한 물결)");
    }

    [MenuItem("Tools/Minion/Use Minion Fx/10 Bounce Double")] static void U10() => Use(9);
    [MenuItem("Tools/Minion/Use Minion Fx/11 Bounce Spray")] static void U11() => Use(10);
    [MenuItem("Tools/Minion/Use Minion Fx/12 Bounce Skim")] static void U12() => Use(11);
    [MenuItem("Tools/Minion/Use Minion Fx/13 Bounce Bold")] static void U13() => Use(12);
    [MenuItem("Tools/Minion/Use Minion Fx/1 Muzzle Flash")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Minion Fx/2 Muzzle Ring")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Minion Fx/3 Muzzle Gleam")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Minion Fx/4 Orbit Spark")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Minion Fx/5 Orbit Ring")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Minion Fx/6 Pierce Streak")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Minion Fx/7 Pierce Cone")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Minion Fx/8 Bounce Ripple")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Minion Fx/9 Bounce Pop")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Minion Fx/None Muzzle")] static void N1() => Remove(EffectType.MinionMuzzle);
    [MenuItem("Tools/Minion/Use Minion Fx/None Orbit")] static void N2() => Remove(EffectType.MinionOrbitHit);
    [MenuItem("Tools/Minion/Use Minion Fx/None Pierce")] static void N3() => Remove(EffectType.MinionPierceHit);
    [MenuItem("Tools/Minion/Use Minion Fx/None Bounce")] static void N4() => Remove(EffectType.MinionBounceHit);

    // 후보를 Resources/Effect로 복사 (같은 자리 예전 것은 바꿈)
    public static void Use(int i)
    {
        string src = PathOf(NAMES[i]);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[MinionFxBuilder] 후보 없음: {src} → Create Minion Fx Candidates 먼저");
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
        Debug.Log($"[MinionFxBuilder] {type} = {NAMES[i]}");
    }

    static void Remove(EffectType type)
    {
        AssetDatabase.DeleteAsset(ResOf(type));
        Debug.Log($"[MinionFxBuilder] {type} = 없음");
    }

    static void SetCells(string[] paths, string[] targetNames, string usage)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[MinionFxBuilder] EffectMaker 설정 타입을 못 찾음");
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
        Set("interval", 0.4f);
        Set("loopTime", 1f);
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

    #region ① 공용 발사 1~3 (+x = 쏘는 방향)
    // 1 섬광: 총구에서 작은 흰빛이 번쩍 + 앞으로 짧은 불티 3~4개
    static void Muzzle1(Transform r)
    {
        Pop(r, "Flash", glow, WARM, 0.55f, 0.1f, 0.5f, 5, new Vector3(0.08f, 0f, 0f), Vector3.one);
        Sparks(r, "Sparks", WARM, YELLOW, 4, 0.07f, 4f, 7f, 0.12f, 15f, 0f);
    }

    // 2 고리: 쏘는 방향을 향한 납작한 고리가 앞으로 밀려나며 퍼짐 + 작은 번쩍
    static void Muzzle2(Transform r)
    {
        var rg = Pop(r, "Ring", ring, WHITE, 0.45f, 0.14f, 0.3f, 5, new Vector3(0.12f, 0f, 0f), new Vector3(0.35f, 1f, 1f));
        rg.GetComponent<FxPart>().moveFrom = new Vector3(-0.12f, 0f, 0f);
        rg.GetComponent<FxPart>().moveTime = 0.14f;
        Pop(r, "Flash", glow, WARM, 0.35f, 0.08f, 0.5f, 6, Vector3.zero, Vector3.one);
    }

    // 3 별빛: 총구에 4갈래 별빛이 반짝 (앞쪽으로 길게)
    static void Muzzle3(Transform r)
    {
        Pop(r, "Gleam", gleam, WARM, 0.6f, 0.12f, 0.6f, 5, new Vector3(0.06f, 0f, 0f), new Vector3(1.4f, 0.7f, 1f));
        Pop(r, "Core", glow, WHITE, 0.25f, 0.1f, 0.6f, 6, Vector3.zero, Vector3.one);
    }
    #endregion

    #region ② 오빗 부딪힘 4~5
    // 4 불티: 부딪힌 자리에서 흰·하늘 불티가 사방으로 짧게 튐 + 번쩍
    static void Orbit4(Transform r)
    {
        Sparks(r, "Sparks", WHITE, SKY, 6, 0.07f, 4f, 6f, 0.14f, 180f, 0f);
        Pop(r, "Flash", glow, SKY, 0.5f, 0.1f, 0.4f, 5, Vector3.zero, Vector3.one);
    }

    // 5 충격 고리: 작은 고리가 빠르게 퍼짐 + 충격 별
    static void Orbit5(Transform r)
    {
        Pop(r, "Ring", softRing, SKY, 0.6f, 0.16f, 0.2f, 5, Vector3.zero, Vector3.one);
        Pop(r, "Impact", impact, WHITE, 0.45f, 0.1f, 0.5f, 6, Vector3.zero, Vector3.one);
    }
    #endregion

    #region ③ 피어 관통 6~7 (+x = 탄 방향)
    // 6 관통선: 탄 방향으로 가늘고 긴 빛줄기가 적을 꿰뚫고 사라짐
    static void Pierce6(Transform r)
    {
        var line = Pop(r, "Streak", ray, WARM, 1f, 0.16f, 0.3f, 5, new Vector3(0.15f, 0f, 0f), new Vector3(1.2f, 0.18f, 1f));
        var p = line.GetComponent<FxPart>();
        p.startScale = 0.4f;
        Pop(r, "Flash", glow, WARM, 0.4f, 0.1f, 0.4f, 6, Vector3.zero, Vector3.one);
    }

    // 7 꿰뚫는 불티: 적 뒤쪽으로 부채꼴로 불티가 튀어나감 + 작은 번쩍
    static void Pierce7(Transform r)
    {
        Sparks(r, "Sparks", WARM, YELLOW, 7, 0.07f, 5f, 8f, 0.14f, 25f, 0f);
        Pop(r, "Flash", glow, WARM, 0.45f, 0.1f, 0.4f, 6, Vector3.zero, Vector3.one);
    }
    #endregion

    #region ④ 플릭 튕김 8~9
    // 8 물결: 납작한 연두 물결 고리가 퍼짐 + 물방울이 위로 통 튐
    static void Bounce8(Transform r)
    {
        Pop(r, "Ripple", ring, MINT, 0.7f, 0.2f, 0.3f, 5, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        var ps = Sparks(r, "Drops", WHITE, MINT, 5, 0.06f, 2.5f, 3.5f, 0.18f, 35f, 0f);
        ps.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // 위로
        var main = ps.main;
        main.gravityModifier = 1.2f;
    }

    static ParticleSystem Drops(Transform r, int count, float arc, float speedMul)
    {
        var ps = Sparks(r, "Drops", WHITE, MINT, count, 0.06f, 2.5f * speedMul, 3.5f * speedMul, 0.18f, arc, 0f);
        ps.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // 위로
        var main = ps.main;
        main.gravityModifier = 1.2f;
        return ps;
    }

    // 10 두 겹 물결: 물결 고리가 두 번 연달아 퍼짐 + 물방울
    static void Bounce10(Transform r)
    {
        Pop(r, "Ripple", ring, MINT, 0.6f, 0.18f, 0.3f, 5, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        var second = Pop(r, "Ripple2", ring, MINT, 0.85f, 0.2f, 0.3f, 5, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        second.GetComponent<FxPart>().delay = 0.07f;
        Drops(r, 5, 35f, 1f);
    }

    // 11 물보라: 물결 + 물방울이 더 많이·넓게 튐 + 작은 흰 번쩍
    static void Bounce11(Transform r)
    {
        Pop(r, "Ripple", ring, MINT, 0.7f, 0.2f, 0.3f, 5, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        Drops(r, 10, 55f, 1.15f);
        Pop(r, "Flash", glow, WHITE, 0.35f, 0.08f, 0.5f, 6, Vector3.zero, Vector3.one);
    }

    // 12 물수제비: 더 납작하고 옆으로 긴 물결 (수면을 스치는 느낌) + 물방울 조금
    static void Bounce12(Transform r)
    {
        Pop(r, "Ripple", ring, MINT, 0.85f, 0.2f, 0.25f, 5, new Vector3(0f, -0.1f, 0f), new Vector3(1.2f, 0.3f, 1f));
        Pop(r, "Inner", softRing, WHITE, 0.45f, 0.14f, 0.3f, 6, new Vector3(0f, -0.1f, 0f), new Vector3(1.2f, 0.3f, 1f));
        Drops(r, 3, 25f, 0.9f);
    }

    // 13 진한 물결: 8과 같은 모양인데 초록을 진하게 + 안쪽 흰 고리
    static void Bounce13(Transform r)
    {
        Pop(r, "Ripple", ring, new Color(0.3f, 0.9f, 0.4f, 1f), 0.7f, 0.2f, 0.3f, 5, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        Pop(r, "Inner", ring, WHITE, 0.4f, 0.16f, 0.3f, 6, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.45f, 1f));
        Drops(r, 5, 35f, 1f);
    }

    // 9 통: 작은 별이 통 튀어 오르며 반짝 + 흰 고리
    static void Bounce9(Transform r)
    {
        var st = Pop(r, "Star", star, WHITE, 0.3f, 0.18f, 0.5f, 6, new Vector3(0f, 0.15f, 0f), Vector3.one);
        st.GetComponent<FxPart>().moveFrom = new Vector3(0f, -0.15f, 0f);
        st.GetComponent<FxPart>().moveTime = 0.12f;
        Pop(r, "Ring", softRing, MINT, 0.5f, 0.16f, 0.2f, 5, Vector3.zero, Vector3.one);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build)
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
            fx.hold = 0.25f;
            fx.fadeOut = 0.05f;
            fx.body = body;
            fx.appearFrom = 1f;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

    // 한 번 커지며 사라지는 그림 (size = 지름, shape = 가로·세로 비율)
    static SpriteRenderer Pop(Transform parent, string name, Sprite sprite, Color color, float size, float time, float from, int order, Vector3 pos, Vector3 shape)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos * SIZE;
        go.transform.localScale = Vector3.Scale(shape, Vector3.one * UnitOf(sprite) * size * SIZE);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time * TIME;
        p.startScale = from;
        p.endScale = 1f;
        p.fadeFrom = 0.3f;
        return sr;
    }

    // +x 쪽으로 퍼지는 짧은 불티 (arc = 반각, 180 = 사방)
    static ParticleSystem Sparks(Transform parent, string name, Color from, Color to, int count, float size, float speedMin, float speedMax, float life, float arc, float delay)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.1f;
        main.startDelay = delay;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f * TIME, life * TIME);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin * SIZE, speedMax * SIZE);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f * SIZE, size * SIZE);
        main.startColor = from;
        main.maxParticles = 20;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        if (arc >= 180f)
        {
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = arc;
            shape.radius = 0.02f;
            shape.rotation = new Vector3(0f, 90f, 0f); // 원뿔 +z → +x
        }
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = 1f;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, spark);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = particleMat;
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.05f;
        rend.lengthScale = 2f;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 6;
        return ps;
    }

    static void LoadAssets()
    {
        glow = Load("FxSpark1_White");
        ring = Load("ImmuneRing");
        softRing = Load("FxSoftRing");
        spark = Load("ImmuneSpark");
        gleam = Load("FxGleam");
        ray = Load("FxRay");
        impact = Load("FxImpact1_White");
        star = Load("FxStar5");
        string matPath = DIR + "/MinionFxParticle.mat";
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
            Debug.LogWarning($"[MinionFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion
}
