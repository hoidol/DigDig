using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// (2026-12-07 사용자) Lobby 씬에 모닥불(장작 자리 · 불 파티클 자리 · Light2D 2개) + 전체 조명(Global Light 2D)을 만들어 LobbyCampfire에 연결
// 슬라임(LobbyReturnController.slime) 왼쪽에 놓음 (캐릭터 그림은 왼쪽을 봄 → 불을 바라봄)
// (2026-12-07) 불 파티클도 같이 만듦: FireParticle 하위 Flames(만화 연기 시트를 불꽃 색으로 올림) · Core(바닥 빛 덩어리) · Embers(튀어 오르는 불씨)
//   재질 = 인게임 FlameEffect와 같은 CartoonVFX 재질(Smoke2_White_Sheet · Glow_White3) → 2D 렌더러에서 확인된 것
// 이미 있으면 지우고 새로 만듦. 장작 그림은 씬에서 직접 넣고 위치·색·밝기도 씬에서 수정
public static class LobbyCampfireBuilder
{
    const string CAMPFIRE_NAME = "Campfire";
    const string GLOBAL_LIGHT_NAME = "GlobalLight2D";

    [MenuItem("Tools/Lobby/Add Campfire To Lobby Scene")]
    public static void Build()
    {
        var controller = Object.FindFirstObjectByType<LobbyReturnController>(FindObjectsInactive.Include);
        if (controller == null || controller.slime == null)
        {
            Debug.LogWarning("[LobbyCampfireBuilder] LobbyReturnController(슬라임 연결)가 열린 씬에 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        var scene = controller.gameObject.scene;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == CAMPFIRE_NAME || go.name == GLOBAL_LIGHT_NAME)
                Undo.DestroyObjectImmediate(go);

        Transform slime = controller.slime;
        int[] allLayers = SortingLayer.layers.Select(l => l.id).ToArray();

        // 전체 조명: 살짝 어둡고 푸른 저녁 → 불빛이 보임 (1이면 지금과 같은 밝기)
        var globalGo = new GameObject(GLOBAL_LIGHT_NAME);
        Undo.RegisterCreatedObjectUndo(globalGo, "Add Campfire");
        SceneManager_Move(globalGo, scene);
        var global = globalGo.AddComponent<Light2D>();
        global.lightType = Light2D.LightType.Global;
        global.intensity = 0.45f; // (2026-12-07 사용자) 로비를 더 어둡게
        global.color = new Color(0.78f, 0.8f, 0.95f);
        global.targetSortingLayers = allLayers;

        // 모닥불: 슬라임 왼쪽 발밑 높이
        var root = new GameObject(CAMPFIRE_NAME);
        Undo.RegisterCreatedObjectUndo(root, "Add Campfire");
        SceneManager_Move(root, scene);
        root.transform.position = slime.position + new Vector3(-1.9f, -0.15f, 0f);

        var logs = new GameObject("Logs");
        logs.transform.SetParent(root.transform, false);
        var logsSr = logs.AddComponent<SpriteRenderer>();
        var slimeSr = slime.GetComponentInChildren<SpriteRenderer>();
        if (slimeSr != null)
        {
            logsSr.sortingLayerID = slimeSr.sortingLayerID;
            logsSr.sortingOrder = slimeSr.sortingOrder;
        }

        var fireAnchor = new GameObject("FireParticle"); // 불 ParticleSystem 묶음 (Order in Layer는 장작보다 높게)
        fireAnchor.transform.SetParent(root.transform, false);
        fireAnchor.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        int fireLayer = logsSr.sortingLayerID;
        int fireOrder = logsSr.sortingOrder + 1;
        CreateFlames(fireAnchor.transform, fireLayer, fireOrder + 1);
        CreateCore(fireAnchor.transform, fireLayer, fireOrder);
        CreateEmbers(fireAnchor.transform, fireLayer, fireOrder + 2);

        Light2D fireLight = CreatePointLight(root.transform, "FireLight", new Vector3(0f, 0.5f, 0f), allLayers,
            new Color(1f, 0.55f, 0.2f), 1.3f, 0.3f, 5f, 0.55f);
        Light2D coreGlow = CreatePointLight(root.transform, "CoreGlow", new Vector3(0f, 0.35f, 0f), allLayers,
            new Color(1f, 0.75f, 0.4f), 1.6f, 0.1f, 1.4f, 0.7f);

        var campfire = root.AddComponent<LobbyCampfire>();
        campfire.fireLight = fireLight;
        campfire.coreGlow = coreGlow;
        Transform body = slime.Find("Body");
        campfire.slimeBody = body != null ? body : (slimeSr != null ? slimeSr.transform : null);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("[LobbyCampfireBuilder] 생성: Campfire(Logs · FireParticle · FireLight · CoreGlow) + GlobalLight2D (씬 저장은 직접)");
    }

    static Light2D CreatePointLight(Transform parent, string name, Vector3 localPos, int[] layers,
        Color color, float intensity, float innerRadius, float outerRadius, float falloff)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightInnerRadius = innerRadius;
        light.pointLightOuterRadius = outerRadius;
        light.falloffIntensity = falloff;
        light.targetSortingLayers = layers;
        return light;
    }

    const string SMOKE_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Smoke2_White_Sheet.mat";
    const string GLOW_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Glow_White3.mat";

    // 불꽃: 연기 퍼프 시트(3×2)를 노랑 → 주황 → 빨강으로 물들여 위로 올리며 작아지고 사라짐
    static void CreateFlames(Transform parent, int layer, int order)
    {
        var ps = CreateSystem(parent, "Flames", SMOKE_MAT, layer, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 60;
        var emission = ps.emission;
        emission.rateOverTime = 24f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.2f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 위로
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Gradient(
            new[] { (new Color(1f, 0.95f, 0.55f), 0f), (new Color(1f, 0.6f, 0.15f), 0.35f), (new Color(0.95f, 0.25f, 0.08f), 0.75f), (new Color(0.5f, 0.1f, 0.05f), 1f) },
            new[] { (0f, 0f), (1f, 0.08f), (0.9f, 0.6f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.15f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 1.2f;
        noise.scrollSpeed = 0.8f;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 3;
        sheet.numTilesY = 2;
    }

    // 바닥 빛 덩어리: 장작 위에 크게 깔리는 주황 빛 (불의 몸통)
    static void CreateCore(Transform parent, int layer, int order)
    {
        var ps = CreateSystem(parent, "Core", GLOW_MAT, layer, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.5f);
        main.maxParticles = 20;
        var emission = ps.emission;
        emission.rateOverTime = 14f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Gradient(
            new[] { (new Color(1f, 0.75f, 0.3f), 0f), (new Color(1f, 0.45f, 0.12f), 1f) },
            new[] { (0f, 0f), (0.55f, 0.3f), (0f, 1f) });
    }

    // 불씨: 작게 튀어 올라 흔들리며 사라짐
    static void CreateEmbers(Transform parent, int layer, int order)
    {
        var ps = CreateSystem(parent, "Embers", GLOW_MAT, layer, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
        main.maxParticles = 30;
        var emission = ps.emission;
        emission.rateOverTime = 4f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 20f;
        shape.radius = 0.25f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Gradient(
            new[] { (new Color(1f, 0.9f, 0.5f), 0f), (new Color(1f, 0.45f, 0.1f), 1f) },
            new[] { (1f, 0f), (1f, 0.6f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)));
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.8f;
    }

    static ParticleSystem CreateSystem(Transform parent, string name, string matPath, int layer, int order)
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
        var r = go.GetComponent<ParticleSystemRenderer>();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
            Debug.LogWarning($"[LobbyCampfireBuilder] 재질 없음: {matPath} (파티클 재질을 직접 넣을 것)");
        r.sharedMaterial = mat;
        r.sortingLayerID = layer;
        r.sortingOrder = order;
        return ps;
    }

    static Gradient Gradient((Color c, float t)[] colors, (float a, float t)[] alphas)
    {
        var g = new Gradient();
        g.SetKeys(
            System.Array.ConvertAll(colors, k => new GradientColorKey(k.c, k.t)),
            System.Array.ConvertAll(alphas, k => new GradientAlphaKey(k.a, k.t)));
        return g;
    }

    static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene scene)
    {
        if (go.scene != scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
    }
}
