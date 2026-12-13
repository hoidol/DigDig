using UnityEditor;
using UnityEditor.SceneManagement;

namespace EffectMaker
{
    // (2026-12-12 사용자) EffectMaker를 씬 이동 없이 플레이: 플레이 동안만 시작 씬을 EffectMaker로 바꾸고(playModeStartScene),
    // 플레이가 끝나면(에디트 모드로 돌아오면) 원래 시작 씬 설정으로 되돌림. 컴파일(도메인 리로드)이 끼어도 SessionState로 기억
    [InitializeOnLoad]
    public static class EffectMakerPlayRestore
    {
        const string ACTIVE_KEY = "EffectMaker_PlayRestore_Active";
        const string PREV_KEY = "EffectMaker_PlayRestore_Prev";

        static EffectMakerPlayRestore()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // 플레이가 아닌데 기록이 남아 있으면(에디터가 중간에 꺼졌다 켜짐 등) 바로 되돌림
            if (!EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(ACTIVE_KEY, false))
                Restore();
        }

        public static void Begin(SceneAsset scene)
        {
            if (!SessionState.GetBool(ACTIVE_KEY, false))
            {
                SceneAsset prev = EditorSceneManager.playModeStartScene;
                SessionState.SetString(PREV_KEY, prev != null ? AssetDatabase.GetAssetPath(prev) : "");
                SessionState.SetBool(ACTIVE_KEY, true);
            }
            EditorSceneManager.playModeStartScene = scene;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ACTIVE_KEY, false))
                Restore();
        }

        static void Restore()
        {
            string prev = SessionState.GetString(PREV_KEY, "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prev) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prev);
            SessionState.EraseBool(ACTIVE_KEY);
            SessionState.EraseString(PREV_KEY);
        }
    }
}
