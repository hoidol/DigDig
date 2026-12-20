using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-20 사용자) 룬·코어 보상 연출 창(RewardIntroCanvas)을 열린 씬에 만듦 (이미 있으면 안 건드림 → 이후엔 씬에서 직접 수정)
//   크기 기준(CanvasScaler)·글씨 모양 = CoreCanvas 복사, 정렬 = CoreCanvas·SelectRuneCanvas보다 위
//   그림: 상자 = SelectRuneCanvas.rewardChestSprite, 코어 = Item/Thum/Economy_Gem_02_Yellow, 빛 = Effect/FxCoreGlow, 빛줄기 = Effect/FxRay (씬에서 바꿔도 됨)
public static class RewardIntroBuilder
{
    const string GLOW = "Assets/2.Sprites/Effect/FxCoreGlow.png";
    const string RAY = "Assets/2.Sprites/Effect/FxRay.png";
    const string CORE = "Assets/2.Sprites/Item/Thum/Economy_Gem_02_Yellow.png";

    [MenuItem("Tools/InGame/Add Reward Intro To Scene")]
    public static void Build()
    {
        if (Object.FindFirstObjectByType<RewardIntroCanvas>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[RewardIntroBuilder] 이미 있음 (씬에서 직접 수정)");
            return;
        }
        CoreCanvas core = Object.FindFirstObjectByType<CoreCanvas>(FindObjectsInactive.Include);
        SelectRuneCanvas rune = Object.FindFirstObjectByType<SelectRuneCanvas>(FindObjectsInactive.Include);
        if (core == null)
        {
            Debug.LogWarning("[RewardIntroBuilder] 씬에 CoreCanvas가 없음 (크기 기준·글씨를 복사할 곳)");
            return;
        }

        var root = new GameObject("RewardIntroCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(root, "Add Reward Intro");
        root.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = root.GetComponent<Canvas>();
        Canvas coreCanvas = core.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        int order = coreCanvas.sortingOrder;
        if (rune != null && rune.TryGetComponent(out Canvas rc))
            order = Mathf.Max(order, rc.sortingOrder);
        canvas.sortingOrder = order + 5;
        EditorUtility.CopySerialized(core.GetComponent<CanvasScaler>(), root.GetComponent<CanvasScaler>());

        Image dim = MakeImage("Dim", root.transform, null, new Color(0, 0, 0, 0), true);
        Stretch(dim.rectTransform);

        var center = new GameObject("Center", typeof(RectTransform));
        center.layer = root.layer;
        var centerRt = (RectTransform)center.transform;
        centerRt.SetParent(root.transform, false);
        centerRt.sizeDelta = new Vector2(800, 800);
        centerRt.anchoredPosition = new Vector2(0, 120);

        Image rays = MakeImage("Rays", centerRt, Load(RAY), new Color(1f, 0.85f, 0.45f, 0f), false);
        rays.rectTransform.sizeDelta = new Vector2(1000, 1000);
        Image glow = MakeImage("CoreGlow", centerRt, Load(GLOW), new Color(1f, 0.85f, 0.4f, 0.8f), false);
        glow.rectTransform.sizeDelta = new Vector2(560, 560);
        Image chest = MakeImage("Chest", centerRt, rune != null ? rune.rewardChestSprite : null, Color.white, false);
        chest.rectTransform.sizeDelta = new Vector2(380, 380);
        chest.preserveAspect = true;
        Image coreImg = MakeImage("Core", centerRt, Load(CORE), Color.white, false);
        coreImg.rectTransform.sizeDelta = new Vector2(240, 240);
        coreImg.preserveAspect = true;

        var fx = new GameObject("FxAnchor", typeof(RectTransform));
        fx.layer = root.layer;
        var fxRt = (RectTransform)fx.transform;
        fxRt.SetParent(centerRt, false);
        fxRt.sizeDelta = new Vector2(100, 100);

        TMP_Text label = null;
        if (core.titleText != null)
        {
            label = Object.Instantiate(core.titleText, centerRt);
            label.name = "Label";
            foreach (TranslateText tt in label.GetComponents<TranslateText>())
                Object.DestroyImmediate(tt);
            var lrt = label.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = new Vector2(0, 340);
            lrt.sizeDelta = new Vector2(1100, 150);
            label.alignment = TextAlignmentOptions.Center;
            label.text = "룬 보상!";
            label.raycastTarget = false;
        }

        var intro = root.AddComponent<RewardIntroCanvas>();
        intro.dim = dim;
        intro.fxAnchor = fxRt;
        intro.rays = rays;
        intro.chestImage = chest;
        intro.coreImage = coreImg;
        intro.coreGlow = glow;
        intro.labelText = label;

        root.SetActive(false);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[RewardIntroBuilder] RewardIntroCanvas 만듦 (꺼진 상태, 연출 때 켜짐) → 씬 저장");
    }

    static Sprite Load(string path)
    {
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null)
            Debug.LogWarning($"[RewardIntroBuilder] 그림 없음: {path}");
        return s;
    }

    static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
