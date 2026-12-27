using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-26 사용자) 튜토리얼을 한 창에서 테스트·수정 (Tools/Tutorial/튜토리얼 창)
// - [▶ 처음부터] / 단계마다 [▶ 여기부터]: 앞 단계를 자동으로 넘기고 그 단계부터 직접 해 봄 (TutorialTestRunner)
// - 단계를 펼치면 문구(6개 언어)·칸·카드·대상을 바로 수정 → 프리팹·Translate.csv에 저장. 플레이 중에 고친 것도 남음
// - 플레이 중 [↻ 다시]: 게임은 그대로 두고 고친 내용으로 그 단계부터 다시
public class TutorialWindow : EditorWindow
{
    static readonly (TutorialType type, string label, string prefabName, string when)[] TUTORIALS =
    {
        (TutorialType.FirstPlay, "첫 플레이", "FirstPlayTutorial", "처음 실행한 유저가 로비 대신 바로 들어가는 판"),
        (TutorialType.Rune, "룬", "RuneTutorial", "룬 선택 창이 처음 열릴 때 (지금은 꺼 둠 → 게임에선 안 나옴, 이 창에서만)"),
        (TutorialType.Elite, "엘리트", "EliteTutorial", "엘리트 wave가 처음 시작될 때"),
        (TutorialType.Skill, "스킬", "SkillTutorial", "용사가 첫 스킬을 얻은 뒤 wave가 시작될 때"),
    };

    static readonly Dictionary<Type, string> STEP_LABELS = new()
    {
        { typeof(DialogueTutorialStep), "대화" },
        { typeof(FocusTutorialStep), "포커스 안내" },
        { typeof(WaitTutorialStep), "시간 대기" },
        { typeof(WaitFadeEndTutorialStep), "페이드 끝 대기" },
        { typeof(StartWaveTutorialStep), "게임 시작" },
        { typeof(SetActiveTutorialStep), "오브젝트 켜기·끄기" },
        { typeof(SetSlimeTileTutorialStep), "슬라임 위치 지정" },
        { typeof(MoveSlimeTutorialStep), "슬라임 드래그" },
        { typeof(MoveMinionTutorialStep), "미니언 드래그" },
        { typeof(SpawnMinionTutorialStep), "미니언 소환" },
        { typeof(MergeMinionTutorialStep), "미니언 합성" },
        { typeof(SetOfferCardsTutorialStep), "카드 지정" },
        { typeof(ClickCardInfoTutorialStep), "카드 정보 보기" },
        { typeof(PlaceOfferCardTutorialStep), "카드 드래그" },
        { typeof(PressNextWaveTutorialStep), "Start 버튼 누르기" },
        { typeof(WaitWaveStartTutorialStep), "wave 시작 대기" },
        { typeof(WaitBreakTimeTutorialStep), "브레이크타임 대기" },
        { typeof(BuyExpTutorialStep), "경험치 구매" },
        { typeof(WaitLevelUpTutorialStep), "레벨업 창 대기" },
        { typeof(PressSpeedUpTutorialStep), "배속 버튼 누르기" },
        { typeof(WaitRuneSelectTutorialStep), "룬 선택 대기" },
        { typeof(HoldSkillInfoTutorialStep), "스킬 꾹 누르기" },
    };

    // 씬 오브젝트 이름·경로를 적는 필드 → [선택한 것] 버튼
    static readonly string[] SCENE_NAME_FIELDS = { "targetName", "extraTargetName", "fingerTargetName" };
    const int GRID = 6;

    [SerializeField] int tab;
    [SerializeField] int openStep = -1;
    [SerializeField] bool showLanguages;
    [SerializeField] bool followPlay = true;
    Vector2 scroll;

    GameObject prefab;
    readonly List<TutorialStep> steps = new();
    bool needSave;
    double lastEditTime;
    int lastPlayingStep = -1;
    string[] minionKeys;
    readonly Dictionary<string, string[]> textEdits = new(); // 저장 안 한 번역 문구
    readonly Dictionary<string, string> newKeys = new();     // 새로 만들 번역 key 이름 (필드별)
    string textError;
    GUIStyle summaryStyle;

    TutorialType CurType => TUTORIALS[tab].type;
    string PrefabPath => $"{TutorialEditorMenu.TUTORIAL_PREFAB_DIR}/{TUTORIALS[tab].prefabName}.prefab";

    [MenuItem("Tools/Tutorial/튜토리얼 창", priority = -100)]
    static void Open() => GetWindow<TutorialWindow>("튜토리얼");

    void OnEnable()
    {
        minSize = new Vector2(420, 300);
        Load();
        Undo.undoRedoPerformed += OnUndo;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndo;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        SavePrefab();
    }

    void OnFocus()
    {
        TutorialTextTable.Reload(); // CSV를 다른 곳에서 고쳤을 수 있음
        RefreshSteps();
    }

    void OnProjectChange() => RefreshSteps();

    void OnUndo()
    {
        MarkEdited();
        Repaint();
    }

    void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
            SavePrefab();
        lastPlayingStep = -1;
    }

    // 플레이 중 지금 단계 표시 + 입력이 멈추면 프리팹 저장
    void OnInspectorUpdate()
    {
        if (needSave && !EditorGUIUtility.editingTextField && EditorApplication.timeSinceStartup - lastEditTime > 0.5)
            SavePrefab();
        if (!Application.isPlaying)
            return;
        int playing = PlayingStep;
        if (playing != lastPlayingStep)
        {
            lastPlayingStep = playing;
            if (followPlay && playing >= 0 && TutorialTestRunner.TargetStep <= 0 && !EditorGUIUtility.editingTextField)
                openStep = playing;
        }
        Repaint();
    }

    int PlayingStep
    {
        get
        {
            Tutorial t = TutorialTestRunner.Current;
            return t != null && t.tutorialType == CurType ? t.StepIdx : -1;
        }
    }

    #region 프리팹 읽기·저장
    void Load()
    {
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        RefreshSteps();
    }

    void RefreshSteps()
    {
        if (prefab == null)
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        steps.Clear();
        if (prefab != null)
            prefab.GetComponentsInChildren(true, steps); // Tutorial.Awake와 같은 순서
        minionKeys = null;
    }

    void MarkEdited()
    {
        needSave = true;
        lastEditTime = EditorApplication.timeSinceStartup;
    }

    void SavePrefab()
    {
        if (!needSave || prefab == null)
            return;
        needSave = false;
        PrefabUtility.SavePrefabAsset(prefab);
    }

    // 단계 추가·삭제·순서 변경. edit(단계들, 단계 부모)
    void EditStructure(Action<List<TutorialStep>, Transform> edit)
    {
        SavePrefab();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var list = root.GetComponentsInChildren<TutorialStep>(true).ToList();
            Transform parent = list.Count > 0 ? list[0].transform.parent : root.transform.Find("Steps");
            edit(list, parent != null ? parent : root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        prefab = null;
        RefreshSteps();
        Repaint();
    }

    void ShowAddMenu(int afterIdx)
    {
        var menu = new GenericMenu();
        foreach (Type type in TypeCache.GetTypesDerivedFrom<TutorialStep>().Where(t => !t.IsAbstract).OrderBy(LabelOf))
        {
            Type t = type;
            menu.AddItem(new GUIContent(LabelOf(t)), false, () =>
            {
                EditStructure((list, parent) =>
                {
                    var go = new GameObject(LabelOf(t));
                    go.transform.SetParent(parent, false);
                    if (afterIdx >= 0 && afterIdx < list.Count)
                        go.transform.SetSiblingIndex(list[afterIdx].transform.GetSiblingIndex() + 1);
                    go.AddComponent(t);
                });
                openStep = afterIdx + 1;
            });
        }
        menu.ShowAsContext();
    }

    void MoveStep(int idx, int dir)
    {
        EditStructure((list, _) =>
        {
            int target = list[idx + dir].transform.GetSiblingIndex();
            list[idx].transform.SetSiblingIndex(target);
        });
        if (openStep == idx)
            openStep = idx + dir;
        else if (openStep == idx + dir)
            openStep = idx;
    }

    void DuplicateStep(int idx)
    {
        EditStructure((list, parent) =>
        {
            GameObject copy = Instantiate(list[idx].gameObject, parent);
            copy.name = list[idx].name + " 복사";
            copy.transform.SetSiblingIndex(list[idx].transform.GetSiblingIndex() + 1);
        });
        openStep = idx + 1;
    }

    void DeleteStep(int idx)
    {
        if (!EditorUtility.DisplayDialog("단계 삭제", $"'{steps[idx].name}' 단계를 삭제할까요?\n(되돌리기 안 됨)", "삭제", "취소"))
            return;
        EditStructure((list, _) => DestroyImmediate(list[idx].gameObject));
        openStep = -1;
    }
    #endregion

    #region 화면
    void OnGUI()
    {
        summaryStyle ??= new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };

        int newTab = GUILayout.Toolbar(tab, TUTORIALS.Select(t => t.label).ToArray(), GUILayout.Height(24));
        if (newTab != tab)
        {
            SavePrefab();
            GUI.FocusControl(null);
            tab = newTab;
            openStep = -1;
            prefab = null;
            Load();
        }
        EditorGUILayout.LabelField("나오는 때: " + TUTORIALS[tab].when, EditorStyles.miniLabel);

        DrawPlayBar();
        DrawStatus();
        if (prefab == null)
        {
            EditorGUILayout.HelpBox($"프리팹이 없습니다: {PrefabPath}", MessageType.Error);
            return;
        }
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        bool locked = stage != null && stage.assetPath == PrefabPath;
        if (locked)
            EditorGUILayout.HelpBox("이 프리팹이 프리팹 편집 화면에 열려 있어서 여기서는 수정할 수 없습니다. 편집 화면을 닫아 주세요.", MessageType.Warning);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < steps.Count; i++)
            if (steps[i] != null)
                DrawStep(i, locked);
        using (new EditorGUI.DisabledScope(locked))
            if (GUILayout.Button("+ 단계 추가 (맨 뒤)"))
                ShowAddMenu(steps.Count - 1);
        EditorGUILayout.EndScrollView();
    }

    void DrawPlayBar()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("▶ 처음부터", GUILayout.Height(28)))
                Play(0);
            using (new EditorGUI.DisabledScope(PlayingStep < 0))
            {
                if (GUILayout.Button(new GUIContent("⏭ 단계 넘기기", "지금 단계의 조작을 대신 하고 다음 단계로"), GUILayout.Height(28)))
                    TutorialTestRunner.SkipCurrent();
            }
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
                if (GUILayout.Button("■ 플레이 끝내기", GUILayout.Height(28)))
                    EditorApplication.isPlaying = false;
            if (GUILayout.Button(new GUIContent("프리팹 열기", "대화창·손가락 모양은 프리팹에서 수정"), GUILayout.Height(28)))
            {
                SavePrefab();
                AssetDatabase.OpenAsset(prefab);
                GUIUtility.ExitGUI();
            }
        }

        if (!Application.isPlaying)
            return;
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("화면 언어", GUILayout.Width(55));
            LanguageType[] langs = TranslateManager.SUPPORTED;
            for (int i = 0; i < langs.Length; i++)
                if (GUILayout.Button(TranslateManager.GetTitle(langs[i]), EditorStyles.miniButton))
                    ChangeLanguage(langs[i]);
            followPlay = GUILayout.Toggle(followPlay, new GUIContent("진행 단계 펼치기", "플레이가 넘어갈 때마다 지금 단계를 펼침"), GUILayout.Width(115));
        }
        int playing = PlayingStep;
        string state = TutorialTestRunner.TargetStep > 0 ? $"자동 진행 중 → {TutorialTestRunner.TargetStep + 1}번째 단계까지"
            : playing >= 0 ? $"진행 중: {playing + 1} / {steps.Count}"
            : TutorialManager.forcedTypeDone ? "튜토리얼이 끝났습니다"
            : TutorialTestRunner.IsActive ? "튜토리얼 시작 준비 중..."
            : "일반 플레이 중 (▶를 누르면 튜토리얼 판으로 다시 시작)";
        EditorGUILayout.HelpBox(state, MessageType.None);
    }

    // 저장하지 않고 이번 플레이에서만 바꿈. 떠 있는 튜토리얼 글씨는 그 단계를 다시 해야 바뀜
    void ChangeLanguage(LanguageType language)
    {
        TranslateManager.ChangeLanguage(language, false);
        int playing = PlayingStep;
        if (playing >= 0)
            TutorialTestRunner.ReplayFrom(CurType, playing);
    }

    void DrawStatus()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            bool completed = TutorialManager.IsCompleted(CurType);
            bool now = EditorGUILayout.ToggleLeft(new GUIContent("이미 본 것으로 기록", "일반 플레이에서 이 튜토리얼이 나올지. 이 창의 ▶는 기록과 상관없이 나오고 기록을 바꾸지 않음"), completed, GUILayout.Width(150));
            if (now != completed)
                TutorialManager.SetCompleted(CurType, now);
            BuildSetting setting = BuildSetting.Instance;
            if (setting != null)
            {
                bool skip = EditorGUILayout.ToggleLeft(new GUIContent("일반 플레이에서 튜토리얼 끄기", "BuildSetting.skipTutorial (테스트 모드일 때만). 이 창의 ▶에는 영향 없음"), setting.skipTutorial);
                if (skip != setting.skipTutorial)
                {
                    setting.skipTutorial = skip;
                    EditorUtility.SetDirty(setting);
                    AssetDatabase.SaveAssetIfDirty(setting);
                }
            }
        }
        if (!string.IsNullOrEmpty(textError))
            EditorGUILayout.HelpBox(textError, MessageType.Error);
    }

    void Play(int step)
    {
        GUI.FocusControl(null);
        SavePrefab();
        TutorialTestRunner.Play(CurType, step);
    }

    void DrawStep(int idx, bool locked)
    {
        TutorialStep step = steps[idx];
        bool isPlayingStep = idx == PlayingStep;
        Color prevColor = GUI.backgroundColor;
        if (isPlayingStep)
            GUI.backgroundColor = new Color(0.45f, 1f, 0.55f);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            GUI.backgroundColor = prevColor;
            using (new EditorGUILayout.HorizontalScope())
            {
                bool open = EditorGUILayout.Foldout(openStep == idx, $"{(isPlayingStep ? "● " : "")}{idx + 1}. [{LabelOf(step.GetType())}] {step.name}", true);
                if (open != (openStep == idx))
                {
                    GUI.FocusControl(null);
                    openStep = open ? idx : -1;
                }
                if (GUILayout.Button(new GUIContent("▶ 여기부터", "새 판에서 앞 단계를 자동으로 넘기고 이 단계부터"), EditorStyles.miniButton, GUILayout.Width(72)))
                    Play(idx);
                using (new EditorGUI.DisabledScope(!Application.isPlaying))
                    if (GUILayout.Button(new GUIContent("↻ 다시", "게임은 그대로 두고, 고친 내용으로 이 단계부터 다시 (앞 단계의 결과가 필요하면 ▶ 여기부터)"), EditorStyles.miniButton, GUILayout.Width(50)))
                    {
                        GUI.FocusControl(null);
                        SavePrefab();
                        TutorialTestRunner.ReplayFrom(CurType, idx);
                    }
            }
            string summary = Summary(step);
            if (openStep != idx)
            {
                if (summary.Length > 0)
                    EditorGUILayout.LabelField(summary, summaryStyle);
                return;
            }
            using (new EditorGUI.DisabledScope(locked))
            {
                DrawStepFields(step);
                DrawStepButtons(idx);
            }
        }
    }

    void DrawStepButtons(int idx)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(idx == 0))
                if (GUILayout.Button("▲ 위로", EditorStyles.miniButton))
                    Later(() => MoveStep(idx, -1));
            using (new EditorGUI.DisabledScope(idx >= steps.Count - 1))
                if (GUILayout.Button("▼ 아래로", EditorStyles.miniButton))
                    Later(() => MoveStep(idx, 1));
            if (GUILayout.Button("복사", EditorStyles.miniButton))
                Later(() => DuplicateStep(idx));
            if (GUILayout.Button("+ 뒤에 추가", EditorStyles.miniButton))
                ShowAddMenu(idx);
            if (GUILayout.Button("삭제", EditorStyles.miniButton))
                Later(() => DeleteStep(idx));
        }
    }

    // 그리는 도중에 단계 목록이 바뀌지 않게 다음 틱에
    static void Later(Action action)
    {
        GUI.FocusControl(null);
        EditorApplication.delayCall += () => action();
    }

    static string LabelOf(Type type) => STEP_LABELS.TryGetValue(type, out string label) ? label : type.Name.Replace("TutorialStep", "");

    // 접힌 단계에 보이는 글: 안내·대사의 한국어
    static string Summary(TutorialStep step)
    {
        var texts = new List<string>();
        if (!string.IsNullOrEmpty(step.hint))
            texts.Add(step.hint);
        if (step is WaitLevelUpTutorialStep levelUp)
            texts.Add(levelUp.heroHint);
        if (step is DialogueTutorialStep d && d.lines != null)
            texts.AddRange(d.lines);
        return string.Join("\n", texts.Where(t => !string.IsNullOrEmpty(t)).Select(t => "“" + (TutorialTextTable.Get(t)?[0] ?? t) + "”"));
    }
    #endregion

    #region 단계 값 수정
    void DrawStepFields(TutorialStep step)
    {
        var go = new SerializedObject(step.gameObject);
        EditorGUILayout.PropertyField(go.FindProperty("m_Name"), new GUIContent("단계 이름"));
        if (go.ApplyModifiedProperties())
            MarkEdited();

        var so = new SerializedObject(step);
        SerializedProperty p = so.GetIterator();
        for (bool enter = true; p.NextVisible(enter); enter = false)
        {
            if (p.name == "m_Script")
                continue;
            DrawField(p.Copy());
        }
        if (so.ApplyModifiedProperties())
            MarkEdited();
    }

    void DrawField(SerializedProperty p)
    {
        if (p.name == "hint")
        {
            DrawText(p, "안내 글");
            return;
        }
        if (p.name == "heroHint")
        {
            DrawText(p, "용사 선택 안내");
            return;
        }
        if (p.name == "lines" && p.isArray)
        {
            for (int i = 0; i < p.arraySize; i++)
                if (DrawText(p.GetArrayElementAtIndex(i), $"대사 {i + 1}", true))
                {
                    p.DeleteArrayElementAtIndex(i);
                    break;
                }
            if (GUILayout.Button("+ 대사 추가", EditorStyles.miniButton))
            {
                p.arraySize++;
                p.GetArrayElementAtIndex(p.arraySize - 1).stringValue = "";
            }
            return;
        }
        if (p.name == "minionKey")
        {
            MinionPopup(p, "미니언");
            return;
        }
        if (p.name == "minionKeys" && p.isArray)
        {
            for (int i = 0; i < p.arraySize; i++)
                MinionPopup(p.GetArrayElementAtIndex(i), $"카드 {i + 1}");
            return;
        }
        if (p.propertyType == SerializedPropertyType.Vector2Int && p.name.EndsWith("ileIndex"))
        {
            DrawTileGrid(p);
            return;
        }
        EditorGUILayout.PropertyField(p, true);
        if (SCENE_NAME_FIELDS.Contains(p.name))
        {
            Transform selected = Selection.activeTransform;
            using (new EditorGUI.DisabledScope(selected == null))
                if (GUILayout.Button(selected == null ? "Hierarchy에서 오브젝트를 고르면 경로를 넣을 수 있음" : $"↑ 선택한 오브젝트로: {ScenePath(selected)}", EditorStyles.miniButton))
                    p.stringValue = ScenePath(selected);
        }
    }

    static string ScenePath(Transform tr)
    {
        string path = tr.name;
        for (Transform t = tr.parent; t != null; t = t.parent)
            path = t.name + "/" + path;
        return path;
    }

    void MinionPopup(SerializedProperty p, string label)
    {
        minionKeys ??= AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null && !string.IsNullOrEmpty(d.key)).Select(d => d.key).Distinct().OrderBy(k => k).ToArray();
        int idx = Array.IndexOf(minionKeys, p.stringValue);
        string[] labels = minionKeys.Select(k => TutorialTextTable.Get($"Minion.{k}") is { } t ? $"{t[0]} ({k})" : k).ToArray();
        int picked = EditorGUILayout.Popup(label, idx, labels);
        if (picked != idx && picked >= 0)
            p.stringValue = minionKeys[picked];
        if (idx < 0)
            EditorGUILayout.HelpBox($"없는 미니언 key: {p.stringValue}", MessageType.Error);
    }

    // 6*6 칸을 눌러서 고르기
    void DrawTileGrid(SerializedProperty p)
    {
        Vector2Int cur = p.vector2IntValue;
        EditorGUILayout.LabelField($"{p.displayName}: ({cur.x}, {cur.y})   ■ = 튜토리얼 때 막힌 칸");
        Color prev = GUI.backgroundColor;
        for (int y = 0; y < GRID; y++)
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                for (int x = 0; x < GRID; x++)
                {
                    var index = new Vector2Int(x, y);
                    bool blocked = TileManager.TUTORIAL_BLOCKED_TILES.Contains(index);
                    GUI.backgroundColor = index == cur ? Color.cyan : blocked ? Color.gray : prev;
                    if (GUILayout.Button(blocked ? "■" : $"{x},{y}", EditorStyles.miniButton, GUILayout.Width(36), GUILayout.Height(22)))
                        p.vector2IntValue = index;
                }
            }
        GUI.backgroundColor = prev;
    }

    // 글씨 칸 하나: key가 번역표에 있으면 6개 언어를 바로 수정. 반환 = [삭제]를 눌렀는지
    bool DrawText(SerializedProperty p, string label, bool canRemove = false)
    {
        bool remove = false;
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                p.stringValue = EditorGUILayout.TextField(new GUIContent(label, "번역 key 또는 글씨. 비우면 안 보임"), p.stringValue);
                if (canRemove && GUILayout.Button("삭제", EditorStyles.miniButton, GUILayout.Width(40)))
                    remove = true;
            }
            string key = p.stringValue;
            if (string.IsNullOrEmpty(key))
                return remove;
            string[] saved = TutorialTextTable.Get(key);
            if (saved == null)
                DrawNewKey(p);
            else
                DrawTranslations(key, saved);
        }
        return remove;
    }

    void DrawTranslations(string key, string[] saved)
    {
        string[] values = textEdits.TryGetValue(key, out string[] edit) ? edit : saved;
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0 && !showLanguages)
                break;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(TutorialTextTable.LABELS[i], GUILayout.Width(65));
                string v = EditorGUILayout.TextArea(values[i], EditorStyles.textArea);
                if (v != values[i])
                {
                    if (edit == null)
                        textEdits[key] = values = edit = (string[])saved.Clone();
                    values[i] = v;
                }
            }
        }
        showLanguages = EditorGUILayout.Foldout(showLanguages, "다른 언어", true);
        if (values.Any(string.IsNullOrWhiteSpace))
            EditorGUILayout.HelpBox("비어 있는 언어가 있습니다.", MessageType.Warning);
        if (edit == null)
            return;
        bool onlyKorean = edit[0] != saved[0] && edit.Skip(1).SequenceEqual(saved.Skip(1));
        if (onlyKorean)
            EditorGUILayout.HelpBox("한국어만 바뀌었습니다. 다른 언어도 맞춰 주세요.", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("문구 저장 (Translate.csv)"))
            {
                GUI.FocusControl(null);
                textError = TutorialTextTable.Save(key, edit);
                if (textError == null)
                    textEdits.Remove(key);
            }
            if (GUILayout.Button("되돌리기", GUILayout.Width(70)))
            {
                GUI.FocusControl(null);
                textEdits.Remove(key);
            }
        }
    }

    // 번역표에 없는 글씨 → key를 정해 번역표에 추가
    void DrawNewKey(SerializedProperty p)
    {
        EditorGUILayout.HelpBox("번역표에 없는 글씨라 모든 언어에서 이 글씨 그대로 나옵니다.", MessageType.Warning);
        string id = p.serializedObject.targetObject.GetInstanceID() + p.propertyPath;
        string key = newKeys.TryGetValue(id, out string k) ? k : "Tutorial_";
        using (new EditorGUILayout.HorizontalScope())
        {
            newKeys[id] = key = EditorGUILayout.TextField("새 번역 key", key);
            using (new EditorGUI.DisabledScope(key == "Tutorial_" || TutorialTextTable.Get(key) != null))
                if (GUILayout.Button("번역표에 추가", GUILayout.Width(90)))
                {
                    GUI.FocusControl(null);
                    var values = new string[TutorialTextTable.COLUMNS.Length];
                    Array.Fill(values, "");
                    values[0] = p.stringValue;
                    textError = TutorialTextTable.Save(key, values);
                    if (textError == null)
                    {
                        p.stringValue = key;
                        newKeys.Remove(id);
                        showLanguages = true;
                    }
                }
        }
        if (TutorialTextTable.Get(key) != null)
            EditorGUILayout.LabelField("이미 있는 key입니다.", EditorStyles.miniLabel);
    }
    #endregion
}
