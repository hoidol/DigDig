using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-13 사용자) 멀티 진행 방식(브레이크타임 없음, 하단 카드 창 상시)에 필요한 씬 UI
//   (2026-12-13) 하단 게임 UI가 씬 분리됨(Tools/InGame/Split Game UI Scenes) → ①~③도 MultiGameUI 씬 BottomGameCanvas(GameBottomUI) 아래에 만듦
//   ① BottomGameCanvas/Panel/MultiTabBar = 하단 탭 [성장][용사] (NextWaveButton 모양 복사, 번역 Multi_Tab_Growth·Multi_Tab_Hero)
//              ② BottomGameCanvas/Panel/HeroSkillHudSlot_Multi = [용사] 탭에서 용사 스킬 HUD 자리 (탭 줄 바로 위)
//              ③ DiceCoinPanel/GainText = wave 시작 "+3" 글씨 (꺼 둔 채, DiceCoinPanel.ShowGain)
//   MultiGameUI 씬: ④ PlayersSlot_Wave(참가자 목록 자리) = 카드 창(550) 바로 위
//   다시 실행해도 이미 있는 건 새로 만들지 않음 (자리·모양은 씬에서 고친 그대로)
public static class MultiRuleUiBuilder
{
    const string MULTI_UI_SCENE = "Assets/4.Scenes/MultiGameUI.unity";
    const float CARD_PANEL_H = 550f;  // BreaktimePanel 높이
    const float HUD_H = 323.25f;      // HeroSkillHud 높이
    const string SLOT_NAME = "HeroSkillHudSlot_Multi";
    const string GAIN_NAME = "GainText";
    const string TAB_BAR_NAME = "MultiTabBar";
    const float TAB_BOTTOM = 12f, TAB_H = 104f, TAB_W = 280f, TAB_GAP = 20f;
    const float TAB_TOP = TAB_BOTTOM + TAB_H + 8f;   // 탭 줄 위 = 용사 스킬 HUD 자리
    const float PLAYERS_Y = CARD_PANEL_H + 8f;       // 참가자 목록 = 카드 창 위
    const float OLD_HUD_SLOT_Y = CARD_PANEL_H;       // 이전(탭 전) 자동 자리 → 다시 실행하면 탭 위로
    const float OLD_PLAYERS_Y = 882f;

    [MenuItem("Tools/Multi/Add Multi Rule UI")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[MultiRuleUI] 플레이 중에는 실행 안 함");
            return;
        }
        BuildBottom();
        BuildMultiUi();
    }

    // (2026-12-13 사용자) 멀티 다시 뽑기 버튼: 글씨 아래 값 칸 = [주사위 코인 아이콘] 2 → 값 칸(PricePanel, 가로 정렬) 맨 앞에 아이콘
    //   그림 = 같은 판의 DiceCoinPanel 아이콘. 열린 씬(MultiGameUI)에서 실행, 이미 있으면 연결만. 씬 저장은 직접
    [MenuItem("Tools/Multi/Add Reroll Dice Icon")]
    public static void BuildRerollDiceIcon()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[MultiRuleUI] 플레이 중에는 실행 안 함");
            return;
        }
        Scene scene = SceneManager.GetSceneByPath(MULTI_UI_SCENE);
        MinionOfferSystem offer = scene.isLoaded ? FindInScene<MinionOfferSystem>(scene) : null;
        if (offer == null || offer.rerollButton == null || offer.rerollCount == null)
        {
            Debug.LogWarning("[MultiRuleUI] MultiGameUI 씬을 열고 실행 (다시 뽑기 버튼·값 글씨 연결 필요)");
            return;
        }
        Transform price = offer.rerollCount.transform.parent;
        Transform existing = price.Find("DiceIcon");
        UnityEngine.UI.Image icon = existing != null ? existing.GetComponent<UnityEngine.UI.Image>() : null;
        if (icon == null)
        {
            DiceCoinPanel dice = FindInScene<DiceCoinPanel>(scene);
            UnityEngine.UI.Image src = dice != null ? dice.GetComponentInChildren<UnityEngine.UI.Image>(true) : null;
            foreach (UnityEngine.UI.Image img in dice != null ? dice.GetComponentsInChildren<UnityEngine.UI.Image>(true) : new UnityEngine.UI.Image[0])
                if (img.gameObject.name == "Image") { src = img; break; }
            var go = new GameObject("DiceIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            go.layer = 5;
            Undo.RegisterCreatedObjectUndo(go, "Add Reroll Dice Icon");
            var rt = (RectTransform)go.transform;
            rt.SetParent(price, false);
            rt.SetAsFirstSibling();
            float h = ((RectTransform)price).sizeDelta.y;
            rt.sizeDelta = new Vector2(h - 6f, h - 6f);
            icon = go.GetComponent<UnityEngine.UI.Image>();
            icon.sprite = src != null ? src.sprite : null;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }
        Undo.RecordObject(offer, "Add Reroll Dice Icon");
        offer.rerollDiceIcon = icon;
        EditorUtility.SetDirty(offer);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[MultiRuleUI] 다시 뽑기 값 칸에 주사위 코인 아이콘 연결 (씬 저장은 직접)");
    }

    // (2026-12-17 사용자) 멀티 슬롯 잠금 버튼: 다시 뽑기 버튼(RerollButton)을 복사해 바로 아래에 SlotLockButton("잠그기" + [주사위 코인] 1)
    //   + 카드 줄(MinionOfferPanel) 오른쪽 위 자물쇠 SlotLockMark(Icon_Lock, 잠긴 동안만 켬). 열린 MultiGameUI 씬에서 실행, 이미 있으면 연결만. 씬 저장은 직접
    [MenuItem("Tools/Multi/Add Slot Lock Button")]
    public static void BuildSlotLockButton()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[MultiRuleUI] 플레이 중에는 실행 안 함");
            return;
        }
        Scene scene = SceneManager.GetSceneByPath(MULTI_UI_SCENE);
        MinionOfferSystem offer = scene.isLoaded ? FindInScene<MinionOfferSystem>(scene) : null;
        if (offer == null || offer.rerollButton == null)
        {
            Debug.LogWarning("[MultiRuleUI] MultiGameUI 씬을 열고 실행 (다시 뽑기 버튼 연결 필요)");
            return;
        }
        Transform parent = offer.rerollButton.transform.parent;
        Transform existing = parent.Find("SlotLockButton");
        GameObject go;
        if (existing != null)
            go = existing.gameObject;
        else
        {
            go = Object.Instantiate(offer.rerollButton.gameObject, parent, false);
            Undo.RegisterCreatedObjectUndo(go, "Add Slot Lock Button");
            go.name = "SlotLockButton";
            go.SetActive(true);
            go.transform.SetSiblingIndex(offer.rerollButton.transform.GetSiblingIndex() + 1);
            var rt = (RectTransform)go.transform;
            var src = (RectTransform)offer.rerollButton.transform;
            rt.sizeDelta = new Vector2(src.sizeDelta.x, 110f);
            rt.anchoredPosition = src.anchoredPosition + new Vector2(0f, -(src.sizeDelta.y + rt.sizeDelta.y) * 0.5f - 6f);
            go.GetComponent<UnityEngine.UI.Button>().onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            foreach (TranslateText t in go.GetComponentsInChildren<TranslateText>(true))
                Object.DestroyImmediate(t); // 글씨는 코드가 잠금 상태에 따라 바꿈
            Transform ad = go.transform.Find("PricePanel/AD");
            if (ad != null)
                Object.DestroyImmediate(ad.gameObject);
        }
        TMP_Text label = null, count = null;
        foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.transform.parent.name == "PricePanel")
                count = t;
            else if (label == null)
                label = t;
        }
        if (label != null)
            label.text = "잠그기";
        if (count != null)
        {
            count.text = MultiGame.MULTI_SLOT_LOCK_DICE_COIN.ToString();
            EditorUtility.SetDirty(count);
        }
        Transform price = go.transform.Find("PricePanel");
        Transform diceIcon = price != null ? price.Find("DiceIcon") : null;
        if (diceIcon != null)
            diceIcon.gameObject.SetActive(true);

        // 자물쇠 표시 = 카드 줄 오른쪽 위
        Transform markT = offer.transform.Find("SlotLockMark");
        if (markT == null)
        {
            var mgo = new GameObject("SlotLockMark", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            mgo.layer = 5;
            Undo.RegisterCreatedObjectUndo(mgo, "Add Slot Lock Button");
            var mrt = (RectTransform)mgo.transform;
            mrt.SetParent(offer.transform, false);
            mrt.SetAsLastSibling();
            mrt.anchorMin = mrt.anchorMax = new Vector2(1f, 1f);
            mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.anchoredPosition = new Vector2(-16f, -16f);
            mrt.sizeDelta = new Vector2(72f, 72f);
            var img = mgo.GetComponent<UnityEngine.UI.Image>();
            img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/UI/Icon/Icon_Lock.png");
            img.preserveAspect = true;
            img.raycastTarget = false;
            mgo.SetActive(false);
            markT = mrt;
        }

        Undo.RecordObject(offer, "Add Slot Lock Button");
        offer.slotLockButton = go.GetComponent<UnityEngine.UI.Button>();
        offer.slotLockText = label;
        offer.slotLockPrice = price != null ? price.gameObject : null;
        offer.slotLockMark = markT.gameObject;
        EditorUtility.SetDirty(offer);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[MultiRuleUI] SlotLockButton(다시 뽑기 아래) · SlotLockMark(카드 줄 오른쪽 위) 연결 (씬 저장은 직접)");
    }

    static Scene OpenOrGet(string path, out bool opened)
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

    static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            T c = r.GetComponentInChildren<T>(true);
            if (c != null)
                return c;
        }
        return null;
    }

    static void BuildBottom()
    {
        Scene scene = OpenOrGet(MULTI_UI_SCENE, out bool opened);
        GameBottomUI bottom = FindInScene<GameBottomUI>(scene);
        DiceCoinPanel dice = FindInScene<DiceCoinPanel>(scene);
        if (bottom == null || dice == null)
        {
            Debug.LogWarning("[MultiRuleUI] MultiGameUI 씬에 GameBottomUI·DiceCoinPanel 없음 → 메뉴 Tools/InGame/Split Game UI Scenes 먼저");
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
            return;
        }

        // ① 용사 스킬 HUD 자리 (HUD와 같은 앵커: 아래 가로 꽉 채움, 피봇 아래)
        Transform hudParent = bottom.heroSkillHud != null ? bottom.heroSkillHud.transform.parent : bottom.transform;
        Transform slotT = hudParent.Find(SLOT_NAME);
        if (slotT == null)
        {
            var go = new GameObject(SLOT_NAME, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Add Multi Rule UI");
            go.transform.SetParent(hudParent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, TAB_TOP);
            rt.sizeDelta = new Vector2(0f, HUD_H); // 크기는 표시용 (HUD는 위치·앵커만 따라감)
            slotT = rt;
        }
        else if (Mathf.Approximately(((RectTransform)slotT).anchoredPosition.y, OLD_HUD_SLOT_Y))
        {
            Undo.RecordObject(slotT, "Add Multi Rule UI");
            ((RectTransform)slotT).anchoredPosition = new Vector2(0f, TAB_TOP); // 이전 자리(카드 창 위) → 탭 줄 위
        }
        BuildTabs(bottom, hudParent);
        Undo.RecordObject(bottom, "Add Multi Rule UI");
        bottom.multiHeroSkillHudSlot = (RectTransform)slotT;
        EditorUtility.SetDirty(bottom);

        // ② "+3" 글씨 = 코인 글씨 복사 (위쪽, 연두, 꺼 둠)
        Transform gainT = dice.transform.Find(GAIN_NAME);
        if (gainT == null && dice.coinText != null)
        {
            TMP_Text gain = Object.Instantiate(dice.coinText, dice.transform);
            Undo.RegisterCreatedObjectUndo(gain.gameObject, "Add Multi Rule UI");
            gain.name = GAIN_NAME;
            foreach (TranslateText t in gain.GetComponentsInChildren<TranslateText>(true))
                Object.DestroyImmediate(t);
            gain.text = "+3";
            gain.color = new Color(0.55f, 1f, 0.35f);
            gain.fontStyle |= FontStyles.Bold;
            gain.alignment = TextAlignmentOptions.Center;
            gain.raycastTarget = false;
            var rt = gain.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 60f);
            rt.sizeDelta = new Vector2(160f, 60f);
            gain.gameObject.SetActive(false);
            gainT = gain.transform;
        }
        if (gainT != null)
        {
            Undo.RecordObject(dice, "Add Multi Rule UI");
            dice.gainText = gainT.GetComponent<TMP_Text>();
            EditorUtility.SetDirty(dice);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log($"[MultiRuleUI] MultiGameUI: {TAB_BAR_NAME}([성장][용사] 탭) · {SLOT_NAME}(용사 탭 HUD 자리) · DiceCoinPanel/{GAIN_NAME}(\"+3\") 연결 → 씬 저장");
    }

    // 탭 줄 = 맨 아래 가운데 [성장][용사]. 버튼 모양 = NextWaveButton 복사 (멀티에선 안 쓰는 버튼)
    static void BuildTabs(GameBottomUI bottom, Transform parent)
    {
        Transform bar = parent.Find(TAB_BAR_NAME);
        if (bar == null)
        {
            var go = new GameObject(TAB_BAR_NAME, typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup));
            Undo.RegisterCreatedObjectUndo(go, "Add Multi Rule UI");
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, TAB_BOTTOM);
            rt.sizeDelta = new Vector2(TAB_W * 2 + TAB_GAP, TAB_H);
            var layout = go.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = TAB_GAP;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            bar = rt;
        }
        bar.SetAsLastSibling(); // 다른 하단 UI 위에 그려짐
        MinionOfferSystem offer = bottom.GetComponentInChildren<MinionOfferSystem>(true);
        UnityEngine.UI.Button template = offer != null ? offer.nextButton : null;
        UnityEngine.UI.Button growth = Tab(bar, template, "GrowthTab", "Multi_Tab_Growth", "성장");
        UnityEngine.UI.Button hero = Tab(bar, template, "HeroTab", "Multi_Tab_Hero", "용사");
        Undo.RecordObject(bottom, "Add Multi Rule UI");
        bottom.multiTabBar = bar.gameObject;
        bottom.multiGrowthTabButton = growth;
        bottom.multiHeroTabButton = hero;
        EditorUtility.SetDirty(bottom);
    }

    static UnityEngine.UI.Button Tab(Transform bar, UnityEngine.UI.Button template, string name, string key, string label)
    {
        Transform t = bar.Find(name);
        if (t != null)
            return t.GetComponent<UnityEngine.UI.Button>();
        GameObject go;
        if (template != null)
        {
            go = Object.Instantiate(template.gameObject, bar, false);
            go.SetActive(true);
        }
        else
            go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        Undo.RegisterCreatedObjectUndo(go, "Add Multi Rule UI");
        go.name = name;
        go.transform.SetParent(bar, false);
        var button = go.GetComponent<UnityEngine.UI.Button>();
        button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        TMP_Text text = go.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            var tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tgo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tgo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            text = tgo.GetComponent<TMP_Text>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 44;
        }
        text.text = label;
        text.enableAutoSizing = true;
        text.fontSizeMax = 52;
        TranslateText tr = text.GetComponent<TranslateText>();
        if (tr == null) // (Unity 오브젝트는 ?? 대신 == null)
            tr = text.gameObject.AddComponent<TranslateText>();
        foreach (TranslateText other in go.GetComponentsInChildren<TranslateText>(true))
            if (other != tr)
                Object.DestroyImmediate(other);
        tr.text = text;
        tr.key = key;
        return button;
    }

    static void BuildMultiUi()
    {
        Scene scene = OpenOrGet(MULTI_UI_SCENE, out bool opened);
        MultiPlayersPanel p = FindInScene<MultiPlayersPanel>(scene);
        if (p == null || p.waveSlot == null)
        {
            Debug.LogWarning("[MultiRuleUI] MultiGameUI 씬에 MultiPlayersPanel·PlayersSlot_Wave 없음 (Tools/UI/MultiGameUI/Apply Players Bottom + Chat 먼저)");
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
            return;
        }
        // 참가자 목록 = 카드 창 + 용사 스킬 HUD 위 (아직 카드 창보다 아래 있을 때만 올림 → 다시 실행해도 그대로)
        float wy = p.waveSlot.anchoredPosition.y;
        if (wy < CARD_PANEL_H || Mathf.Approximately(wy, OLD_PLAYERS_Y))
        {
            Undo.RecordObject(p.waveSlot, "Add Multi Rule UI");
            p.waveSlot.anchoredPosition = new Vector2(p.waveSlot.anchoredPosition.x, PLAYERS_Y);
            EditorUtility.SetDirty(p.waveSlot);
        }
        float y = p.waveSlot.anchoredPosition.y;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log($"[MultiRuleUI] MultiGameUI: PlayersSlot_Wave y = {y} (카드 창 + HUD 위) → 씬 저장");
    }
}
