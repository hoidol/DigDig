using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-19 사용자) 각인 "스킬 사용 시" 버프 이펙트 = 용사 → 정예 미니언으로 점프하듯 날아가는 파티클. 후보 → EffectMaker로 비교
// - 메뉴 Tools/Item/Create HeroCore Jump Effect Candidates (EffectMaker): 3.Prefabs/Effect/EngraveJump 에 후보 6개 (다시 실행하면 새로 만듦)
//     루트 = FxJumpEffect(궤적 값: 시간·높이·튀기·차례 간격) + FxTint(색, 게임은 스탯마다 바꿈) / 날아가는 부품 / 꺼진 자식 "Impact" = 닿을 때 터짐
//   + EffectMaker 설정(용도 "각인 점프", 시전자 = 슬라임, 칸 1~6 = EliteJump(정예 3기로 점프)). Resources/Effect/HeroCoreJumpEffect가 없으면 1번을 복사해 둠
// - 메뉴 Tools/Item/Use HeroCore Jump Effect/N: 고른 후보를 게임 이펙트 Resources/Effect/HeroCoreJumpEffect로 복사 (EffectType.EngraveJump)
// 그림 = 2.Sprites/Effect 공용 그림 (흰색 → FxTint로 칠함)
public static class HeroCoreJumpEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/EngraveJump";
    const string MATERIAL_PATH = DIR + "/EngraveJumpParticle.mat";
    const string GAME_PATH = "Assets/Resources/Effect/EngraveJumpEffect.prefab";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string LAYER = "OverDefault";

    static readonly Color GOLD = new Color(1f, 0.83f, 0.35f, 1f);
    static readonly Color WHITE = Color.white;
    static readonly Color SOFT = new Color(1f, 1f, 1f, 0.75f);

    public static readonly string[] NAMES = { "Jump_1_Orb", "Jump_2_Star", "Jump_3_Comet", "Jump_4_Chevron", "Jump_5_Swarm", "Jump_6_Bounce", "Jump_7_OrbChevron" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite core, glow, ring, disc, star, spark, gleam, chevron, dot;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Item/Create HeroCore Jump Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { Orb1, Star2, Comet3, Chevron4, Swarm5, Bounce6, OrbChevron7 };
        for (int i = 0; i < builds.Length; i++)
            Save(NAMES[i], builds[i]);
        AssetDatabase.SaveAssets();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(GAME_PATH) == null)
            Use(0);
        SetupEffectMaker();
        Debug.Log($"[HeroCoreJumpEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Item/Use HeroCore Jump Effect/N");
    }

    [MenuItem("Tools/Item/Use HeroCore Jump Effect/1 Orb")] static void U1() => Use(0);
    [MenuItem("Tools/Item/Use HeroCore Jump Effect/2 Star")] static void U2() => Use(1);
    [MenuItem("Tools/Item/Use HeroCore Jump Effect/3 Comet")] static void U3() => Use(2);
    [MenuItem("Tools/Item/Use HeroCore Jump Effect/4 Chevron")] static void U4() => Use(3);
    [MenuItem("Tools/Item/Use HeroCore Jump Effect/5 Swarm")] static void U5() => Use(4);
    [MenuItem("Tools/Item/Use HeroCore Jump Effect/6 Bounce")] static void U6() => Use(5);
    [MenuItem("Tools/Item/Use HeroCore Jump Effect/7 OrbChevron")] static void U7() => Use(6);

    public static void Use(int i)
    {
        string path = PathOf(NAMES[i]);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning($"[HeroCoreJumpEffectBuilder] 후보 없음: {path} → Create HeroCore Jump Effect Candidates 먼저");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(GAME_PATH) != null)
            AssetDatabase.DeleteAsset(GAME_PATH);
        AssetDatabase.CopyAsset(path, GAME_PATH);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroCoreJumpEffectBuilder] 각인 점프 이펙트 = {NAMES[i]} → {GAME_PATH}");
    }
    #endregion

    #region 후보 1~6
    // 1 Orb: 빛 구슬(흰 가운데 + 금빛 테두리, 맥박) + 지나간 자리에 빛 가루 / 닿으면 번쩍 + 고리 + 스파크
    static void Orb1(Transform r)
    {
        Jump(r, time: 0.4f, height: 0.7f);
        Part(r, "Halo", glow, GOLD, 0.8f, 4, scale: 0.75f, scalePulse: 0.12f, speed: 14f);
        var c = Part(r, "Core", core, WHITE, 1f, 6, scale: 0.35f);
        Trail(r, "Dust", dot, perDist: 28f, size: 0.12f, life: 0.3f);
        ImpactBasic(r, ring, 0.6f);
        Tint(r, c.transform);
    }

    // 2 Star: 빠르게 도는 별 + 반짝이 꼬리 / 닿으면 큰 별 번쩍 + 점 흩어짐
    static void Star2(Transform r)
    {
        Jump(r, time: 0.42f, height: 0.85f);
        Part(r, "Glow", glow, GOLD, 0.6f, 4, scale: 0.7f);
        var s = Part(r, "Star", star, WHITE, 1f, 6, scale: 0.42f, spin: 720f);
        Trail(r, "Sparkle", spark, perDist: 14f, size: 0.2f, life: 0.35f, randomRot: true);
        var imp = Impact(r);
        Burst(imp, "Flash", glow, GOLD, 0.9f, 4, time: 0.15f, from: 0.3f, to: 0.7f, fade: 0.1f);
        var b = Burst(imp, "BigStar", star, WHITE, 1f, 6, time: 0.25f, from: 0.15f, to: 0.55f, fade: 0.35f);
        b.GetComponent<FxPart>().spinSpeed = 240f;
        Sparks(imp, "Dots", dot, count: 10, speed: 3f, size: 0.1f, life: 0.3f);
        Tint(r, s.transform);
    }

    // 3 Comet: 날아가는 방향으로 늘어난 빛 + 긴 꼬리, 빠르고 낮게 / 닿으면 번쩍 + 고리
    static void Comet3(Transform r)
    {
        var j = Jump(r, time: 0.3f, height: 0.45f);
        j.alignToVelocity = true;
        var h = Part(r, "Head", gleam, GOLD, 1f, 5, scale: 0.6f);
        h.transform.localScale = new Vector3(0.9f, 0.35f, 1f);
        var c = Part(r, "Core", core, WHITE, 1f, 6, scale: 0.28f);
        Trail(r, "Tail", disc, perDist: 40f, size: 0.22f, life: 0.25f);
        ImpactBasic(r, ring, 0.55f);
        Tint(r, c.transform);
    }

    // 4 Chevron: 위 화살표(강화 느낌)가 통통 맥박 + 점 꼬리 / 닿으면 화살표 3개가 위로 솟음 + 고리 (버프 받은 느낌)
    static void Chevron4(Transform r)
    {
        Jump(r, time: 0.42f, height: 0.8f);
        Part(r, "Glow", glow, GOLD, 0.55f, 4, scale: 0.65f, alphaPulse: 0.3f, speed: 10f);
        var c = Part(r, "Chevron", chevron, WHITE, 1f, 6, scale: 0.38f, scalePulse: 0.15f, speed: 16f);
        Trail(r, "Dots", dot, perDist: 20f, size: 0.1f, life: 0.3f);
        var imp = Impact(r);
        Burst(imp, "Ring", ring, GOLD, 1f, 5, time: 0.25f, from: 0.15f, to: 0.6f, fade: 0.3f);
        Rise(imp, "Arrows", chevron, count: 3, size: 0.2f, life: 0.45f, speed: 1.4f);
        Tint(r, c.transform);
    }

    // 5 Swarm: 가운데 없이 작은 반짝이 무리가 뭉쳐 날아감 / 닿으면 부드러운 빛 + 퍼지는 고리 2겹
    static void Swarm5(Transform r)
    {
        Jump(r, time: 0.45f, height: 0.9f);
        var cloud = Particles(r, "Cloud", spark, true, local: true);
        var main = cloud.main;
        main.startLifetime = 0.35f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = cloud.emission;
        em.rateOverTime = 45f;
        var shape = cloud.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.16f;
        Trail(r, "Trail", dot, perDist: 22f, size: 0.09f, life: 0.35f);
        var imp = Impact(r);
        Burst(imp, "Disc", disc, GOLD, 0.7f, 4, time: 0.2f, from: 0.25f, to: 0.55f, fade: 0.2f);
        Burst(imp, "Ring1", ring, WHITE, 1f, 5, time: 0.22f, from: 0.1f, to: 0.5f, fade: 0.3f);
        var r2 = Burst(imp, "Ring2", ring, GOLD, 0.9f, 5, time: 0.25f, from: 0.15f, to: 0.75f, fade: 0.3f);
        r2.GetComponent<FxPart>().delay = 0.07f;
        Tint(r, null);
    }

    // 6 Bounce: 말랑한 빛 덩어리가 높이 뛰어 닿고, 그 자리에서 통·통 두 번 더 튐 / 마지막에 번쩍 + 스파크
    static void Bounce6(Transform r)
    {
        var j = Jump(r, time: 0.45f, height: 1f);
        j.bounceCount = 2;
        j.bounceHeightMul = 0.35f;
        Part(r, "Blob", disc, GOLD, 0.9f, 5, scale: 0.42f, scalePulse: 0.18f, speed: 18f);
        var c = Part(r, "Core", core, WHITE, 1f, 6, scale: 0.25f);
        Trail(r, "Drops", dot, perDist: 18f, size: 0.11f, life: 0.3f);
        ImpactBasic(r, ring, 0.55f);
        Tint(r, c.transform);
    }

    // 7 OrbChevron (2026-12-19 사용자 확정): 1 Orb처럼 빛 구슬로 날아가서, 닿으면 4 Chevron처럼 고리 + 화살표 3개가 위로 솟음
    static void OrbChevron7(Transform r)
    {
        Jump(r, time: 0.4f, height: 0.7f);
        Part(r, "Halo", glow, GOLD, 0.8f, 4, scale: 0.75f, scalePulse: 0.12f, speed: 14f);
        var c = Part(r, "Core", core, WHITE, 1f, 6, scale: 0.35f);
        Trail(r, "Dust", dot, perDist: 28f, size: 0.12f, life: 0.3f);
        var imp = Impact(r);
        Burst(imp, "Ring", ring, GOLD, 1f, 5, time: 0.25f, from: 0.15f, to: 0.6f, fade: 0.3f);
        Rise(imp, "Arrows", chevron, count: 3, size: 0.2f, life: 0.45f, speed: 1.4f);
        Tint(r, c.transform);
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

    static FxJumpEffect Jump(Transform r, float time, float height)
    {
        var j = r.gameObject.AddComponent<FxJumpEffect>();
        j.effectType = EffectType.EngraveJump;
        j.jumpTime = time;
        j.jumpHeight = height;
        return j;
    }

    // 금색 기본 (게임에서 스탯마다 SetColor), 흰 가운데는 색을 조금만 입힘
    static void Tint(Transform r, Transform light)
    {
        var t = r.gameObject.AddComponent<FxTint>();
        t.color = GOLD;
        t.lightParts = light != null ? new[] { light } : new Transform[0];
    }

    static Transform Impact(Transform r)
    {
        var go = new GameObject(FxJumpEffect.IMPACT_CHILD);
        go.transform.SetParent(r, false);
        go.SetActive(false);
        return go.transform;
    }

    static void ImpactBasic(Transform r, Sprite ringSprite, float size)
    {
        var imp = Impact(r);
        Burst(imp, "Flash", glow, WHITE, 0.9f, 4, time: 0.14f, from: 0.5f * size, to: 1.2f * size, fade: 0.1f);
        Burst(imp, "Ring", ringSprite, GOLD, 1f, 5, time: 0.24f, from: 0.2f * size, to: 1.1f * size, fade: 0.3f);
        Sparks(imp, "Sparks", spark, count: 8, speed: 3f * size, size: 0.2f * size, life: 0.25f);
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, int order,
        float scale = 1f, float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 4f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = LAYER;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.spinSpeed = spin;
        p.scalePulse = scalePulse;
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = speed;
        return sr;
    }

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, int order,
        float time, float from, float to, float fade)
    {
        var sr = Part(parent, name, sprite, color, alpha, order);
        var p = sr.GetComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static ParticleSystem Particles(Transform parent, string name, Sprite sprite, bool loop, bool local)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = loop;
        main.duration = loop ? 1f : 0.1f;
        main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = WHITE;
        main.maxParticles = 100;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = LAYER;
        rend.sortingOrder = 3;
        return ps;
    }

    // 지나간 자리에 남는 알갱이 (월드 기준, 거리마다)
    static void Trail(Transform parent, string name, Sprite sprite, float perDist, float size, float life, bool randomRot = false)
    {
        var ps = Particles(parent, name, sprite, true, local: false);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        if (randomRot)
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = perDist;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
    }

    // 한 번에 사방으로 튀는 알갱이 (닿을 때)
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life)
    {
        var ps = Particles(parent, name, sprite, false, local: true);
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
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 7;
    }

    // 위로 솟는 그림 (닿을 때, 버프 화살표)
    static void Rise(Transform parent, string name, Sprite sprite, int count, float size, float life, float speed)
    {
        var ps = Particles(parent, name, sprite, false, local: true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.6f, 0.1f, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed);
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 7;
    }

    static void LoadSprites()
    {
        core = Load("FxCoreGlow");
        glow = Load("ImmuneGlow");
        ring = Load("FxSoftRing");
        disc = Load("FxSoftDisc");
        star = Load("FxStar5");
        spark = Load("FxSpark1_White");
        gleam = Load("FxGleam");
        chevron = Load("FxChevron");
        dot = Load("ImmuneDot");
    }

    static Sprite Load(string name)
    {
        string path = $"{SPRITE_DIR}/{name}.png";
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            if (obj is Sprite s)
                return s;
        Debug.LogWarning($"[HeroCoreJumpEffectBuilder] 그림 없음: {path}");
        return null;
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
            Debug.LogWarning("[HeroCoreJumpEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var spawnType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int jump = (int)System.Enum.Parse(spawnType, "EliteJump");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < NAMES.Length ? PathOf(NAMES[i]) : "";
            targets[i] = jump;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "각인 점프 (용사 → 정예)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("casterTile", 2);
        Set("spawnTarget", Enum("spawnTarget", "EliteJump"));
        Set("followTarget", false);
        Set("interval", 1.6f);
        Set("maxLife", 3f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
