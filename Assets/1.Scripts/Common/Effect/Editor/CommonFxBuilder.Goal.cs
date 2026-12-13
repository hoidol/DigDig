using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-13 사용자) 적 도착 지점 표시 = 그림 없이 이펙트만 → 후보를 EffectMaker로 비교
// - 메뉴 Tools/Effect/Goal/Create Goal Marker Candidates (6) → 3.Prefabs/Effect/Goal/Goal_1~6 (없는 것만 = 직접 고친 값 보존, 덮어쓰기 메뉴 따로)
//   EffectMaker: 이펙트 자리 = 타일 가운데, 적이 그 위를 돌며 지나감(적 아래에 깔리는지 확인) → Tools/Effect Maker [▶ 플레이]
// - 단위 = 타일 1칸 = 1. 우리 편 색(파랑·금색, 마계문 빨강·보라와 구분). 바닥 부품은 위아래로 눌러(0.55) 땅에 깔린 느낌
//   정렬 = UnderDefault 20~30 (맵 판 -500 · 경로 선 10 위, 적 아래)
// - 고르기 = Tools/Effect/Goal/Apply Goal Effect = N → 3.Prefabs/Stage/EnemyGoal.prefab Fx 아래로 복사
// - 맵에 놓기 = Tools/Stage/Goal/Add Enemy Goals To Stage Maps → Resources/StageMap/Stage*.prefab 경로 도착 지점마다 (크기 = 타일 1칸)
public static partial class CommonFxBuilder
{
    const string GOAL_FX_DIR = "Assets/3.Prefabs/Effect/Goal";
    const string GOAL_PREFAB = "Assets/3.Prefabs/Stage/EnemyGoal.prefab";
    const string GOAL_LAYER = "UnderDefault";
    const int GOAL_ORDER = 20;
    const float GOAL_SQUASH = 0.55f;

    static readonly string[] GOAL_NAMES =
    {
        "Goal_1_Beacon", "Goal_2_RuneCircle", "Goal_3_Ripple", "Goal_4_HexShield", "Goal_5_Pillar", "Goal_6_Star",
    };

    static readonly Color GL_BLUE = new Color(0.35f, 0.72f, 1f, 1f);
    static readonly Color GL_SKY = new Color(0.7f, 0.92f, 1f, 1f);
    static readonly Color GL_GOLD = new Color(1f, 0.85f, 0.3f, 1f);

    #region 메뉴
    [MenuItem("Tools/Effect/Goal/Create Goal Marker Candidates (6)")]
    public static void CreateGoalCandidates() => BuildGoalCandidates(false);

    [MenuItem("Tools/Effect/Goal/Rebuild Goal Marker Candidates (덮어쓰기)")]
    public static void RebuildGoalCandidates() => BuildGoalCandidates(true);

    static void BuildGoalCandidates(bool overwrite)
    {
        Prepare(SET3);
        Directory.CreateDirectory(GOAL_FX_DIR);
        AssetDatabase.Refresh();
        System.Action<Transform>[] builds = { Goal1, Goal2, Goal3, Goal4, Goal5, Goal6 };
        for (int i = 0; i < GOAL_NAMES.Length; i++)
        {
            string path = $"{GOAL_FX_DIR}/{GOAL_NAMES[i]}.prefab";
            if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(GOAL_NAMES[i]);
            try
            {
                builds[i](root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();
        SetupGoalEffectMaker();
        Debug.Log($"[Goal] 도착 표시 후보 {GOAL_NAMES.Length}개 ({GOAL_FX_DIR}) → Tools/Effect Maker [▶ 플레이] (칸 1~6, 타일 가운데)");
    }

    [MenuItem("Tools/Effect/Goal/Apply Goal Effect = 1 Beacon")] static void AGL1() => ApplyGoalEffect(0);
    [MenuItem("Tools/Effect/Goal/Apply Goal Effect = 2 RuneCircle")] static void AGL2() => ApplyGoalEffect(1);
    [MenuItem("Tools/Effect/Goal/Apply Goal Effect = 3 Ripple")] static void AGL3() => ApplyGoalEffect(2);
    [MenuItem("Tools/Effect/Goal/Apply Goal Effect = 4 HexShield")] static void AGL4() => ApplyGoalEffect(3);
    [MenuItem("Tools/Effect/Goal/Apply Goal Effect = 5 Pillar")] static void AGL5() => ApplyGoalEffect(4);
    [MenuItem("Tools/Effect/Goal/Apply Goal Effect = 6 Star")] static void AGL6() => ApplyGoalEffect(5);

    static void SetupGoalEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[Goal] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 칸을 직접 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < GOAL_NAMES.Length ? $"{GOAL_FX_DIR}/{GOAL_NAMES[i]}.prefab" : "";
            targets[i] = -1;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "적 도착 지점 표시");
        Set("casterType", Enum("casterType", "Minion"));
        Set("spawnTarget", Enum("spawnTarget", "TileCenter"));
        Set("followTarget", false);
        Set("enemyCount", 3);       // 적이 표시 위를 지나가며 돎 → 적 아래에 깔리는지
        Set("enemyRadius", 1f);
        Set("enemySpeed", 40f);
        Set("interval", 6f);
        Set("loopTime", 5.5f);
        Set("maxLife", 7f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("cameraSize", 1.6f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(GOAL_FX_DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + GOAL_FX_DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region 후보 (도착 지점 = 원점, 타일 1칸 = 1)
    static Transform GoalGround(Transform r)
    {
        var g = new GameObject("Ground").transform;
        g.SetParent(r, false);
        g.localScale = new Vector3(1f, GOAL_SQUASH, 1f);
        return g;
    }

    static SpriteRenderer LPart(Transform p, string name, Sprite sp, Color c, float alpha, int order, float scale,
        float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 3f, float phase = 0f)
        => Part(p, name, sp, c, alpha, GOAL_LAYER, GOAL_ORDER + order, scale, spin, scalePulse, alphaPulse, speed, phase);

    // 바닥에서 위로 떠오르는 반짝이
    static ParticleSystem Rise(Transform r, string name, Sprite sp, Color a, Color b, float rate, float size, float radius, float vMin, float vMax, int order)
    {
        var ps = NewParticles(r, name, sp, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.scale = new Vector3(1f, GOAL_SQUASH, 1f);
        RiseVel(ps, vMin, vMax);
        ShrinkOverLife(ps);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(0f, 0.2f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = GOAL_LAYER;
        rend.sortingOrder = GOAL_ORDER + order;
        return ps;
    }

    // 바닥에서 고리가 퍼져 나가며 사라짐 (반복)
    static ParticleSystem Ripple(Transform ground, string name, Sprite sp, Color c, float rate, float from, float to, float life, int order)
    {
        var ps = NewParticles(ground, name, sp, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = to;
        main.startColor = c;
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from / to, 2f, 2f), new Keyframe(1, 1f, 0f, 0f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(0f, 0.15f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = GOAL_LAYER;
        rend.sortingOrder = GOAL_ORDER + order;
        return ps;
    }

    // 1 Beacon: 파란 바닥 빛 + 금색 고리 맥박 + 금색 반짝이가 떠오름
    static void Goal1(Transform r)
    {
        var g = GoalGround(r);
        LPart(g, "Glow", softDisc, GL_BLUE, 0.55f, 0, 1.1f, scalePulse: 0.06f, alphaPulse: 0.3f, speed: 2.5f);
        LPart(g, "Ring", softRing, GL_GOLD, 0.9f, 1, 0.95f, scalePulse: 0.05f, alphaPulse: 0.2f, speed: 2.5f);
        Rise(r, "Sparkles", dot, GL_GOLD, GL_SKY, 7f, 0.07f, 0.35f, 0.5f, 0.9f, 3);
    }

    // 2 RuneCircle: 바닥 마법진 = 점선 고리·고리·호가 서로 반대로 돎 (파랑·금색)
    static void Goal2(Transform r)
    {
        var g = GoalGround(r);
        LPart(g, "Glow", softDisc, GL_BLUE, 0.35f, 0, 1.05f, alphaPulse: 0.3f, speed: 2f);
        LPart(g, "Dash", dash, GL_SKY, 0.85f, 1, 1.0f, spin: 40f);
        LPart(g, "Ring", ring, GL_GOLD, 0.8f, 2, 0.75f, spin: -25f);
        LPart(g, "Arc", arc, GL_BLUE, 0.9f, 3, 0.55f, spin: 90f);
    }

    // 3 Ripple (2026-12-13 사용자 확정, 초록 빛): 바닥에서 초록 고리가 퍼져 나감 (여기가 목적지) + 가운데 연두 빛
    static readonly Color GL_GREEN = new Color(0.3f, 1f, 0.45f, 1f);
    static readonly Color GL_LIME = new Color(0.75f, 1f, 0.5f, 1f);
    static readonly Color GL_MINT = new Color(0.6f, 1f, 0.75f, 1f);

    static void Goal3(Transform r)
    {
        var g = GoalGround(r);
        LPart(g, "Core", softDisc, GL_LIME, 0.7f, 0, 0.45f, scalePulse: 0.1f, alphaPulse: 0.3f, speed: 3f);
        Ripple(g, "Ripples", softRing, GL_GREEN, 1.2f, 0.25f, 1.15f, 1.6f, 1);
        LPart(g, "Edge", ring, GL_MINT, 0.35f, 2, 1.0f);
    }

    // 4 HexShield: 육각 방패 고리가 천천히 돌며 맥박 (지키는 곳) + 위로 떠오르는 파란 알갱이
    static void Goal4(Transform r)
    {
        var g = GoalGround(r);
        var hex = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/ImmuneHexRing.png") ?? ring;
        LPart(g, "Glow", softDisc, GL_BLUE, 0.4f, 0, 1.1f, alphaPulse: 0.25f, speed: 2f);
        LPart(g, "Hex", hex, GL_SKY, 0.85f, 1, 1.0f, spin: 15f, scalePulse: 0.04f, speed: 2f);
        LPart(g, "Inner", softRing, GL_GOLD, 0.6f, 2, 0.55f, alphaPulse: 0.4f, speed: 3f, phase: 1.5f);
        Rise(r, "Motes", dot, GL_SKY, GL_BLUE, 9f, 0.06f, 0.45f, 0.35f, 0.7f, 3);
    }

    // 5 Pillar: 세로 빛 기둥(멀리서도 보임) + 바닥 고리 + 떠오르는 반짝이
    static void Goal5(Transform r)
    {
        var g = GoalGround(r);
        LPart(g, "Glow", softDisc, GL_BLUE, 0.5f, 0, 1.0f, alphaPulse: 0.25f, speed: 2f);
        LPart(g, "Ring", softRing, GL_SKY, 0.8f, 1, 0.9f, scalePulse: 0.05f, speed: 2f);
        var beam = LPart(r, "Beam", softDisc, GL_SKY, 0.45f, 2, 1f, alphaPulse: 0.35f, speed: 2.5f);
        beam.transform.localScale = new Vector3(0.45f, 1.8f, 1f);
        beam.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        Rise(r, "Sparkles", dot, GL_GOLD, GL_SKY, 10f, 0.06f, 0.25f, 0.7f, 1.2f, 3);
    }

    // 6 Star: 바닥에 금색 별이 천천히 돌며 맥박 + 퍼지는 고리
    static void Goal6(Transform r)
    {
        var g = GoalGround(r);
        LPart(g, "Glow", softDisc, GL_GOLD, 0.4f, 0, 1.05f, alphaPulse: 0.3f, speed: 2f);
        LPart(g, "Star", star5, GL_GOLD, 0.9f, 1, 0.7f, spin: 20f, scalePulse: 0.06f, speed: 2.5f);
        Ripple(g, "Ripples", softRing, GL_SKY, 0.8f, 0.4f, 1.1f, 1.8f, 2);
    }
    #endregion

    #region 도착 프리팹 · 이펙트 적용 · 맵에 놓기
    static GameObject EnsureGoalPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GOAL_PREFAB);
        if (prefab != null)
            return prefab;
        Directory.CreateDirectory(Path.GetDirectoryName(GOAL_PREFAB));
        var root = new GameObject("EnemyGoal");
        try
        {
            var goal = root.AddComponent<EnemyGoal>();
            var fx = new GameObject("Fx").transform;
            fx.SetParent(root.transform, false);
            goal.fx = fx;
            return PrefabUtility.SaveAsPrefabAsset(root, GOAL_PREFAB);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void ApplyGoalEffect(int i)
    {
        string src = $"{GOAL_FX_DIR}/{GOAL_NAMES[i]}.prefab";
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(src);
        if (fx == null)
        {
            Debug.LogWarning($"[Goal] 후보 없음: {src} (Tools/Effect/Goal/Create Goal Marker Candidates 먼저)");
            return;
        }
        EnsureGoalPrefab();
        GameObject root = PrefabUtility.LoadPrefabContents(GOAL_PREFAB);
        try
        {
            var goal = root.GetComponent<EnemyGoal>();
            Transform parent = goal != null && goal.fx != null ? goal.fx : root.transform;
            for (int c = parent.childCount - 1; c >= 0; c--)
                Object.DestroyImmediate(parent.GetChild(c).gameObject);
            var copy = Object.Instantiate(fx, parent, false);
            copy.name = fx.name;
            copy.transform.localPosition = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(root, GOAL_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Goal] 도착 표시 = {GOAL_NAMES[i]} → {GOAL_PREFAB} Fx");
    }

    // 스테이지 맵마다 경로 도착 지점(같은 자리는 하나)에 도착 표시. 예전 것(EnemyGoal)은 지우고 다시
    [MenuItem("Tools/Stage/Goal/Add Enemy Goals To Stage Maps")]
    static void AddGoalsToStageMaps()
    {
        var goalPrefab = EnsureGoalPrefab();
        int total = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/StageMap" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var stage = root.GetComponent<Stage>();
                if (stage == null)
                    continue;
                foreach (EnemyGoal old in root.GetComponentsInChildren<EnemyGoal>(true))
                    Object.DestroyImmediate(old.gameObject);
                Canvas.ForceUpdateCanvases();
                float tileH = TileWorldHeight(stage);
                var ends = new System.Collections.Generic.List<Vector3>();
                if (stage.routes != null)
                    foreach (StageRoute route in stage.routes)
                    {
                        Transform[] pts = route?.GetValidPoints();
                        if (pts == null || pts.Length == 0)
                            continue;
                        Vector3 p = pts[pts.Length - 1].position;
                        if (!ends.Exists(e => (e - p).sqrMagnitude < tileH * tileH * 0.25f))
                            ends.Add(p);
                    }
                for (int i = 0; i < ends.Count; i++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(goalPrefab, root.transform);
                    go.name = ends.Count > 1 ? $"EnemyGoal_{i}" : "EnemyGoal";
                    Vector3 ps = root.transform.lossyScale;
                    go.transform.localScale = new Vector3(tileH / ps.x, tileH / ps.y, 1f);
                    go.transform.position = ends[i];
                    total++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[Goal] {Path.GetFileName(path)}: 도착 표시 {ends.Count}개 (크기 = 타일 {tileH:0.###})");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Goal] 스테이지 맵에 도착 표시 {total}개 놓음");
    }
    #endregion
}
