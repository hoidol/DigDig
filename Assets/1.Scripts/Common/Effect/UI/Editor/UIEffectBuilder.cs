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
//   만든 뒤: UIEffect.effectType에 UIEffectType 새 값(맨 뒤에 추가) 지정 → UIEffectSystem.Play로 재생. 크기는 UIParticle Scale에서
public static class UIEffectBuilder
{
    const string FOLDER = "Assets/Resources/" + UIEffectSystem.RESOURCES_PATH;
    const float UI_SCALE = 100f;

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

    static GameObject Build(GameObject src)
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
}
