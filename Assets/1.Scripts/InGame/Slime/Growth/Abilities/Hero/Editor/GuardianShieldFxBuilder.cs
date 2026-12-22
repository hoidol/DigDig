using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자 "가디언쉴드 가자") 가디언 쉴드 효과 후보 → EffectMaker로 비교
//   이미 있는 것(내려찍기 낙하·흙먼지·폭발·쇼크웨이브, 돌진 긁힌 자국·흙먼지·잔상·부딪힘 이펙트) 말고 빈 곳 4군데:
//   ① 방패 벽이 서 있는 동안 (지금 = 1초마다 고리만) ② 적이 벽에 막히는 순간 (지금 = 소리만)
//   ③ 회전 방패(기본 공격) (지금 = 그림만) ④ 방패 돌진 동안 용사 (지금 = 발밑 흙먼지만)
//   색 = 방벽 에너지(황토·황금) + 강철 방패. 방벽 = 새 셰이더 Slime/SpriteBarrier(육각 무늬 보호막)
// - 메뉴 Tools/Hero/Create Guardian Shield Fx Candidates (EffectMaker): 3.Prefabs/Effect/GuardianShield 에 후보 9개 + 미리보기
//     1~3 방패 벽 유지 (용사 몸 가운데, 계속) · 4~5 막힘 (적 자리, 한 번) · 6~7 회전 방패 (방패 자식, 계속) · 8~9 돌진 (+x = 달리는 방향, 계속)
//     EffectMaker 칸 6~7 = Preview_Orbit_N (방패 3개가 돌며), 8~9 = Preview_Charge_N (용사 그림이 적에게 달려감)
// - 메뉴 Tools/Hero/Use Guardian Wall Fx/N · Use Guardian Block Fx/N · Use Guardian Orbit Shield Fx/N · Use Guardian Charge Fx/N
public static class GuardianShieldFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/GuardianShield";
    const string PARTICLE_MAT = DIR + "/GuardianParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string QUAD_PATH = "Assets/3.Prefabs/Effect/Swordmaster/AuraQuad.png"; // 흰 사각형 Full Rect 1유닛
    const string SHIELD_SPRITE = "Assets/2.Sprites/Hero/Weapon/Shield.png";
    const string BODY_SPRITE = "Assets/2.Sprites/Hero/OrcGuardian.png";
    const string WALL_PREFAB = "Assets/3.Prefabs/Hero/Skill/OrcGuardian/1_ShieldWall.prefab";
    const string CHARGE_PREFAB = "Assets/3.Prefabs/Hero/Skill/OrcGuardian/2_ShieldCharge.prefab";
    const string HERO_PREFAB = "Assets/3.Prefabs/SlimeAbility/Hero/HeroOrcGuardian.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const float SHIELD_SCALE = 0.7f; // OrcGuardianHero.shieldScale

    static readonly Color GOLD = new Color(1f, 0.78f, 0.3f, 1f);
    static readonly Color AMBER = new Color(1f, 0.58f, 0.15f, 1f);
    static readonly Color LIGHT = new Color(1f, 0.96f, 0.78f, 1f);
    static readonly Color STEEL = new Color(0.75f, 0.88f, 1f, 1f);

    public static readonly string[] WALL_NAMES = { "Wall_1_Barrier", "Wall_2_Curtain", "Wall_3_HexRing" };
    public static readonly string[] BLOCK_NAMES = { "Block_4_HexRipple", "Block_5_Clang" };
    public static readonly string[] ORBIT_NAMES = { "Orbit_6_GoldTrail", "Orbit_7_Glow" };
    public static readonly string[] CHARGE_NAMES = { "Charge_8_Bulwark", "Charge_9_Gale" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";
    static string PreviewOf(string name) => $"{DIR}/Preview_{name}.prefab";

    static Sprite quad, glow, disc, ring, dashRing, hexRing, hex, spark, burst8, gleam, shieldSprite, bodySprite;
    static Material particleMat, barrierMat, barrierArcMat, barrierPulseMat, curtainMat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Guardian Shield Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        System.Action<Transform>[] walls = { Wall1, Wall2, Wall3 };
        System.Action<Transform>[] blocks = { Block4, Block5 };
        System.Action<Transform>[] orbits = { Orbit6, Orbit7 };
        System.Action<Transform>[] charges = { Charge8, Charge9 };
        for (int i = 0; i < walls.Length; i++)
            Save(PathOf(WALL_NAMES[i]), walls[i]);
        for (int i = 0; i < blocks.Length; i++)
            Save(PathOf(BLOCK_NAMES[i]), blocks[i]);
        for (int i = 0; i < orbits.Length; i++)
        {
            Save(PathOf(ORBIT_NAMES[i]), orbits[i]);
            var fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(ORBIT_NAMES[i]));
            Save(PreviewOf(ORBIT_NAMES[i]), r => PreviewOrbit(r, fx));
        }
        for (int i = 0; i < charges.Length; i++)
        {
            Save(PathOf(CHARGE_NAMES[i]), charges[i]);
            var fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(CHARGE_NAMES[i]));
            Save(PreviewOf(CHARGE_NAMES[i]), r => PreviewCharge(r, fx));
        }
        AssetDatabase.SaveAssets();
        SetupCandidateCells();
        Debug.Log($"[GuardianShieldFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 방패 벽 · 4~5 막힘 · 6~7 회전 방패 · 8~9 돌진");
    }

    [MenuItem("Tools/Hero/Show Guardian Shield Fx Candidates (EffectMaker)")]
    public static void SetupCandidateCells()
    {
        var paths = new[]
        {
            PathOf(WALL_NAMES[0]), PathOf(WALL_NAMES[1]), PathOf(WALL_NAMES[2]),
            PathOf(BLOCK_NAMES[0]), PathOf(BLOCK_NAMES[1]),
            PreviewOf(ORBIT_NAMES[0]), PreviewOf(ORBIT_NAMES[1]),
            PreviewOf(CHARGE_NAMES[0]), PreviewOf(CHARGE_NAMES[1]),
        };
        var targets = new[] { "Caster", "Caster", "Caster", "NearestEnemy", "NearestEnemy", "Caster", "Caster", "Projectile", "Projectile" };
        SetCells(paths, targets, "가디언 쉴드 (1~3 방패 벽 · 4~5 막힘 · 6~7 회전 방패 · 8~9 돌진)");
    }

    // (2026-12-22 사용자 확정) 방패 벽 2 빛 장막 · 막힘 5 쾅 · 회전 방패 6 황금 꼬리 · 돌진 8 돌격 방벽
    [MenuItem("Tools/Hero/Create & Apply Guardian Shield Fx (Curtain · Clang · GoldTrail · Bulwark)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        UseWall(1);
        UseBlock(1);
        UseOrbit(0);
        UseCharge(0);
        ShowApplied();
    }

    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/3 Guardian Shield")]
    public static void ShowApplied()
    {
        SetCells(new[] { PathOf(WALL_NAMES[1]), PathOf(BLOCK_NAMES[1]), PreviewOf(ORBIT_NAMES[0]), PreviewOf(CHARGE_NAMES[0]) },
            new[] { "Caster", "NearestEnemy", "Caster", "Projectile" },
            "적용된 이펙트 3: 가디언 쉴드(방패 벽 빛 장막 · 막힘 쾅 · 회전 방패 황금 꼬리 · 돌진 돌격 방벽)");
    }

    [MenuItem("Tools/Hero/Use Guardian Wall Fx/1 Barrier")] static void UW1() => UseWall(0);
    [MenuItem("Tools/Hero/Use Guardian Wall Fx/2 Curtain")] static void UW2() => UseWall(1);
    [MenuItem("Tools/Hero/Use Guardian Wall Fx/3 HexRing")] static void UW3() => UseWall(2);
    [MenuItem("Tools/Hero/Use Guardian Wall Fx/None")] static void UW0() => UseWall(-1);
    [MenuItem("Tools/Hero/Use Guardian Block Fx/4 HexRipple")] static void UB4() => UseBlock(0);
    [MenuItem("Tools/Hero/Use Guardian Block Fx/5 Clang")] static void UB5() => UseBlock(1);
    [MenuItem("Tools/Hero/Use Guardian Block Fx/None")] static void UB0() => UseBlock(-1);
    [MenuItem("Tools/Hero/Use Guardian Orbit Shield Fx/6 GoldTrail")] static void UO6() => UseOrbit(0);
    [MenuItem("Tools/Hero/Use Guardian Orbit Shield Fx/7 Glow")] static void UO7() => UseOrbit(1);
    [MenuItem("Tools/Hero/Use Guardian Orbit Shield Fx/None")] static void UO0() => UseOrbit(-1);
    [MenuItem("Tools/Hero/Use Guardian Charge Fx/8 Bulwark")] static void UC8() => UseCharge(0);
    [MenuItem("Tools/Hero/Use Guardian Charge Fx/9 Gale")] static void UC9() => UseCharge(1);
    [MenuItem("Tools/Hero/Use Guardian Charge Fx/None")] static void UC0() => UseCharge(-1);

    public static void UseWall(int i) => Apply(WALL_PREFAB, i < 0 ? null : WALL_NAMES[i], (r, fx) => r.GetComponent<OrcGuardianWallSkill>().wallFxPrefab = fx);
    public static void UseBlock(int i) => Apply(WALL_PREFAB, i < 0 ? null : BLOCK_NAMES[i], (r, fx) => r.GetComponent<OrcGuardianWallSkill>().blockFxPrefab = fx);
    public static void UseOrbit(int i) => Apply(HERO_PREFAB, i < 0 ? null : ORBIT_NAMES[i], (r, fx) => r.GetComponent<OrcGuardianHero>().shieldFxPrefab = fx);
    public static void UseCharge(int i) => Apply(CHARGE_PREFAB, i < 0 ? null : CHARGE_NAMES[i], (r, fx) => r.GetComponent<OrcGuardianChargeSkill>().chargeFxPrefab = fx);

    static void Apply(string target, string name, System.Action<GameObject, GameObject> set)
    {
        GameObject fx = null;
        if (name != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            if (fx == null)
            {
                Debug.LogWarning($"[GuardianShieldFxBuilder] 후보 없음: {PathOf(name)} → Create Guardian Shield Fx Candidates 먼저");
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
        Debug.Log($"[GuardianShieldFxBuilder] {Path.GetFileNameWithoutExtension(target)} = {(fx != null ? fx.name : "없음")}");
    }

    static void SetCells(string[] paths, string[] targetNames, string usage)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[GuardianShieldFxBuilder] EffectMaker 설정 타입을 못 찾음");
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
            cells[i] = i < paths.Length ? paths[i] : "";
            targets[i] = (int)System.Enum.Parse(targetType, i < targetNames.Length ? targetNames[i] : "Caster");
            if (cells[i] != "" && AssetDatabase.LoadAssetAtPath<GameObject>(cells[i]) == null)
                Debug.LogWarning($"[GuardianShieldFxBuilder] 칸 {i + 1} 프리팹 없음: {cells[i]}");
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", usage);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 2.5f);
        Set("loopTime", 2f);
        Set("maxLife", 3f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region ① 방패 벽 유지 1~3 (용사 몸 가운데, 계속)
    // 1 Barrier: 용사를 감싼 황금 육각 보호막(테두리 빛 + 무늬 맥박 + 아래→위 빛 띠) + 발밑 황금 빛 + 올라가는 빛 알갱이
    static void Wall1(Transform r)
    {
        var dome = Quad(r, "Barrier", barrierMat, new Vector3(2.1f, 2.1f, 1f), Vector3.zero, FRONT, 2);
        var p = dome.gameObject.AddComponent<FxPart>();
        p.scalePulse = 0.02f;
        p.pulseSpeed = 3f;
        var foot = Sprite(r, "Floor", glow, GOLD, 0.55f, BACK, 1, 2.2f, new Vector3(0f, -0.55f, 0f));
        foot.transform.localScale = Vector3.Scale(foot.transform.localScale, new Vector3(1f, 0.35f, 1f));
        Rising(r, "Motes", spark, LIGHT, 10f, 0.8f, 0.1f, 0.9f, 1.1f, new Vector3(0f, -0.5f, 0f));
    }

    // 2 Curtain: 발밑에서 황금 빛 장막이 일렁이며 솟음(뒤 큰 장막 + 앞 옅은 장막) + 발밑 고리
    static void Wall2(Transform r)
    {
        var back = Quad(r, "CurtainBack", curtainMat, new Vector3(2f, 2.6f, 1f), new Vector3(0f, 0.55f, 0f), BACK, 2);
        var front = Quad(r, "CurtainFront", curtainMat, new Vector3(1.6f, 2.1f, 1f), new Vector3(0f, 0.3f, 0f), FRONT, 2);
        front.color = new Color(1f, 1f, 1f, 0.35f);
        var floor = Sprite(r, "FloorRing", ring, GOLD, 0.8f, BACK, 1, 1.8f, new Vector3(0f, -0.6f, 0f));
        floor.transform.localScale = Vector3.Scale(floor.transform.localScale, new Vector3(1f, 0.35f, 1f));
        var fp = floor.gameObject.AddComponent<FxPart>();
        fp.alphaPulse = 0.3f;
        fp.pulseSpeed = 3f;
    }

    // 3 HexRing: 발밑 황금 육각 고리 두 겹이 서로 반대로 돌고 + 바깥 점선 고리 + 위로 떠오르는 작은 육각 조각
    static void Wall3(Transform r)
    {
        Vector3 floorPos = new Vector3(0f, -0.6f, 0f);
        var h1 = Sprite(r, "HexRingA", hexRing, GOLD, 0.95f, BACK, 2, 2f, floorPos);
        Flatten(h1.transform);
        h1.gameObject.AddComponent<FxPart>().spinSpeed = 40f;
        var h2 = Sprite(r, "HexRingB", hexRing, LIGHT, 0.6f, BACK, 3, 1.5f, floorPos);
        Flatten(h2.transform);
        h2.gameObject.AddComponent<FxPart>().spinSpeed = -60f;
        var d = Sprite(r, "Dash", dashRing, AMBER, 0.7f, BACK, 1, 2.5f, floorPos);
        Flatten(d.transform);
        d.gameObject.AddComponent<FxPart>().spinSpeed = 25f;
        var g = Sprite(r, "Glow", glow, GOLD, 0.45f, BACK, 0, 2.4f, floorPos);
        Flatten(g.transform);
        Rising(r, "HexMotes", hex, GOLD, 6f, 0.9f, 0.16f, 1.1f, 0.9f, floorPos);
    }

    static void Flatten(Transform t) => t.localScale = Vector3.Scale(t.localScale, new Vector3(1f, 0.38f, 1f));
    #endregion

    #region ② 막힘 4~5 (적 자리, 한 번)
    // 4 HexRipple: 적 앞에 육각 보호막 조각이 번쩍 퍼졌다 사라짐 + 황금 불티
    static void Block4(Transform r)
    {
        var q = Quad(r, "Ripple", barrierPulseMat, new Vector3(1.3f, 1.3f, 1f), Vector3.zero, FRONT, 5);
        var fs = q.gameObject.AddComponent<FxSweep>();
        fs.sweepTime = 0.15f;
        fs.fadeDelay = 0.05f;
        fs.fadeTime = 0.2f;
        Sprite(r, "Flash", glow, LIGHT, 1f, FRONT, 6, 0.8f, Vector3.zero).gameObject.AddComponent<FxPart>().Burst(0.14f, 0.5f, 1.3f, 0.1f);
        Sparks(r, "Sparks", GOLD, 10, 5f);
    }

    // 5 Clang: 쾅 부딪힘 = 흰·황금 번쩍 + 8갈래 + 4갈래 반짝 + 강철 불티
    static void Block5(Transform r)
    {
        Sprite(r, "Flash", glow, LIGHT, 1f, FRONT, 6, 1f, Vector3.zero).gameObject.AddComponent<FxPart>().Burst(0.12f, 0.5f, 1.4f, 0.1f);
        Sprite(r, "Burst", burst8, GOLD, 1f, FRONT, 5, 0.9f, Vector3.zero).gameObject.AddComponent<FxPart>().Burst(0.18f, 0.3f, 1.2f, 0.35f);
        Sprite(r, "Gleam", gleam, LIGHT, 1f, FRONT, 7, 0.9f, Vector3.zero).gameObject.AddComponent<FxPart>().Burst(0.2f, 0.4f, 1.2f, 0.4f);
        Sparks(r, "Sparks", STEEL, 12, 6f);
    }
    #endregion

    #region ③ 회전 방패 6~7 (방패 자식, 월드 크기, 계속)
    // 6 GoldTrail: 방패가 지나간 자리에 황금 꼬리
    static void Orbit6(Transform r)
    {
        Trail(r, "Trail", 0.5f, 0.22f, GOLD, 0.75f, -2);
        Trail(r, "TrailCore", 0.18f, 0.14f, LIGHT, 0.9f, -1);
    }

    // 7 Glow: 방패 뒤 황금 빛이 맥박치고 가끔 반짝 + 작은 불티 꼬리
    static void Orbit7(Transform r)
    {
        var g = Sprite(r, "Glow", glow, GOLD, 0.8f, FRONT, -1, 1.2f, Vector3.zero);
        var p = g.gameObject.AddComponent<FxPart>();
        p.scalePulse = 0.12f;
        p.alphaPulse = 0.3f;
        p.pulseSpeed = 8f;
        var ps = NewParticles(r, "Sparkle", spark, LIGHT, FRONT, 1);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        var em = ps.emission;
        em.rateOverTime = 14f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        Fade(ps, LIGHT, GOLD);
    }

    // 미리보기: 방패 3개가 반경 1.3으로 돎 (게임 = 공격 범위), 방패마다 효과
    static void PreviewOrbit(Transform r, GameObject fx)
    {
        var spin = new GameObject("Spin");
        spin.transform.SetParent(r, false);
        spin.AddComponent<FxPart>().spinSpeed = 160f;
        for (int i = 0; i < 3; i++)
        {
            var s = new GameObject($"Shield{i}");
            s.transform.SetParent(spin.transform, false);
            float a = i * 120f * Mathf.Deg2Rad;
            s.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 1.3f;
            s.transform.localScale = Vector3.one * SHIELD_SCALE;
            var sr = s.AddComponent<SpriteRenderer>();
            sr.sprite = shieldSprite;
            sr.sortingLayerName = FRONT;
            sr.sortingOrder = 0;
            s.AddComponent<FxUpright>();
            if (fx != null)
            {
                var f = (GameObject)PrefabUtility.InstantiatePrefab(fx, s.transform);
                f.transform.localScale = Vector3.one / SHIELD_SCALE;
            }
        }
    }
    #endregion

    #region ④ 돌진 8~9 (+x = 달리는 방향, 계속)
    // 8 Bulwark: 앞쪽에 황금 방벽 부채꼴(방패 막) + 앞 빛 + 뒤로 흐르는 속도선
    static void Charge8(Transform r)
    {
        Quad(r, "FrontBarrier", barrierArcMat, new Vector3(2f, 2f, 1f), new Vector3(-0.2f, 0f, 0f), FRONT, 4);
        var g = Sprite(r, "FrontGlow", glow, GOLD, 0.6f, FRONT, 3, 1.4f, new Vector3(0.7f, 0f, 0f));
        g.transform.localScale = Vector3.Scale(g.transform.localScale, new Vector3(0.5f, 1f, 1f));
        SpeedLines(r, "SpeedLines", LIGHT, 18f);
    }

    // 9 Gale: 몸 둘레 황금 바람 꼬리 3줄 + 앞 번쩍 맥박 + 뒤로 흐르는 속도선
    static void Charge9(Transform r)
    {
        for (int i = 0; i < 3; i++)
        {
            var t = new GameObject($"Wind{i}");
            t.transform.SetParent(r, false);
            t.transform.localPosition = new Vector3(0.2f, (i - 1) * 0.42f, 0f);
            Trail(t.transform, "Trail", 0.16f, 0.3f, i == 1 ? LIGHT : GOLD, 0.8f, 2);
        }
        var g = Sprite(r, "FrontGlow", glow, LIGHT, 0.7f, FRONT, 3, 1.1f, new Vector3(0.55f, 0f, 0f));
        var p = g.gameObject.AddComponent<FxPart>();
        p.scalePulse = 0.15f;
        p.pulseSpeed = 14f;
        SpeedLines(r, "SpeedLines", GOLD, 26f);
    }

    // 미리보기: 용사 그림(똑바로 서 있음)이 적에게 달려감 (EffectMaker Projectile), 효과 = 몸 가운데
    static void PreviewCharge(Transform r, GameObject fx)
    {
        var body = new GameObject("Body");
        body.transform.SetParent(r, false);
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite = bodySprite;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = 0;
        sr.flipX = true; // 그림은 왼쪽을 봄 → 오른쪽(+x)으로 달림
        float h = bodySprite != null ? bodySprite.bounds.size.y : 1f;
        body.transform.localScale = Vector3.one * (1.3f / h);
        Vector3 c = bodySprite != null ? bodySprite.bounds.center * (1.3f / h) : Vector3.zero;
        body.transform.localPosition = -c;
        body.AddComponent<FxUpright>();
        if (fx != null)
            PrefabUtility.InstantiatePrefab(fx, r);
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

    static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * UnitOf(sprite) * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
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

    static void Fade(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 발밑 둘레에서 위로 천천히 떠오르는 알갱이 (계속)
    static void Rising(Transform parent, string name, Sprite sprite, Color color, float rate, float radius, float size, float life, float speedY, Vector3 pos)
    {
        var ps = NewParticles(parent, name, sprite, color, FRONT, 3);
        ps.transform.localPosition = pos;
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(radius * 2f, 0.1f, 0.1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        vel.y = new ParticleSystem.MinMaxCurve(speedY * 0.6f, speedY);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        Fade(ps, LIGHT, color);
    }

    // 한 번 튀는 불티 (길게 늘어남)
    static void Sparks(Transform parent, string name, Color color, int count, float speed)
    {
        var ps = NewParticles(parent, name, spark, LIGHT, FRONT, 8);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = 1.5f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.06f;
        rend.lengthScale = 2.2f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 돌진 속도선: 몸 앞쪽 넓은 띠에서 생겨 뒤(-x)로 빠르게 흘러감 (로컬 = 달리는 방향 따라 돎)
    static void SpeedLines(Transform parent, string name, Color color, float rate)
    {
        var ps = NewParticles(parent, name, spark, color, FRONT, 1);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = new Vector3(0.5f, 0f, 0f);
        shape.scale = new Vector3(0.2f, 1.4f, 0.1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-9f, -6f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.08f;
        rend.lengthScale = 2f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void Trail(Transform parent, string name, float width, float time, Color color, float alpha, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = particleMat;
        tr.time = time;
        tr.minVertexDistance = 0.04f;
        tr.widthMultiplier = width;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(color, 0.35f), new GradientColorKey(AMBER, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.numCapVertices = 2;
        tr.sortingLayerName = FRONT;
        tr.sortingOrder = order;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
    }

    static void LoadAssets()
    {
        quad = AssetDatabase.LoadAssetAtPath<Sprite>(QUAD_PATH);
        if (quad == null)
            Debug.LogWarning($"[GuardianShieldFxBuilder] 사각형 그림 없음: {QUAD_PATH}");
        glow = Load("FxSpark1_White");
        disc = Load("FxSoftDisc");
        ring = Load("ImmuneRing");
        dashRing = Load("ImmuneDashRing");
        hexRing = Load("ImmuneHexRing");
        hex = Load("ImmuneHex");
        spark = Load("ImmuneSpark");
        burst8 = Load("FxBurst8");
        gleam = Load("FxGleam");
        shieldSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SHIELD_SPRITE);
        bodySprite = AssetDatabase.LoadAssetAtPath<Sprite>(BODY_SPRITE);
        particleMat = EnsureMaterial(PARTICLE_MAT, "Sprites/Default", null);
        // 셰이더 머티리얼: 이미 있으면 손으로 고친 값 유지
        barrierMat = EnsureMaterial(DIR + "/Barrier.mat", "Slime/SpriteBarrier", null);
        barrierArcMat = EnsureMaterial(DIR + "/BarrierArc.mat", "Slime/SpriteBarrier", m => { m.SetFloat("_Arc", 65f); m.SetFloat("_RimWidth", 0.22f); m.SetFloat("_Fill", 0.08f); m.SetFloat("_ScanSpeed", 2.5f); });
        barrierPulseMat = EnsureMaterial(DIR + "/BarrierPulse.mat", "Slime/SpriteBarrier", m => { m.SetFloat("_HexScale", 4.5f); m.SetFloat("_HexAlpha", 0.8f); m.SetFloat("_Fill", 0.2f); m.SetFloat("_Intensity", 1.3f); });
        curtainMat = EnsureMaterial(DIR + "/GoldCurtain.mat", "Slime/SpriteAura", m =>
        {
            m.SetColor("_ColorLow", new Color(1f, 0.55f, 0.1f, 1f));
            m.SetColor("_ColorHigh", new Color(1f, 0.92f, 0.55f, 1f));
            m.SetFloat("_Intensity", 1.1f);
        });
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[GuardianShieldFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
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
            Debug.LogWarning($"[GuardianShieldFxBuilder] 셰이더 없음: {shaderName}");
            sh = Shader.Find("Sprites/Default");
        }
        m = new Material(sh);
        init?.Invoke(m);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    #endregion
}

static class FxPartBurstExt
{
    // 커지며 사라지는 한 번 효과 설정 (빌더용)
    public static FxPart Burst(this FxPart p, float time, float from, float to, float fade)
    {
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return p;
    }
}
