using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-09 사용자) 로비 비 효과(Rain)
// (2026-12-10 사용자) 모양 후보 3개 → EffectMaker로 비교, 범위는 LobbyRain.area(씬 뷰에서 끌기)
// - 메뉴 Tools/Lobby/Create Lobby Rain Candidates (EffectMaker): 3.Prefabs/Effect/LobbyRain 에 후보 3개(다시 실행하면 새로) + EffectMaker 칸 1~3
//     1 Classic  = 가는 빗줄기 + 작게 튀는 물방울 + 납작한 물결 (12-09 처음 모양)
//     2 Storm    = 폭우: 굵고 빠른 사선 빗줄기 많이 + 큰 튀김 + 범위 전체에 흐린 물안개
//     3 Droplet  = 만화풍: 느리게 떨어지는 동글한 물방울 + 바닥에 퍼지는 물결 고리 + 톡 튀는 방울
//   (후보 크기 = EffectMaker 한 칸(카메라 3.2)에 맞춤, 로비에 놓을 때 범위를 로비 화면에 맞게 다시 잡음)
// - 메뉴 Tools/Lobby/Use Lobby Rain/N: Lobby 씬 루트 Rain을 그 후보 프리팹으로 바꿈(프리팹 연결 유지).
//     이미 범위를 정한 Rain이 있으면 그 범위·위치를 그대로 이어받음, 처음이면 카메라·슬라임 발 높이로 잡음.
//     정렬 = 슬라임 그림 레이어 +50(캐릭터·모닥불 앞). 씬 저장은 직접
public static class LobbyRainBuilder
{
    const string NAME = "Rain";
    const string DIR = "Assets/3.Prefabs/Effect/LobbyRain";
    const string GLOW_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Glow_White3.mat";
    const string SPRITE_MAT = DIR + "/RainSprite.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";

    public static readonly string[] NAMES = { "Rain_1_Classic", "Rain_2_Storm", "Rain_3_Droplet" };
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    // 후보 프리팹 범위 = EffectMaker 한 칸(카메라 크기 3.2 → 세로 6.4)
    static readonly Vector2 CELL_CENTER = new Vector2(0f, 0.3f);
    static readonly Vector2 CELL_SIZE = new Vector2(5.6f, 5.8f);
    const float CELL_BAND = 1.4f;

    static Material glowMat, spriteMat;
    static Sprite softDisc, softRing, dot;

    #region 메뉴
    [MenuItem("Tools/Lobby/Create Lobby Rain Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAssets();
        System.Action<GameObject>[] builds = { BuildClassic, BuildStorm, BuildDroplet };
        for (int i = 0; i < NAMES.Length; i++)
            Save(NAMES[i], builds[i]);
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[LobbyRainBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Lobby/Use Lobby Rain/N");
    }

    [MenuItem("Tools/Lobby/Use Lobby Rain/1 Classic")] static void U1() => Use(0);
    [MenuItem("Tools/Lobby/Use Lobby Rain/2 Storm")] static void U2() => Use(1);
    [MenuItem("Tools/Lobby/Use Lobby Rain/3 Droplet")] static void U3() => Use(2);

    // 예전 메뉴 이름 유지 = 1 Classic으로 놓기
    [MenuItem("Tools/Lobby/Add Rain To Lobby Scene")]
    public static void Build() => Use(0);

    public static void Use(int index)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(NAMES[index]));
        if (prefab == null)
        {
            CreateCandidates();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(NAMES[index]));
            if (prefab == null)
                return;
        }
        var controller = Object.FindFirstObjectByType<LobbyReturnController>(FindObjectsInactive.Include);
        if (controller == null || controller.slime == null)
        {
            Debug.LogWarning("[LobbyRainBuilder] LobbyReturnController(슬라임 연결)가 열린 씬에 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        var scene = controller.gameObject.scene;

        // 이전 Rain: 정해 둔 범위가 있으면 이어받고 지움
        LobbyRain old = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == NAME && old == null)
                old = go.GetComponent<LobbyRain>();
        bool keepArea = old != null && old.areaSet;
        Vector3 oldPos = keepArea ? old.transform.position : Vector3.zero;
        Vector2 oldCenter = keepArea ? old.areaCenter : Vector2.zero;
        Vector2 oldSize = keepArea ? old.areaSize : Vector2.zero;
        float oldBand = keepArea ? old.groundBand : 0f;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == NAME)
                Undo.DestroyObjectImmediate(go);

        var slimeSr = controller.slime.GetComponentInChildren<SpriteRenderer>();
        int layer = slimeSr != null ? slimeSr.sortingLayerID : 0;
        int order = (slimeSr != null ? slimeSr.sortingOrder : 0) + 50;

        var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        root.name = NAME;
        Undo.RegisterCreatedObjectUndo(root, "Use Lobby Rain");
        var rain = root.GetComponent<LobbyRain>();

        if (keepArea)
        {
            root.transform.position = oldPos;
            rain.areaCenter = oldCenter;
            rain.areaSize = oldSize;
            rain.groundBand = oldBand;
        }
        else
        {
            // 처음: 카메라 가운데에 두고, 위 = 화면 위 + 3(키 큰 화면 여유), 아래 = 슬라임 발 - 2.1, 땅 띠 3
            Camera cam = null;
            foreach (var go in scene.GetRootGameObjects())
                if (cam == null)
                    cam = go.GetComponentInChildren<Camera>(true);
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            float halfH = cam != null && cam.orthographic ? cam.orthographicSize : 10f;
            float groundY = slimeSr != null ? slimeSr.bounds.min.y : controller.slime.position.y;
            root.transform.position = new Vector3(camPos.x, camPos.y, 0f);
            float top = halfH + 3f;
            float bottom = groundY - camPos.y - 2.1f;
            rain.areaCenter = new Vector2(0f, (top + bottom) * 0.5f);
            rain.areaSize = new Vector2(24f, top - bottom);
            rain.groundBand = 3f;
        }
        rain.areaSet = true;

        // 정렬: 슬라임 레이어로 옮기고 순서는 후보에서 정한 간격 그대로 +order
        foreach (var r in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            r.sortingLayerID = layer;
            r.sortingOrder = order + r.sortingOrder;
        }
        rain.Apply();

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log($"[LobbyRainBuilder] 로비 비 = {NAMES[index]}{(keepArea ? " (이전 범위 유지)" : "")}. 범위는 씬 뷰에서 Rain을 골라 끌어서 조절 (씬 저장은 직접)");
    }
    #endregion

    #region 후보
    // 1 Classic: 12-09 처음 모양
    static void BuildClassic(GameObject root)
    {
        var rain = AddRain(root, amount: 1f, wind: -1.5f, fallSpeed: 22f, drops: 9f, splashes: 3.2f, ripples: 1.3f, mist: 0f);

        // (2026-12-12 사용자) 빗줄기 더 잘 보이게: 굵기 0.05~0.09 → 0.08~0.13, 알파 0.25~0.5 → 0.55~0.85, 길이 0.06 → 0.075 (방출 수는 그대로)
        rain.drops = Drops(root.transform, 0, glowMat, null, new Vector2(0.08f, 0.13f), 0.075f,
            new Color(0.8f, 0.9f, 1f, 0.55f), new Color(0.92f, 0.96f, 1f, 0.85f));
        rain.splashes = Splashes(root.transform, 1, glowMat, null, new Vector2(1.5f, 2.8f), new Vector2(0.04f, 0.08f),
            new Color(0.8f, 0.9f, 1f, 0.6f));
        rain.ripples = Ripples(root.transform, -1, glowMat, null, new Vector2(0.3f, 0.45f), 0.27f, new Vector2(0.35f, 0.55f),
            new Color(0.8f, 0.9f, 1f, 0.35f), 0.4f, 1.6f);
    }

    // 2 Storm: 굵고 빠른 사선 빗줄기 + 큰 튀김 + 흐린 물안개
    static void BuildStorm(GameObject root)
    {
        var rain = AddRain(root, amount: 1f, wind: -4.5f, fallSpeed: 30f, drops: 20f, splashes: 7f, ripples: 2.5f, mist: 0.35f);

        rain.drops = Drops(root.transform, 0, glowMat, null, new Vector2(0.07f, 0.13f), 0.07f,
            new Color(0.7f, 0.8f, 0.95f, 0.35f), new Color(0.88f, 0.94f, 1f, 0.7f));
        rain.splashes = Splashes(root.transform, 1, glowMat, null, new Vector2(2.2f, 3.8f), new Vector2(0.05f, 0.11f),
            new Color(0.82f, 0.9f, 1f, 0.7f));
        rain.ripples = Ripples(root.transform, -1, glowMat, null, new Vector2(0.4f, 0.6f), 0.25f, new Vector2(0.3f, 0.45f),
            new Color(0.8f, 0.9f, 1f, 0.4f), 0.4f, 1.8f);
        rain.mist = Mist(root.transform, -2, rain.wind);
    }

    // 3 Droplet: 만화풍 동글한 물방울(살짝 늘인 방울) + 퍼지는 물결 고리 + 톡 튀는 방울
    static void BuildDroplet(GameObject root)
    {
        var rain = AddRain(root, amount: 1f, wind: -0.6f, fallSpeed: 9f, drops: 2.4f, splashes: 1.6f, ripples: 1.1f, mist: 0f);

        rain.drops = Drops(root.transform, 0, spriteMat, softDisc, new Vector2(0.12f, 0.18f), 0.035f,
            new Color(0.62f, 0.82f, 1f, 0.75f), new Color(0.8f, 0.92f, 1f, 0.9f));
        rain.splashes = Splashes(root.transform, 1, spriteMat, dot != null ? dot : softDisc, new Vector2(1.6f, 2.4f), new Vector2(0.06f, 0.1f),
            new Color(0.72f, 0.88f, 1f, 0.9f));
        rain.ripples = Ripples(root.transform, -1, spriteMat, softRing, new Vector2(0.45f, 0.65f), 0.3f, new Vector2(0.6f, 0.8f),
            new Color(0.75f, 0.9f, 1f, 0.6f), 0.2f, 1.5f);
    }

    static LobbyRain AddRain(GameObject root, float amount, float wind, float fallSpeed, float drops, float splashes, float ripples, float mist)
    {
        var rain = root.AddComponent<LobbyRain>();
        rain.amount = amount;
        rain.wind = wind;
        rain.fallSpeed = fallSpeed;
        rain.areaCenter = CELL_CENTER;
        rain.areaSize = CELL_SIZE;
        rain.groundBand = CELL_BAND;
        rain.dropsPerUnit = drops;
        rain.splashesPerUnit = splashes;
        rain.ripplesPerUnit = ripples;
        rain.mistPerUnit = mist;
        return rain;
    }

    // 빗줄기: 범위 윗변에서 생겨 아래로, 속도 방향으로 늘임 (범위·수명·바람은 LobbyRain.Apply)
    static ParticleSystem Drops(Transform parent, int order, Material mat, Sprite sprite, Vector2 size, float stretch, Color a, Color b)
    {
        var ps = CreateSystem(parent, "Drops", order, mat, sprite);
        var main = ps.main;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -1.6f);
        vel.y = new ParticleSystem.MinMaxCurve(-20f, -24f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = stretch;
        r.lengthScale = 1f;
        return ps;
    }

    // 튀는 물방울: 땅 띠에서 위로 튀었다 떨어짐
    static ParticleSystem Splashes(Transform parent, int order, Material mat, Sprite sprite, Vector2 speed, Vector2 size, Color color)
    {
        var ps = CreateSystem(parent, "Splashes", order, mat, sprite);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.gravityModifier = 1.2f;
        main.startColor = color;
        main.maxParticles = 600;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 박스 Z(방출 방향) → 위, Z 폭 = 땅 띠 높이
        shape.randomDirectionAmount = 0.35f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade();
        return ps;
    }

    // 물결: 바닥에 납작한 빛/고리가 넓어지며 사라짐
    static ParticleSystem Ripples(Transform parent, int order, Material mat, Sprite sprite, Vector2 sizeX, float flat, Vector2 life,
        Color color, float growFrom, float growTo)
    {
        var ps = CreateSystem(parent, "Ripples", order, mat, sprite);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(sizeX.x, sizeX.y);
        main.startSizeY = new ParticleSystem.MinMaxCurve(sizeX.x * flat, sizeX.y * flat);
        main.startSizeZ = 1f;
        main.startColor = color;
        main.maxParticles = 300;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, growFrom), new Keyframe(1f, growTo)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade();
        return ps;
    }

    // 물안개: 범위 전체에 크고 흐린 빛이 바람 방향으로 천천히 흐름
    static ParticleSystem Mist(Transform parent, int order, float wind)
    {
        var ps = CreateSystem(parent, "Mist", order, glowMat, null);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startColor = new Color(0.75f, 0.85f, 1f, 0.07f);
        main.maxParticles = 200;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(wind * 0.15f, wind * 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        return ps;
    }

    static ParticleSystem CreateSystem(Transform parent, string name, int order, Material mat, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var shape = ps.shape;
        shape.enabled = true;
        if (sprite != null)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            sheet.SetSprite(0, sprite);
        }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingLayerName = "Default";
        r.sortingOrder = order;
        return ps;
    }

    static Gradient Fade()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
        return g;
    }
    #endregion

    #region 에셋 · EffectMaker
    static void Save(string name, System.Action<GameObject> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root);
            root.GetComponent<LobbyRain>()?.Apply();
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void LoadAssets()
    {
        glowMat = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MAT);
        if (glowMat == null)
            Debug.LogWarning($"[LobbyRainBuilder] 재질 없음: {GLOW_MAT} (파티클 재질을 직접 넣을 것)");
        softDisc = LoadSprite("FxSoftDisc");
        softRing = LoadSprite("FxSoftRing");
        dot = LoadSprite("ImmuneDot");
        spriteMat = AssetDatabase.LoadAssetAtPath<Material>(SPRITE_MAT);
        if (spriteMat == null)
        {
            spriteMat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(spriteMat, SPRITE_MAT);
        }
    }

    static Sprite LoadSprite(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[LobbyRainBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }

    // EffectMaker: 칸 1~3 = 후보, 타일 가운데에 켜 둠(오래 켜 두고 다시 만듦)
    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[LobbyRainBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < NAMES.Length ? PathOf(NAMES[i]) : "";
            targets[i] = -1;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "로비 비");
        Set("nameFilter", "Rain_");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "TileCenter"));
        Set("followTarget", false);
        Set("interval", 8f);
        Set("loopTime", 8f);
        Set("maxLife", 9f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("cameraSize", 3.2f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
