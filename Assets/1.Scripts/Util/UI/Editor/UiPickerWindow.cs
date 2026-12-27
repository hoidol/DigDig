using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-10 사용자) UI 후보 고르기 창 (SoundPicker처럼): 창마다 Layer Lab 부품으로 만든 후보 프리팹 여러 개를 미리보기로 비교하고 골라 씬에 적용
// - 창 = Tools/UI/UI Picker. 위에서 대상(예: HeroInfoCanvas) 고르기 → [후보 다시 만들기] = 빌더 실행 → 후보마다 미리보기 그림(예시 데이터 채움)
// - [씬에 적용] = 열린 씬의 그 창(컴포넌트 타입으로 찾음)을 후보 복사본(프리팹 연결 없음)으로 교체: 이름·부모·순서·켜짐 유지, Undo 가능, 씬 저장은 직접
// - 후보 프리팹 = Assets/3.Prefabs/UI/Candidates/{대상}/ (적용 후에도 남김 → 다시 비교 가능), 미리보기 PNG = Library/UiPicker/
// - 새 대상 = 아래 TARGETS에 빌더 클래스(후보 이름·만들기·예시 채우기) 추가
public class UiPickerWindow : EditorWindow
{
    public class Target
    {
        public string title;
        public Type componentType;          // 씬에서 교체할 창 컴포넌트 (scenePath를 쓰면 비워도 됨)
        public string scenePath;            // (2026-12-11) 창의 한 부분만 교체: 씬 경로 끝부분 (예: BottomGameCanvas/Panel/BreaktimePanel). 후보 프리팹 루트 = 그 부분(캔버스 없음)
        public string folder;               // 후보 프리팹 폴더
        public (string file, string label)[] candidates;
        public Action build;                // 후보 전부 다시 만들기
        public Action<GameObject> fillSample; // 미리보기용 예시 데이터 (실행 중 매니저 없이)
        public string id;                   // (2026-12-11) 미리보기 PNG 폴더 이름. 같은 창을 탭별로 따로 미리볼 때 (비우면 컴포넌트 타입 이름)
        // (2026-12-11) 여러 형제 오브젝트를 한 번에 교체 (예: 피해 집계 버튼 + 창): scenePath = 그 부모 경로(예: GameCanvas/Panel),
        //   후보 프리팹 루트 = 부모를 꽉 채운 빈 판, 바로 아래 자식 = 이 이름들 → 적용 때 자식만 부모로 옮기고 같은 이름 오브젝트를 교체
        public string[] parts;
        // (2026-12-12) 캔버스가 아닌 월드 그림 후보 (예: 범위 표시 Range): 미리보기 = 캔버스 없이 카메라 앞에 놓고 찍음 (worldViewSize = 카메라 orthographicSize)
        public bool world;
        public float worldViewSize = 5f;
        // (2026-12-12) 씬 교체 대신 직접 적용 (예: 미니언 프리팹 전부의 Range 교체). applyLabel = 버튼 글씨, applyHelp = 창 위 안내
        public Action<string> apply;
        public string applyLabel;
        public string applyHelp;
        // (2026-12-16) UI Picker 싱글·멀티 탭용 씬 이름 직접 지정 (비우면 씬 파일에서 자동으로 찾음)
        public string[] scenes;
        public string Key => componentType != null ? componentType.Name
            : (scenePath + (parts != null ? "/" + string.Join("+", parts) : "")).Replace('/', '_');
        public string Id => string.IsNullOrEmpty(id) ? Key : id;
    }

    static readonly Target[] TARGETS =
    {
        HeroInfoCanvasCandidates.Target,
        MinionInfoCanvasCandidates.Target,
        MinionEquipCanvasCandidates.Target,
        ShopCanvasCandidates.Target,
        MinionManageCanvasCandidates.Target,
        MultiMenuCanvasCandidates.Target,
        HeroManagementCanvasCandidates.HeroTabTarget,
        HeroManagementCanvasCandidates.TrainingTabTarget,
        BreaktimePanelCandidates.Target,
        TileItemInfoPanelCandidates.Target,
        AllySettingPanelCandidates.Target,
        WaveEnemyInfoPanelCandidates.Target,
        WaveHudCandidates.Target,
        DamageMeterCandidates.Target,
        InGameMissionCandidates.Target,
        LevelUpCanvasCandidates.HeroSelectTarget,
        LevelUpCanvasCandidates.StatChangeTarget,
        LevelUpCanvasCandidates.HeroBoostTarget,
        LevelUpCanvasCandidates.MinionEnhanceTarget,
        AchievementCanvasCandidates.Target,
        OnlineWaitingCanvasCandidates.Target,
        SkillTooltipCandidates.Target,
        HeroSkillHudCandidates.Target,
        TilePointerCandidates.Target,
        ResultCanvasCandidates.Target,
        FailCanvasCandidates.Target,
        DefenceTableCanvasCandidates.Target,
        MinionEvolutionCanvasCandidates.Target,
        SlotMachineOfferCandidates.Target,
        MultiBottomUiCandidates.Target,
        MultiGameUiCandidates.PlayersTarget,
        MultiGameUiCandidates.ReadyTarget,
        MultiGameUiCandidates.ResultTarget,
        MultiGameUiCandidates.SpectateTarget,
        RangeIndicatorCandidates.Target,
        TitleUiCandidates.NicknameTarget,
        TitleUiCandidates.LoginTarget,
        NicknameChangeCanvasCandidates.Target, // (2026-12-27 사용자) 로비 닉네임 변경 창
        CoreCanvasCandidates.Target,
        CoreOwnedPanelCandidates.Target, // (2026-12-19) 보급품 창 "내 보급품" 칸 (이전: 카드 합성 표시 CoreCardMergeCandidates 삭제)
        HeroCoreSlotsPanelCandidates.Target, // (2026-12-19 사용자) 보급품 창 "내 각인" 4칸 (wave 10·20·30·40)
        CoreOwnedInfoCandidates.Target,
        ResourceBarCandidates.Target,
        HeroCoreStatusBarCandidates.SingleTarget,
        HeroCoreStatusBarCandidates.MultiTarget,
        BreaktimeLayoutCandidates.SingleItemTarget, // (2026-12-16) 브레이크타임 아이템 줄 위치
        BreaktimeLayoutCandidates.MultiItemTarget,
        LobbyFrameCandidates.Target, // (2026-12-24 사용자) 로비 공통 틀: 상단 바 + 하단 탭
        // (2026-12-16 사용자) 상점 버튼 삭제 → 브레이크타임 배치 + 상점 버튼 후보(BreaktimeLayoutCandidates)는 목록에서 뺌
    };

    const int PREVIEW_W = 621, PREVIEW_H = 1104; // 1242x2208 절반
    const string PREVIEW_DIR = "Library/UiPicker";

    int targetIndex;
    Vector2 scroll;

    // (2026-12-16 사용자) 싱글·멀티 별로 보기: 대상이 들어 있는 씬을 씬 파일에서 자동으로 찾아 탭으로 거름
    //   싱글 = SingleGameUI·InGame · 멀티 = MultiGameUI·MultiGame · 로비 = Lobby·Title · 기타 = 씬에서 못 찾음(월드 그림·프리팹 일괄 적용 등)
    //   [씬에 적용] 때도 지금 탭의 씬을 먼저 찾음 (싱글·멀티 씬을 같이 열어 둬도 맞는 쪽에 적용)
    static readonly string[] MODES = { "전체", "싱글", "멀티", "로비", "기타" };
    static readonly string[][] MODE_SCENES =
    {
        null,
        new[] { "SingleGameUI", "InGame" },
        new[] { "MultiGameUI", "MultiGame" },
        new[] { "Lobby", "Title" },
        new string[0],
    };
    const string MODE_PREF = "UiPicker.Mode";
    static Dictionary<string, string[]> targetScenes; // Target.Id → 들어 있는 씬 이름들
    public static string[] PreferScenes;              // FindInScene이 먼저 볼 씬 (지금 탭)
    readonly Dictionary<string, Texture2D> previews = new();

    [MenuItem("Tools/UI/UI Picker")]
    public static void Open() => GetWindow<UiPickerWindow>("UI Picker");

    Target Current => TARGETS[Mathf.Clamp(targetIndex, 0, TARGETS.Length - 1)];
    static string PrefKey(Target t) => $"UiPicker.Chosen.{t.Key}";

    void OnDisable()
    {
        foreach (Texture2D tex in previews.Values)
            if (tex != null)
                DestroyImmediate(tex);
        previews.Clear();
    }

    void OnGUI()
    {
        int mode = EditorPrefs.GetInt(MODE_PREF, 0);
        using (new EditorGUILayout.HorizontalScope())
        {
            int next = GUILayout.Toolbar(mode, MODES, GUILayout.Height(24));
            if (next != mode)
            {
                mode = next;
                EditorPrefs.SetInt(MODE_PREF, mode);
            }
            if (GUILayout.Button(new GUIContent("씬 다시 찾기", "대상이 어느 씬에 있는지 씬 파일을 다시 읽음 (씬 저장 후)"), GUILayout.Width(90), GUILayout.Height(24)))
                targetScenes = null;
        }
        PreferScenes = MODE_SCENES[mode];

        List<int> visible = Enumerable.Range(0, TARGETS.Length).Where(i => InMode(TARGETS[i], mode)).ToList();
        if (visible.Count == 0)
        {
            EditorGUILayout.HelpBox($"'{MODES[mode]}'에 해당하는 대상이 없어요.", MessageType.Info);
            return;
        }
        if (!visible.Contains(targetIndex))
            targetIndex = visible[0];
        string[] titles = visible.Select(i => $"{TARGETS[i].title}{SceneSuffix(TARGETS[i], mode)}").ToArray();
        int pick = EditorGUILayout.Popup($"대상 ({visible.Count})", visible.IndexOf(targetIndex), titles);
        targetIndex = visible[Mathf.Clamp(pick, 0, visible.Count - 1)];
        Target target = Current;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("후보 다시 만들기", GUILayout.Height(26)))
            {
                target.build();
                RefreshPreviews(target);
            }
            if (GUILayout.Button("미리보기 다시 그리기", GUILayout.Height(26)))
                RefreshPreviews(target);
        }
        string chosen = EditorPrefs.GetString(PrefKey(target), "");
        EditorGUILayout.HelpBox((target.applyHelp ?? "[씬에 적용] = 열린 씬의 창을 이 후보로 교체 (Undo 가능, 씬 저장은 직접).") + " ★ = 마지막으로 적용한 후보", MessageType.None);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        float cellW = Mathf.Max(200f, (position.width - 40f) / Mathf.Max(1, target.candidates.Length));
        float imgH = cellW * PREVIEW_H / PREVIEW_W;
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (var (file, label) in target.candidates)
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(cellW)))
                {
                    string path = $"{target.folder}/{file}.prefab";
                    bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
                    GUILayout.Label((chosen == file ? "★ " : "") + label, EditorStyles.boldLabel);
                    Rect r = GUILayoutUtility.GetRect(cellW - 8, imgH);
                    Texture2D tex = GetPreview(target, file);
                    if (tex != null)
                        GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                    else
                        EditorGUI.HelpBox(r, exists ? "미리보기 없음 → [미리보기 다시 그리기]" : "후보 없음 → [후보 다시 만들기]", MessageType.Info);
                    using (new EditorGUI.DisabledScope(!exists))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("프리팹 보기"))
                                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                            if (GUILayout.Button(target.applyLabel ?? "씬에 적용"))
                            {
                                if (target.apply != null)
                                {
                                    target.apply(file);
                                    EditorPrefs.SetString(PrefKey(target), file);
                                }
                                else
                                    ApplyToScene(target, file);
                            }
                        }
                    }
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    static bool InMode(Target t, int mode)
    {
        if (mode == 0)
            return true;
        string[] scenes = GetScenes(t);
        if (mode == MODES.Length - 1)
            return !scenes.Any(sc => MODE_SCENES.Skip(1).Any(ms => ms.Contains(sc)));
        return scenes.Any(sc => MODE_SCENES[mode].Contains(sc));
    }

    // 전체 탭에서만 씬 이름을 붙임 (예: " [SingleGameUI·MultiGameUI]")
    static string SceneSuffix(Target t, int mode)
    {
        if (mode != 0)
            return "";
        string[] scenes = GetScenes(t);
        return scenes.Length > 0 ? $"  [{string.Join("·", scenes)}]" : "";
    }

    static string[] GetScenes(Target t)
    {
        if (targetScenes == null)
            targetScenes = FindAllTargetScenes();
        return targetScenes.TryGetValue(t.Id, out string[] s) ? s : new string[0];
    }

    // 씬 파일(텍스트)에서 찾기: componentType = 그 스크립트 GUID가 씬에 있음 · scenePath = 경로 첫 이름과 마지막 이름(parts면 그 이름들)이 씬에 있음
    static Dictionary<string, string[]> FindAllTargetScenes()
    {
        var sceneTexts = new Dictionary<string, string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/4.Scenes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            try { sceneTexts[Path.GetFileNameWithoutExtension(path)] = File.ReadAllText(path); }
            catch (IOException) { }
        }
        var result = new Dictionary<string, string[]>();
        foreach (Target t in TARGETS)
        {
            if (t.scenes != null)
            {
                result[t.Id] = t.scenes;
                continue;
            }
            var needles = new List<string>();
            if (t.componentType != null)
            {
                MonoScript script = FindScript(t.componentType);
                string g = script != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(script)) : null;
                if (string.IsNullOrEmpty(g))
                    continue;
                needles.Add("guid: " + g);
            }
            else if (!string.IsNullOrEmpty(t.scenePath))
            {
                string[] seg = t.scenePath.Split('/');
                needles.Add("m_Name: " + seg[0] + "\n");
                needles.Add("m_Name: " + seg[seg.Length - 1] + "\n");
                if (t.parts != null)
                    needles.AddRange(t.parts.Select(x => "m_Name: " + x + "\n"));
            }
            else
                continue;
            string[] found = sceneTexts.Where(kv => needles.All(n => kv.Value.Contains(n))).Select(kv => kv.Key).OrderBy(x => x).ToArray();
            result[t.Id] = found;
        }
        return result;
    }

    static readonly Dictionary<Type, MonoScript> scriptCache = new();
    static MonoScript FindScript(Type type)
    {
        if (scriptCache.TryGetValue(type, out MonoScript m))
            return m;
        foreach (string g in AssetDatabase.FindAssets($"{type.Name} t:MonoScript"))
        {
            var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g));
            if (ms != null && ms.GetClass() == type)
            {
                m = ms;
                break;
            }
        }
        scriptCache[type] = m;
        return m;
    }

    Texture2D GetPreview(Target target, string file)
    {
        string key = $"{target.Id}/{file}";
        if (previews.TryGetValue(key, out Texture2D tex) && tex != null)
            return tex;
        string png = Path.Combine(PREVIEW_DIR, target.Id, file + ".png");
        if (!File.Exists(png))
            return null;
        tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(png));
        previews[key] = tex;
        return tex;
    }

    void RefreshPreviews(Target target)
    {
        foreach (var (file, _) in target.candidates)
        {
            string key = $"{target.Id}/{file}";
            if (previews.TryGetValue(key, out Texture2D old) && old != null)
                DestroyImmediate(old);
            previews.Remove(key);
        }
        RenderPreviews(target);
        Repaint();
    }

    // 후보마다 미리보기 PNG (Library/UiPicker/{타입}/{후보}.png). 반환 = 만든 파일들
    public static List<string> RenderPreviews(Target target)
    {
        var files = new List<string>();
        string dir = Path.Combine(PREVIEW_DIR, target.Id);
        Directory.CreateDirectory(dir);
        foreach (var (file, _) in target.candidates)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{target.folder}/{file}.prefab");
            if (prefab == null)
                continue;
            Texture2D tex = target.world
                ? RenderWorldPrefab(prefab, PREVIEW_W * 2, PREVIEW_H * 2, target.worldViewSize, target.fillSample)
                : RenderPrefab(prefab, PREVIEW_W * 2, PREVIEW_H * 2, target.fillSample);
            string png = Path.Combine(dir, file + ".png");
            File.WriteAllBytes(png, tex.EncodeToPNG());
            DestroyImmediate(tex);
            files.Add(Path.GetFullPath(png));
        }
        return files;
    }

    // (2026-12-12) 월드 그림 후보: 미리보기 씬 원점에 놓고 직교 카메라로 찍음 (fill이 배경·예시 오브젝트를 같은 씬에 추가해도 됨)
    public static Texture2D RenderWorldPrefab(GameObject prefab, int w, int h, float viewSize, Action<GameObject> fill)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        try
        {
            var camGo = new GameObject("PreviewCam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true;
            cam.orthographicSize = viewSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.2f, 0.26f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.targetTexture = rt;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.SetActive(true);
            try { fill?.Invoke(go); }
            catch (Exception e) { Debug.LogWarning($"[UiPicker] 예시 데이터 채우기 실패 ({prefab.name}): {e.Message}"); }
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            rt.Release();
            DestroyImmediate(rt);
        }
    }

    // 미리보기 씬(로비 씬과 별개)에 후보를 놓고 카메라로 찍음
    public static Texture2D RenderPrefab(GameObject prefab, int w, int h, Action<GameObject> fill)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        try
        {
            var camGo = new GameObject("PreviewCam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.2f, 0.26f, 1f); // 로비 배경 대신
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.targetTexture = rt;

            GameObject go;
            Canvas canvas;
            if (prefab.GetComponent<Canvas>() != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                canvas = go.GetComponent<Canvas>();
            }
            else
            {
                // (2026-12-11) 부분 후보: 1242x2208 캔버스 + 화면 전체 Panel 아래에 놓음 (fill이 부모에 배경을 그려도 됨)
                var canvasGo = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvasGo.layer = 5;
                SceneManager.MoveGameObjectToScene(canvasGo, scene);
                var cs = canvasGo.GetComponent<CanvasScaler>();
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1242, 2208);
                cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                var panel = new GameObject("Panel", typeof(RectTransform));
                panel.layer = 5;
                var prt = (RectTransform)panel.transform;
                prt.SetParent(canvasGo.transform, false);
                prt.anchorMin = Vector2.zero;
                prt.anchorMax = Vector2.one;
                prt.offsetMin = prt.offsetMax = Vector2.zero;
                go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, panel.transform);
                canvas = canvasGo.GetComponent<Canvas>();
            }
            go.SetActive(true);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
                typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(scaler, null);

            try { fill?.Invoke(go); }
            catch (Exception e) { Debug.LogWarning($"[UiPicker] 예시 데이터 채우기 실패 ({prefab.name}): {e.Message}"); }

            GameObject all = canvas.gameObject;
            foreach (ThumColorBackdrop b in all.GetComponentsInChildren<ThumColorBackdrop>(true))
                b.Refresh();
            for (int pass = 0; pass < 3; pass++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var lg in all.GetComponentsInChildren<LayoutGroup>(true))
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lg.transform);
                foreach (TMP_Text t in all.GetComponentsInChildren<TMP_Text>(true))
                    t.ForceMeshUpdate(true, true);
            }
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            rt.Release();
            DestroyImmediate(rt);
        }
    }

    // 열린 씬의 창을 후보 복사본으로 교체
    public static void ApplyToScene(Target target, string file)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{target.folder}/{file}.prefab");
        GameObject oldGo = FindInScene(target);
        if (prefab == null || oldGo == null)
        {
            Debug.LogWarning($"[UiPicker] {(prefab == null ? "후보 프리팹" : $"열린 씬의 {(target.componentType != null ? target.componentType.Name : target.scenePath)}")} 없음");
            return;
        }
        if (target.parts != null)
        {
            ApplyParts(target, file, prefab, oldGo);
            return;
        }
        Transform parent = oldGo.transform.parent;
        int sibling = oldGo.transform.GetSiblingIndex();
        bool active = oldGo.activeSelf;
        string name = oldGo.name;
        Scene scene = oldGo.scene;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(go, $"UI Picker {file}");
        if (parent != null)
            go.transform.SetParent(parent, false);
        go.transform.SetSiblingIndex(sibling);
        go.name = name;
        go.SetActive(active);
        if (oldGo.GetComponent<WideScreenCanvas>() != null && go.GetComponent<WideScreenCanvas>() == null)
            go.AddComponent<WideScreenCanvas>(); // (2026-12-27) 넓은 화면 9:16 대응 이어받기
        int remapped = RemapExternalReferences(oldGo, go, out List<string> missing);
        int kept = KeepOutgoingReferences(oldGo, go);
        Undo.DestroyObjectImmediate(oldGo);
        if (remapped > 0)
            Debug.Log($"[UiPicker] 밖에서 연결된 참조 {remapped}개를 새 오브젝트로 옮김");
        if (kept > 0)
            Debug.Log($"[UiPicker] 안에서 밖을 가리키던 연결 {kept}개를 새 후보에 그대로 이어 줌");
        foreach (string m in missing)
            Debug.LogWarning($"[UiPicker] 새 후보에 같은 오브젝트가 없어 연결이 끊김: {m}");

        EditorPrefs.SetString(PrefKey(target), file);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Debug.Log($"[UiPicker] {name} ← {file} 적용 (씬 저장은 직접)");
    }

    // (2026-12-11) 여러 형제 교체(Target.parts): 후보 루트(빈 판) 아래 parts 이름 자식을 씬 부모로 옮기고 같은 이름의 기존 자식을 교체
    //   순서 = parts 순서대로, 기존 것 중 가장 앞 자리부터 (뒤에 그릴 것을 parts 뒤쪽에). 켜짐 = 기존 것 그대로 (씬에 없던 이름은 후보 그대로)
    //   후보에 없는 이름은 씬의 기존 것 유지
    static void ApplyParts(Target target, string file, GameObject prefab, GameObject parentGo)
    {
        Transform parent = parentGo.transform;
        Scene scene = parentGo.scene;
        var holder = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(holder, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(holder, $"UI Picker {file}");
        holder.transform.SetParent(parent, false); // 부모를 꽉 채우므로 자식을 옮겨도 위치가 그대로

        var pairs = new List<(GameObject oldRoot, GameObject newRoot)>();
        GameObject first = null;
        int index = target.parts.Select(p => parent.Find(p)).Where(t => t != null).Select(t => t.GetSiblingIndex())
            .DefaultIfEmpty(parent.childCount).Min();
        foreach (string part in target.parts)
        {
            Transform newT = holder.transform.Find(part);
            Transform oldT = parent.Find(part);
            if (newT == null)
            {
                Debug.LogWarning($"[UiPicker] 후보 {file}에 {part} 없음 → 씬의 기존 것 유지");
                continue;
            }
            Undo.SetTransformParent(newT, parent, $"UI Picker {file}");
            newT.SetSiblingIndex(Mathf.Clamp(index++, 0, parent.childCount - 1));
            if (oldT != null)
            {
                newT.gameObject.SetActive(oldT.gameObject.activeSelf);
                pairs.Add((oldT.gameObject, newT.gameObject));
            }
            if (first == null)
                first = newT.gameObject;
        }
        int remapped = RemapExternalReferences(pairs, out List<string> missing);
        var olds = pairs.Select(p => p.oldRoot).ToList();
        int kept = pairs.Sum(p => KeepOutgoingReferences(p.oldRoot, p.newRoot, olds));
        foreach (GameObject old in olds)
            Undo.DestroyObjectImmediate(old);
        Undo.DestroyObjectImmediate(holder);
        if (remapped > 0)
            Debug.Log($"[UiPicker] 밖에서 연결된 참조 {remapped}개를 새 오브젝트로 옮김");
        if (kept > 0)
            Debug.Log($"[UiPicker] 안에서 밖을 가리키던 연결 {kept}개를 새 후보에 그대로 이어 줌");
        foreach (string m in missing)
            Debug.LogWarning($"[UiPicker] 새 후보에 같은 오브젝트가 없어 연결이 끊김: {m}");

        EditorPrefs.SetString(PrefKey(target), file);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = first;
        Debug.Log($"[UiPicker] {string.Join(", ", target.parts)} ← {file} 적용 (씬 저장은 직접)");
    }

    // 교체할 씬 오브젝트: componentType = 그 컴포넌트, scenePath = 경로 끝부분이 같은 오브젝트 (열린 씬 전부, 꺼진 것 포함)
    public static GameObject FindInScene(Target target)
    {
        if (target.componentType != null)
        {
            var c = Resources.FindObjectsOfTypeAll(target.componentType).OfType<Component>()
                .Where(x => x.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(x))
                .OrderBy(x => IsPreferred(x.gameObject.scene) ? 0 : 1)
                .FirstOrDefault();
            return c != null ? c.gameObject : null;
        }
        var order = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
            .OrderBy(sc => IsPreferred(sc) ? 0 : 1).ToList();
        foreach (Scene s in order)
        {
            if (!s.isLoaded)
                continue;
            foreach (GameObject root in s.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    string path = PathOf(t, null);
                    if (path == target.scenePath || path.EndsWith("/" + target.scenePath))
                        return t.gameObject;
                }
        }
        return null;
    }

    static bool IsPreferred(Scene s) => PreferScenes != null && PreferScenes.Contains(s.name);

    static string PathOf(Transform t, Transform root)
    {
        if (t == root)
            return "";
        string path = t.name;
        while (t.parent != null && t.parent != root)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    // (2026-12-11) 교체 전 오브젝트를 가리키던 씬의 다른 컴포넌트 필드(예: GameCanvas.expBar)를 새 오브젝트로 옮김
    //   같은 상대 경로 + 같은 타입 → 없으면 새 후보 안에 그 타입이 하나뿐이면 그것. 못 찾으면 missing에 적음
    static int RemapExternalReferences(GameObject oldRoot, GameObject newRoot, out List<string> missing)
        => RemapExternalReferences(new List<(GameObject, GameObject)> { (oldRoot, newRoot) }, out missing);

    // (2026-12-11) 여러 쌍을 한 번에 (parts 교체): 교체되는 예전 것·새 것 안의 컴포넌트는 건너뜀
    static int RemapExternalReferences(List<(GameObject oldRoot, GameObject newRoot)> pairs, out List<string> missing)
    {
        missing = new List<string>();
        var inside = new Dictionary<UnityEngine.Object, int>(); // 예전 쪽 오브젝트 → 쌍 번호
        for (int i = 0; i < pairs.Count; i++)
            foreach (Transform t in pairs[i].oldRoot.GetComponentsInChildren<Transform>(true))
            {
                inside[t.gameObject] = i;
                foreach (Component c in t.GetComponents<Component>())
                    if (c != null)
                        inside[c] = i;
            }
        if (pairs.Count == 0)
            return 0;
        int count = 0;
        foreach (GameObject root in pairs[0].oldRoot.scene.GetRootGameObjects())
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || inside.ContainsKey(c) || pairs.Any(p => c.transform.IsChildOf(p.newRoot.transform)))
                    continue;
                var so = new SerializedObject(c);
                SerializedProperty it = so.GetIterator();
                bool changed = false;
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null
                        || !inside.TryGetValue(it.objectReferenceValue, out int pi))
                        continue;
                    UnityEngine.Object mapped = MapObject(it.objectReferenceValue, pairs[pi].oldRoot, pairs[pi].newRoot);
                    string label = $"{c.gameObject.name}.{c.GetType().Name}.{it.propertyPath} → {it.objectReferenceValue.name}";
                    if (mapped == null)
                    {
                        missing.Add(label);
                        continue;
                    }
                    it.objectReferenceValue = mapped;
                    changed = true;
                    count++;
                }
                if (changed)
                {
                    Undo.RecordObject(c, "UI Picker remap");
                    so.ApplyModifiedProperties();
                }
            }
        return count;
    }

    // (2026-12-11) 안→밖 연결 유지: 새 후보의 컴포넌트(예전과 같은 경로·타입) 참조가 비어 있고, 예전 것은 교체 부분 밖을 가리켰으면 복사
    //   예: HeroSkillHud.tooltipRoot → 형제 SkillTooltip (후보 프리팹 안에서는 연결할 수 없음)
    static int KeepOutgoingReferences(GameObject oldRoot, GameObject newRoot, List<GameObject> alsoReplaced = null)
    {
        int count = 0;
        foreach (Component oldC in oldRoot.GetComponentsInChildren<Component>(true))
        {
            if (oldC == null || oldC is Transform)
                continue;
            Transform same = oldC.gameObject == oldRoot ? newRoot.transform : newRoot.transform.Find(PathOf(oldC.transform, oldRoot.transform));
            if (same == null)
                continue;
            Component newC = same.GetComponent(oldC.GetType());
            if (newC == null)
                continue;
            var oldSo = new SerializedObject(oldC);
            var newSo = new SerializedObject(newC);
            SerializedProperty it = oldSo.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null || it.name == "m_Script")
                    continue;
                UnityEngine.Object o = it.objectReferenceValue;
                GameObject target = o is GameObject g ? g : o is Component c ? c.gameObject : null;
                if (target == null || !target.scene.IsValid() || target.transform.IsChildOf(oldRoot.transform)
                    || (alsoReplaced != null && alsoReplaced.Any(r => target.transform.IsChildOf(r.transform))))
                    continue; // 에셋 참조·교체 부분 안 참조(함께 교체되는 형제 포함)는 건너뜀
                SerializedProperty np = newSo.FindProperty(it.propertyPath);
                if (np == null || np.propertyType != SerializedPropertyType.ObjectReference || np.objectReferenceValue != null)
                    continue;
                np.objectReferenceValue = o;
                changed = true;
                count++;
            }
            if (changed)
                newSo.ApplyModifiedPropertiesWithoutUndo();
        }
        return count;
    }

    static UnityEngine.Object MapObject(UnityEngine.Object o, GameObject oldRoot, GameObject newRoot)
    {
        GameObject oldGo = o is GameObject g ? g : ((Component)o).gameObject;
        Type type = o is GameObject ? null : o.GetType();
        Transform same = oldGo == oldRoot ? newRoot.transform : newRoot.transform.Find(PathOf(oldGo.transform, oldRoot.transform));
        if (same != null)
        {
            if (type == null)
                return same.gameObject;
            Component c = same.GetComponent(type);
            if (c != null)
                return c;
        }
        if (type == null)
            return null;
        Component[] all = newRoot.GetComponentsInChildren(type, true);
        return all.Length == 1 ? all[0] : null;
    }

    public static Target FindTarget(Type type) => TARGETS.FirstOrDefault(t => t.componentType == type);
}
