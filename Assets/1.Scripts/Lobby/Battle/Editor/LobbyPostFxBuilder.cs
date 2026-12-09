using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// (2026-12-09 사용자) 로비 분위기 = 비 속에서 모닥불을 쬐며 쉬는 슬라임, 어둡고 진지한 영화 느낌 → 후처리(Post Processing)
//   Lobby 씬 루트 LobbyPostFx(Global Volume) + 프로필 Assets/Settings/LobbyCinematicProfile.asset, 로비 카메라 Post Processing 켬
//   - 노출 낮춤·대비 올림·채도 낮춤 (어둡고 진지하게)
//   - Split Toning = 어두운 곳 푸른 청록, 밝은 곳 주황 (빗속 차가운 밤 + 따뜻한 불빛, 영화 색감)
//   - Bloom = 불빛이 번짐 / Vignette = 가장자리 어둡게 (모닥불에 시선) / Film Grain = 필름 질감 / Tonemapping Neutral
// 다시 실행하면 Volume만 새로 만들고, 프로필이 이미 있으면 값은 그대로 둠(사용자가 고친 값 유지).
// 값을 처음 값으로 되돌리려면 메뉴 Tools/Lobby/Reset Cinematic PostFx Profile
public static class LobbyPostFxBuilder
{
    const string NAME = "LobbyPostFx";
    const string PROFILE_PATH = "Assets/Settings/LobbyCinematicProfile.asset";

    [MenuItem("Tools/Lobby/Add Cinematic PostFx To Lobby Scene")]
    public static void Build()
    {
        var controller = Object.FindFirstObjectByType<LobbyReturnController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogWarning("[LobbyPostFxBuilder] LobbyReturnController가 열린 씬에 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        var scene = controller.gameObject.scene;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == NAME)
                Undo.DestroyObjectImmediate(go);

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE_PATH);
        if (profile == null)
            profile = CreateProfile();

        var root = new GameObject(NAME);
        Undo.RegisterCreatedObjectUndo(root, "Add Lobby PostFx");
        if (root.scene != scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var volume = root.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        volume.sharedProfile = profile;

        // 로비 카메라 후처리 켬
        int cams = 0;
        foreach (var go in scene.GetRootGameObjects())
            foreach (var cam in go.GetComponentsInChildren<Camera>(true))
            {
                var data = cam.GetUniversalAdditionalCameraData();
                Undo.RecordObject(data, "Add Lobby PostFx");
                data.renderPostProcessing = true;
                Undo.RecordObject(cam, "Add Lobby PostFx");
                cam.allowHDR = true;
                EditorUtility.SetDirty(data);
                cams++;
            }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log($"[LobbyPostFxBuilder] 생성: {NAME}(Global Volume, 프로필 {PROFILE_PATH}) + 카메라 {cams}개 Post Processing 켬 (씬 저장은 직접)");
    }

    [MenuItem("Tools/Lobby/Reset Cinematic PostFx Profile")]
    public static void ResetProfile()
    {
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE_PATH) != null)
            AssetDatabase.DeleteAsset(PROFILE_PATH);
        VolumeProfile profile = CreateProfile();
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (v.name == NAME)
            {
                v.sharedProfile = profile;
                EditorUtility.SetDirty(v);
                EditorSceneManager.MarkSceneDirty(v.gameObject.scene);
            }
        Debug.Log($"[LobbyPostFxBuilder] 프로필을 처음 값으로: {PROFILE_PATH}");
    }

    static VolumeProfile CreateProfile()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, PROFILE_PATH);

        var tone = Add<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.Neutral);

        var color = Add<ColorAdjustments>(profile);
        color.postExposure.Override(-0.35f);
        color.contrast.Override(22f);
        color.saturation.Override(-28f);
        color.colorFilter.Override(new Color(0.9f, 0.94f, 1f));

        var split = Add<SplitToning>(profile);
        split.shadows.Override(new Color(0.32f, 0.5f, 0.6f)); // 청록 그림자
        split.highlights.Override(new Color(0.85f, 0.6f, 0.38f)); // 주황 불빛
        split.balance.Override(-25f);

        var bloom = Add<Bloom>(profile);
        bloom.threshold.Override(0.85f);
        bloom.intensity.Override(0.9f);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(new Color(1f, 0.8f, 0.6f));

        var vignette = Add<Vignette>(profile);
        vignette.color.Override(Color.black);
        vignette.center.Override(new Vector2(0.5f, 0.45f));
        vignette.intensity.Override(0.42f);
        vignette.smoothness.Override(0.5f);

        var grain = Add<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Medium1);
        grain.intensity.Override(0.3f);
        grain.response.Override(0.8f);

        var chroma = Add<ChromaticAberration>(profile);
        chroma.intensity.Override(0.08f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // 프로필 안에 컴포넌트를 하위 에셋으로 저장 (안 하면 다시 열 때 사라짐)
    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T comp = profile.Add<T>(true);
        comp.name = typeof(T).Name;
        comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(comp, profile);
        return comp;
    }
}
