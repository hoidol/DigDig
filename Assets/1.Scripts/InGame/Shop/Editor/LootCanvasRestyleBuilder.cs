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
