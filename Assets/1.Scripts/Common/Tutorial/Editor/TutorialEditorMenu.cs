using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 튜토리얼 에디터 메뉴
// - Create Tutorial Prefabs: TutorialManager 프리팹(Resources/Init) + FirstPlay 튜토리얼 프리팹(전용 Canvas + 기본 블록 순서)을 만들고
//   매니저의 tutorialPrefabs에 등록한다 (이미 있으면 건너뜀). 튜토리얼은 씬에 두지 않는다 (TutorialManager가 생성)
//   만든 뒤 모양(대화창·손가락)과 블록 값(대사·칸·미니언 key), 숨길 UI 이름(hideObjectNames)은 프리팹에서 고친다
// - Reset Tutorial Progress: 완료 기록(PlayerPrefs) 삭제 → 다시 처음 실행한 유저처럼
public static class TutorialEditorMenu
{
    const string SLIME_SPEAKER_KEY = "Slime";
    const string SLIME_SPEAKER_NAME = "마왕을 꿈꾸는 슬라임";

    public const string MANAGER_PREFAB_PATH = "Assets/Resources/Init/TutorialManager.prefab";
    public const string TUTORIAL_PREFAB_DIR = "Assets/3.Prefabs/Tutorial";
    public const string FIRST_PLAY_PREFAB_PATH = TUTORIAL_PREFAB_DIR + "/FirstPlayTutorial.prefab";

    [MenuItem("Tools/Tutorial/Create Tutorial Prefabs")]
    public static void CreatePrefabs()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MANAGER_PREFAB_PATH) == null)
        {
            GameObject manager = new GameObject("TutorialManager");
            manager.AddComponent<TutorialManager>();
            PrefabUtility.SaveAsPrefabAsset(manager, MANAGER_PREFAB_PATH);
            UnityEngine.Object.DestroyImmediate(manager);
            Debug.Log($"[Tutorial] 생성 {MANAGER_PREFAB_PATH}");
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(FIRST_PLAY_PREFAB_PATH) == null)
        {
            if (!AssetDatabase.IsValidFolder(TUTORIAL_PREFAB_DIR))
                AssetDatabase.CreateFolder("Assets/3.Prefabs", "Tutorial");
            GameObject root = CreateFirstPlayTutorialObject();
            PrefabUtility.SaveAsPrefabAsset(root, FIRST_PLAY_PREFAB_PATH);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[Tutorial] 생성 {FIRST_PLAY_PREFAB_PATH}");
        }

        // 매니저 프리팹에 튜토리얼 프리팹 등록
        Tutorial firstPlay = AssetDatabase.LoadAssetAtPath<Tutorial>(FIRST_PLAY_PREFAB_PATH);
        GameObject managerRoot = PrefabUtility.LoadPrefabContents(MANAGER_PREFAB_PATH);
        TutorialManager tutorialManager = managerRoot.GetComponent<TutorialManager>();
        if (firstPlay != null && !tutorialManager.tutorialPrefabs.Contains(firstPlay))
        {
            tutorialManager.tutorialPrefabs.Add(firstPlay);
            PrefabUtility.SaveAsPrefabAsset(managerRoot, MANAGER_PREFAB_PATH);
            Debug.Log("[Tutorial] TutorialManager.tutorialPrefabs에 FirstPlayTutorial 등록");
        }
        PrefabUtility.UnloadPrefabContents(managerRoot);
        AssetDatabase.SaveAssets();
    }

    // 진행 순서 = 자식 순서. 블록을 복사·삭제·순서 변경해서 흐름을 바꾼다
    static GameObject CreateFirstPlayTutorialObject()
    {
        GameObject root = new GameObject("FirstPlayTutorial");
        Tutorial tutorial = root.AddComponent<Tutorial>();
        tutorial.tutorialType = TutorialType.FirstPlay;
        tutorial.canvas = CreateCanvas(root.transform);

        Transform steps = new GameObject("Steps").transform;
        steps.SetParent(root.transform, false);
        AddFirstPlaySteps(steps);
        return root;
    }

    // (2026-11-30) FirstPlay 흐름
    // Wave 1 브레이크타임: 슬라임 드래그 → 카드(Orbit·Flame·Lightning) 중 Orbit 드래그 소환 → Start Wave
    // Wave 2 브레이크타임: 레벨업(EXP +1) 버튼 2번 → 레벨업 창(평소처럼 랜덤 카드, 직접 고름) → 카드 줄의 Orbit을 필드 Orbit 위로 드래그해 합성
    static void AddFirstPlaySteps(Transform steps)
    {
        // (2026-11-30) 대화 없이 손 안내·포커스(그림)로만 설명
        AddStep<SetSlimeTileTutorialStep>(steps, "01_슬라임 위치 지정 (오른쪽 아래 그룹)", s => s.tileIndex = new Vector2Int(4, 4));
        AddStep<WaitFadeEndTutorialStep>(steps, "02_페이드 끝날 때까지 대기");
        AddStep<StartWaveTutorialStep>(steps, "03_게임 시작 (Wave 1 브레이크타임)");
        AddStep<SetOfferCardsTutorialStep>(steps, "04_카드 지정 (Orbit·Flame·Ice)",
            s => s.minionKeys = new System.Collections.Generic.List<string> { "Orbit", "Flame", "Ice" });
        AddStep<MoveSlimeTutorialStep>(steps, "05_슬라임 드래그 (왼쪽 위 그룹의 오른쪽 아래 2,2)", s =>
        {
            s.targetTileIndex = new Vector2Int(2, 2); // (2026-12-06 사용자)
            s.slowGame = false; // 브레이크타임 (적 없음)
            s.hint = "Tutorial_MoveSlime";
        });
        AddStep<PlaceOfferCardTutorialStep>(steps, "06_Orbit 카드 드래그 (빈 칸 소환)", s =>
        {
            s.minionKey = "Orbit";
            s.mergeWithField = false;
            s.targetTileIndex = new Vector2Int(3, 2); // (2026-12-06 사용자)
            s.hint = "Tutorial_PlaceCard";
        });
        // (2026-12-06 사용자) 카드를 놓으면 주사위 코인이 줄어든다는 걸 주사위 코인 칸 포커스로
        AddStep<FocusTutorialStep>(steps, "06-1_주사위 코인 위치 포커스", s =>
        {
            s.targetName = "DiceCoinPanel";
            s.hint = "Tutorial_DiceCoin";
        });
        // (2026-12-06 사용자) Orbit 다음 = 3번째 카드 Ice를 (0,2)에
        AddStep<PlaceOfferCardTutorialStep>(steps, "06-2_Ice 카드 드래그 (빈 칸 소환 0,2)", s =>
        {
            s.minionKey = "Ice";
            s.mergeWithField = false;
            s.targetTileIndex = new Vector2Int(0, 2);
            s.hint = "Tutorial_PlaceSlowMinion"; // (2026-12-06 사용자)
        });
        AddStep<PressNextWaveTutorialStep>(steps, "07_Start Wave 버튼", s => s.hint = "Tutorial_StartWave");
        // (2026-12-06 사용자) 배속 튜토리얼(20초 대기 → 배속 버튼 2배)은 뺌. 배속·미션·피해 집계 버튼은 처음부터 보임
        AddStep<WaitBreakTimeTutorialStep>(steps, "08_Wave 1 클리어 → Wave 2 브레이크타임 대기", s => s.minNextWaveIdx = 1);
        AddDialogue(steps, "08-1_대화 (레벨업해서 용사로)", "Tutorial_LevelUpToHero");
        AddStep<BuyExpTutorialStep>(steps, "09_레벨업 버튼 (2번 → 레벨업)");
        AddStep<WaitLevelUpTutorialStep>(steps, "10_레벨업 창 (랜덤 카드, 직접 선택)");
        AddDialogue(steps, "10-1_대화 (용사로 변함 · 용사 레벨업 · 합성)", "Tutorial_BecameHero", "Tutorial_HeroLevelUp", "Tutorial_MergeLast");
        AddStep<SetOfferCardsTutorialStep>(steps, "11_카드 지정 (Orbit·Flame·Lightning)",
            s => s.minionKeys = new System.Collections.Generic.List<string> { "Orbit", "Flame", "Lightning" });
        AddStep<PlaceOfferCardTutorialStep>(steps, "12_Orbit 카드 드래그 (필드 Orbit 위로 합성)", s =>
        {
            s.minionKey = "Orbit";
            s.mergeWithField = true;
            s.hint = "Tutorial_MergeLast";
        });
    }

    // 이미 만든 FirstPlay 프리팹의 Steps 아래 블록을 지금 흐름(AddFirstPlaySteps)으로 다시 만든다. 대화창·손·포커스 등 Canvas는 그대로
    [MenuItem("Tools/Tutorial/Rebuild FirstPlay Steps")]
    public static void RebuildFirstPlaySteps()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        Tutorial tutorial = root.GetComponent<Tutorial>();
        Transform steps = root.transform.Find("Steps");
        if (steps == null)
        {
            steps = new GameObject("Steps").transform;
            steps.SetParent(root.transform, false);
        }
        for (int i = steps.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(steps.GetChild(i).gameObject);
        AddFirstPlaySteps(steps);
        tutorial.steps.Clear(); // 비워 두면 Awake에서 자식 순서대로 채움
        int count = steps.childCount;
        PrefabUtility.SaveAsPrefabAsset(root, FIRST_PLAY_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"[Tutorial] FirstPlay 블록 다시 만듦 ({count}개) {FIRST_PLAY_PREFAB_PATH}");
    }

    static void AddDialogue(Transform parent, string name, params string[] lines)
    {
        AddStep<DialogueTutorialStep>(parent, name, s =>
        {
            s.speakerKey = SLIME_SPEAKER_KEY;
            s.lines = lines != null && lines.Length > 0 ? lines : new[] { "(대사를 입력하세요)" };
        });
    }

    static void AddStep<T>(Transform parent, string name, Action<T> setup = null) where T : TutorialStep
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        T step = go.AddComponent<T>();
        setup?.Invoke(step);
    }

    // 전용 Canvas: 화면 블록(투명) + 화면 중앙 대화창. 토스트(5000)·페이드보다 아래, 게임 UI(100)보다 위
    static TutorialCanvas CreateCanvas(Transform parent)
    {
        GameObject canvasGO = new GameObject("TutorialCanvas", typeof(RectTransform));
        canvasGO.layer = LayerMask.NameToLayer("UI");
        canvasGO.transform.SetParent(parent, false);

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasGO.AddComponent<GraphicRaycaster>();
        TutorialCanvas tutorialCanvas = canvasGO.AddComponent<TutorialCanvas>();

        // 화면 블록
        Image block = CreateStretchImage("Block", canvasGO.transform, new Color(0, 0, 0, 0));
        tutorialCanvas.blockObject = block.gameObject;

        // 대화창: 전체 화면 터치 영역 + 가운데 창
        Image touch = CreateStretchImage("Dialogue", canvasGO.transform, new Color(0, 0, 0, 0.4f));
        tutorialCanvas.dialogueObject = touch.gameObject;
        tutorialCanvas.dialogueTouchButton = touch.gameObject.AddComponent<Button>();
        tutorialCanvas.dialogueTouchButton.transition = Selectable.Transition.None;

        GameObject panelGO = new GameObject("Panel", typeof(RectTransform));
        panelGO.layer = canvasGO.layer;
        panelGO.transform.SetParent(touch.transform, false);
        RectTransform panelRect = (RectTransform)panelGO.transform;
        panelRect.sizeDelta = new Vector2(1000, 420);
        Image panelImage = panelGO.AddComponent<Image>();
        panelImage.color = new Color(0.1f, 0.1f, 0.15f, 0.95f);
        panelImage.raycastTarget = false;

        // 초상화: 창 왼쪽 위에 걸침 (스프라이트는 speakers에서 지정, 없으면 숨김)
        GameObject portraitGO = new GameObject("Portrait", typeof(RectTransform));
        portraitGO.layer = canvasGO.layer;
        portraitGO.transform.SetParent(panelGO.transform, false);
        RectTransform portraitRect = (RectTransform)portraitGO.transform;
        portraitRect.anchorMin = portraitRect.anchorMax = new Vector2(0, 1);
        portraitRect.pivot = new Vector2(0, 0);
        portraitRect.anchoredPosition = new Vector2(30, 10);
        portraitRect.sizeDelta = new Vector2(220, 220);
        Image portrait = portraitGO.AddComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        tutorialCanvas.portraitImage = portrait;

        // 화자 이름: 창 위쪽
        TextMeshProUGUI nameText = CreateText("SpeakerName", panelGO.transform, 40, TextAlignmentOptions.Left);
        RectTransform nameRect = nameText.rectTransform;
        nameRect.anchorMin = new Vector2(0, 1);
        nameRect.anchorMax = new Vector2(1, 1);
        nameRect.pivot = new Vector2(0.5f, 1);
        nameRect.offsetMin = new Vector2(50, -90);
        nameRect.offsetMax = new Vector2(-50, -25);
        nameText.color = new Color(1f, 0.85f, 0.3f);
        nameText.text = SLIME_SPEAKER_NAME;
        tutorialCanvas.speakerNameText = nameText;

        TextMeshProUGUI text = CreateText("Text", panelGO.transform, 48, TextAlignmentOptions.Center);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(50, 40);
        textRect.offsetMax = new Vector2(-50, -100);
        text.text = "대사";
        tutorialCanvas.dialogueText = text;

        tutorialCanvas.speakers.Add(new TutorialSpeaker { key = SLIME_SPEAKER_KEY, name = SLIME_SPEAKER_NAME });

        // 손가락 안내: 임시 모양(원하는 손가락 이미지로 교체). 손끝이 가리키는 점 = pivot
        GameObject fingerGO = new GameObject("Finger", typeof(RectTransform));
        fingerGO.layer = canvasGO.layer;
        fingerGO.transform.SetParent(canvasGO.transform, false);
        RectTransform fingerRect = (RectTransform)fingerGO.transform;
        fingerRect.anchorMin = fingerRect.anchorMax = Vector2.zero;
        fingerRect.pivot = new Vector2(0.5f, 1f);
        fingerRect.sizeDelta = new Vector2(120, 120);
        Image fingerImage = fingerGO.AddComponent<Image>();
        fingerImage.raycastTarget = false;
        tutorialCanvas.finger = fingerRect;
        fingerGO.SetActive(false);

        touch.gameObject.SetActive(false);
        tutorialCanvas.EnsureFocus();
        return tutorialCanvas;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    static Image CreateStretchImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        return image;
    }

    // 이미 만든 튜토리얼 프리팹에 포커스(반전 마스크) 오브젝트 추가. 모양(구멍 스프라이트·어두운 색)은 프리팹에서 고친다
    [MenuItem("Tools/Tutorial/Add Focus To Tutorial Prefabs")]
    public static void AddFocusToPrefabs()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        TutorialCanvas canvas = root.GetComponentInChildren<TutorialCanvas>(true);
        if (canvas != null && (canvas.focusRoot == null || canvas.focusBlocker == null))
        {
            canvas.EnsureFocus();
            PrefabUtility.SaveAsPrefabAsset(root, FIRST_PLAY_PREFAB_PATH);
            Debug.Log($"[Tutorial] 포커스 추가 {FIRST_PLAY_PREFAB_PATH}");
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    // (2026-12-06) 화면 위 안내 창(TopHint)을 FirstPlay 프리팹 TutorialCanvas에 만들고 hintObject·hintText 연결. 있으면 지우고 새로
    //   모양·위치는 만든 뒤 프리팹에서 고친다. 터치는 막지 않음 (Raycast Target 끔)
    [MenuItem("Tools/Tutorial/Add Top Hint To Tutorial Prefabs")]
    public static void AddTopHintToPrefabs()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        TutorialCanvas canvas = root.GetComponentInChildren<TutorialCanvas>(true);
        if (canvas == null)
        {
            Debug.LogError("[Tutorial] TutorialCanvas 없음");
            PrefabUtility.UnloadPrefabContents(root);
            return;
        }
        Transform old = canvas.transform.Find("TopHint");
        if (old != null)
            UnityEngine.Object.DestroyImmediate(old.gameObject);

        GameObject panelGO = new GameObject("TopHint", typeof(RectTransform));
        panelGO.layer = canvas.gameObject.layer;
        panelGO.transform.SetParent(canvas.transform, false);
        RectTransform rect = (RectTransform)panelGO.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0, -220);
        rect.sizeDelta = new Vector2(1060, 170);
        Image bg = panelGO.AddComponent<Image>();
        bg.color = new Color(0.1f, 0.1f, 0.15f, 0.92f);
        bg.raycastTarget = false;
        if (canvas.dialogueObject != null) // 대화창 판과 같은 그림이면 같은 모양
        {
            Image dialoguePanel = canvas.dialogueObject.transform.Find("Panel")?.GetComponent<Image>();
            if (dialoguePanel != null)
            {
                bg.sprite = dialoguePanel.sprite;
                bg.type = dialoguePanel.type;
                bg.color = dialoguePanel.color;
            }
        }

        TextMeshProUGUI text = CreateText("Text", panelGO.transform, 50, TextAlignmentOptions.Center);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(40, 20);
        textRect.offsetMax = new Vector2(-40, -20);
        text.enableAutoSizing = true;
        text.fontSizeMin = 30;
        text.fontSizeMax = 50;
        text.text = "안내";
        if (canvas.dialogueText != null)
        {
            text.font = canvas.dialogueText.font;
            text.fontSharedMaterial = canvas.dialogueText.fontSharedMaterial;
            text.color = canvas.dialogueText.color;
        }

        // 포커스(어두운 화면) 위, 손가락 아래
        int idx = canvas.transform.childCount - 1;
        if (canvas.finger != null && canvas.finger.parent == canvas.transform)
            idx = canvas.finger.GetSiblingIndex();
        panelGO.transform.SetSiblingIndex(idx);
        panelGO.SetActive(false);

        canvas.hintObject = panelGO;
        canvas.hintText = text;
        PrefabUtility.SaveAsPrefabAsset(root, FIRST_PLAY_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"[Tutorial] 상단 안내 창 추가 {FIRST_PLAY_PREFAB_PATH}");
    }

    [MenuItem("Tools/Tutorial/Reset Tutorial Progress")]
    static void ResetProgress()
    {
        foreach (TutorialType type in Enum.GetValues(typeof(TutorialType)))
        {
            TutorialManager.SetCompleted(type, false);
        }
        Debug.Log("[Tutorial] 완료 기록 삭제");
    }
}
