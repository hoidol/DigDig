using System.Collections.Generic;
using System.Linq;
using Coffee.UIExtensions;
using UnityEditor;
using UnityEngine;

// (2026-12-10 사용자) 파티클 프리팹 → UI 이펙트 프리팹 (Resources/UIEffect/UI_{이름})
//   Project 창에서 파티클 프리팹(여러 개 가능)을 고르고 메뉴 실행. 원본은 그대로, 복사본(프리팹 연결 끊음)을 만듦
//   루트 = RectTransform + UIParticle(크기 UI_SCALE, 해상도 자동 맞춤) + UIEffect, 하위 = 원본 파티클
//   월드 이펙트 스크립트(Effect 계열)는 지움, 파티클은 unscaled 시간 + 자동 재생 끔 (UIEffect.Play가 재생)
//   SpriteRenderer 등 파티클이 아닌 그림은 UI에 안 그려짐 → 경고만
//   (2026-12-13) UIParticle은 UI 셰이더만 제대로 그림(Shader Graph·Built-in 파티클 셰이더 X → 이상하게 보임)
//     → 재질을 UI 셰이더 복사본으로 바꿈: 이름/셰이더에 Add가 있으면 UI/Additive, 아니면 UI/Default (텍스처·색 복사, MAT_FOLDER/UI_{원본}.mat)
//     이미 만든 이펙트 = 메뉴 Tools/Effect/Fix UI Effect Materials (UI Shader)
//   만든 뒤: UIEffect.effectType에 UIEffectType 새 값(맨 뒤에 추가) 지정 → UIEffectSystem.Play로 재생. 크기는 UIParticle Scale에서
public static class UIEffectBuilder
{
    const string FOLDER = "Assets/Resources/" + UIEffectSystem.RESOURCES_PATH;
    const float UI_SCALE = 100f;
    const string MAT_FOLDER = "Assets/4.Materials/UIEffect";

    [MenuItem("Tools/Effect/Make UI Effect From Selected Particle Prefab")]
    public static void Make()
    {
        var sources = Selection.gameObjects
            .Where(g => PrefabUtility.IsPartOfPrefabAsset(g) && g.GetComponentInChildren<ParticleSystem>(true) != null)
            .ToList();
        if (sources.Count == 0)
        {
            Debug.LogWarning("[UIEffectBuilder] Project 창에서 ParticleSystem이 있는 프리팹을 골라서 실행");
            return;
        }
        if (!AssetDatabase.IsValidFolder(FOLDER))
            AssetDatabase.CreateFolder("Assets/Resources", UIEffectSystem.RESOURCES_PATH);

        var made = new List<string>();
        foreach (GameObject src in sources)
        {
            string path = AssetDatabase.GenerateUniqueAssetPath($"{FOLDER}/UI_{src.name}.prefab");
            GameObject root = Build(src);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            made.Add(path);
        }
        AssetDatabase.SaveAssets();
        Selection.objects = made.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).ToArray();
        Debug.Log($"[UIEffectBuilder] 만듦: {string.Join(", ", made)} → UIEffect.effectType 지정 필요 (UIEffectType 맨 뒤에 추가)");
    }

    [MenuItem("Tools/Effect/Make UI Effect From Selected Particle Prefab", true)]
    static bool Validate() => Selection.gameObjects.Any(PrefabUtility.IsPartOfPrefabAsset);

    public static GameObject Build(GameObject src)
    {
        var root = new GameObject($"UI_{src.name}", typeof(RectTransform));
        root.layer = LayerMask.NameToLayer("UI");
        ((RectTransform)root.transform).sizeDelta = new Vector2(100f, 100f);

        var body = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        body.name = src.name;
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = Vector3.zero;
        body.SetActive(true);

        // 월드 이펙트 재생·풀 스크립트 제거 (UIEffect가 대신함)
        foreach (Effect e in body.GetComponentsInChildren<Effect>(true))
            Object.DestroyImmediate(e);
        foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = root.layer;
        foreach (ParticleSystem ps in body.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.useUnscaledTime = true;
            main.playOnAwake = false;
        }
        foreach (ParticleSystemRenderer r in body.GetComponentsInChildren<ParticleSystemRenderer>(true))
            ToUiMaterials(r);
        var others = body.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToList();
        if (others.Count > 0)
            Debug.LogWarning($"[UIEffectBuilder] {src.name}: 파티클이 아닌 그림은 UI에 안 보임 → {string.Join(", ", others.Select(r => r.name))}");

        var ui = root.AddComponent<UIParticle>();
        ui.autoScalingMode = UIParticle.AutoScalingMode.UIParticle; // 캔버스(해상도) 크기 + transform 크기 반영
        ui.scale = UI_SCALE;
        ui.RefreshParticles();

        var fx = root.AddComponent<UIEffect>();
        fx.uiParticle = ui;
        return root;
    }

    // Resources/UIEffect 프리팹 전부의 파티클 재질을 UI 셰이더로 (씬에 놓인 프리팹 인스턴스도 같이 바뀜)
    [MenuItem("Tools/Effect/Fix UI Effect Materials (UI Shader)")]
    public static void FixAll()
    {
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { FOLDER }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool dirty = false;
            foreach (ParticleSystemRenderer r in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                dirty |= ToUiMaterials(r);
            if (dirty)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                changed++;
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[UIEffectBuilder] UI 셰이더로 바꾼 이펙트 {changed}개");
    }

    static bool ToUiMaterials(ParticleSystemRenderer r)
    {
        bool changed = false;
        Material m = ToUiMaterial(r.sharedMaterial);
        if (m != r.sharedMaterial)
        {
            r.sharedMaterial = m;
            changed = true;
        }
        Material t = ToUiMaterial(r.trailMaterial);
        if (t != r.trailMaterial)
        {
            r.trailMaterial = t;
            changed = true;
        }
        return changed;
    }

    static readonly string[] COLOR_PROPS = { "_Color", "_BaseColor", "_TintColor" };

    static Material ToUiMaterial(Material src)
    {
        if (src == null || src.shader == null || src.shader.name.StartsWith("UI/"))
            return src;
        if (!AssetDatabase.IsValidFolder(MAT_FOLDER))
            AssetDatabase.CreateFolder("Assets/4.Materials", "UIEffect");
        string path = $"{MAT_FOLDER}/UI_{src.name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        bool additive = src.shader.name.IndexOf("Add", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || src.name.IndexOf("Add", System.StringComparison.OrdinalIgnoreCase) >= 0;
        Shader shader = Shader.Find(additive ? "UI/Additive" : "UI/Default");
        if (shader == null)
        {
            Debug.LogWarning($"[UIEffectBuilder] UI 셰이더 없음 ({(additive ? "UI/Additive" : "UI/Default")}) → {src.name} 그대로");
            return src;
        }
        var m = new Material(shader) { name = $"UI_{src.name}" };
        // 텍스처 = 원본에서 처음 찾은 텍스처 (Shader Graph는 속성 이름이 제각각)
        Shader ss = src.shader;
        for (int i = 0; i < ss.GetPropertyCount(); i++)
        {
            if (ss.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture)
                continue;
            string prop = ss.GetPropertyName(i);
            if (prop.StartsWith("unity_"))
                continue;
            Texture tex = src.GetTexture(prop);
            if (tex == null)
                continue;
            m.mainTexture = tex;
            m.mainTextureScale = src.GetTextureScale(prop);
            m.mainTextureOffset = src.GetTextureOffset(prop);
            break;
        }
        foreach (string c in COLOR_PROPS)
            if (src.HasProperty(c))
            {
                m.color = src.GetColor(c);
                break;
            }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
