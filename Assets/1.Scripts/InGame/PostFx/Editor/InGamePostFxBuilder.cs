using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// (2026-12-09 사용자) 인게임 색 보정(그림체 통일 1단계): InGame 씬 루트 InGamePostFx(Global Volume) + 프로필 + 메인 카메라 Post Processing 켬
//   프로필 Assets/Settings/InGameColorGradingProfile.asset = 약하게만:
//   - Color Adjustments: 채도 -12(튀는 원색 팩을 눌러 줌) · 대비 +8(흐린 그림을 또렷하게)
//   - Shadows/Midtones/Highlights: 그림자 살짝 푸르게 · 밝은 곳 살짝 따뜻하게 → 팩마다 다른 색 온도를 한 방향으로
//   Tonemapping·Bloom·Vignette 없음 (이펙트 Bloom은 3단계)
// 다시 실행하면 Volume만 새로, 프로필이 있으면 값은 그대로(고친 값 유지). 처음 값으로 = Tools/InGame/Reset Color Grading Profile
public static class InGamePostFxBuilder
{
    const string NAME = "InGamePostFx";
    const string PROFILE_PATH = "Assets/Settings/InGameColorGradingProfile.asset";

    [MenuItem("Tools/InGame/Add Color Grading PostFx To InGame Scene")]
    public static void Build()
    {
        var gm = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
        if (gm == null)
        {
            Debug.LogWarning("[InGamePostFxBuilder] GameManager가 열린 씬에 없음 (InGame 씬을 열고 실행)");
            return;
        }
        var scene = gm.gameObject.scene;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == NAME)
                Undo.DestroyObjectImmediate(go);

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE_PATH) ?? CreateProfile();

        var root = new GameObject(NAME);
        if (root.scene != scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Add InGame PostFx");
        var volume = root.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        volume.sharedProfile = profile;
        root.AddComponent<InGamePostFx>();

        // 메인 카메라(태그 MainCamera)만 후처리 켬
        int cams = 0;
        foreach (var go in scene.GetRootGameObjects())
            foreach (var cam in go.GetComponentsInChildren<Camera>(true))
            {
                if (!cam.CompareTag("MainCamera"))
                    continue;
                var data = cam.GetUniversalAdditionalCameraData();
                Undo.RecordObject(data, "Add InGame PostFx");
                data.renderPostProcessing = true;
                EditorUtility.SetDirty(data);
                cams++;
            }
        if (cams == 0)
            Debug.LogWarning("[InGamePostFxBuilder] MainCamera 태그 카메라가 없음 → 카메라의 Post Processing을 직접 켤 것");

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log($"[InGamePostFxBuilder] 생성: {NAME}(프로필 {PROFILE_PATH}) + 카메라 {cams}개 Post Processing 켬 (씬 저장 필요)");
    }

    [MenuItem("Tools/InGame/Reset Color Grading Profile")]
    public static void ResetProfile()
    {
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE_PATH) != null)
            AssetDatabase.DeleteAsset(PROFILE_PATH);
        VolumeProfile profile = CreateProfile();
        foreach (var fx in Object.FindObjectsByType<InGamePostFx>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var v = fx.GetComponent<Volume>();
            v.sharedProfile = profile;
            EditorUtility.SetDirty(v);
            EditorSceneManager.MarkSceneDirty(v.gameObject.scene);
        }
        Debug.Log($"[InGamePostFxBuilder] 프로필을 처음 값으로: {PROFILE_PATH}");
    }

    static VolumeProfile CreateProfile()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, PROFILE_PATH);

        var color = Add<ColorAdjustments>(profile);
        color.contrast.Override(8f);
        color.saturation.Override(-12f);

        var smh = Add<ShadowsMidtonesHighlights>(profile);
        smh.shadows.Override(new Vector4(0.97f, 0.99f, 1.06f, 0f));    // 그림자 살짝 푸르게
        smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.97f, 0f)); // 밝은 곳 살짝 따뜻하게

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T comp = profile.Add<T>(true);
        comp.name = typeof(T).Name;
        comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(comp, profile);
        return comp;
    }
}
