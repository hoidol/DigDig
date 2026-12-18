using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-16 사용자) 열린(활성) 씬(InGame / MultiGame)의 LootCanvas 고치기 (이미 고쳤으면 다시 해도 같은 결과)
//   1) GoldPanel 삭제 (보유 다이스 코인은 브레이크타임 자원 줄에 있음)
//   2) RefreshButton = SingleGameUI의 BreaktimePanel/RerollButton 모양 복사 (회색 버튼 + "다시 뽑기" + 아래 알약 칸)
//        알약 칸 = DiceGroup(다이스 코인 그림 + 가격 = refreshPriceText) / AdGroup(광고 그림) 중 하나 (LootCanvas가 켜고 끔)
//   3) ItemShopCard의 PricePanel 삭제 → 같은 자리에 MergePanel(고르면 바로 합성되는 아이템: 아이콘 + "{이름} 합성", 없으면 꺼짐)
//   모양·위치는 씬에서 직접 수정, 씬 저장은 직접
//   ※ UI Picker 후보(LootCanvasCandidates)는 그대로 → 후보를 다시 [씬에 적용]하면 이 메뉴를 한 번 더 실행
public static class LootCanvasRestyleBuilder
{
    const string SINGLE_UI_SCENE = "Assets/4.Scenes/SingleGameUI.unity";
    const string REROLL_PATH = "BottomGameCanvas/Panel/BreaktimePanel/RerollButton";
    const string DICE_ICON = "Assets/Resources/Icons/Currency/DiceCoin.png";
    static readonly Color PILL = Hex("1E1C1C");

    [MenuItem("Tools/InGame/Restyle Loot Canvas (Reroll Button + Merge Preview)")]
    public static void Build()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        LootCanvas lc = Object.FindObjectsByType<LootCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        if (lc == null)
        {
            EditorUtility.DisplayDialog("Loot Canvas", "열린(활성) 씬에 LootCanvas가 없어요. InGame 또는 MultiGame 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        ClearCache();
        Undo.RecordObject(lc, "Restyle Loot Canvas");
        Transform box = lc.transform.Find("Panel");

        // 1) GoldPanel
        Transform gold = box != null ? box.Find("GoldPanel") : null;
        if (gold != null)
            Undo.DestroyObjectImmediate(gold.gameObject);
        lc.goldText = null;

        // 2) 다시 뽑기 버튼
        if (!RestyleRefresh(lc, box))
            return;

        // 3) 카드: 가격 칸 → 합성 미리보기
        foreach (ItemShopCard card in lc.cards ?? new ItemShopCard[0])
            if (card != null)
                RestyleCard(card);

        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = lc.refreshButton != null ? lc.refreshButton.gameObject : lc.gameObject;
        Debug.Log($"[LootCanvasRestyle] {scene.name}: GoldPanel 삭제 · RefreshButton = RerollButton 모양(다이스 코인) · 카드 {lc.cards?.Length ?? 0}장 가격 칸 → 합성 미리보기 (씬 저장은 직접)");
    }

    // (2026-12-17 사용자) 전리품 선택 창엔 고를 아이템만: 보유 아이템 영역(구분선·보유 아이템 제목·보유 수·칸·안내 글씨) 삭제 + 창 높이 줄임
    //   보유 아이템은 장비 창(브레이크타임 [장비] 버튼)에서 봄. 열린(활성) 씬의 LootCanvas, 이미 지웠으면 그대로
    [MenuItem("Tools/InGame/Remove Owned Items From Loot Canvas")]
    public static void RemoveOwned()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        LootCanvas lc = Object.FindObjectsByType<LootCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        Transform box = lc != null ? lc.transform.Find("Panel") : null;
        if (box == null)
        {
            EditorUtility.DisplayDialog("Loot Canvas", "열린(활성) 씬에 LootCanvas/Panel이 없어요. InGame 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        Undo.RecordObject(lc, "Remove Owned From Loot Canvas");
        int removed = 0;
        foreach (string n in new[] { "Line", "OwnedHeader", "Slots", "HintText" })
        {
            Transform t = box.Find(n);
            if (t == null)
                continue;
            Undo.DestroyObjectImmediate(t.gameObject);
            removed++;
        }
        lc.slots = new ItemShopSlot[0];
        lc.ownedCountText = null;
        // 창 아래 = 다시 뽑기 줄 아래 + 여백
        var rt = (RectTransform)box;
        var refresh = box.Find("RefreshRow") as RectTransform;
        if (removed > 0 && refresh != null)
        {
            Undo.RecordObject(rt, "Remove Owned From Loot Canvas");
            float bottom = -refresh.anchoredPosition.y + refresh.sizeDelta.y + 70f; // 위 기준 자식이라 높이만 바꾸면 됨
            float oldH = rt.sizeDelta.y;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, bottom);
            rt.anchoredPosition += new Vector2(0, (oldH - bottom) * (rt.pivot.y - 0.5f)); // 가운데 기준이면 그대로
        }
        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[LootCanvasRestyle] {scene.name}: 보유 아이템 영역 {removed}개 삭제, 창 높이 {rt.sizeDelta.y:0} (씬 저장은 직접)");
    }

    // (2026-12-18 사용자) 보유 아이템 영역 다시 넣기 (옛날 UI처럼 전리품 3장 아래에 보유 칸 ItemManager.MAX_SLOTS개, 누르면 설명 창 → [버리기])
    //   열린(활성) 씬의 LootCanvas. 이미 있으면 지우고 다시 만듦. 창 높이 = 영역 아래 + 여백. 씬 저장은 직접
    [MenuItem("Tools/InGame/Add Owned Items To Loot Canvas")]
    public static void AddOwned()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        LootCanvas lc = Object.FindObjectsByType<LootCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        Transform box = lc != null ? lc.transform.Find("Panel") : null;
        var refresh = box != null ? box.Find("RefreshRow") as RectTransform : null;
        if (box == null || refresh == null)
        {
            EditorUtility.DisplayDialog("Loot Canvas", "열린(활성) 씬에 LootCanvas/Panel/RefreshRow가 없어요. InGame 또는 MultiGame 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        Undo.RecordObject(lc, "Add Owned To Loot Canvas");
        foreach (string n in new[] { "Line", "OwnedHeader", "Slots", "HintText" })
        {
            Transform t = box.Find(n);
            if (t != null)
                Undo.DestroyObjectImmediate(t.gameObject);
        }
        var rt = (RectTransform)box;
        float top = refresh.anchoredPosition.y - refresh.sizeDelta.y - 30f; // 다시 뽑기 줄 아래 (위 기준 자식)
        float bottom = LootCanvasCandidates.BuildOwnedArea(lc, rt, top, Mathf.Min(rt.sizeDelta.x - 40f, 1040f));
        foreach (string n in new[] { "Line", "OwnedHeader", "Slots", "HintText" })
            if (box.Find(n) != null)
                Undo.RegisterCreatedObjectUndo(box.Find(n).gameObject, "Add Owned To Loot Canvas");
        Undo.RecordObject(rt, "Add Owned To Loot Canvas");
        float oldH = rt.sizeDelta.y;
        float newH = -bottom + 60f;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, newH);
        rt.anchoredPosition += new Vector2(0, (oldH - newH) * (rt.pivot.y - 0.5f));
        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[LootCanvasRestyle] {scene.name}: 보유 아이템 칸 {lc.slots.Length}개 추가, 창 높이 {newH:0} (씬 저장은 직접)");
    }

    // (2026-12-18 사용자) MultiGame 씬 전리품 창 = InGame 씬 LootCanvas를 그대로 복사 (MultiGame엔 예전 상점 모양이 남아 있었음)
    //   MultiGame 씬이 활성일 때 실행: InGame 씬을 잠깐 같이 열어 LootCanvas를 복사 → 예전 LootCanvas 자리(부모·순서)에 넣고 예전 것 삭제
    //   Canvas의 카메라·정렬 값은 예전 MultiGame 것을 유지. InGame 씬은 저장 없이 닫음. MultiGame 씬 저장은 직접
    const string INGAME_SCENE = "Assets/4.Scenes/InGame.unity";

    [MenuItem("Tools/InGame/Copy Loot Canvas From InGame To Active Scene")]
    public static void CopyFromInGame()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path == INGAME_SCENE)
        {
            EditorUtility.DisplayDialog("Loot Canvas", "InGame이 아닌 씬(MultiGame)을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        LootCanvas old = Object.FindObjectsByType<LootCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        bool wasOpen = SceneManager.GetSceneByPath(INGAME_SCENE).isLoaded;
        Scene src = wasOpen ? SceneManager.GetSceneByPath(INGAME_SCENE) : EditorSceneManager.OpenScene(INGAME_SCENE, OpenSceneMode.Additive);
        try
        {
            LootCanvas from = Object.FindObjectsByType<LootCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(l => l.gameObject.scene == src);
            if (from == null)
            {
                Debug.LogWarning("[LootCanvasRestyle] InGame 씬에 LootCanvas 없음");
                return;
            }
            GameObject copy = Object.Instantiate(from.gameObject);
            copy.name = from.gameObject.name;
            SceneManager.MoveGameObjectToScene(copy, scene);
            Undo.RegisterCreatedObjectUndo(copy, "Copy Loot Canvas");
            if (old != null)
            {
                copy.transform.SetParent(old.transform.parent, false);
                copy.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
                copy.SetActive(old.gameObject.activeSelf);
                Canvas oc = old.GetComponent<Canvas>(), nc = copy.GetComponent<Canvas>();
                if (oc != null && nc != null)
                {
                    nc.renderMode = oc.renderMode;
                    nc.worldCamera = oc.worldCamera;
                    nc.planeDistance = oc.planeDistance;
                    nc.sortingLayerID = oc.sortingLayerID;
                    nc.sortingOrder = oc.sortingOrder;
                }
                Undo.DestroyObjectImmediate(old.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = copy;
            Debug.Log($"[LootCanvasRestyle] {scene.name}: LootCanvas를 InGame 것으로 교체 (씬 저장은 직접)");
        }
        finally
        {
            if (!wasOpen)
                EditorSceneManager.CloseScene(src, true);
            SceneManager.SetActiveScene(scene);
        }
    }

    // ---------- 2) RefreshButton ----------
    static bool RestyleRefresh(LootCanvas lc, Transform box)
    {
        Transform parent = lc.refreshButton != null ? lc.refreshButton.transform.parent : box != null ? box.Find("RefreshRow") : null;
        if (parent == null)
        {
            Debug.LogWarning("[LootCanvasRestyle] RefreshButton(또는 Panel/RefreshRow) 없음 → 다시 뽑기 버튼은 그대로");
            return true;
        }
        GameObject copy = CopyRerollButton(parent);
        if (copy == null)
        {
            EditorUtility.DisplayDialog("Loot Canvas", $"{SINGLE_UI_SCENE}에서 {REROLL_PATH}를 못 찾았어요.", "확인");
            return false;
        }
        if (lc.refreshButton != null)
            Undo.DestroyObjectImmediate(lc.refreshButton.gameObject);

        var rt = (RectTransform)copy.transform;
        copy.name = "RefreshButton";
        copy.SetActive(true);
        rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, rt.sizeDelta); // 줄 가운데, 크기는 RerollButton 그대로
        foreach (MonoBehaviour m in copy.GetComponents<MonoBehaviour>())
            if (!(m is Button) && !(m is Graphic))
                Object.DestroyImmediate(m);
        Button btn = copy.GetComponent<Button>();
        btn.onClick = new Button.ButtonClickedEvent(); // LootCanvas가 Awake에서 연결

        // 알약 칸: 다이스 코인 + 가격 / 광고
        Transform pill = copy.transform.Find("PricePanel");
        Sprite adSprite = null;
        if (pill != null)
        {
            Image ad = pill.Find("AD")?.GetComponent<Image>();
            adSprite = ad != null ? ad.sprite : null;
            for (int i = pill.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(pill.GetChild(i).gameObject);
            HorizontalLayoutGroup hl = pill.GetComponent<HorizontalLayoutGroup>();
            if (hl != null)
                Object.DestroyImmediate(hl);
        }
        else
        {
            pill = Img(copy.transform, "PricePanel", "RoundSquareBody", PILL).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(170, 40));
        }

        RectTransform dice = Node(pill, "DiceGroup").Stretch();
        Image diceIcon = Img(dice, "DiceIcon", null);
        diceIcon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DICE_ICON);
        diceIcon.preserveAspect = true;
        diceIcon.rectTransform.Center(-22, 0, 36, 36);
        TMP_Text price = Label(dice, "PriceText", "1", 30, Color.white, TextAlignmentOptions.Left, true);
        price.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(2, 0), new Vector2(70, 40));
        price.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform adGroup = Node(pill, "AdGroup").Stretch();
        Image adIcon = Img(adGroup, "AdIcon", null);
        adIcon.sprite = adSprite;
        adIcon.preserveAspect = true;
        adIcon.rectTransform.Center(0, 0, 32, 32);
        adGroup.gameObject.SetActive(false);
        NoRaycast(pill.gameObject);

        lc.refreshButton = btn;
        lc.refreshPriceText = price;
        lc.refreshDiceGroup = dice.gameObject;
        lc.refreshAdGroup = adGroup.gameObject;
        Undo.RegisterCreatedObjectUndo(copy, "Restyle Loot Refresh Button");
        return true;
    }

    // SingleGameUI의 RerollButton을 parent 아래로 복사 (씬이 안 열려 있으면 잠깐 열고 닫음)
    static GameObject CopyRerollButton(Transform parent)
    {
        Scene ui = SceneManager.GetSceneByPath(SINGLE_UI_SCENE);
        bool opened = false;
        if (!ui.isLoaded)
        {
            ui = EditorSceneManager.OpenScene(SINGLE_UI_SCENE, OpenSceneMode.Additive);
            opened = true;
        }
        try
        {
            Transform src = ui.GetRootGameObjects()
                .Select(r => r.name == "BottomGameCanvas" ? r.transform.Find("Panel/BreaktimePanel/RerollButton") : r.transform.Find(REROLL_PATH))
                .FirstOrDefault(t => t != null);
            return src != null ? Object.Instantiate(src.gameObject, parent, false) : null;
        }
        finally
        {
            if (opened)
                EditorSceneManager.CloseScene(ui, true);
        }
    }

    // ---------- 3) 카드 ----------
    static void RestyleCard(ItemShopCard card)
    {
        if (card.mergeObj != null && card.mergeObj.name == LootCardMergeCandidates.MERGE_VIEW)
            return; // (2026-12-17) UI Picker "전리품 카드 합성 표시" 후보를 적용한 카드는 그대로
        Undo.RecordObject(card, "Restyle Loot Card");
        Transform price = card.transform.Find("PricePanel");
        if (price != null)
            Undo.DestroyObjectImmediate(price.gameObject);
        card.priceText = null;
        Transform old = card.transform.Find("MergePanel");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        float w = ((RectTransform)card.transform).sizeDelta.x - 30;
        Image bg = Img(card.transform, "MergePanel", "RoundSquareBody", PILL);
        RectTransform m = bg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 138), new Vector2(w, 56));
        Image frame = Img(m, "IconFrame", "Popup_Box_01~03_White_Border", Color.white);
        frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(46, 46));
        Image icon = Img(frame.transform, "Icon", null);
        icon.preserveAspect = true;
        icon.rectTransform.Center(0, 0, 38, 38);
        TMP_Text text = Label(m, "MergeText", "아이템 합성", 26, Color.white, TextAlignmentOptions.Left, true);
        text.rectTransform.Stretch(62, 0, 8, 0);
        text.enableAutoSizing = true;
        text.fontSizeMin = 16;
        text.fontSizeMax = 26;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        NoRaycast(m.gameObject);
        m.SetSiblingIndex(card.buyButton != null ? card.buyButton.transform.GetSiblingIndex() : m.GetSiblingIndex());
        m.gameObject.SetActive(false);

        card.mergeObj = m.gameObject;
        card.mergeIcon = icon;
        card.mergeGradeImage = frame;
        card.mergeText = text;
        Undo.RegisterCreatedObjectUndo(m.gameObject, "Restyle Loot Card");
        EditorUtility.SetDirty(card);
    }
}
