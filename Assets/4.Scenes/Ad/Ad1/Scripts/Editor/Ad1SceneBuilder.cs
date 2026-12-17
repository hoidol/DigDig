using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-17 사용자) 광고 영상 1(Ad1 씬) 만들기 메뉴. 광고 전용 (빌드에 안 들어감)
//   1. Copy InGame Scene Into Ad1 : InGame 씬 내용을 Ad1 씬에 그대로 복사 (Ad1에 있던 것은 사라짐, Ad1 GUID 유지)
//   2. Add Ad UI To Ad1 Scene     : AdCanvas(손가락·레벨업 버튼·안내 띠·용사 선택·새 스킬·슬롯머신) + Ad1Director(감독 Ad1)
//   만든 뒤 모양·위치·글씨는 씬에서 직접 수정. 진행 수치(wave·용사·미니언·칸)는 Ad1Director 인스펙터
public static class Ad1SceneBuilder
{
    const string AD1_SCENE = "Assets/4.Scenes/Ad/Ad1/Ad1.unity";
    const string INGAME_SCENE = "Assets/4.Scenes/InGame.unity";
    const string TUTORIAL_PREFAB = "Assets/3.Prefabs/Tutorial/FirstPlayTutorial.prefab";
    const string CANVAS_NAME = "AdCanvas";
    const string DIRECTOR_NAME = "Ad1Director";

    static readonly Color DARK = Hex("242424");
    static readonly Color CARD = Hex("2B2B2B");
    static readonly Color REEL = Hex("151515");
    static readonly Color GOLD = Hex("FFD45A");
    static readonly Color SOFT = Hex("E8E2DA");

    [MenuItem("Tools/Ad/Ad1/1. Copy InGame Scene Into Ad1")]
    static void CopyInGameIntoAd1()
    {
        if (!EditorUtility.DisplayDialog("Ad1 씬 다시 만들기",
                "InGame 씬 내용을 Ad1 씬에 그대로 복사합니다.\nAd1 씬에 있던 오브젝트(광고 UI 포함)는 모두 사라집니다.\n\n계속할까요?", "복사", "취소"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        // 열린 Ad1을 닫은 뒤 파일을 덮어씀 (.meta = Ad1 GUID는 그대로)
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        File.Copy(INGAME_SCENE, AD1_SCENE, true);
        AssetDatabase.ImportAsset(AD1_SCENE, ImportAssetOptions.ForceUpdate);
        EditorSceneManager.OpenScene(AD1_SCENE, OpenSceneMode.Single);
        Debug.Log("[Ad1SceneBuilder] InGame → Ad1 복사 완료. 다음: Tools/Ad/Ad1/2. Add Ad UI To Ad1 Scene");
    }

    [MenuItem("Tools/Ad/Ad1/2. Add Ad UI To Ad1 Scene")]
    static void AddAdUI()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != AD1_SCENE)
        {
            EditorUtility.DisplayDialog("Ad1 씬이 아님", $"Ad1 씬({AD1_SCENE})을 열고 실행하세요.", "확인");
            return;
        }
        GameObject oldCanvas = scene.GetRootGameObjects().FirstOrDefault(g => g.name == CANVAS_NAME);
        GameObject oldDirector = scene.GetRootGameObjects().FirstOrDefault(g => g.name == DIRECTOR_NAME);
        if (oldCanvas != null || oldDirector != null)
        {
            if (!EditorUtility.DisplayDialog("이미 있음",
                    $"{CANVAS_NAME}/{DIRECTOR_NAME}가 이미 있습니다. 지우고 다시 만들까요?\n(씬에서 직접 고친 모양·인스펙터 값이 사라집니다)", "다시 만들기", "취소"))
                return;
            if (oldCanvas != null) Undo.DestroyObjectImmediate(oldCanvas);
            if (oldDirector != null) Undo.DestroyObjectImmediate(oldDirector);
        }
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            Debug.LogWarning("[Ad1SceneBuilder] 씬에 EventSystem이 없음 → 버튼이 안 눌림 (1번 메뉴로 InGame을 복사하면 들어 있음)");

        ClearCache();
        RectTransform canvas = BuildCanvas(scene);
        Button levelUp = BuildLevelUpButton(canvas);
        AdBanner banner = BuildBanner(canvas);
        AdSlotMachine slot = BuildSlotMachine(canvas);
        AdHeroSelectPanel heroSelect = BuildHeroSelect(canvas);
        AdSkillPanel skill = BuildSkillPanel(canvas);
        Button skillButton = BuildSkillButton(canvas, out Image skillIcon);
        AdFinger finger = BuildFinger(canvas); // 맨 위

        var directorGo = new GameObject(DIRECTOR_NAME);
        SceneManager.MoveGameObjectToScene(directorGo, scene);
        Ad1 director = directorGo.AddComponent<Ad1>();
        director.finger = finger;
        director.levelUpButton = levelUp;
        director.banner = banner;
        director.heroSelectPanel = heroSelect;
        director.skillPanel = skill;
        director.slotMachine = slot;
        director.skillButton = skillButton;
        director.skillButtonIcon = skillIcon;

        Undo.RegisterCreatedObjectUndo(canvas.gameObject, "Add Ad UI");
        Undo.RegisterCreatedObjectUndo(directorGo, "Add Ad UI");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = directorGo;
        Debug.Log("[Ad1SceneBuilder] AdCanvas + Ad1Director 생성 완료 (씬 저장은 직접)");
    }

    // ---------------------------------------------------------------
    static RectTransform BuildCanvas(Scene scene)
    {
        var go = new GameObject(CANVAS_NAME, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        Canvas c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 1000; // 게임 UI 위
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return (RectTransform)go.transform;
    }

    static void SetButtonText(RectTransform button, string text, float size)
    {
        TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
        if (t == null)
            return;
        t.text = text;
        t.fontSize = size;
        t.fontSharedMaterial = OutlineMat;
    }

    static Button MakeButton(Transform parent, string prefab, string name, string text, float fontSize, Vector2 size)
    {
        RectTransform b = Part(parent, prefab, name);
        b.sizeDelta = size;
        SetButtonText(b, text, fontSize);
        NoRaycast(b.gameObject);
        return OnClick(b.gameObject, null, Hit(b.gameObject));
    }

    // 하단 가운데 [레벨업]
    static Button BuildLevelUpButton(RectTransform canvas)
    {
        Button b = MakeButton(canvas, "Button_02_Green", "LevelUpButton", "레벨업!", 64, new Vector2(460, 160));
        ((RectTransform)b.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(460, 160));
        b.gameObject.SetActive(false);
        return b;
    }

    // "강력한 적들이 몰려옵니다!" 띠
    static AdBanner BuildBanner(RectTransform canvas)
    {
        RectTransform root = Node(canvas, "Banner").Center(0, 380, 1242, 200);
        Image band = Img(root, "Band", "BasicFrame_Rectangle_01~04_Bg", new Color(0.45f, 0.05f, 0.05f, 0.92f));
        band.rectTransform.Stretch();
        Img(band.transform, "LineTop", "LineFrame_01_s_White", GOLD).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1242, 8));
        Img(band.transform, "LineBottom", "LineFrame_01_s_White", GOLD).rectTransform
            .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1242, 8));
        TMP_Text t = Label(band.transform, "Text", "강력한 적들이 몰려옵니다!", 76, GOLD, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch(40, 0, 40, 0);
        var banner = root.gameObject.AddComponent<AdBanner>();
        banner.band = band.rectTransform;
        banner.text = t;
        root.gameObject.SetActive(false);
        return banner;
    }

    // 용사 선택 화면
    static AdHeroSelectPanel BuildHeroSelect(RectTransform canvas)
    {
        RectTransform root = Node(canvas, "HeroSelectPanel").Stretch();
        Dim(root, 0.75f);
        RectTransform window = Node(root, "Window").Center(0, 60, 1180, 900);
        TMP_Text title = Label(window, "Title", "용사를 선택하세요!", 72, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, 0, 1180, 110);
        RectTransform cards = Node(window, "Cards").Top(0, -150, 1180, 600);
        Layout<HorizontalLayoutGroup>(cards.gameObject, 30, new RectOffset(), TextAnchor.MiddleCenter);

        Image card = Img(cards, "HeroCard", "BasicFrame_Rectangle_01~04_Bg", CARD, true);
        card.rectTransform.sizeDelta = new Vector2(360, 580);
        Image iconBg = Img(card.transform, "IconBg", "BasicFrame_Circle_H70_White_Bg", Color.white);
        iconBg.rectTransform.Top(0, -40, 280, 280);
        Image thum = Img(card.transform, "Thum", null, Color.white);
        thum.rectTransform.Top(0, -50, 260, 260);
        thum.preserveAspect = true;
        TMP_Text name = Label(card.transform, "Name", "기사", 56, Color.white, TextAlignmentOptions.Center, true);
        name.rectTransform.Top(0, -340, 340, 80);
        TMP_Text desc = Label(card.transform, "Desc", "물리 · 근거리 범위 공격", 30, SOFT, TextAlignmentOptions.Top);
        desc.rectTransform.Top(0, -430, 320, 130);
        Image check = Img(card.transform, "Selected", "Icon_Check", GOLD);
        check.rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-30, -30), new Vector2(90, 90));
        check.gameObject.SetActive(false);

        var heroCard = card.gameObject.AddComponent<AdHeroCard>();
        heroCard.thumImage = thum;
        heroCard.nameText = name;
        heroCard.descText = desc;
        heroCard.borderImage = iconBg;
        heroCard.selectedMark = check.gameObject;

        var panel = root.gameObject.AddComponent<AdHeroSelectPanel>();
        panel.window = window;
        panel.titleText = title;
        panel.cardTemplate = heroCard;
        root.gameObject.SetActive(false);
        return panel;
    }

    // 새 스킬 화면
    static AdSkillPanel BuildSkillPanel(RectTransform canvas)
    {
        RectTransform root = Node(canvas, "SkillPanel").Stretch();
        Dim(root, 0.75f);
        RectTransform window = Part(root, "Popup_Box_01_DecoBorder", "Window").Center(0, 60, 940, 1000);
        NoRaycast(window.gameObject);
        TMP_Text header = Label(window, "Header", "새 스킬 획득!", 72, GOLD, TextAlignmentOptions.Center, true);
        header.rectTransform.Top(0, -50, 900, 100);
        Image glow = Img(window, "IconGlow", "FxCoreGlow", new Color(1f, 0.83f, 0.35f, 0.7f));
        glow.rectTransform.Top(0, -150, 440, 440);
        Image frame = Img(window, "IconFrame", "BasicFrame_Rectangle_01~04_Bg", Hex("1E1E1E"));
        frame.rectTransform.Top(0, -250, 240, 240);
        Image icon = Img(frame.transform, "Icon", null, Color.white);
        icon.rectTransform.Stretch(18, 18, 18, 18);
        icon.preserveAspect = true;
        TMP_Text stage = Label(window, "Stage", "2단계 스킬", 36, GOLD, TextAlignmentOptions.Center);
        stage.rectTransform.Top(0, -510, 800, 50);
        TMP_Text name = Label(window, "Name", "칼날 회오리", 64, Color.white, TextAlignmentOptions.Center, true);
        name.rectTransform.Top(0, -565, 800, 90);
        TMP_Text desc = Label(window, "Desc", "스킬 설명", 34, SOFT, TextAlignmentOptions.Top);
        desc.rectTransform.Top(0, -665, 800, 170);
        Button confirm = MakeButton(window, "Button_02_Green", "ConfirmButton", "확인", 56, new Vector2(380, 130));
        ((RectTransform)confirm.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(380, 130));

        var panel = root.gameObject.AddComponent<AdSkillPanel>();
        panel.window = window;
        panel.iconImage = icon;
        panel.stageText = stage;
        panel.nameText = name;
        panel.descText = desc;
        panel.confirmButton = confirm;
        panel.iconGlow = glow.rectTransform;
        root.gameObject.SetActive(false);
        return panel;
    }

    // 슬롯머신 (릴 3줄 + 스핀 버튼, 화면 아래에서 올라옴)
    const float REEL_W = 240f, REEL_H = 260f, CELL = 190f, CELL_IMG = 170f;

    static AdSlotMachine BuildSlotMachine(RectTransform canvas)
    {
        RectTransform root = Node(canvas, "SlotMachine").Stretch();
        RectTransform panel = Node(root, "Panel").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 220), new Vector2(1000, 600));
        Img(panel, "Bg", "BasicFrame_Rectangle_01~04_Bg", DARK, true).rectTransform.Stretch();
        Img(panel, "Deco", "Popup_Box_02_White_DecoLine", Hex("635D5A")).rectTransform.Stretch();
        TMP_Text title = Label(panel, "Title", "미니언 뽑기!", 60, GOLD, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, -24, 700, 90);

        var reels = new AdSlotReel[3]; // 예티·썬더·오빗 (Ad1.slotPicks 순서 = 릴 순서)
        for (int i = 0; i < reels.Length; i++)
            reels[i] = BuildReel(panel, i, (i - (reels.Length - 1) / 2f) * 300f);

        Button spin = MakeButton(panel, "Button_02_Yellow", "SpinButton", "스핀!", 56, new Vector2(340, 120));
        ((RectTransform)spin.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(340, 120));

        Image fly = Img(root, "FlyIcon", null, Color.white);
        fly.rectTransform.Center(0, 0, CELL_IMG, CELL_IMG);
        fly.preserveAspect = true;
        fly.gameObject.SetActive(false);

        var slot = root.gameObject.AddComponent<AdSlotMachine>();
        slot.panel = panel;
        slot.shownY = 220f;
        slot.hiddenY = -900f;
        slot.reels = reels;
        slot.spinButton = spin;
        slot.flyIconTemplate = fly;
        root.gameObject.SetActive(false);
        return slot;
    }

    static AdSlotReel BuildReel(RectTransform panel, int idx, float x)
    {
        RectTransform reel = Node(panel, $"Reel{idx}").Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, -270), new Vector2(REEL_W, REEL_H));
        Image glow = Img(reel, "ResultGlow", "FxCoreGlow", new Color(1f, 0.83f, 0.35f, 0.8f));
        glow.rectTransform.Center(0, 0, REEL_W + 120, REEL_H + 120);
        glow.gameObject.SetActive(false);
        Img(reel, "Window", "BasicFrame_Rectangle_01~04_Bg", REEL).rectTransform.Stretch();
        RectTransform view = Node(reel, "Viewport").Stretch(8, 8, 8, 8);
        view.gameObject.AddComponent<RectMask2D>();
        var cells = new Image[5];
        for (int c = 0; c < cells.Length; c++)
        {
            cells[c] = Img(view, $"Cell{c}", null, Color.white);
            cells[c].rectTransform.Center(0, (2 - c) * CELL, CELL_IMG, CELL_IMG);
            cells[c].preserveAspect = true;
        }
        // 위아래 그늘 + 가운데 줄 표시
        Img(reel, "ShadeTop", null, new Color(0, 0, 0, 0.45f)).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(REEL_W, 36));
        Img(reel, "ShadeBottom", null, new Color(0, 0, 0, 0.45f)).rectTransform
            .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(REEL_W, 36));
        Img(reel, "MarkL", "LineFrame_01_s_White", Hex("C9A24A")).rectTransform.Center(-REEL_W / 2 - 14, 0, 20, 8);
        Img(reel, "MarkR", "LineFrame_01_s_White", Hex("C9A24A")).rectTransform.Center(REEL_W / 2 + 14, 0, 20, 8);

        var r = reel.gameObject.AddComponent<AdSlotReel>();
        r.cells = cells;
        r.cellHeight = CELL;
        r.resultGlow = glow.gameObject;
        return r;
    }

    // (2026-12-17 사용자) 스킬 발동 버튼: 하단 가운데 원형 + 스킬 아이콘 (새 스킬 창 뒤 손가락이 누름)
    static Button BuildSkillButton(RectTransform canvas, out Image icon)
    {
        RectTransform root = Node(canvas, "SkillButton").Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 280), new Vector2(240, 240));
        Image bg = Img(root, "Bg", "BasicFrame_Circle_H70_White_Bg", Hex("1E1E1E"), true);
        bg.rectTransform.Stretch();
        Img(root, "Border", "BasicFrame_Circle_H70_White_Border", GOLD).rectTransform.Stretch();
        icon = Img(root, "Icon", null, Color.white);
        icon.rectTransform.Stretch(34, 34, 34, 34);
        icon.preserveAspect = true;
        Button b = OnClick(root.gameObject, null, bg);
        root.gameObject.SetActive(false);
        return b;
    }

    // 이미 만든 AdCanvas에 스킬 버튼만 추가 (다른 UI는 그대로, 손가락보다 아래)
    [MenuItem("Tools/Ad/Ad1/3. Add Skill Button To AdCanvas")]
    static void AddSkillButton()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject canvasGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == CANVAS_NAME);
        Ad1 director = Object.FindFirstObjectByType<Ad1>(FindObjectsInactive.Include);
        if (scene.path != AD1_SCENE || canvasGo == null || director == null)
        {
            EditorUtility.DisplayDialog("Ad1 UI 없음", "Ad1 씬을 열고 먼저 2번 메뉴로 AdCanvas를 만드세요.", "확인");
            return;
        }
        if (canvasGo.transform.Find("SkillButton") != null)
        {
            Debug.Log("[Ad1SceneBuilder] SkillButton이 이미 있음 → 연결만");
        }
        else
        {
            ClearCache();
            BuildSkillButton((RectTransform)canvasGo.transform, out _);
            Undo.RegisterCreatedObjectUndo(canvasGo.transform.Find("SkillButton").gameObject, "Add Skill Button");
        }
        Transform sb = canvasGo.transform.Find("SkillButton");
        Transform finger = canvasGo.transform.Find("Finger");
        if (finger != null)
            sb.SetSiblingIndex(finger.GetSiblingIndex()); // 손가락 바로 아래
        Undo.RecordObject(director, "Link Skill Button");
        director.skillButton = sb.GetComponent<Button>();
        director.skillButtonIcon = sb.Find("Icon").GetComponent<Image>();
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Ad1SceneBuilder] SkillButton 추가·연결 완료 (씬 저장은 직접)");
    }

    // 손가락: 튜토리얼(FirstPlayTutorial) 손가락 그림·크기·피벗을 그대로 가져옴 (없으면 빈 그림)
    static AdFinger BuildFinger(RectTransform canvas)
    {
        Sprite sprite = null;
        Vector2 size = new Vector2(160, 160), pivot = new Vector2(0.5f, 1f);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TUTORIAL_PREFAB);
        TutorialCanvas tc = prefab != null ? prefab.GetComponentInChildren<TutorialCanvas>(true) : null;
        if (tc != null && tc.finger != null)
        {
            Image src = tc.finger.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.sprite != null);
            if (src != null)
            {
                sprite = src.sprite;
                size = src.rectTransform.rect.size;
            }
            pivot = tc.finger.pivot;
        }
        if (sprite == null)
            Debug.LogWarning("[Ad1SceneBuilder] 튜토리얼 손가락 그림을 못 찾음 → AdCanvas/Finger에 그림을 직접 넣으세요");
        Image img = Img(canvas, "Finger", null, Color.white);
        img.sprite = sprite;
        img.preserveAspect = true;
        img.rectTransform.Place(new Vector2(0.5f, 0.5f), pivot, Vector2.zero, size);
        var finger = img.gameObject.AddComponent<AdFinger>();
        finger.body = img.rectTransform;
        img.gameObject.SetActive(false);
        return finger;
    }
}
