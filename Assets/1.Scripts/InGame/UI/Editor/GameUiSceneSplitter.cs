using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-13 사용자) 하단 게임 UI를 싱글/멀티 씬으로 분리 (WaveStart(Next) 버튼 유무 등 서로 달라서, MultiGameUI처럼)
//   InGame 씬 BottomGameCanvas/Panel 아래 → 옮김:
//     BreaktimePanel(카드 창) · HeroSkillHud(스킬 바) · SkillTooltip(스킬 설명, 스킬 바가 씀) + 멀티만 MultiTabBar · HeroSkillHudSlot_Multi
//   새 씬 SingleGameUI(빌드 설정 추가) / 기존 MultiGameUI 씬에 같은 이름의 캔버스 "BottomGameCanvas"(InGame 것 복사, BottomGameCanvas 컴포넌트 대신 GameBottomUI)
//   → UI Picker 후보의 씬 경로(BottomGameCanvas/Panel/…)가 그대로 맞음. InGame엔 유닛·칸 정보·칸 표시만 남음
//   다시 실행: 이미 GameBottomUI가 있는 씬은 건너뜀, InGame에 옮길 게 없으면 아무것도 안 함
public static class GameUiSceneSplitter
{
    const string INGAME = "Assets/4.Scenes/InGame.unity";
    const string SINGLE = "Assets/4.Scenes/SingleGameUI.unity";
    const string MULTI = "Assets/4.Scenes/MultiGameUI.unity";
    static readonly string[] COMMON = { "BreaktimePanel", "HeroSkillHud", "SkillTooltip" };
    static readonly string[] MULTI_ONLY = { "MultiTabBar", "HeroSkillHudSlot_Multi" };

    [MenuItem("Tools/InGame/Split Game UI Scenes")]
    public static void Split()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[GameUiSplit] 플레이 중에는 실행 안 함");
            return;
        }
        Scene inGame = Open(INGAME, out bool inGameOpened);
        BottomGameCanvas bottom = Find<BottomGameCanvas>(inGame);
        Transform panel = bottom != null ? bottom.transform.Find("Panel") : null;
        if (panel == null)
        {
            Debug.LogWarning("[GameUiSplit] InGame 씬에 BottomGameCanvas/Panel 없음");
            return;
        }
        var moveNames = COMMON.Concat(MULTI_ONLY).Where(n => panel.Find(n) != null).ToList();
        if (!moveNames.Contains("BreaktimePanel"))
        {
            Debug.Log("[GameUiSplit] InGame 씬에 BreaktimePanel이 없음 = 이미 분리됨");
            Close(inGame, inGameOpened);
            return;
        }

        // 옮길 오브젝트를 InGame의 다른 오브젝트가 참조하면 분리 후 끊김 → 경고 (실행 중에 찾도록 고쳐야 함)
        var moved = new HashSet<Transform>();
        foreach (string n in moveNames)
            foreach (Transform t in panel.Find(n).GetComponentsInChildren<Transform>(true))
                moved.Add(t);
        string refReport = ReportCrossRefs(inGame, moved);

        // 1) 싱글 씬
        Scene single = SceneManager.GetSceneByPath(SINGLE);
        bool singleOpened = false;
        if (!single.isLoaded)
        {
            if (System.IO.File.Exists(SINGLE))
            {
                single = EditorSceneManager.OpenScene(SINGLE, OpenSceneMode.Additive);
            }
            else
            {
                single = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(single, SINGLE);
            }
            singleOpened = true;
        }
        CopyInto(bottom.gameObject, single, COMMON, false);
        EditorSceneManager.SaveScene(single, SINGLE);

        // 2) 멀티 씬
        Scene multi = Open(MULTI, out bool multiOpened);
        CopyInto(bottom.gameObject, multi, COMMON.Concat(MULTI_ONLY).ToArray(), true);
        EditorSceneManager.SaveScene(multi);

        // 3) InGame에서 지움
        foreach (string n in moveNames)
            Object.DestroyImmediate(panel.Find(n).gameObject);
        EditorUtility.SetDirty(bottom);
        EditorSceneManager.MarkSceneDirty(inGame);
        EditorSceneManager.SaveScene(inGame);

        AddToBuildSettings(SINGLE);
        if (singleOpened) EditorSceneManager.CloseScene(single, true);
        if (multiOpened) EditorSceneManager.CloseScene(multi, true);
        Close(inGame, inGameOpened);
        Debug.Log($"[GameUiSplit] 하단 게임 UI 분리 완료: {string.Join(", ", moveNames)} → SingleGameUI·MultiGameUI 씬 (빌드 설정에 SingleGameUI 추가)\n{refReport}");
    }

    // InGame 하단 캔버스를 복사 → 그 씬으로, 남길 부분만 두고 GameBottomUI 연결 (이미 있으면 건너뜀)
    static void CopyInto(GameObject bottomRoot, Scene scene, string[] keep, bool isMulti)
    {
        if (Find<GameBottomUI>(scene) != null)
        {
            Debug.Log($"[GameUiSplit] {scene.name}에 이미 GameBottomUI 있음 → 건너뜀");
            return;
        }
        GameObject copy = Object.Instantiate(bottomRoot);
        copy.name = bottomRoot.name; // "BottomGameCanvas" (UI Picker 씬 경로 유지)
        SceneManager.MoveGameObjectToScene(copy, scene);
        Object.DestroyImmediate(copy.GetComponent<BottomGameCanvas>());
        Transform panel = copy.transform.Find("Panel");
        foreach (Transform child in copy.transform.Cast<Transform>().ToList())
            if (child != panel)
                Object.DestroyImmediate(child.gameObject);
        foreach (Transform child in panel.Cast<Transform>().ToList())
            if (!keep.Contains(child.name))
                Object.DestroyImmediate(child.gameObject);

        var ui = copy.AddComponent<GameBottomUI>();
        ui.offerButtonObject = panel.Find("BreaktimePanel")?.gameObject;
        ui.heroSkillHud = panel.GetComponentInChildren<HeroSkillHud>(true);
        if (isMulti)
        {
            ui.multiHeroSkillHudSlot = panel.Find("HeroSkillHudSlot_Multi") as RectTransform;
            Transform bar = panel.Find("MultiTabBar");
            ui.multiTabBar = bar != null ? bar.gameObject : null;
            ui.multiGrowthTabButton = bar != null ? bar.Find("GrowthTab")?.GetComponent<UnityEngine.UI.Button>() : null;
            ui.multiHeroTabButton = bar != null ? bar.Find("HeroTab")?.GetComponent<UnityEngine.UI.Button>() : null;
        }
        else
        {
            // 싱글엔 멀티 "+3" 글씨 필요 없음
            DiceCoinPanel dice = copy.GetComponentInChildren<DiceCoinPanel>(true);
            if (dice != null && dice.gainText != null)
            {
                Object.DestroyImmediate(dice.gainText.gameObject);
                dice.gainText = null;
            }
        }
        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // 옮길 것 ↔ InGame 나머지 사이 참조 (분리하면 끊기는 것) 목록
    static string ReportCrossRefs(Scene scene, HashSet<Transform> moved)
    {
        var sb = new StringBuilder();
        bool InMoved(Object o) => o is Component c ? c != null && moved.Contains(c.transform) : o is GameObject g && g != null && moved.Contains(g.transform);
        bool InScene(Object o) => o is Component c ? c != null && c.gameObject.scene == scene : o is GameObject g && g != null && g.scene == scene;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Component comp in root.GetComponentsInChildren<Component>(true))
            {
                if (comp == null || comp is Transform)
                    continue;
                bool src = moved.Contains(comp.transform);
                var so = new SerializedObject(comp);
                SerializedProperty it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null)
                        continue;
                    Object o = it.objectReferenceValue;
                    if (!src && InMoved(o))
                        sb.AppendLine($"  ⚠ InGame {AnimationUtility.CalculateTransformPath(comp.transform, null)} {comp.GetType().Name}.{it.propertyPath} → 옮긴 {o.name}");
                    else if (src && InScene(o) && !InMoved(o) && !(o is BottomGameCanvas) && comp.transform.root != (o as Component)?.transform.root)
                        sb.AppendLine($"  ⚠ 옮긴 {AnimationUtility.CalculateTransformPath(comp.transform, null)} {comp.GetType().Name}.{it.propertyPath} → InGame {o.name}");
                }
            }
        return sb.Length == 0 ? "끊기는 참조 없음" : "끊기는 참조 (실행 중에 찾도록 고칠 것):\n" + sb;
    }

    static void AddToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path))
            return;
        int multiIdx = scenes.FindIndex(s => s.path == MULTI);
        var entry = new EditorBuildSettingsScene(path, true);
        if (multiIdx >= 0)
            scenes.Insert(multiIdx, entry);
        else
            scenes.Add(entry);
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static Scene Open(string path, out bool opened)
    {
        Scene scene = SceneManager.GetSceneByPath(path);
        opened = false;
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            opened = true;
        }
        return scene;
    }

    static void Close(Scene scene, bool opened)
    {
        if (opened)
            EditorSceneManager.CloseScene(scene, true);
    }

    static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            T c = r.GetComponentInChildren<T>(true);
            if (c != null)
                return c;
        }
        return null;
    }
}
