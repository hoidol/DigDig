using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-13 사용자) 적이 나오는 마계문(2.Sprites/Gate.png) 입 안의 "빨려 들어가는" 이펙트 후보 → EffectMaker 문 모드로 비교
// - 메뉴 Tools/Effect/Gate/Create Gate Vortex Candidates (6) → 3.Prefabs/Effect/Gate/Gate_1~6 (없는 것만 만듦 = 직접 고친 값 보존, 덮어쓰기 메뉴 따로)
//   EffectMaker 설정도 바꿈: 시전자 = 문, 적 0, 칸 1~6 = 후보, 이펙트 자리 = 시전자(= 입 안 가운데) → Tools/Effect Maker [▶ 플레이]
// - 이펙트 단위 = 문 그림 단위(100px = 1). 입 안(투명) = 1.3 × 1.82, 가운데 = 피봇(그림 아래)에서 위로 1.46
//   전부 반복. 색은 그림에 구움(빨강·보라·주황). 정렬 = Default 0~9 (문 그림 Default 10 뒤)
// - 고르기 = 메뉴 Tools/Effect/Gate/Apply Gate Effect = N → 3.Prefabs/Stage/EnemyGate.prefab의 Mouth 아래로 복사
// - 맵에 놓기 = 메뉴 Tools/Stage/Gate/Add Enemy Gates To Stage Maps → Resources/StageMap/Stage*.prefab 경로 출발 지점마다
//   (EnemyGate: 맵 가운데보다 왼쪽이면 오른쪽을 봄)
public static partial class CommonFxBuilder
{
    const string GATE_FX_DIR = "Assets/3.Prefabs/Effect/Gate";
    const string GATE_PREFAB = "Assets/3.Prefabs/Stage/EnemyGate.prefab";
    const string GATE_SPRITE = "Assets/2.Sprites/Gate.png";
    const string GATE_LAYER = "Default";
    const int GATE_BODY_ORDER = 10;
    // 입 안 가운데 (피봇 기준, 그림 단위) = EffectMakerStage.GATE_MOUTH_UV와 같은 자리
    static readonly Vector3 GATE_MOUTH = new Vector3(0f, 1.46f, 0f);
    const float GATE_MOUTH_BOTTOM = 0.6f;   // 입 안 아래 끝 (피봇에서 위로) → 적이 여기서 걸어 나옴
    const float GATE_TILE_HEIGHT = 2f;      // 맵에 놓을 때 문 그림(512px 칸) 높이 = 타일 2칸

    static readonly string[] GATE_NAMES =
    {
        "Gate_1_Spiral", "Gate_2_Tunnel", "Gate_3_Streaks", "Gate_4_Smoke", "Gate_5_Rim", "Gate_6_Inferno",
    };

    static readonly Color G_DARK = new Color(0.07f, 0.01f, 0.06f, 1f);
    static readonly Color G_BLACK = new Color(0f, 0f, 0f, 1f);
    static readonly Color G_RED = new Color(1f, 0.22f, 0.12f, 1f);
    static readonly Color G_PURPLE = new Color(0.62f, 0.2f, 0.95f, 1f);
    static readonly Color G_ORANGE = new Color(1f, 0.58f, 0.15f, 1f);
    static readonly Color G_SMOKE = new Color(0.28f, 0.05f, 0.12f, 1f);

    #region 메뉴
    [MenuItem("Tools/Effect/Gate/Create Gate Vortex Candidates (6)")]
    public static void CreateGateCandidates() => BuildGateCandidates(false);

    [MenuItem("Tools/Effect/Gate/Rebuild Gate Vortex Candidates (덮어쓰기)")]
    public static void RebuildGateCandidates() => BuildGateCandidates(true);

    static void BuildGateCandidates(bool overwrite)
    {
        Prepare(SET3);
        Directory.CreateDirectory(GATE_FX_DIR);
        AssetDatabase.Refresh();
        System.Action<Transform>[] builds = { Gate1, Gate2, Gate3, Gate4, Gate5, Gate6 };
        for (int i = 0; i < GATE_NAMES.Length; i++)
        {
            string path = $"{GATE_FX_DIR}/{GATE_NAMES[i]}.prefab";
            if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(GATE_NAMES[i]);
            try
            {
                builds[i](root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();
        SetupGateEffectMaker();
        Debug.Log($"[Gate] 문 이펙트 후보 {GATE_NAMES.Length}개 ({GATE_FX_DIR}) → Tools/Effect Maker [▶ 플레이] (시전자 = 문, 칸 1~6)");
    }

    [MenuItem("Tools/Effect/Gate/Apply Gate Effect = 1 Spiral")] static void AG1() => ApplyGateEffect(0);
    [MenuItem("Tools/Effect/Gate/Apply Gate Effect = 2 Tunnel")] static void AG2() => ApplyGateEffect(1);
    [MenuItem("Tools/Effect/Gate/Apply Gate Effect = 3 Streaks")] static void AG3() => ApplyGateEffect(2);
    [MenuItem("Tools/Effect/Gate/Apply Gate Effect = 4 Smoke")] static void AG4() => ApplyGateEffect(3);
    [MenuItem("Tools/Effect/Gate/Apply Gate Effect = 5 Rim")] static void AG5() => ApplyGateEffect(4);
    [MenuItem("Tools/Effect/Gate/Apply Gate Effect = 6 Inferno")] static void AG6() => ApplyGateEffect(5);

    // EffectMaker: 시전자 = 문, 적 없음, 칸 1~6 후보 (자리 = 시전자 = 입 안 가운데)
    static void SetupGateEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[Gate] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 시전자 = 문, 칸을 직접 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < GATE_NAMES.Length ? $"{GATE_FX_DIR}/{GATE_NAMES[i]}.prefab" : "";
            targets[i] = -1;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "마계문 빨려 들어가는 이펙트");
        Set("casterType", Enum("casterType", "Gate"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("enemyCount", 0);
        Set("interval", 6f);
        Set("loopTime", 5.5f);
        Set("maxLife", 7f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("cameraSize", 1.4f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(GATE_FX_DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + GATE_FX_DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region 후보 (입 안 가운데 = 원점, 단위 = 문 그림 단위)
    // 입 안을 덮는 어두운 바탕 (입 밖은 문 그림이 가림)
    static Transform GateBase(Transform r, Color backdrop)
    {
        var sq = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Square 1.png");
        var bg = Plain(r, "Backdrop", sq, backdrop, 1f, GATE_LAYER, 0, 1f);
        bg.transform.localScale = new Vector3(1.6f, 2.1f, 1f); // 그림 1 유닛 → 1.6 × 2.1 (입 1.3 × 1.82보다 조금 크게)
        // 소용돌이 = 입 모양에 맞춘 세로 타원 (안의 회전·파티클이 같이 눌림)
        var v = new GameObject("Vortex").transform;
        v.SetParent(r, false);
        v.localScale = new Vector3(0.72f, 0.98f, 1f);
        return v;
    }

    static SpriteRenderer GPart(Transform v, string name, Sprite sp, Color c, float alpha, int order, float scale,
        float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 3f)
    {
        var sr = Part(v, name, sp, c, alpha, GATE_LAYER, order, scale, spin, scalePulse, alphaPulse, speed);
        return sr;
    }

    // 가장자리(반지름 1)에서 생겨 가운데로 빨려 들어가는 알갱이 (radial < 0 = 안쪽, orbital = 휘감김)
    static ParticleSystem Suck(Transform v, string name, Sprite sp, Color a, Color b, float rate, float sizeMin, float sizeMax,
        float radial, float orbital, int order, float alpha = 1f)
    {
        var ps = NewParticles(v, name, sp, true);
        var main = ps.main;
        float life = 0.95f / Mathf.Max(0.05f, Mathf.Abs(radial));
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.85f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(a.r, a.g, a.b, alpha), new Color(b.r, b.g, b.b, alpha));
        main.maxParticles = 150;
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1f;
        shape.radiusThickness = 0.15f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f);
        vel.radial = new ParticleSystem.MinMaxCurve(radial);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(orbital);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.15f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(0f, 0.25f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = GATE_LAYER;
        rend.sortingOrder = order;
        return ps;
    }

    // 1 Spiral: 빨강·보라 나선 두 겹이 안쪽으로 감기며 돌고, 주황 불씨가 가장자리에서 빨려 들어감
    static void Gate1(Transform r)
    {
        var v = GateBase(r, G_DARK);
        GPart(v, "Glow", softDisc, G_RED, 0.5f, 1, 2.0f, scalePulse: 0.06f, alphaPulse: 0.3f);
        GPart(v, "SpiralA", spiral, G_RED, 0.95f, 2, 2.0f, spin: 200f);
        GPart(v, "SpiralB", spiral, G_PURPLE, 0.75f, 3, 1.35f, spin: 300f);
        GPart(v, "Core", softDisc, G_BLACK, 1f, 4, 0.55f, scalePulse: 0.1f, speed: 2f);
        Suck(v, "Embers", dot, G_ORANGE, G_RED, 18f, 0.07f, 0.13f, -1.3f, 2.5f, 5);
    }

    // 2 Tunnel: 고리가 크게 생겨 가운데로 작아지며 사라짐(깊은 굴 속으로 빨려 들어가는 느낌) + 점선 고리 회전
    static void Gate2(Transform r)
    {
        var v = GateBase(r, G_DARK);
        GPart(v, "Glow", softDisc, G_PURPLE, 0.35f, 1, 2.0f, alphaPulse: 0.3f, speed: 2f);
        var ps = NewParticles(v, "Rings", softRing, true);
        var main = ps.main;
        main.startLifetime = 1.4f;
        main.startSize = 2.3f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = 2.4f;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f, -0.4f, -0.4f), new Keyframe(1, 0.03f, -1.6f, -1.6f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(G_RED, 0f), new GradientColorKey(G_PURPLE, 0.6f), new GradientColorKey(G_DARK, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(2f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = GATE_LAYER;
        rend.sortingOrder = 2;
        GPart(v, "DashRing", dash, G_RED, 0.5f, 3, 1.9f, spin: 70f);
        GPart(v, "Core", softDisc, G_BLACK, 1f, 4, 0.45f);
    }

    // 3 Streaks: 빛 줄기가 휘감기며 빠르게 빨려 들어감 (늘어난 알갱이)
    static void Gate3(Transform r)
    {
        var v = GateBase(r, G_DARK);
        GPart(v, "Glow", softDisc, G_RED, 0.4f, 1, 1.9f, alphaPulse: 0.35f, speed: 3.5f);
        var streaks = Suck(v, "Streaks", dot, G_ORANGE, G_RED, 34f, 0.05f, 0.09f, -1.8f, 3f, 3);
        var rend = streaks.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.lengthScale = 2f;
        rend.velocityScale = 0.25f;
        Suck(v, "Dust", dot, G_PURPLE, G_PURPLE, 14f, 0.04f, 0.08f, -0.9f, 1.5f, 2, 0.8f);
        GPart(v, "Core", softDisc, G_BLACK, 1f, 4, 0.6f, scalePulse: 0.08f, speed: 2.5f);
    }

    // 4 Smoke: 검붉은 연기가 돌면서 빨려 들어감 + 가운데 붉은 빛 맥박
    static void Gate4(Transform r)
    {
        var v = GateBase(r, G_DARK);
        GPart(v, "Glow", softDisc, G_RED, 0.6f, 1, 1.4f, scalePulse: 0.12f, alphaPulse: 0.4f, speed: 2.5f);
        var smoke = Suck(v, "Smoke", puff, G_SMOKE, G_PURPLE, 12f, 0.45f, 0.75f, -0.8f, 2f, 2, 0.75f);
        var rot = smoke.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(2.5f);
        Suck(v, "Embers", dot, G_ORANGE, G_RED, 8f, 0.05f, 0.1f, -1.1f, 2.2f, 3);
        GPart(v, "Core", softDisc, G_BLACK, 1f, 4, 0.5f);
    }

    // 5 Rim: 새까만 구멍 + 붉은 테두리(맥박) + 반대로 도는 고리·호 + 테두리를 맴돌다 천천히 빨려 드는 점
    static void Gate5(Transform r)
    {
        var v = GateBase(r, G_BLACK);
        GPart(v, "RimGlow", softRing, G_RED, 0.9f, 1, 1.85f, scalePulse: 0.05f, alphaPulse: 0.25f, speed: 3f);
        GPart(v, "Ring", ring, G_ORANGE, 0.55f, 2, 1.6f, spin: 60f);
        GPart(v, "Arc", arc, G_PURPLE, 0.8f, 3, 1.3f, spin: -150f);
        Suck(v, "Orbit", dot, G_ORANGE, G_PURPLE, 16f, 0.05f, 0.1f, -0.45f, 4f, 4);
        GPart(v, "Core", softDisc, G_BLACK, 1f, 5, 1.1f);
    }

    // 6 Inferno: 주황 불빛 소용돌이 + 검은 연기가 빨려 들어감 + 불씨
    static void Gate6(Transform r)
    {
        var v = GateBase(r, G_DARK);
        GPart(v, "Glow", softDisc, G_ORANGE, 0.7f, 1, 2.1f, scalePulse: 0.06f, alphaPulse: 0.3f, speed: 4f);
        GPart(v, "Spiral", spiral, G_RED, 0.9f, 2, 2.0f, spin: 150f);
        Suck(v, "BlackSmoke", puff, G_BLACK, G_SMOKE, 10f, 0.4f, 0.65f, -0.9f, 2f, 3, 0.65f);
        Suck(v, "Embers", dot, G_ORANGE, new Color(1f, 0.85f, 0.3f), 20f, 0.06f, 0.11f, -1.5f, 2.8f, 4);
        GPart(v, "Core", softDisc, G_BLACK, 1f, 5, 0.5f);
    }
    #endregion

    #region 문 프리팹 · 이펙트 적용 · 맵에 놓기
    // 문 프리팹 (없으면 만듦): EnemyGate(루트) → Body(그림, Default 10) · Mouth(입 안 가운데, 이펙트 자리)
    static GameObject EnsureGatePrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GATE_PREFAB);
        if (prefab != null)
            return prefab;
        Directory.CreateDirectory(Path.GetDirectoryName(GATE_PREFAB));
        var root = new GameObject("EnemyGate");
        try
        {
            var gate = root.AddComponent<EnemyGate>();
            var body = new GameObject("Body").AddComponent<SpriteRenderer>();
            body.transform.SetParent(root.transform, false);
            body.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GATE_SPRITE);
            body.sortingLayerName = GATE_LAYER;
            body.sortingOrder = GATE_BODY_ORDER;
            var mouth = new GameObject("Mouth").transform;
            mouth.SetParent(root.transform, false);
            mouth.localPosition = GATE_MOUTH;
            gate.body = body;
            gate.mouth = mouth;
            return PrefabUtility.SaveAsPrefabAsset(root, GATE_PREFAB);
        }
        finally { Object.DestroyImmediate(root); }
    }

    [MenuItem("Tools/Stage/Gate/Create Enemy Gate Prefab")]
    static void CreateGatePrefab()
    {
        var p = EnsureGatePrefab();
        EditorGUIUtility.PingObject(p);
    }

    static void ApplyGateEffect(int i)
    {
        string src = $"{GATE_FX_DIR}/{GATE_NAMES[i]}.prefab";
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(src);
        if (fx == null)
        {
            Debug.LogWarning($"[Gate] 후보 없음: {src} (Tools/Effect/Gate/Create Gate Vortex Candidates 먼저)");
            return;
        }
        EnsureGatePrefab();
        GameObject root = PrefabUtility.LoadPrefabContents(GATE_PREFAB);
        try
        {
            var gate = root.GetComponent<EnemyGate>();
            Transform mouth = gate != null && gate.mouth != null ? gate.mouth : root.transform;
            for (int c = mouth.childCount - 1; c >= 0; c--)
                Object.DestroyImmediate(mouth.GetChild(c).gameObject);
            // 프리팹 연결 대신 복사 (문 안에서 직접 고칠 수 있게)
            var copy = Object.Instantiate(fx, mouth, false);
            copy.name = fx.name;
            copy.transform.localPosition = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(root, GATE_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Gate] 문 이펙트 = {GATE_NAMES[i]} → {GATE_PREFAB} Mouth");
    }

    // 스테이지 맵마다 경로 출발 지점(타일 한 칸 안에 붙은 지점은 하나로)에 문 프리팹을 놓음. 예전에 놓은 문(EnemyGate)은 지우고 다시
    [MenuItem("Tools/Stage/Gate/Add Enemy Gates To Stage Maps")]
    static void AddGatesToStageMaps()
    {
        var gatePrefab = EnsureGatePrefab();
        var gateSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GATE_SPRITE);
        float spriteHeight = gateSprite != null ? gateSprite.rect.height / gateSprite.pixelsPerUnit : 5.12f;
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
                foreach (EnemyGate old in root.GetComponentsInChildren<EnemyGate>(true))
                    Object.DestroyImmediate(old.gameObject);
                Canvas.ForceUpdateCanvases();
                float tileH = TileWorldHeight(stage);
                float worldScale = tileH * GATE_TILE_HEIGHT / spriteHeight;
                // 출발 지점이 타일 한 칸 안으로 붙어 있으면 문 하나 (그 지점들의 가운데)
                var groups = new List<List<Vector3>>();
                if (stage.routes != null)
                    foreach (StageRoute route in stage.routes)
                    {
                        Transform[] pts = route?.GetValidPoints();
                        if (pts == null || pts.Length == 0)
                            continue;
                        Vector3 p = pts[0].position;
                        var near = groups.Find(g => g.Exists(q => (q - p).sqrMagnitude < tileH * tileH));
                        if (near != null)
                            near.Add(p);
                        else
                            groups.Add(new List<Vector3> { p });
                    }
                var starts = groups.ConvertAll(g =>
                {
                    Vector3 sum = Vector3.zero;
                    foreach (Vector3 q in g)
                        sum += q;
                    return sum / g.Count;
                });
                for (int i = 0; i < starts.Count; i++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab, root.transform);
                    go.name = starts.Count > 1 ? $"EnemyGate_{i}" : "EnemyGate";
                    Vector3 parentScale = root.transform.lossyScale;
                    go.transform.localScale = new Vector3(worldScale / parentScale.x, worldScale / parentScale.y, 1f);
                    // 적이 입 안 아래 끝에서 걸어 나오게: 문 피봇을 출발 지점보다 조금 아래로
                    go.transform.position = starts[i] - new Vector3(0f, GATE_MOUTH_BOTTOM * worldScale, 0f);
                    go.GetComponent<EnemyGate>().FaceByStage();
                    total++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[Gate] {Path.GetFileName(path)}: 문 {starts.Count}개 (타일 높이 {tileH:0.###} → 문 크기 {worldScale:0.###})");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Gate] 스테이지 맵에 문 {total}개 놓음 (맵 가운데보다 왼쪽 = 오른쪽을 봄). 위치·크기는 프리팹에서 직접 고쳐도 됨");
    }

    static float TileWorldHeight(Stage stage)
    {
        var corners = new Vector3[4];
        foreach (Tile t in stage.GetComponentsInChildren<Tile>(true))
            if (t.transform is RectTransform rt)
            {
                rt.GetWorldCorners(corners);
                float h = Vector3.Distance(corners[0], corners[1]);
                if (h > 0.0001f)
                    return h;
            }
        return 1f;
    }
    #endregion
}
