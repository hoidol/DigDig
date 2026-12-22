using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자 "네크로맨서도 가자 스킬2 쓰면 불 마법진처럼 검은 보라 어두운 느낌 마법진, 해골 문양") 네크로맨서 저주 효과 후보 → EffectMaker로 비교
//   빈 곳 2군데: ① 저주 시전 때 슬라임 발밑 (지금 = 보라 고리 + 쇼크웨이브) ② 저주 걸린 적마다 (지금 = 공용 Stigma)
//   마법진 = 화염술사 불 마법진 셰이더(Slime/SpriteMagicCircle)에 해골 문양(_Emblem)·어두운 바닥(_DarkAlpha) 추가해서 보라로
// - 메뉴 Tools/Hero/Create Necromancer Fx Candidates (EffectMaker): 3.Prefabs/Effect/Necromancer 에 후보
//     1~4 저주 시전 (슬라임 자리, 반경 3 기준, 한 번) · 5~8 저주 표식 (적 자리, 한 번)
// - 메뉴 Tools/Hero/Use Necromancer Curse Cast Fx/N · Use Necromancer Curse Mark Fx/N
public static class NecromancerFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Necromancer";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string QUAD_PATH = "Assets/3.Prefabs/Effect/Swordmaster/AuraQuad.png";
    const string CURSE_PREFAB = "Assets/3.Prefabs/Hero/Skill/Necromancer/2_Curse.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const float CAST_RADIUS = 3f;
    const float CAST_SCALE = 0.7f; // 화염술사 마법진처럼 범위의 70%
    const float FLAT = 0.45f;      // 바닥에 깔린 마법진 세로 비율

    static readonly Color VIOLET = new Color(0.75f, 0.45f, 1f, 1f);
    static readonly Color PURPLE = new Color(0.45f, 0.12f, 0.85f, 1f);
    static readonly Color DEEP = new Color(0.22f, 0.02f, 0.38f, 1f);
    static readonly Color SMOKE = new Color(0.07f, 0f, 0.12f, 1f);
    static readonly Color PINK = new Color(1f, 0.55f, 1f, 1f);

    public static readonly string[] CAST_NAMES = { "Curse_1_SkullCircle", "Curse_2_DarkSkull", "Curse_3_RisingSkull", "Curse_4_SkullGate" };
    public static readonly string[] MARK_NAMES = { "Mark_5_Skull", "Mark_6_Brand", "Mark_7_Smoke", "Mark_8_GreenEye" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite quad, glow, softDisc, spark;
    static Material particleMat, circleMat, darkCircleMat, darkRuneMat, skullMat, greenSkullMat, darkBrandMat, pillarMat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Necromancer Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        System.Action<Transform>[] casts = { Cast1, Cast2, Cast3, Cast4 };
        System.Action<Transform>[] marks = { Mark5, Mark6, Mark7, Mark8 };
        for (int i = 0; i < casts.Length; i++)
            Save(CAST_NAMES[i], casts[i]);
        for (int i = 0; i < marks.Length; i++)
            Save(MARK_NAMES[i], marks[i]);
        AssetDatabase.SaveAssets();
        SetupCandidateCells();
        Debug.Log($"[NecromancerFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~4 저주 시전 · 5~8 저주 표식");
    }

    [MenuItem("Tools/Hero/Show Necromancer Fx Candidates (EffectMaker)")]
    public static void SetupCandidateCells()
    {
        var paths = new string[9];
        var targets = new string[9];
        for (int i = 0; i < 4; i++) { paths[i] = PathOf(CAST_NAMES[i]); targets[i] = "Caster"; }
        for (int i = 0; i < 4; i++) { paths[4 + i] = PathOf(MARK_NAMES[i]); targets[4 + i] = "NearestEnemy"; }
        SetCells(paths, targets, "네크로맨서 저주 (1~4 시전 해골 마법진 · 5~8 적 저주 표식)");
    }

    // (2026-12-22 사용자 확정) 시전 2 어둠 해골 마법진 · 적 표식 5 해골 표식
    [MenuItem("Tools/Hero/Create & Apply Necromancer Fx (DarkSkull · Skull)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        UseCast(1);
        UseMark(0);
        ShowApplied();
    }

    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/5 Necromancer")]
    public static void ShowApplied() =>
        SetCells(new[] { PathOf(CAST_NAMES[1]), PathOf(MARK_NAMES[0]) }, new[] { "Caster", "NearestEnemy" },
            "적용된 이펙트 5: 네크로맨서(저주 시전 어둠 해골 마법진 · 저주 표식 해골 표식)");

    [MenuItem("Tools/Hero/Use Necromancer Curse Cast Fx/1 SkullCircle")] static void UC1() => UseCast(0);
    [MenuItem("Tools/Hero/Use Necromancer Curse Cast Fx/2 DarkSkull")] static void UC2() => UseCast(1);
    [MenuItem("Tools/Hero/Use Necromancer Curse Cast Fx/3 RisingSkull")] static void UC3() => UseCast(2);
    [MenuItem("Tools/Hero/Use Necromancer Curse Cast Fx/4 SkullGate")] static void UC4() => UseCast(3);
    [MenuItem("Tools/Hero/Use Necromancer Curse Cast Fx/None")] static void UC0() => UseCast(-1);
    [MenuItem("Tools/Hero/Use Necromancer Curse Mark Fx/5 Skull")] static void UM5() => UseMark(0);
    [MenuItem("Tools/Hero/Use Necromancer Curse Mark Fx/6 Brand")] static void UM6() => UseMark(1);
    [MenuItem("Tools/Hero/Use Necromancer Curse Mark Fx/7 Smoke")] static void UM7() => UseMark(2);
    [MenuItem("Tools/Hero/Use Necromancer Curse Mark Fx/8 GreenEye")] static void UM8() => UseMark(3);
    [MenuItem("Tools/Hero/Use Necromancer Curse Mark Fx/None")] static void UM0() => UseMark(-1);

    public static void UseCast(int i) => Apply(i < 0 ? null : CAST_NAMES[i], (s, fx) => s.castFxPrefab = fx);
    public static void UseMark(int i) => Apply(i < 0 ? null : MARK_NAMES[i], (s, fx) => s.curseMarkFxPrefab = fx);

    static void Apply(string name, System.Action<NecromancerCurseSkill, GameObject> set)
    {
        GameObject fx = null;
        if (name != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            if (fx == null)
            {
                Debug.LogWarning($"[NecromancerFxBuilder] 후보 없음: {PathOf(name)} → Create Necromancer Fx Candidates 먼저");
                return;
            }
        }
        GameObject root = PrefabUtility.LoadPrefabContents(CURSE_PREFAB);
        try
        {
            set(root.GetComponent<NecromancerCurseSkill>(), fx);
            PrefabUtility.SaveAsPrefabAsset(root, CURSE_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[NecromancerFxBuilder] 2_Curse = {(fx != null ? fx.name : "없음")}");
    }

    static void SetCells(string[] paths, string[] targetNames, string usage)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[NecromancerFxBuilder] EffectMaker 설정 타입을 못 찾음");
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
            if (cells[i] != "" && AssetDatabase.LoadAssetAtPath<GameObject>(cells[i]) == null)
                Debug.LogWarning($"[NecromancerFxBuilder] 칸 {i + 1} 프리팹 없음: {cells[i]}");
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", usage);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", false);
        Set("interval", 1.8f);
        Set("loopTime", 2.2f);
        Set("maxLife", 2.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region ① 저주 시전 1~4 (슬라임 자리, 반경 3 기준 → 게임 = 저주 범위에 맞춰 크기)
    static Transform Holder(Transform root)
    {
        var holder = new GameObject("Scaled");
        holder.transform.SetParent(root, false);
        holder.transform.localScale = Vector3.one * CAST_SCALE;
        return holder.transform;
    }

    // 바닥에 깔리며 가운데부터 펼쳐지는 마법진 (납작)
    static SpriteRenderer FloorCircle(Transform r, Material m, float hold)
    {
        var circle = Quad(r, "MagicCircle", m, new Vector3(CAST_RADIUS * 2.1f, CAST_RADIUS * 2.1f * FLAT, 1f), Vector3.zero, BACK, 3);
        var fs = circle.gameObject.AddComponent<FxSweep>();
        fs.sweepTime = 0.25f;
        fs.fadeDelay = hold;
        fs.fadeTime = 0.45f;
        return circle;
    }

    // 1 해골 마법진: 보라로 빛나는 마법진 (가운데 해골, 눈이 분홍으로 빛남) + 둘레에서 보라 불티가 솟음 + 검은 연기
    static void Cast1(Transform root)
    {
        Transform r = Holder(root);
        FloorCircle(r, circleMat, 0.5f);
        RimWisps(r, VIOLET, PURPLE, 0.1f);
        DarkSmoke(r, CAST_RADIUS * 0.8f, 14, 0.9f);
        Flash(r, "Flash", VIOLET, 1.8f, 0.2f, 6);
    }

    // 2 어둠 해골 마법진: 바닥이 검보라로 어둡게 깔리고 그 위에 해골 마법진 선 + 가운데에서 보라 오로라 기둥 + 검은 연기가 피어오름
    static void Cast2(Transform root)
    {
        Transform r = Holder(root);
        FloorCircle(r, darkCircleMat, 0.6f);
        Pillar(r);
        DarkSmoke(r, CAST_RADIUS * 0.7f, 22, 1.1f);
        RimWisps(r, VIOLET, DEEP, 0.15f);
    }

    // 3 떠오르는 해골: 바닥은 어두운 룬 마법진(삼각형) + 가운데에서 큰 해골이 솟아올라 눈이 번쩍인 뒤 사라짐
    static void Cast3(Transform root)
    {
        Transform r = Holder(root);
        FloorCircle(r, darkRuneMat, 0.6f);
        RisingSkull(r, skullMat, 2.4f, new Vector3(0f, 1.6f, 0f), 0.1f);
        DarkSmoke(r, CAST_RADIUS * 0.6f, 16, 1f);
        RimWisps(r, VIOLET, PURPLE, 0.1f);
    }

    // 4 해골 소환진: 1(빛나는 해골 마법진) + 3(솟는 해골) + 검은 연기
    static void Cast4(Transform root)
    {
        Transform r = Holder(root);
        FloorCircle(r, circleMat, 0.6f);
        RisingSkull(r, skullMat, 2f, new Vector3(0f, 1.5f, 0f), 0.15f);
        DarkSmoke(r, CAST_RADIUS * 0.75f, 20, 1f);
        RimWisps(r, VIOLET, DEEP, 0.12f);
        Flash(r, "Flash", VIOLET, 1.6f, 0.2f, 6);
    }

    static void RisingSkull(Transform r, Material m, float size, Vector3 pos, float delay)
    {
        var skull = Quad(r, "Skull", m, new Vector3(size, size, 1f), pos, FRONT, 5);
        var p = skull.gameObject.AddComponent<FxPart>();
        p.delay = delay;
        p.burstTime = 1.1f;
        p.startScale = 0.55f;
        p.endScale = 1.05f;
        p.fadeFrom = 0.55f;
        p.moveFrom = new Vector3(0f, -size * 0.45f, 0f);
        p.moveTime = 0.5f;
    }

    static void Pillar(Transform r)
    {
        var pillar = Quad(r, "DarkPillar", pillarMat, new Vector3(2.6f, 3.6f, 1f), new Vector3(0f, 1.5f, 0f), FRONT, 4);
        var pp = pillar.gameObject.AddComponent<FxPart>();
        pp.burstTime = 0.9f;
        pp.startScale = 0.6f;
        pp.endScale = 1.1f;
        pp.fadeFrom = 0.45f;
    }

    // 마법진 둘레(납작한 원)에서 위로 솟는 보라 불티
    static void RimWisps(Transform r, Color from, Color to, float delay)
    {
        var ps = NewParticles(r, "RimWisps", spark, from, FRONT, 5);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
        main.duration = 0.35f;
        var em = ps.emission;
        em.rateOverTime = 90f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = CAST_RADIUS * 0.98f;
        shape.radiusThickness = 0f;
        shape.scale = new Vector3(1f, FLAT, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.8f, 3f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.12f;
        rend.lengthScale = 1.5f;
        GrowParticles(ps, 1f, 0.3f);
        FadeParticles(ps, from, to);
    }

    // 검보라 연기 덩어리가 바닥에서 천천히 피어오름 (보통 알파 → 어두워짐)
    static void DarkSmoke(Transform r, float radius, int count, float life)
    {
        var ps = NewParticles(r, "DarkSmoke", softDisc, SMOKE, BACK, 4);
        var main = ps.main;
        main.startDelay = 0.05f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 1f;
        shape.scale = new Vector3(1f, FLAT, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        vel.y = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
        GrowParticles(ps, 0.5f, 1.3f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(DEEP, 0f), new GradientColorKey(SMOKE, 0.4f), new GradientColorKey(SMOKE, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0.3f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }
    #endregion

    #region ② 저주 표식 5~8 (적 자리)
    // 5 해골 표식: 작은 보라 해골이 적 위로 떠오르며 눈이 빛나고 사라짐 + 검은 연기 한 줌
    static void Mark5(Transform r)
    {
        RisingSkull(r, skullMat, 0.9f, new Vector3(0f, 0.55f, 0f), 0f);
        SmallSmoke(r);
        Flash(r, "Flash", VIOLET, 0.8f, 0.15f, 6);
    }

    // 6 해골 낙인: 어두운 작은 마법진(가운데 해골)이 적 몸에 찍힘 (세운 원, 돌면서 사라짐)
    static void Mark6(Transform r)
    {
        var brand = Quad(r, "Brand", darkBrandMat, new Vector3(1.1f, 1.1f, 1f), Vector3.zero, FRONT, 5);
        var fs = brand.gameObject.AddComponent<FxSweep>();
        fs.sweepTime = 0.18f;
        fs.fadeDelay = 0.7f;
        fs.fadeTime = 0.35f;
        var p = brand.gameObject.AddComponent<FxPart>();
        p.burstTime = 1.25f;
        p.startScale = 1.4f;
        p.endScale = 0.9f;
        p.fadeFrom = 1f;
        Flash(r, "Flash", PINK, 0.7f, 0.14f, 6);
    }

    // 7 저주 연기: 검보라 연기가 적을 감싸며 피어오름 + 보라 불티
    static void Mark7(Transform r)
    {
        SmallSmoke(r);
        var ps = NewParticles(r, "Wisps", spark, VIOLET, FRONT, 5);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.12f;
        rend.lengthScale = 1.5f;
        FadeParticles(ps, VIOLET, DEEP);
        Flash(r, "Flash", PURPLE, 0.9f, 0.15f, 6);
    }

    // 8 초록 눈 해골: 5와 같은데 해골이 더 어둡고 눈이 초록으로 빛남
    static void Mark8(Transform r)
    {
        RisingSkull(r, greenSkullMat, 0.9f, new Vector3(0f, 0.55f, 0f), 0f);
        SmallSmoke(r);
    }

    static void SmallSmoke(Transform r)
    {
        var ps = NewParticles(r, "Smoke", softDisc, SMOKE, FRONT, 3);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 0.95f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 7) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        vel.y = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        GrowParticles(ps, 0.6f, 1.3f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(PURPLE, 0f), new GradientColorKey(SMOKE, 0.35f), new GradientColorKey(SMOKE, 1f) },
            new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0.4f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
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

    static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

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

    static void Flash(Transform parent, string name, Color color, float size, float time, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * UnitOf(glow) * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = glow;
        sr.color = color;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = 0.4f;
        p.endScale = 1f;
        p.fadeFrom = 0.1f;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, string layer, int order)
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
        main.startSpeed = 0f;
        main.startColor = color;
        main.maxParticles = 100;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = particleMat;
        rend.sortingLayerName = layer;
        rend.sortingOrder = order;
        return ps;
    }

    static void GrowParticles(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
    }

    static void FadeParticles(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void CircleColors(Material m, float emblem)
    {
        m.SetColor("_ColorCore", new Color(0.9f, 0.72f, 1f, 1f));
        m.SetColor("_ColorGlow", new Color(0.5f, 0.12f, 0.95f, 1f));
        m.SetColor("_ColorEye", PINK);
        m.SetFloat("_Emblem", emblem);
        m.SetFloat("_Spin", 0.25f);
        m.SetFloat("_Intensity", 1.6f);
        m.SetFloat("_SkullScale", 0.5f); // 바닥 마법진 가운데 해골 (납작하게 눌리니 크게)
        m.SetFloat("_LineWidth", 0.014f);
    }

    static void Dark(Material m, float alpha)
    {
        m.SetFloat("_DarkAlpha", alpha);
        m.SetColor("_DarkColor", new Color(0.06f, 0f, 0.1f, 1f));
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
    }

    static void LoadAssets()
    {
        quad = AssetDatabase.LoadAssetAtPath<Sprite>(QUAD_PATH);
        glow = Load("FxSpark1_White");
        softDisc = Load("FxSoftDisc");
        spark = Load("ImmuneSpark");
        particleMat = EnsureMaterial(DIR + "/NecroParticle.mat", "Sprites/Default", null);
        const string MC = "Slime/SpriteMagicCircle";
        circleMat = EnsureMaterial(DIR + "/CurseCircle.mat", MC, m => CircleColors(m, 1f));
        darkCircleMat = EnsureMaterial(DIR + "/CurseCircleDark.mat", MC, m => { CircleColors(m, 1f); Dark(m, 0.8f); });
        darkRuneMat = EnsureMaterial(DIR + "/CurseRuneDark.mat", MC, m => { CircleColors(m, 0f); Dark(m, 0.75f); });
        skullMat = EnsureMaterial(DIR + "/CurseSkull.mat", MC, m =>
        {
            CircleColors(m, 2f);
            m.SetFloat("_SkullScale", 0.85f);
            m.SetFloat("_LineWidth", 0.02f);
            m.SetFloat("_Glow", 0.09f);
        });
        greenSkullMat = EnsureMaterial(DIR + "/CurseSkullGreen.mat", MC, m =>
        {
            CircleColors(m, 2f);
            m.SetColor("_ColorCore", new Color(0.6f, 0.4f, 0.85f, 1f));
            m.SetColor("_ColorGlow", new Color(0.3f, 0.05f, 0.55f, 1f));
            m.SetColor("_ColorEye", new Color(0.5f, 1f, 0.45f, 1f));
            m.SetFloat("_SkullScale", 0.85f);
            m.SetFloat("_LineWidth", 0.02f);
            m.SetFloat("_Glow", 0.09f);
        });
        darkBrandMat = EnsureMaterial(DIR + "/CurseBrand.mat", MC, m =>
        {
            CircleColors(m, 1f);
            Dark(m, 0.7f);
            m.SetFloat("_SkullScale", 0.42f);
            m.SetFloat("_LineWidth", 0.03f);
            m.SetFloat("_Spin", 0.6f);
            m.SetFloat("_Runes", 14f);
        });
        pillarMat = EnsureMaterial(DIR + "/CursePillar.mat", "Slime/SpriteAura", m =>
        {
            m.SetColor("_ColorLow", new Color(0.35f, 0.05f, 0.7f, 1f));
            m.SetColor("_ColorHigh", new Color(0.8f, 0.5f, 1f, 1f));
            m.SetFloat("_Intensity", 1.3f);
            m.SetFloat("_Speed", 2f);
            m.SetFloat("_Width", 0.9f);
        });
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[NecromancerFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }

    static Material EnsureMaterial(string path, string shaderName, System.Action<Material> init)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
        {
            init?.Invoke(m); // 다시 만들 때 값도 맞춤
            EditorUtility.SetDirty(m);
            return m;
        }
        Shader sh = Shader.Find(shaderName);
        if (sh == null)
        {
            Debug.LogWarning($"[NecromancerFxBuilder] 셰이더 없음: {shaderName}");
            sh = Shader.Find("Sprites/Default");
        }
        m = new Material(sh);
        init?.Invoke(m);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    #endregion
}
