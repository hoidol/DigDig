using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자 "파이어메이지도 가자") 화염술사 효과 후보 → EffectMaker로 비교
//   이미 있는 것(불길 = 1_FireTrail_Fx 꼬리·바닥 불, 화염 폭발 = 고리 + 흔들림·히트스톱) 말고 빈 곳 3군데:
//   ① 화상 걸린 적이 터질 때 (지금 = 임시 SmallExplosion, 중첩 상관없이 같은 크기) → 중첩이 많을수록 크게 (explodeFxStackScale)
//   ② 화염 폭발을 쓰는 순간 용사 자리 (지금 = 고리만) → 폭발 범위에 맞춰 크기 (castFxDesignRadius 3)
//   ③ 불길이 고른 적에게 붙는 순간 (지금 = 임시 SmallExplosion)
//   불 마법사라 팩 폭발(CartoonVFX9X 2D Explosion · ActionGameVFX, Hovl Toon Projectiles 2 Hit)을 크기만 맞춰 그대로 씀 + 불꽃 고리는 칼빛 셰이더(Slime/SpriteSlashSweep)를 불 색으로
// - 메뉴 Tools/Hero/Create Fire Mage Fx Candidates (EffectMaker): 3.Prefabs/Effect/FireMage 에 후보 9개
//     1~4 적 폭발 (적 자리, 한 번) · 5~7 시전 (용사 자리, 반경 3 기준, 한 번) · 8~9 불길 점화 (적 자리, 한 번)
// - 메뉴 Tools/Hero/Use Fire Mage Explode Fx/N · Use Fire Mage Cast Fx/N · Use Fire Mage Ignite Fx/N
public static class FireMageFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/FireMage";
    const string PARTICLE_MAT = DIR + "/FireMageParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string QUAD_PATH = "Assets/3.Prefabs/Effect/Swordmaster/AuraQuad.png";
    const string EXPLODE_PREFAB = "Assets/3.Prefabs/Hero/Skill/FireMage/2_FireExplosion.prefab";
    const string TRAIL_PREFAB = "Assets/3.Prefabs/Hero/Skill/FireMage/1_FireTrail.prefab";
    const string ACTION = "Assets/CartoonVFX9X/ActionGameVFX/Particles/";
    const string EXPLO2D = "Assets/CartoonVFX9X/2D Explosion VFX/Prefabs/";
    const string HOVL = "Assets/Hovl Studio/Toon Projectiles 2/Prefabs/";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const float CAST_RADIUS = 3f;

    static readonly Color YELLOW = new Color(1f, 0.88f, 0.35f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.5f, 0.1f, 1f);
    static readonly Color RED = new Color(1f, 0.22f, 0.08f, 1f);
    static readonly Color LIGHT = new Color(1f, 0.97f, 0.8f, 1f);

    public static readonly string[] EXPLODE_NAMES = { "Explode_1_Blast", "Explode_2_Flare", "Explode_3_Star", "Explode_4_Sun" };
    public static readonly string[] CAST_NAMES = { "Cast_5_FireRing", "Cast_6_FlameWave", "Cast_7_MagicCircle" };
    public static readonly string[] IGNITE_NAMES = { "Ignite_8_FireStar", "Ignite_9_Spark" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite quad, glow, ring, dashRing, hexRing, spark, fire, flame;
    static Material particleMat, fireSweepMat, magicCircleMat, firePillarMat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Fire Mage Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        System.Action<Transform>[] explodes = { Explode1, Explode2, Explode3, Explode4 };
        System.Action<Transform>[] casts = { Cast5, Cast6, Cast7 };
        System.Action<Transform>[] ignites = { Ignite8, Ignite9 };
        for (int i = 0; i < explodes.Length; i++)
            Save(EXPLODE_NAMES[i], explodes[i]);
        for (int i = 0; i < casts.Length; i++)
            Save(CAST_NAMES[i], casts[i]);
        for (int i = 0; i < ignites.Length; i++)
            Save(IGNITE_NAMES[i], ignites[i]);
        AssetDatabase.SaveAssets();
        SetupCandidateCells();
        Debug.Log($"[FireMageFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~4 적 폭발 · 5~7 시전 · 8~9 불길 점화");
    }

    [MenuItem("Tools/Hero/Show Fire Mage Fx Candidates (EffectMaker)")]
    public static void SetupCandidateCells()
    {
        var paths = new string[9];
        var targets = new string[9];
        for (int i = 0; i < 4; i++) { paths[i] = PathOf(EXPLODE_NAMES[i]); targets[i] = "NearestEnemy"; }
        for (int i = 0; i < 3; i++) { paths[4 + i] = PathOf(CAST_NAMES[i]); targets[4 + i] = "Caster"; }
        for (int i = 0; i < 2; i++) { paths[7 + i] = PathOf(IGNITE_NAMES[i]); targets[7 + i] = "NearestEnemy"; }
        SetCells(paths, targets, "화염술사 (1~4 적 폭발 · 5~7 화염 폭발 시전 · 8~9 불길 점화)");
    }

    // (2026-12-22 사용자 확정) 적 폭발 4 노란 태양 · 시전 7 불 마법진(셰이더로 다시 만듦) · 불길 점화도 4 노란 태양
    [MenuItem("Tools/Hero/Create & Apply Fire Mage Fx (Sun · MagicCircle · Sun)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        UseExplode(3);
        UseCast(2);
        Apply(TRAIL_PREFAB, EXPLODE_NAMES[3], (r, fx) => r.GetComponent<FireMageTrailSkill>().igniteFxPrefab = fx);
        ShowApplied();
    }

    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/4 Fire Mage")]
    public static void ShowApplied() =>
        SetCells(new[] { PathOf(EXPLODE_NAMES[3]), PathOf(CAST_NAMES[2]), PathOf(EXPLODE_NAMES[3]) }, new[] { "NearestEnemy", "Caster", "NearestEnemy" },
            "적용된 이펙트 4: 화염술사(적 폭발 노란 태양 · 화염 폭발 시전 불 마법진 · 불길 점화 노란 태양)");

    [MenuItem("Tools/Hero/Use Fire Mage Explode Fx/1 Blast")] static void UE1() => UseExplode(0);
    [MenuItem("Tools/Hero/Use Fire Mage Explode Fx/2 Flare")] static void UE2() => UseExplode(1);
    [MenuItem("Tools/Hero/Use Fire Mage Explode Fx/3 Star")] static void UE3() => UseExplode(2);
    [MenuItem("Tools/Hero/Use Fire Mage Explode Fx/4 Sun")] static void UE4() => UseExplode(3);
    [MenuItem("Tools/Hero/Use Fire Mage Explode Fx/None")] static void UE0() => UseExplode(-1);
    [MenuItem("Tools/Hero/Use Fire Mage Cast Fx/5 FireRing")] static void UC5() => UseCast(0);
    [MenuItem("Tools/Hero/Use Fire Mage Cast Fx/6 FlameWave")] static void UC6() => UseCast(1);
    [MenuItem("Tools/Hero/Use Fire Mage Cast Fx/7 MagicCircle")] static void UC7() => UseCast(2);
    [MenuItem("Tools/Hero/Use Fire Mage Cast Fx/None")] static void UC0() => UseCast(-1);
    [MenuItem("Tools/Hero/Use Fire Mage Ignite Fx/8 FireStar")] static void UI8() => UseIgnite(0);
    [MenuItem("Tools/Hero/Use Fire Mage Ignite Fx/9 Spark")] static void UI9() => UseIgnite(1);
    [MenuItem("Tools/Hero/Use Fire Mage Ignite Fx/None")] static void UI0() => UseIgnite(-1);

    public static void UseExplode(int i) => Apply(EXPLODE_PREFAB, i < 0 ? null : EXPLODE_NAMES[i], (r, fx) => r.GetComponent<FireMageExplodeSkill>().explodeFxPrefab = fx);
    public static void UseCast(int i) => Apply(EXPLODE_PREFAB, i < 0 ? null : CAST_NAMES[i], (r, fx) => r.GetComponent<FireMageExplodeSkill>().castFxPrefab = fx);
    public static void UseIgnite(int i) => Apply(TRAIL_PREFAB, i < 0 ? null : IGNITE_NAMES[i], (r, fx) => r.GetComponent<FireMageTrailSkill>().igniteFxPrefab = fx);

    static void Apply(string target, string name, System.Action<GameObject, GameObject> set)
    {
        GameObject fx = null;
        if (name != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            if (fx == null)
            {
                Debug.LogWarning($"[FireMageFxBuilder] 후보 없음: {PathOf(name)} → Create Fire Mage Fx Candidates 먼저");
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
        Debug.Log($"[FireMageFxBuilder] {Path.GetFileNameWithoutExtension(target)} = {(fx != null ? fx.name : "없음")}");
    }

    static void SetCells(string[] paths, string[] targetNames, string usage)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[FireMageFxBuilder] EffectMaker 설정 타입을 못 찾음");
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
                Debug.LogWarning($"[FireMageFxBuilder] 칸 {i + 1} 프리팹 없음: {cells[i]}");
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", usage);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", false);
        Set("interval", 1.6f);
        Set("loopTime", 2f);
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

    #region ① 적 폭발 1~4 (적 자리, 지름 약 1.4 = 중첩 1 기준)
    // 1 Blast: 만화풍 주황 폭발 + 검은 연기 고리 (2D Explosion 3)
    static void Explode1(Transform r) => Pack(r, EXPLO2D + "Explosion3.prefab", "Blast", 0.44f);

    // 2 Flare: 흰 섬광이 크게 번쩍한 뒤 주황 불덩이 (2D Explosion 13)
    static void Explode2(Transform r) => Pack(r, EXPLO2D + "Explosion13.prefab", "Flare", 0.4f);

    // 3 Star: 별 모양 섬광 + 붉은 불덩이 (2D Explosion 14)
    static void Explode3(Transform r) => Pack(r, EXPLO2D + "Explosion14.prefab", "Star", 0.4f);

    // 4 Sun: 노란 불꽃 폭발 + 초승달 충격 + 섬광 (ActionGameVFX Explosion_Yellow_2), 연기 적음
    static void Explode4(Transform r) => Pack(r, ACTION + "Explosion_Yellow_2.prefab", "Sun", 0.4f);
    #endregion

    #region ② 시전 5~7 (용사 자리, 반경 3 기준 → 게임 = 폭발 범위에 맞춰 크기)
    // 5 FireRing: 불꽃 칼빛이 한 바퀴 휘감아 범위 끝까지 (흰 노란 날 + 주황 결) + 가운데 번쩍 + 불티
    static void Cast5(Transform r)
    {
        Sweep(r, "Ring", fireSweepMat, CAST_RADIUS, 0.18f, 3);
        Flash(r, "Flash", YELLOW, 1.8f, 0.18f, 5);
        RingFlames(r, "Embers", spark, YELLOW, CAST_RADIUS * 0.85f, 28, 0.12f, 6f, 0.1f);
    }

    // 6 FlameWave: 용사에서 불꽃 파도가 범위 끝까지 퍼짐 (고리 두 겹 + 바깥으로 달리는 불꽃 알갱이) + 가운데 폭발
    static void Cast6(Transform r)
    {
        Grow(r, "WaveRing", ring, ORANGE, 1f, FRONT, 3, CAST_RADIUS * 2f, 0.3f, 0.05f, 0.5f);
        Grow(r, "WaveRing2", ring, YELLOW, 0.8f, FRONT, 4, CAST_RADIUS * 1.6f, 0.26f, 0.05f, 0.5f);
        var ps = NewParticles(r, "Flames", fire, ORANGE, FRONT, 5);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(CAST_RADIUS * 2.8f, CAST_RADIUS * 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        shape.radiusThickness = 0f;
        GrowParticles(ps, 0.6f, 1.2f);
        FadeParticles(ps, YELLOW, RED);
        Pack(r, ACTION + "Explosion_Yellow_2.prefab", "CenterBlast", 0.45f);
    }

    // 7 MagicCircle: (2026-12-22 사용자 "좋은데 너무 그림 같음 → 이펙트처럼") 셰이더 마법진(Slime/SpriteMagicCircle, 빛나는 고리·룬 띠·겹친 삼각형이 돌고 일렁임)이
    //   바닥에 가운데부터 펼쳐짐 + 가운데에서 불 오로라 기둥(Slime/SpriteAura 불 색)이 솟았다 사라짐 + 마법진 둘레에서 불꽃이 솟음 + 번쩍
    const float CAST7_SCALE = 0.7f; // (2026-12-22 사용자) 마법진 전체 크기 70% (폭발 범위 기준보다 작게)

    static void Cast7(Transform root)
    {
        var holder = new GameObject("Scaled");
        holder.transform.SetParent(root, false);
        holder.transform.localScale = Vector3.one * CAST7_SCALE;
        Transform r = holder.transform;
        var circle = Quad(r, "MagicCircle", magicCircleMat, new Vector3(CAST_RADIUS * 2.1f, CAST_RADIUS * 2.1f * 0.42f, 1f), Vector3.zero, BACK, 3);
        var fs = circle.gameObject.AddComponent<FxSweep>();
        fs.sweepTime = 0.22f;
        fs.fadeDelay = 0.35f;
        fs.fadeTime = 0.35f;
        var pillar = Quad(r, "FirePillar", firePillarMat, new Vector3(1.8f, 3.4f, 1f), new Vector3(0f, 1.45f, 0f), FRONT, 4);
        var pp = pillar.gameObject.AddComponent<FxPart>();
        pp.burstTime = 0.75f;
        pp.startScale = 0.6f;
        pp.endScale = 1.1f;
        pp.fadeFrom = 0.45f;
        // 마법진 둘레(납작한 원)에서 위로 솟는 불꽃
        var ps = NewParticles(r, "RimFlames", spark, YELLOW, FRONT, 5); // (만화 불꽃 그림은 그림처럼 보여 → 위로 길게 늘어나는 불티)
        var main = ps.main;
        main.startDelay = 0.12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        main.duration = 0.3f;
        var em = ps.emission;
        em.rateOverTime = 110f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = CAST_RADIUS * 0.98f;
        shape.radiusThickness = 0f;
        shape.scale = new Vector3(1f, 0.42f, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.12f;
        rend.lengthScale = 1.5f;
        GrowParticles(ps, 1f, 0.3f);
        FadeParticles(ps, YELLOW, RED);
        RingFlames(r, "Embers", spark, YELLOW, 0.4f, 18, 0.1f, 6f, 0.05f);
        Flash(r, "Flash", YELLOW, 2f, 0.18f, 6);
    }

    static void Flatten(Transform t) => t.localScale = Vector3.Scale(t.localScale, new Vector3(1f, 0.4f, 1f));
    #endregion

    #region ③ 불길 점화 8~9 (적 자리)
    // 8 FireStar: 붉은 별 모양 불꽃이 터짐 (Hovl Hit 4)
    static void Ignite8(Transform r) => Pack(r, HOVL + "Hit 4.prefab", "FireStar", 0.8f);

    // 9 Spark: 주황 불티가 사방으로 튐 (Hovl Hit 1) + 작은 불꽃
    static void Ignite9(Transform r)
    {
        Pack(r, HOVL + "Hit 1.prefab", "Spark", 0.8f);
        Flash(r, "Flash", ORANGE, 0.9f, 0.14f, 4);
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

    // 팩 이펙트 넣기: 크기 = 부모 배율 따라가게(Hierarchy), 정렬 = OverDefault (게임에서 스크립트가 배율을 곱함)
    static void Pack(Transform parent, string path, string name, float scale)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogWarning($"[FireMageFxBuilder] 팩 이펙트 없음: {path}");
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
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = FRONT;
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

    static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * UnitOf(sprite) * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    // 작게 시작해 size까지 커지며 사라짐
    static SpriteRenderer Grow(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size, float time, float from, float fade)
    {
        var sr = Sprite(parent, name, sprite, color, alpha, layer, order, size);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = 1f;
        p.fadeFrom = fade;
        return sr;
    }

    static void Flash(Transform parent, string name, Color color, float size, float time, int order) =>
        Grow(parent, name, glow, color, 1f, FRONT, order, size, time, 0.4f, 0.1f);

    // 원형 칼빛 셰이더를 불 색으로 (한 바퀴)
    static void Sweep(Transform parent, string name, Material m, float outerRadius, float sweepTime, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        float size = outerRadius / Mathf.Max(0.1f, m.GetFloat("_Radius")) * 2f;
        go.transform.localScale = new Vector3(size, size, 1f) * UnitOf(quad);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sharedMaterial = m;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var fs = go.AddComponent<FxSweep>();
        fs.sweepTime = sweepTime;
        fs.endProgress = 1.35f;
        fs.fadeDelay = 0.02f;
        fs.fadeTime = 0.18f;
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

    // 원 둘레에서 바깥으로 튀는 불티 (한 번)
    static void RingFlames(Transform parent, string name, Sprite sprite, Color color, float radius, int count, float size, float speed, float delay)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, FRONT, 6);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.15f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.2f;
        lim.limit = 1.5f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.06f;
        rend.lengthScale = 2.2f;
        FadeParticles(ps, LIGHT, color);
    }

    static void LoadAssets()
    {
        quad = AssetDatabase.LoadAssetAtPath<Sprite>(QUAD_PATH);
        glow = Load("FxSpark1_White");
        ring = Load("ImmuneRing");
        dashRing = Load("ImmuneDashRing");
        hexRing = Load("ImmuneHexRing");
        spark = Load("ImmuneSpark");
        fire = Load("FxToonFire");
        flame = Load("FxToonFlame");
        particleMat = EnsureMaterial(PARTICLE_MAT, "Sprites/Default", null);
        fireSweepMat = EnsureMaterial(DIR + "/FireSweep.mat", "Slime/SpriteSlashSweep", m =>
        {
            m.SetColor("_ColorEdge", new Color(1f, 0.95f, 0.6f, 1f));
            m.SetColor("_ColorBody", new Color(1f, 0.45f, 0.05f, 1f));
            m.SetColor("_ColorDeep", new Color(0.8f, 0.1f, 0.02f, 1f));
            m.SetFloat("_Width", 0.4f);
            m.SetFloat("_Trail", 0.8f);
            m.SetFloat("_Streaks", 40f);
        });
        magicCircleMat = EnsureMaterial(DIR + "/FireMagicCircle.mat", "Slime/SpriteMagicCircle", null);
        firePillarMat = EnsureMaterial(DIR + "/FirePillar.mat", "Slime/SpriteAura", m =>
        {
            m.SetColor("_ColorLow", new Color(1f, 0.3f, 0.05f, 1f));
            m.SetColor("_ColorHigh", new Color(1f, 0.85f, 0.35f, 1f));
            m.SetFloat("_Intensity", 1.5f);
            m.SetFloat("_Speed", 2.6f);
            m.SetFloat("_Width", 0.6f);
        });
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[FireMageFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }

    static Material EnsureMaterial(string path, string shaderName, System.Action<Material> init)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
            return m;
        Shader sh = Shader.Find(shaderName);
        if (sh == null)
        {
            Debug.LogWarning($"[FireMageFxBuilder] 셰이더 없음: {shaderName}");
            sh = Shader.Find("Sprites/Default");
        }
        m = new Material(sh);
        init?.Invoke(m);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    #endregion
}
