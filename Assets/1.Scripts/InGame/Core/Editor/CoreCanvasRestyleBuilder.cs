using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-16 사용자) 열린(활성) 씬(InGame / MultiGame)의 CoreCanvas 고치기 (이미 고쳤으면 다시 해도 같은 결과)
//   1) GoldPanel 삭제 (보유 다이스 코인은 브레이크타임 자원 줄에 있음)
//   2) RefreshButton = SingleGameUI의 BreaktimePanel/RerollButton 모양 복사 (회색 버튼 + "다시 뽑기" + 아래 알약 칸)
//        알약 칸 = DiceGroup(다이스 코인 그림 + 가격 = refreshPriceText) / AdGroup(광고 그림) 중 하나 (CoreCanvas가 켜고 끔)
//   3) (2026-12-19 사용자 합성 없음 → 안 함) 예전: CoreCard의 PricePanel → MergePanel
//   모양·위치는 씬에서 직접 수정, 씬 저장은 직접
//   ※ UI Picker 후보(CoreCanvasCandidates)는 그대로 → 후보를 다시 [씬에 적용]하면 이 메뉴를 한 번 더 실행
public static class CoreCanvasRestyleBuilder
{
    const string SINGLE_UI_SCENE = "Assets/4.Scenes/SingleGameUI.unity";
    const string REROLL_PATH = "BottomGameCanvas/Panel/BreaktimePanel/RerollButton";
    const string DICE_ICON = "Assets/Resources/Icons/Currency/DiceCoin.png";
    static readonly Color PILL = Hex("1E1C1C");

    [MenuItem("Tools/InGame/Restyle Supply Canvas (Reroll Button)")]
    public static void Build()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        CoreCanvas lc = Object.FindObjectsByType<CoreCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        if (lc == null)
        {
            EditorUtility.DisplayDialog("Supply Canvas", "열린(활성) 씬에 CoreCanvas가 없어요. InGame 또는 MultiGame 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        ClearCache();
        Undo.RecordObject(lc, "Restyle Supply Canvas");
        Transform box = lc.transform.Find("Panel");

        // 1) GoldPanel
        Transform gold = box != null ? box.Find("GoldPanel") : null;
        if (gold != null)
            Undo.DestroyObjectImmediate(gold.gameObject);
        lc.goldText = null;

        // 2) 다시 뽑기 버튼
        if (!RestyleRefresh(lc, box))
            return;

        // 3) (2026-12-19 사용자) 합성 없음 → 카드 합성 미리보기 안 만듦 (예전 RestyleCard)

        EditorUtility.SetDirty(lc);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = lc.refreshButton != null ? lc.refreshButton.gameObject : lc.gameObject;
        Debug.Log($"[CoreCanvasRestyle] {scene.name}: GoldPanel 삭제 · RefreshButton = RerollButton 모양(다이스 코인) (씬 저장은 직접)");
    }

    // (2026-12-18 사용자) MultiGame 씬 보급품 창 = InGame 씬 CoreCanvas를 그대로 복사 (MultiGame엔 예전 상점 모양이 남아 있었음)
    //   MultiGame 씬이 활성일 때 실행: InGame 씬을 잠깐 같이 열어 CoreCanvas를 복사 → 예전 CoreCanvas 자리(부모·순서)에 넣고 예전 것 삭제
    //   Canvas의 카메라·정렬 값은 예전 MultiGame 것을 유지. InGame 씬은 저장 없이 닫음. MultiGame 씬 저장은 직접
    const string INGAME_SCENE = "Assets/4.Scenes/InGame.unity";

    [MenuItem("Tools/InGame/Copy Supply Canvas From InGame To Active Scene")]
    public static void CopyFromInGame()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path == INGAME_SCENE)
        {
            EditorUtility.DisplayDialog("Supply Canvas", "InGame이 아닌 씬(MultiGame)을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        CoreCanvas old = Object.FindObjectsByType<CoreCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.gameObject.scene == scene);
        bool wasOpen = SceneManager.GetSceneByPath(INGAME_SCENE).isLoaded;
        Scene src = wasOpen ? SceneManager.GetSceneByPath(INGAME_SCENE) : EditorSceneManager.OpenScene(INGAME_SCENE, OpenSceneMode.Additive);
        try
        {
            CoreCanvas from = Object.FindObjectsByType<CoreCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(l => l.gameObject.scene == src);
            if (from == null)
            {
                Debug.LogWarning("[CoreCanvasRestyle] InGame 씬에 CoreCanvas 없음");
                return;
            }
            GameObject copy = Object.Instantiate(from.gameObject);
            copy.name = from.gameObject.name;
            SceneManager.MoveGameObjectToScene(copy, scene);
            Undo.RegisterCreatedObjectUndo(copy, "Copy Supply Canvas");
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
            Debug.Log($"[CoreCanvasRestyle] {scene.name}: CoreCanvas를 InGame 것으로 교체 (씬 저장은 직접)");
        }
        finally
        {
            if (!wasOpen)
                EditorSceneManager.CloseScene(src, true);
            SceneManager.SetActiveScene(scene);
        }
    }

    // ---------- 2) RefreshButton ----------
    static bool RestyleRefresh(CoreCanvas lc, Transform box)
    {
        Transform parent = lc.refreshButton != null ? lc.refreshButton.transform.parent : box != null ? box.Find("RefreshRow") : null;
        if (parent == null)
        {
            Debug.LogWarning("[CoreCanvasRestyle] RefreshButton(또는 Panel/RefreshRow) 없음 → 다시 뽑기 버튼은 그대로");
            return true;
        }
        GameObject copy = CopyRerollButton(parent);
        if (copy == null)
        {
            EditorUtility.DisplayDialog("Supply Canvas", $"{SINGLE_UI_SCENE}에서 {REROLL_PATH}를 못 찾았어요.", "확인");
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
        btn.onClick = new Button.ButtonClickedEvent(); // CoreCanvas가 Awake에서 연결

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
        Undo.RegisterCreatedObjectUndo(copy, "Restyle Supply Refresh Button");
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
}
