using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자) 네크로멘서 망령을 "스킬같이"(지금은 그림만) + 총잡이 스킬1·2 발사 레이 강화 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Ghost & Gunslinger Ray Fx Candidates (EffectMaker): 후보 8개 (다시 실행하면 새로 만듦)
//     1~4 = 망령에 붙는 이펙트 (3.Prefabs/Effect/NecroGhost/Ghost_*, 망령 그림(약 2유닛) 기준, 망령과 같이 움직임·좌우 뒤집힘)
//           EffectMaker 칸 = 망령 그림을 넣은 미리보기(Preview_Ghost_*)가 적 쪽으로 날아감(Projectile)
//     5~8 = 스킬 발사 레이 (3.Prefabs/Effect/GunslingerRay/Ray_*, FxBeam: 총구 → +x, 게임이 길이를 적까지로 맞춤)
//           EffectMaker 칸 = 시전자 → 가까운 적 쪽 (CasterToEnemy, 길이 = 기본 2.2)
// - 메뉴 Tools/Hero/Use Necromancer Ghost Fx/N → 1_Ghost.ghostFxPrefab
//        Tools/Hero/Use Gunslinger Rapid Ray/N → 1_RapidFire.rapidRayFxPrefab · Use Gunslinger Barrage Ray/N → 2_Barrage.barrageRayFxPrefab
public static class GhostAndRayFxBuilder
{
    const string GHOST_DIR = "Assets/3.Prefabs/Effect/NecroGhost";
    const string RAY_DIR = "Assets/3.Prefabs/Effect/GunslingerRay";
    const string MATERIAL_PATH = RAY_DIR + "/GunslingerRayParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string GHOST_SPRITE = "Assets/2.Sprites/Hero/Weapon/Ghost.png";
    const string GHOST_SKILL = "Assets/3.Prefabs/Hero/Skill/Necromancer/1_Ghost.prefab";
    const string RAPID_SKILL = "Assets/3.Prefabs/Hero/Skill/Gunslinger/1_RapidFire.prefab";
    const string BARRAGE_SKILL = "Assets/3.Prefabs/Hero/Skill/Gunslinger/2_Barrage.prefab";
    const string GHOST_LAYER = "Default"; // 망령 몸 = Default 10
    const string FRONT = "OverDefault";

    static readonly Color PURPLE = new Color(0.65f, 0.35f, 1f, 1f);
    static readonly Color VIOLET = new Color(0.85f, 0.7f, 1f, 1f);
    static readonly Color DEEP = new Color(0.4f, 0.12f, 0.75f, 1f);
    static readonly Color GOLD = new Color(1f, 0.85f, 0.35f, 1f);    // GunslingerHero.shotColor
    static readonly Color LIGHT = new Color(1f, 0.97f, 0.82f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.6f, 0.2f, 1f);

    public static readonly string[] GHOST_NAMES = { "Ghost_1_Aura", "Ghost_2_Smoke", "Ghost_3_SoulFire", "Ghost_4_Afterimage" };
    // (2026-12-22 사용자) "셰이더로 혼·망령처럼, 불 흩날리듯" → 망령 몸 머티리얼 후보 (Slime/SpriteSpirit)
    public static readonly string[] SPIRIT_NAMES = { "Spirit_A_Soft", "Spirit_B_Flame", "Spirit_C_Wild" };
    const string SPIRIT_SHADER = "Slime/SpriteSpirit";
    static string SpiritPath(string name) => $"{GHOST_DIR}/{name}.mat";
    public static readonly string[] RAY_NAMES = { "Ray_5_Beam", "Ray_6_Tracer", "Ray_7_Double", "Ray_8_Heavy" };

    static string GhostPath(string name) => $"{GHOST_DIR}/{name}.prefab";
    static string RayPath(string name) => $"{RAY_DIR}/{name}.prefab";

    static Sprite ghost, glow, disc, ring, dashRing, spark, cloud, curl, flame, star, burst8, ray;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Ghost & Gunslinger Ray Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(GHOST_DIR);
        Directory.CreateDirectory(RAY_DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] ghosts = { Ghost1, Ghost2, Ghost3, Ghost4 };
        System.Action<Transform>[] rays = { Ray5, Ray6, Ray7, Ray8 };
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            Save(GhostPath(GHOST_NAMES[i]), ghosts[i]);
            Save(GhostPath("Preview_" + GHOST_NAMES[i]), r => { GhostBody(r); ghosts[k](r); });
            Save(RayPath(RAY_NAMES[i]), rays[i]);
        }
        Save(GhostPath("Preview_Ghost_0_Now"), GhostBody);
        CreateSpirits();
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log("[GhostAndRayFxBuilder] 후보 → EffectMaker 칸 1~4 = 망령 1~4 (망령 그림 포함) · 5~8 = 레이 5~8 · 9 = 지금 망령(그림만). 고르기 = Tools/Hero/Use Necromancer Ghost Fx/N · Use Gunslinger Rapid Ray/N · Use Gunslinger Barrage Ray/N");
    }

    [MenuItem("Tools/Hero/Use Necromancer Ghost Fx/1 Aura")] static void UG1() => UseGhost(0);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Fx/2 Smoke")] static void UG2() => UseGhost(1);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Fx/3 SoulFire")] static void UG3() => UseGhost(2);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Fx/4 Afterimage")] static void UG4() => UseGhost(3);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Fx/None")] static void UG0() => UseGhost(-1);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Shader/A Soft")] static void US1() => UseSpirit(0);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Shader/B Flame")] static void US2() => UseSpirit(1);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Shader/C Wild")] static void US3() => UseSpirit(2);
    [MenuItem("Tools/Hero/Use Necromancer Ghost Shader/None")] static void US0() => UseSpirit(-1);

    public static void UseSpirit(int i)
    {
        Material m = i < 0 ? null : AssetDatabase.LoadAssetAtPath<Material>(SpiritPath(SPIRIT_NAMES[i]));
        if (i >= 0 && m == null)
        {
            Debug.LogWarning($"[GhostAndRayFxBuilder] 머티리얼 없음: {SpiritPath(SPIRIT_NAMES[i])} → Create Ghost & Gunslinger Ray Fx Candidates 먼저");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(GHOST_SKILL);
        try
        {
            root.GetComponent<NecromancerGhostSkill>().ghostMaterial = m;
            PrefabUtility.SaveAsPrefabAsset(root, GHOST_SKILL);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[GhostAndRayFxBuilder] 망령 셰이더 = {(m != null ? m.name : "없음")}");
    }

    // 셰이더 값 3가지 (머티리얼은 다시 만들 때 값을 덮어씀 → 손으로 고친 값을 지키려면 이름을 바꿔 둘 것)
    static void CreateSpirits()
    {
        Shader sh = Shader.Find(SPIRIT_SHADER);
        if (sh == null)
        {
            Debug.LogWarning($"[GhostAndRayFxBuilder] 셰이더 없음: {SPIRIT_SHADER}");
            return;
        }
        // 이름, 일렁임, 불꽃 높이, 불꽃 속도, 불꽃 끊김, 꼬리 부서짐, 몸 투명도
        object[][] sets =
        {
            new object[] { SPIRIT_NAMES[0], 0.008f, 0.08f, 1.2f, 0.5f, 0.45f, 0.85f },
            new object[] { SPIRIT_NAMES[1], 0.012f, 0.15f, 1.6f, 0.4f, 0.6f, 0.82f },
            new object[] { SPIRIT_NAMES[2], 0.02f, 0.24f, 2.2f, 0.32f, 0.85f, 0.75f },
        };
        foreach (object[] v in sets)
        {
            string path = SpiritPath((string)v[0]);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            m.SetFloat("_Wobble", (float)v[1]);
            m.SetFloat("_FlameHeight", (float)v[2]);
            m.SetFloat("_FlameSpeed", (float)v[3]);
            m.SetFloat("_FlameCut", (float)v[4]);
            m.SetFloat("_Erode", (float)v[5]);
            m.SetFloat("_BodyAlpha", (float)v[6]);
            m.SetColor("_BodyTint", new Color(1f, 0.95f, 1f, 1f));
            m.SetFloat("_FlameGlow", 1.8f);
            EditorUtility.SetDirty(m);
            Material captured = m;
            Save(GhostPath("Preview_" + v[0]), r => GhostBody(r, captured));
        }
        // 셰이더 B + 오라(1) 함께
        var b = AssetDatabase.LoadAssetAtPath<Material>(SpiritPath(SPIRIT_NAMES[1]));
        Save(GhostPath("Preview_Spirit_B_Aura"), r => { GhostBody(r, b); Ghost1(r); });
    }

    [MenuItem("Tools/Hero/Use Gunslinger Rapid Ray/5 Beam")] static void UR5() => UseRay(true, 0);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Ray/6 Tracer")] static void UR6() => UseRay(true, 1);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Ray/7 Double")] static void UR7() => UseRay(true, 2);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Ray/8 Heavy")] static void UR8() => UseRay(true, 3);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Ray/None")] static void UR0() => UseRay(true, -1);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Ray/5 Beam")] static void UB5() => UseRay(false, 0);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Ray/6 Tracer")] static void UB6() => UseRay(false, 1);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Ray/7 Double")] static void UB7() => UseRay(false, 2);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Ray/8 Heavy")] static void UB8() => UseRay(false, 3);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Ray/None")] static void UB0() => UseRay(false, -1);

    public static void UseGhost(int i) => Apply(GHOST_SKILL, i < 0 ? null : GhostPath(GHOST_NAMES[i]),
        (root, fx) => root.GetComponent<NecromancerGhostSkill>().ghostFxPrefab = fx);

    public static void UseRay(bool rapid, int i) => Apply(rapid ? RAPID_SKILL : BARRAGE_SKILL, i < 0 ? null : RayPath(RAY_NAMES[i]), (root, fx) =>
    {
        if (rapid) root.GetComponent<GunslingerRapidSkill>().rapidRayFxPrefab = fx;
        else root.GetComponent<GunslingerBarrageSkill>().barrageRayFxPrefab = fx;
    });

    static void Apply(string target, string path, System.Action<GameObject, GameObject> set)
    {
        GameObject fx = null;
        if (path != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fx == null)
            {
                Debug.LogWarning($"[GhostAndRayFxBuilder] 후보 없음: {path} → Create Ghost & Gunslinger Ray Fx Candidates 먼저");
                return;
            }
        }
        GameObject root = PrefabUtility.LoadPrefabContents(target);
        try
        {
            set(root, fx);
            PrefabUtility.SaveAsPrefabAsset(root, target);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[GhostAndRayFxBuilder] {Path.GetFileNameWithoutExtension(target)} = {(fx != null ? fx.name : "없음")}");
    }
    #endregion

    #region 망령 1~4 (망령에 붙음, 반복)
    // 미리보기 전용: 망령 그림 (게임 1_Ghost_Fx의 Body와 같음)
    static void GhostBody(Transform r) => GhostBody(r, null);

    static void GhostBody(Transform r, Material m)
    {
        var sr = Sprite(r, "PreviewBody", ghost, Color.white, 0.76f, GHOST_LAYER, 10, 0f);
        sr.transform.localScale = Vector3.one;
        if (m != null)
            sr.sharedMaterial = m;
    }

    // 1 Aura: 뒤에 보랏빛이 맥박 치고 + 발밑 어두운 그림자 + 위로 피어오르는 보라 기운
    static void Ghost1(Transform r)
    {
        Part(r, "Glow", glow, PURPLE, 0.75f, 8, 2.8f, alphaPulse: 0.4f, scalePulse: 0.08f, speed: 6f);
        var shadow = Part(r, "Shadow", disc, DEEP, 0.45f, 7, 1.6f);
        shadow.transform.localScale = Vector3.Scale(shadow.transform.localScale, new Vector3(1f, 0.35f, 1f));
        shadow.transform.localPosition = new Vector3(0f, -0.85f, 0f);
        Rising(r, "Wisps", curl, PURPLE, rate: 10f, radius: 0.6f, size: 0.45f, life: 0.8f, world: true);
        Rising(r, "Motes", spark, VIOLET, rate: 14f, radius: 0.7f, size: 0.14f, life: 0.7f, world: true);
    }

    // 2 Smoke: 지나간 자리에 보라 연기가 남아 퍼지며 사라짐 + 은은한 빛
    static void Ghost2(Transform r)
    {
        Part(r, "Glow", glow, PURPLE, 0.55f, 8, 2.4f, alphaPulse: 0.3f, speed: 5f);
        var ps = NewParticles(r, "Smoke", cloud, PURPLE, true, GHOST_LAYER, 9);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 8f;
        em.rateOverDistance = 5f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.5f;
        Grow(ps, 0.7f, 1.4f);
        Fade(ps, VIOLET, DEEP, 0.55f);
    }

    // 3 SoulFire: 보라 영혼불 3개가 망령 둘레를 돌고 + 불티가 피어오름 + 빛
    static void Ghost3(Transform r)
    {
        Part(r, "Glow", glow, PURPLE, 0.5f, 8, 2.4f, alphaPulse: 0.3f, speed: 7f);
        var spin = new GameObject("Orbit").transform;
        spin.SetParent(r, false);
        spin.gameObject.AddComponent<FxPart>().spinSpeed = 160f;
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            var f = Part(spin, $"Flame{i}", flame, PURPLE, 0.95f, 11, 0.55f, scalePulse: 0.12f, speed: 9f);
            f.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.6f, 0f) * 1.05f;
            f.gameObject.AddComponent<FxUpright>();
        }
        Rising(r, "Embers", spark, VIOLET, rate: 16f, radius: 0.8f, size: 0.13f, life: 0.6f, world: true);
    }

    // 4 Afterimage: 움직인 자리에 보라 잔상이 남음 + 빛 + 작은 빛 알갱이
    static void Ghost4(Transform r)
    {
        Part(r, "Glow", glow, PURPLE, 0.5f, 8, 2.4f, alphaPulse: 0.3f, speed: 6f);
        var ps = NewParticles(r, "Afterimage", ghost, PURPLE, true, GHOST_LAYER, 9);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.35f;
        main.startSize = ghost != null ? Mathf.Max(ghost.bounds.size.x, ghost.bounds.size.y) : 2f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 3.5f;
        var shape = ps.shape;
        shape.enabled = false;
        Fade(ps, VIOLET, DEEP, 0.45f);
        Rising(r, "Motes", spark, VIOLET, rate: 12f, radius: 0.7f, size: 0.12f, life: 0.6f, world: true);
    }
    #endregion

    #region 레이 5~8 (FxBeam, 총구 → +x)
    static FxBeam Beam(Transform r, float life)
    {
        var b = r.gameObject.AddComponent<FxBeam>();
        b.length = 2.2f;
        b.life = life;
        return b;
    }

    static Transform End(Transform r, FxBeam b)
    {
        var t = new GameObject("End").transform;
        t.SetParent(r, false);
        b.endPoint = t;
        return t;
    }

    // 5 Beam: 흰 심 + 금빛 겉 굵은 빛줄기가 빠르게 가늘어짐 + 총구 섬광 + 맞은 자리 번쩍·별
    static void Ray5(Transform r)
    {
        var b = Beam(r, 0.16f);
        b.lines = new[] { Line(r, "Outer", GOLD, 0.24f, 0.85f, 5), Line(r, "Core", LIGHT, 0.09f, 1f, 6) };
        Burst(r, "Muzzle", glow, LIGHT, 1f, 7, 0.1f, 0.4f, 0.9f, 0.1f);
        var end = End(r, b);
        // (2026-12-22 사용자) 맞은 자리 터짐을 더 크게: 번쩍 1 → 1.9 · 별 0.8 → 1.5 · 금빛 고리 추가 · 불티 6 → 12개
        Burst(end, "Flash", glow, LIGHT, 1f, 7, 0.16f, 0.6f, 1.9f, 0.1f);
        Burst(end, "Star", star, GOLD, 1f, 8, 0.2f, 0.5f, 1.5f, 0.3f);
        Burst(end, "Ring", ring, GOLD, 0.9f, 6, 0.22f, 0.3f, 1.6f, 0.3f);
        Sparks(end, "Sparks", spark, 12, 7f, 0.16f, 0.25f);
    }

    // 6 Tracer: 가는 선 + 빛나는 탄이 총구 → 적으로 쏜살같이 + 맞은 자리 불티
    static void Ray6(Transform r)
    {
        var b = Beam(r, 0.2f);
        b.lines = new[] { Line(r, "Line", GOLD, 0.06f, 0.8f, 5) };
        var tracer = new GameObject("Tracer").transform;
        tracer.SetParent(r, false);
        var t1 = Sprite(tracer, "Streak", glow, LIGHT, 1f, FRONT, 7, 0f);
        t1.transform.localScale = new Vector3(0.9f, 0.18f, 1f) * UnitOf(glow);
        t1.transform.localPosition = new Vector3(-0.3f, 0f, 0f);
        var t2 = Sprite(tracer, "Head", glow, GOLD, 1f, FRONT, 6, 0f);
        t2.transform.localScale = Vector3.one * 0.35f * UnitOf(glow);
        b.tracer = tracer;
        b.tracerTime = 0.06f;
        Burst(r, "Muzzle", star, GOLD, 1f, 7, 0.1f, 0.2f, 0.6f, 0.2f);
        var end = End(r, b);
        var e = Burst(end, "Flash", glow, LIGHT, 1f, 7, 0.12f, 0.3f, 0.8f, 0.1f);
        e.GetComponent<FxPart>().delay = 0.05f;
        Sparks(end, "Sparks", spark, 8, 6f, 0.13f, 0.2f, delay: 0.05f);
    }

    // 7 Double: 흰 심 + 넓고 흐린 주황 빛줄기 두 겹 + 빛줄기를 따라 불티가 흩어짐 + 맞은 자리 고리
    static void Ray7(Transform r)
    {
        var b = Beam(r, 0.2f);
        b.lines = new[] { Line(r, "Wide", ORANGE, 0.36f, 0.45f, 4), Line(r, "Mid", GOLD, 0.14f, 0.9f, 5), Line(r, "Core", LIGHT, 0.05f, 1f, 6) };
        var ps = NewParticles(r, "Along", spark, GOLD, false, FRONT, 8);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.randomDirectionAmount = 1f;
        Fade(ps, LIGHT, ORANGE, 1f);
        b.alongBeam = ps;
        var end = End(r, b);
        Burst(end, "Ring", ring, GOLD, 1f, 7, 0.2f, 0.2f, 0.9f, 0.3f);
        Burst(end, "Flash", glow, LIGHT, 1f, 8, 0.12f, 0.3f, 0.8f, 0.1f);
    }

    // 8 Heavy: 아주 굵은 빛줄기 + 총구 8갈래 섬광 + 맞은 자리 8갈래 폭발·충격 고리 (가장 셈)
    static void Ray8(Transform r)
    {
        var b = Beam(r, 0.22f);
        b.thinPower = 2f;
        b.lines = new[] { Line(r, "Outer", ORANGE, 0.5f, 0.6f, 4), Line(r, "Mid", GOLD, 0.26f, 0.95f, 5), Line(r, "Core", LIGHT, 0.1f, 1f, 6) };
        Burst(r, "Muzzle", burst8, GOLD, 1f, 7, 0.14f, 0.3f, 1.1f, 0.3f);
        Burst(r, "MuzzleGlow", glow, LIGHT, 1f, 6, 0.12f, 0.5f, 1.2f, 0.1f);
        var end = End(r, b);
        Burst(end, "Burst", burst8, GOLD, 1f, 8, 0.18f, 0.3f, 1.3f, 0.35f);
        Burst(end, "Ring", ring, LIGHT, 1f, 7, 0.24f, 0.2f, 1.5f, 0.3f);
        Sparks(end, "Sparks", spark, 10, 7f, 0.15f, 0.25f);
    }
    #endregion

    #region 부품
    static void Save(string path, System.Action<Transform> build)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        try
        {
            build(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

    // size = 긴 쪽 유닛 (0 = 그림 원래 크기)
    static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        if (size > 0f)
            go.transform.localScale = Vector3.one * size * UnitOf(sprite);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    // 망령용 반복 부품 (Default 레이어)
    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, int order, float size,
        float alphaPulse = 0f, float scalePulse = 0f, float speed = 4f)
    {
        var sr = Sprite(parent, name, sprite, color, alpha, GHOST_LAYER, order, size);
        if (alphaPulse > 0f || scalePulse > 0f)
        {
            var p = sr.gameObject.AddComponent<FxPart>();
            p.alphaPulse = alphaPulse;
            p.scalePulse = scalePulse;
            p.pulseSpeed = speed;
        }
        return sr;
    }

    // 레이용 한 번 터짐 (OverDefault, size 1 = 1유닛)
    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, int order,
        float time, float from, float to, float fade)
    {
        var sr = Sprite(parent, name, sprite, color, alpha, FRONT, order, 1f);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static LineRenderer Line(Transform r, string name, Color color, float width, float alpha, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(r, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = false;
        lr.positionCount = 2;
        lr.SetPosition(0, Vector3.zero);
        lr.SetPosition(1, new Vector3(2.2f, 0f, 0f));
        lr.widthMultiplier = width;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.85f));
        lr.startColor = lr.endColor = new Color(color.r, color.g, color.b, alpha);
        lr.numCapVertices = 3;
        lr.sortingLayerName = FRONT;
        lr.sortingOrder = order;
        return lr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, bool loop, string layer, int order)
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
        main.maxParticles = 80;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = layer;
        rend.sortingOrder = order;
        return ps;
    }

    static void Fade(ParticleSystem ps, Color from, Color to, float alpha)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void Grow(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
    }

    // 위로 피어오르는 알갱이 (반복)
    static void Rising(Transform parent, string name, Sprite sprite, Color color, float rate, float radius, float size, float life, bool world)
    {
        var ps = NewParticles(parent, name, sprite, color, true, GHOST_LAYER, 11);
        var main = ps.main;
        if (world)
            main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        vel.y = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        Fade(ps, color, DEEP, 0.9f);
    }

    // 한 번에 튀는 알갱이 (레이 맞은 자리)
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, float delay = 0f)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, false, FRONT, 9);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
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
        Fade(ps, LIGHT, GOLD, 1f);
    }

    static void LoadSprites()
    {
        ghost = AssetDatabase.LoadAssetAtPath<Sprite>(GHOST_SPRITE);
        if (ghost == null)
            Debug.LogWarning($"[GhostAndRayFxBuilder] 망령 그림 없음: {GHOST_SPRITE}");
        glow = Load("FxSpark1_White");
        disc = Load("FxSoftDisc");
        ring = Load("ImmuneRing");
        dashRing = Load("ImmuneDashRing");
        spark = Load("ImmuneSpark");
        cloud = Load("FxToonCloud");
        curl = Load("FxToonCurl");
        flame = Load("FxToonFlame");
        star = Load("FxImpact1_White");
        burst8 = Load("FxBurst8");
        ray = Load("FxRay");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[GhostAndRayFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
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
            Debug.LogWarning("[GhostAndRayFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int projectile = (int)System.Enum.Parse(targetType, "Projectile");
        int toEnemy = (int)System.Enum.Parse(targetType, "CasterToEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            // (2026-12-22 사용자 셰이더 요청) 1~3 = 셰이더 A·B·C, 4 = 셰이더 B + 오라 / 5~8 = 레이 / 9 = 지금 망령
            cells[i] = i < 3 ? GhostPath("Preview_" + SPIRIT_NAMES[i]) : i == 3 ? GhostPath("Preview_Spirit_B_Aura") : i < 8 ? RayPath(RAY_NAMES[i - 4]) : GhostPath("Preview_Ghost_0_Now");
            targets[i] = i >= 4 && i < 8 ? toEnemy : projectile;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "망령 셰이더 1 A·2 B·3 C·4 B+오라 · 총잡이 레이 5~8 · 9 지금 망령");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", false);
        Set("interval", 0.8f);
        Set("maxLife", 2f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        foreach (string dir in new[] { GHOST_DIR, RAY_DIR })
            if (!folders.Contains(dir) && !folders.Contains("Assets/3.Prefabs/Effect"))
                folders += ";" + dir;
        Set("folders", folders);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
