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
    const string SLIME_SPEAKER_NAME = ""; // (2026-12-07 사용자) 화자 이름 안 보임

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
        AddCardInfoSteps(steps);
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
        // (2026-12-26 사용자) wave 시작 20초(게임 시간, 배속이면 빨라짐) 뒤 이동 규칙 안내 + 슬라임을 (3,3)으로 드래그
        AddStep<MoveSlimeTutorialStep>(steps, "07-1_슬라임 드래그 (wave 중, 20초 뒤 3,3)", s =>
        {
            s.targetTileIndex = new Vector2Int(3, 3);
            s.startDelay = 20f;
            s.delayUsesGameSpeed = true;
            s.slowGame = true;
            s.hint = "Tutorial_MinionLockedInWave";
        });
        AddStep<WaitBreakTimeTutorialStep>(steps, "08_Wave 1 클리어 → Wave 2 브레이크타임 대기", s => s.minNextWaveIdx = 1);
        AddStep<FocusTutorialStep>(steps, "08-0_주사위 코인 획득 포커스", s =>
        {
            s.targetName = "DiceCoinPanel";
            s.hint = "Tutorial_WaveDiceCoin";
        });
        AddDialogue(steps, "08-1_대화 (레벨업해서 용사로)", "Tutorial_LevelUpToHero");
        AddStep<BuyExpTutorialStep>(steps, "09_경험치 구매 1번", s =>
        {
            s.buyCount = 1;
            s.hint = "Tutorial_BuyExp";
        });
        AddStep<BuyExpTutorialStep>(steps, "09-2_경험치 구매 한 번 더 → 레벨업", s => s.hint = "Tutorial_BuyExpAgain");
        AddStep<WaitLevelUpTutorialStep>(steps, "10_레벨업 창 (랜덤 카드, 직접 선택)", s => s.heroHint = "Tutorial_PickHero");
        AddStep<WaitTutorialStep>(steps, "10-0_용사 변신 보여 주기", s => s.seconds = 2f); // 창이 닫히고 0.5초 뒤 변신 + 이펙트 1.2초
        AddDialogue(steps, "10-1_대화 (용사로 변함 · 용사 레벨업 · 합성)", "Tutorial_BecameHero", "Tutorial_HeroLevelUp", "Tutorial_MergeStronger");
        AddStep<SetOfferCardsTutorialStep>(steps, "11_카드 지정 (Orbit·Flame·Lightning)",
            s => s.minionKeys = new System.Collections.Generic.List<string> { "Orbit", "Flame", "Lightning" });
        AddStep<PlaceOfferCardTutorialStep>(steps, "12_Orbit 카드 드래그 (필드 Orbit 위로 합성)", s =>
        {
            s.minionKey = "Orbit";
            s.mergeWithField = true;
            s.hint = "Tutorial_MergeLast";
        });
        // (2026-12-26 사용자) 브레이크타임엔 미니언도 옮길 수 있음 → Start 버튼 포커스로 끝 (wave 중 용사 이동 안내는 뺌)
        AddStep<MoveMinionTutorialStep>(steps, "12-1_Ice 드래그 (0,2 → 1,2)", s =>
        {
            s.minionKey = "Ice";
            s.targetTileIndex = new Vector2Int(1, 2);
            s.hint = "Tutorial_MinionMoveInBreak";
        });
        AddStep<PressNextWaveTutorialStep>(steps, "13_Start Wave 버튼 (Wave 2)", s => s.hint = "Tutorial_StartWave");
    }

    // (2026-12-21 사용자) Orbit 카드를 드래그하기 전: 슬롯 머신(카드 줄) 포커스 "미니언을 소환할 수 있어요" → Orbit 카드를 눌러 정보 확인 → 1초 뒤 드래그 안내(06)
    const string CARD_INFO_STEP_PREFIX = "05-1_";
    static void AddCardInfoSteps(Transform steps)
    {
        AddStep<FocusTutorialStep>(steps, CARD_INFO_STEP_PREFIX + "슬롯 머신 포커스 (미니언 소환)", s =>
        {
            s.targetName = "MinionOfferPanel/CardContainer";
            s.blockTouch = true; // 보여 주기만 (카드를 눌러도 설명이 안 열림)
            s.hint = "Tutorial_SummonMinion";
        });
        AddStep<ClickCardInfoTutorialStep>(steps, "05-2_Orbit 카드 눌러 정보 확인", s =>
        {
            s.minionKey = "Orbit";
            s.afterShowDelay = 2.5f; // (2026-12-26 사용자)
            s.hint = "Tutorial_CheckMinionInfo";
        });
    }

    // 이미 만든 FirstPlay 프리팹에 카드 정보 블록 2개(05-1·05-2)만 06 블록 앞에 넣는다 (다른 블록·값은 그대로). 이미 있으면 건너뜀
    [MenuItem("Tools/Tutorial/Add Card Info Steps To FirstPlay")]
    public static void AddCardInfoStepsToFirstPlay()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        Transform steps = root.transform.Find("Steps");
        Transform place = null;
        bool exists = false;
        if (steps != null)
        {
            foreach (Transform child in steps)
            {
                if (child.name.StartsWith(CARD_INFO_STEP_PREFIX))
                    exists = true;
                if (place == null && child.name.StartsWith("06_"))
                    place = child;
            }
        }
        if (steps == null || place == null || exists)
        {
            Debug.LogWarning(exists ? "[Tutorial] 카드 정보 블록이 이미 있음" : "[Tutorial] Steps 또는 06_ 블록 없음");
            PrefabUtility.UnloadPrefabContents(root);
            return;
        }

        int insertIdx = place.GetSiblingIndex();
        int before = steps.childCount;
        AddCardInfoSteps(steps);
        for (int i = before; i < steps.childCount; i++)
            steps.GetChild(i).SetSiblingIndex(insertIdx + (i - before));
        root.GetComponent<Tutorial>().steps.Clear(); // 비워 두면 Awake에서 자식 순서대로 채움
        PrefabUtility.SaveAsPrefabAsset(root, FIRST_PLAY_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"[Tutorial] 카드 정보 블록 추가 {FIRST_PLAY_PREFAB_PATH}");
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

    // (2026-12-07 사용자) 룬 튜토리얼 프리팹: FirstPlay 프리팹을 복사(대화창·손·포커스·안내 창 모양 그대로) → 블록만 룬용으로 + 매니저 등록
    //   다시 실행하면 새로 만듦. 룬 선택 창이 처음 열릴 때 시작 (SelectRuneCanvas.TryBeginRuneTutorial)
    public const string RUNE_PREFAB_PATH = TUTORIAL_PREFAB_DIR + "/RuneTutorial.prefab";

    [MenuItem("Tools/Tutorial/Create Rune Tutorial Prefab")]
    public static void CreateRuneTutorialPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        root.name = "RuneTutorial";
        Tutorial tutorial = root.GetComponent<Tutorial>();
        tutorial.tutorialType = TutorialType.Rune;
        tutorial.hideObjectNames.Clear();
        tutorial.steps.Clear();
        Transform steps = root.transform.Find("Steps");
        for (int i = steps.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(steps.GetChild(i).gameObject);

        AddDialogue(steps, "01_대화 (룬 = 타일 강화 아이템)", "Tutorial_RuneIntro");
        AddStep<WaitRuneSelectTutorialStep>(steps, "02_룬 고르기", s =>
        {
            s.waitFor = WaitRuneSelectTutorialStep.WaitFor.PickRune;
            s.hint = "Tutorial_RunePick";
        });
        AddStep<WaitRuneSelectTutorialStep>(steps, "03_칸 고르기 (타일 강화)", s =>
        {
            s.waitFor = WaitRuneSelectTutorialStep.WaitFor.PickTile;
            s.hint = "Tutorial_RuneTile";
        });

        PrefabUtility.SaveAsPrefabAsset(root, RUNE_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(root);

        Tutorial prefab = AssetDatabase.LoadAssetAtPath<Tutorial>(RUNE_PREFAB_PATH);
        GameObject managerRoot = PrefabUtility.LoadPrefabContents(MANAGER_PREFAB_PATH);
        TutorialManager manager = managerRoot.GetComponent<TutorialManager>();
        manager.tutorialPrefabs.RemoveAll(t => t == null || (t.tutorialType == TutorialType.Rune && t != prefab));
        if (!manager.tutorialPrefabs.Contains(prefab))
            manager.tutorialPrefabs.Add(prefab);
        PrefabUtility.SaveAsPrefabAsset(managerRoot, MANAGER_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(managerRoot);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Tutorial] 룬 튜토리얼 만듦 {RUNE_PREFAB_PATH} (매니저 등록)");
    }

    // (2026-12-08 사용자) 엘리트 튜토리얼: 엘리트가 처음 나오면 게임을 멈추고 대화 (5 웨이브마다 강적 · 체력 높음 · 상태 이상 절반)
    //   RuneTutorial처럼 FirstPlay 프리팹을 복사해 블록만 교체. 다시 실행하면 새로 만듦
    public const string ELITE_PREFAB_PATH = TUTORIAL_PREFAB_DIR + "/EliteTutorial.prefab";

    [MenuItem("Tools/Tutorial/Create Elite Tutorial Prefab")]
    public static void CreateEliteTutorialPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        root.name = "EliteTutorial";
        Tutorial tutorial = root.GetComponent<Tutorial>();
        tutorial.tutorialType = TutorialType.Elite;
        tutorial.hideObjectNames.Clear();
        tutorial.steps.Clear();
        Transform steps = root.transform.Find("Steps");
        for (int i = steps.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(steps.GetChild(i).gameObject);

        AddStep<DialogueTutorialStep>(steps, "01_대화 (엘리트 = 5 웨이브마다 강적, 게임 멈춤)", s =>
        {
            s.speakerKey = SLIME_SPEAKER_KEY;
            s.pauseGame = true;
            s.lines = new[] { "Tutorial_EliteIntro", "Tutorial_EliteHp", "Tutorial_EliteDebuff" };
        });

        PrefabUtility.SaveAsPrefabAsset(root, ELITE_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(root);

        Tutorial prefab = AssetDatabase.LoadAssetAtPath<Tutorial>(ELITE_PREFAB_PATH);
        GameObject managerRoot = PrefabUtility.LoadPrefabContents(MANAGER_PREFAB_PATH);
        TutorialManager manager = managerRoot.GetComponent<TutorialManager>();
        manager.tutorialPrefabs.RemoveAll(t => t == null || (t.tutorialType == TutorialType.Elite && t != prefab));
        if (!manager.tutorialPrefabs.Contains(prefab))
            manager.tutorialPrefabs.Add(prefab);
        PrefabUtility.SaveAsPrefabAsset(managerRoot, MANAGER_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(managerRoot);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Tutorial] 엘리트 튜토리얼 만듦 {ELITE_PREFAB_PATH} (매니저 등록)");
    }

    // (2026-12-26 사용자) 꾹 누르기 원: 손가락 아래에 HoldRing(어두운 원 + 차오르는 노란 원 + 흰 테두리)을 만들고 연결. 있으면 새로. 모양은 프리팹에서 고친다
    [MenuItem("Tools/Tutorial/Add Hold Ring To Tutorial Prefabs")]
    public static void AddHoldRingToPrefabs()
    {
        foreach (string path in new[] { FIRST_PLAY_PREFAB_PATH, SKILL_PREFAB_PATH })
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            AddHoldRing(root.GetComponentInChildren<TutorialCanvas>(true));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[Tutorial] 꾹 누르기 원 추가 {path}");
        }
    }

    static void AddHoldRing(TutorialCanvas canvas)
    {
        if (canvas.holdRing != null)
            UnityEngine.Object.DestroyImmediate(canvas.holdRing.gameObject);
        GameObject go = new GameObject("HoldRing", typeof(RectTransform));
        go.layer = canvas.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(canvas.transform, false);
        rect.sizeDelta = new Vector2(230, 230);
        if (canvas.finger != null && canvas.finger.parent == canvas.transform)
            rect.SetSiblingIndex(canvas.finger.GetSiblingIndex()); // 손가락 바로 아래
        const string CIRCLE = "Assets/2.Sprites/UI/Frame/BasicFrame_Circle_H96_White_";
        AddRingImage("Bg", rect, CIRCLE + "Bg.png", new Color(0, 0, 0, 0.45f));
        Image fill = AddRingImage("Fill", rect, CIRCLE + "Bg.png", new Color(1f, 0.85f, 0.2f, 0.65f));
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top;
        fill.fillClockwise = true;
        fill.fillAmount = 0.6f;
        AddRingImage("Border", rect, CIRCLE + "Border.png", Color.white);
        canvas.holdRing = rect;
        canvas.holdFill = fill;
        go.SetActive(false);
    }

    static Image AddRingImage(string name, Transform parent, string spritePath, Color color)
    {
        Image image = CreateStretchImage(name, parent, color);
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        image.raycastTarget = false;
        return image;
    }

    // (2026-12-26 사용자) 스킬 튜토리얼: 용사가 첫 스킬을 얻은 뒤 wave가 시작되면 바로 (HeroSlimeAbility.TryBeginSkillTutorial), 튜토리얼 동안 게임 시간 0
    //   01 하단 스킬 UI 포커스 + "용사는 고유 스킬들이 있어요." (화면 누르면 다음, 스킬 버튼은 안 눌림)
    //   02 에너지 줄 포커스 + "스킬은 에너지가 있어야 사용할 수 있어요."
    //   03 스킬 버튼 줄 포커스 + 꾹 누르는 손가락(원이 차오름) + "스킬을 쭉 눌러 정보를 확인해주세요" → 꾹 눌러 정보창이 뜨면 다음 (짧게 눌러도 스킬 안 나감)
    //   04 스킬 줄 + 정보창 포커스 + "에너지가 다 차면 스킬을 사용해주세요." (화면 누르면 끝, 정보창도 닫힘)
    //   RuneTutorial처럼 FirstPlay 프리팹을 복사해 블록만 교체. 다시 실행하면 새로 만듦. 대상 이름은 프리팹 블록에서 수정
    public const string SKILL_PREFAB_PATH = TUTORIAL_PREFAB_DIR + "/SkillTutorial.prefab";

    [MenuItem("Tools/Tutorial/Create Skill Tutorial Prefab")]
    public static void CreateSkillTutorialPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(FIRST_PLAY_PREFAB_PATH);
        root.name = "SkillTutorial";
        Tutorial tutorial = root.GetComponent<Tutorial>();
        tutorial.tutorialType = TutorialType.Skill;
        tutorial.pauseGame = true;
        tutorial.hideObjectNames.Clear();
        tutorial.steps.Clear();
        Transform steps = root.transform.Find("Steps");
        for (int i = steps.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(steps.GetChild(i).gameObject);

        AddStep<FocusTutorialStep>(steps, "01_스킬 UI 포커스 (용사 고유 스킬)", s =>
        {
            s.targetName = "HeroSkillHud";
            s.blockTouch = true;
            s.hint = "Tutorial_SkillIntro";
        });
        AddStep<FocusTutorialStep>(steps, "02_에너지 포커스 (스킬은 에너지로 사용)", s =>
        {
            s.targetName = "HeroSkillHud/EnergyRow";
            s.blockTouch = true;
            s.hint = "Tutorial_SkillEnergy";
        });
        AddStep<HoldSkillInfoTutorialStep>(steps, "03_스킬 꾹 눌러 정보 보기", s =>
        {
            s.targetName = "HeroSkillHud/SkillRow";
            s.fingerTargetName = "HeroSkillHud/SkillRow/Skill0";
            s.hint = "Tutorial_SkillHold";
        });
        AddStep<FocusTutorialStep>(steps, "04_스킬 사용 안내 (정보창 같이)", s =>
        {
            s.targetName = "HeroSkillHud/SkillRow";
            s.extraTargetName = "BottomGameCanvas/Panel/SkillTooltip"; // 정보창은 HeroSkillHud 옆(같은 Panel 아래)
            s.blockTouch = true;
            s.hint = "Tutorial_SkillUse";
        });
        AddHoldRing(tutorial.canvas);

        PrefabUtility.SaveAsPrefabAsset(root, SKILL_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(root);

        Tutorial prefab = AssetDatabase.LoadAssetAtPath<Tutorial>(SKILL_PREFAB_PATH);
        GameObject managerRoot = PrefabUtility.LoadPrefabContents(MANAGER_PREFAB_PATH);
        TutorialManager manager = managerRoot.GetComponent<TutorialManager>();
        manager.tutorialPrefabs.RemoveAll(t => t == null || (t.tutorialType == TutorialType.Skill && t != prefab));
        if (!manager.tutorialPrefabs.Contains(prefab))
            manager.tutorialPrefabs.Add(prefab);
        PrefabUtility.SaveAsPrefabAsset(managerRoot, MANAGER_PREFAB_PATH);
        PrefabUtility.UnloadPrefabContents(managerRoot);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Tutorial] 스킬 튜토리얼 만듦 {SKILL_PREFAB_PATH} (매니저 등록)");
    }

    // (2026-12-26 사용자) FirstPlay의 대화창(Dialogue)을 다른 튜토리얼 프리팹에 그대로 복사. 대화창 모양은 FirstPlay에서만 고치고 이 메뉴로 맞춤
    [MenuItem("Tools/Tutorial/Copy FirstPlay Dialogue To Others")]
    public static void CopyFirstPlayDialogue()
    {
        TutorialCanvas source = AssetDatabase.LoadAssetAtPath<GameObject>(FIRST_PLAY_PREFAB_PATH).GetComponentInChildren<TutorialCanvas>(true);
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { TUTORIAL_PREFAB_DIR }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path == FIRST_PLAY_PREFAB_PATH)
                continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            TutorialCanvas canvas = root.GetComponentInChildren<TutorialCanvas>(true);
            if (canvas != null && canvas.dialogueObject != null)
            {
                GameObject old = canvas.dialogueObject;
                GameObject copy = UnityEngine.Object.Instantiate(source.dialogueObject, old.transform.parent, false);
                copy.name = source.dialogueObject.name;
                copy.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
                UnityEngine.Object.DestroyImmediate(old);
                canvas.dialogueObject = copy;
                canvas.dialogueText = Same(source.dialogueText);
                canvas.speakerNameText = Same(source.speakerNameText);
                canvas.portraitImage = Same(source.portraitImage);
                canvas.dialogueTouchButton = Same(source.dialogueTouchButton);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[Tutorial] 대화창 복사 {path}");

                // 원본 대화창 안의 컴포넌트 → 복사본의 같은 컴포넌트 (원본에 없으면 null)
                T Same<T>(T component) where T : Component
                {
                    if (component == null)
                        return null;
                    int idx = Array.IndexOf(source.dialogueObject.GetComponentsInChildren<T>(true), component);
                    return idx < 0 ? null : copy.GetComponentsInChildren<T>(true)[idx];
                }
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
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
