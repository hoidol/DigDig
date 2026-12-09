using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-09 사용자) Lobby 씬에 비 효과(Rain) 만들기: 카메라 위에서 떨어지는 빗줄기 + 슬라임 발 높이 주변 땅에 튀는 물방울·물결
//   재질 = 모닥불과 같은 CartoonVFX Glow_White3 (빗줄기 = 길게 늘인 빛, 물결 = 납작하게 퍼지는 빛)
//   정렬 = 슬라임 그림과 같은 레이어, 앞쪽(+50) → 캐릭터·모닥불 앞에 내림
// 이미 있으면 지우고 새로 만듦. 위치·범위·색은 씬에서, 비 양·바람은 Rain의 LobbyRain 인스펙터
public static class LobbyRainBuilder
{
    const string NAME = "Rain";
    const string GLOW_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Glow_White3.mat";

    [MenuItem("Tools/Lobby/Add Rain To Lobby Scene")]
    public static void Build()
    {
        var controller = Object.FindFirstObjectByType<LobbyReturnController>(FindObjectsInactive.Include);
        if (controller == null || controller.slime == null)
        {
            Debug.LogWarning("[LobbyRainBuilder] LobbyReturnController(슬라임 연결)가 열린 씬에 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        var scene = controller.gameObject.scene;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == NAME)
                Undo.DestroyObjectImmediate(go);

        Camera cam = null;
        foreach (var go in scene.GetRootGameObjects())
            if (cam == null)
                cam = go.GetComponentInChildren<Camera>(true);
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        float halfH = cam != null && cam.orthographic ? cam.orthographicSize : 10f;

        var slimeSr = controller.slime.GetComponentInChildren<SpriteRenderer>();
        int layer = slimeSr != null ? slimeSr.sortingLayerID : 0;
        int order = (slimeSr != null ? slimeSr.sortingOrder : 0) + 50;
        float groundY = slimeSr != null ? slimeSr.bounds.min.y : controller.slime.position.y;

        var root = new GameObject(NAME);
        Undo.RegisterCreatedObjectUndo(root, "Add Rain");
        if (root.scene != scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = new Vector3(camPos.x, camPos.y, 0f);

        var rain = root.AddComponent<LobbyRain>();
        rain.drops = CreateDrops(root.transform, halfH, layer, order);
        rain.splashes = CreateSplashes(root.transform, groundY - camPos.y, layer, order + 1);
        rain.ripples = CreateRipples(root.transform, groundY - camPos.y, layer, order - 1);
        rain.Apply();

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("[LobbyRainBuilder] 생성: Rain(Drops · Splashes · Ripples) (씬 저장은 직접)");
    }

    // 빗줄기: 화면 위(키가 큰 화면 대비 여유)에서 생겨 아래로 빠르게, 속도 방향으로 길게 늘임
    static ParticleSystem CreateDrops(Transform parent, float halfH, int layer, int order)
    {
        float top = halfH + 3f;
        float fallSpeed = 22f;
        var ps = CreateSystem(parent, "Drops", new Vector3(0f, top, 0f), layer, order);
        var main = ps.main;
        main.startLifetime = (top * 2f + 2f) / fallSpeed;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.85f, 1f, 0.25f), new Color(0.85f, 0.92f, 1f, 0.5f));
        main.maxParticles = 1500;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(24f, 0.5f, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -1.6f);
        vel.y = new ParticleSystem.MinMaxCurve(-fallSpeed * 0.9f, -fallSpeed * 1.1f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 1f;
        return ps;
    }

    // 튀는 물방울: 땅 띠에서 작게 위로 튀었다 떨어짐
    static ParticleSystem CreateSplashes(Transform parent, float groundLocalY, int layer, int order)
    {
        var ps = CreateSystem(parent, "Splashes", new Vector3(0f, groundLocalY - 0.6f, 0f), layer, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.gravityModifier = 1.2f;
        main.startColor = new Color(0.8f, 0.9f, 1f, 0.6f);
        main.maxParticles = 300;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 박스 Z(방출 방향) → 위, Z 폭 3 = 땅 띠 높이
        shape.scale = new Vector3(14f, 0f, 3f);
        shape.randomDirectionAmount = 0.35f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade();
        return ps;
    }

    // 물결: 바닥에 납작한 빛이 넓어지며 사라짐
    static ParticleSystem CreateRipples(Transform parent, float groundLocalY, int layer, int order)
    {
        var ps = CreateSystem(parent, "Ripples", new Vector3(0f, groundLocalY - 0.6f, 0f), layer, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.08f, 0.12f);
        main.startSizeZ = 1f;
        main.startColor = new Color(0.8f, 0.9f, 1f, 0.35f);
        main.maxParticles = 150;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 3f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1.6f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade();
        return ps;
    }

    static ParticleSystem CreateSystem(Transform parent, string name, Vector3 localPos, int layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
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
        var mat = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MAT);
        if (mat == null)
            Debug.LogWarning($"[LobbyRainBuilder] 재질 없음: {GLOW_MAT} (파티클 재질을 직접 넣을 것)");
        r.sharedMaterial = mat;
        r.sortingLayerID = layer;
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
}
