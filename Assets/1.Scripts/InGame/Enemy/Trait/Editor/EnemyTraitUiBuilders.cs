using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 적 특성 UI를 씬에 만드는 메뉴 (다시 실행하면 지우고 새로). 모양·위치는 만든 뒤 씬에서 직접 수정, 씬 저장은 직접
public static class EnemyTraitUiBuilders
{
    static readonly Color ROW_BG = new Color(0f, 0f, 0f, 0.55f);
    static readonly Color NAME_COLOR = new Color(1f, 0.85f, 0.4f);
    static readonly Color DESC_COLOR = new Color(0.92f, 0.92f, 0.92f);
    
    // 인게임: 다음 wave 적 정보(WaveEnemyInfoPanel/Root) 아래에 특성 목록
    [MenuItem("Tools/InGame/Add Enemy Trait List To WaveEnemyInfoPanel")]
    public static void AddToWaveEnemyInfoPanel()
    {
        var panel = Object.FindFirstObjectByType<WaveEnemyInfoPanel>(FindObjectsInactive.Include);
        if (panel == null || panel.obj == null)
        {
            Debug.LogWarning("[EnemyTraitUiBuilders] WaveEnemyInfoPanel(Root)이 열린 씬에 없음 → InGame 씬을 열고 다시 실행");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, "Add Enemy Trait List");
        if (panel.traitList != null)
            Object.DestroyImmediate(panel.traitList.gameObject);

        EnemyTraitListPanel list = BuildList(panel.obj.transform, "EnemyTraitList", false, 720f);
        var rt = (RectTransform)list.transform;
        // Root 바로 아래 (강적 안내 글씨 자리 90 아래), Root와 같은 폭
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -104f);
        rt.sizeDelta = new Vector2(0f, rt.sizeDelta.y);
        panel.traitList = list;
        Finish(panel, list.gameObject, "WaveEnemyInfoPanel/Root/EnemyTraitList");
    }

    // 로비: BattleCanvas에 "이번 판 적 특성" 미리 보기
    [MenuItem("Tools/Lobby/Add Enemy Trait Preview To Battle Canvas")]
    public static void AddToBattleCanvas()
    {
        var canvas = Object.FindFirstObjectByType<BattleCanvas>(FindObjectsInactive.Include);
        if (canvas == null)
        {
            Debug.LogWarning("[EnemyTraitUiBuilders] BattleCanvas가 열린 씬에 없음 → Lobby 씬을 열고 다시 실행");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Add Enemy Trait Preview");
        if (canvas.enemyTraitPreview != null)
            Object.DestroyImmediate(canvas.enemyTraitPreview.gameObject);

        EnemyTraitListPanel list = BuildList(canvas.transform, "EnemyTraitPreview", true, 860f);
        var rt = (RectTransform)list.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -420f);
        list.hideWhenEmpty = false;
        canvas.enemyTraitPreview = list;
        Finish(canvas, list.gameObject, "BattleCanvas/EnemyTraitPreview");
    }

    static EnemyTraitListPanel BuildList(Transform parent, string name, bool withTitle, float width)
    {
        RectTransform root = UiKit.Node(parent, name);
        root.sizeDelta = new Vector2(width, 100f);
        var bgImg = root.gameObject.AddComponent<Image>();
        bgImg.color = new Color(0f, 0f, 0f, withTitle ? 0.35f : 0f);
        bgImg.raycastTarget = false;
        var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = root.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var list = root.gameObject.AddComponent<EnemyTraitListPanel>();
        if (withTitle)
        {
            TextMeshProUGUI title = UiKit.Label(root, "Title", "이번 판 적 특성", 36f, Color.white, TextAlignmentOptions.Center, true);
            title.Key("EnemyTrait_PreviewTitle");
            Height(title.gameObject, 50f);
            list.titleText = title;
        }
        if (withTitle)
        {
            // 특성 붙은 적 그림 (Resources/Icons/EnemyTrait/Enemy, 메뉴 Tools/Enemy/Capture Enemy Trait Image)
            Image enemy = UiKit.Img(root, "EnemyImage", null, Color.white);
            enemy.preserveAspect = true;
            enemy.raycastTarget = false;
            Height(enemy.gameObject, 200f);
            list.enemyImage = enemy;
        }
        list.rowTemplate = BuildRow(root);
        if (withTitle)
        {
            TextMeshProUGUI empty = UiKit.Label(root, "Empty", "특성 없음", 28f, DESC_COLOR);
            empty.Key("EnemyTrait_None");
            Height(empty.gameObject, 44f);
            empty.gameObject.SetActive(false);
            list.emptyObj = empty.gameObject;
        }
        return list;
    }

    static EnemyTraitRow BuildRow(Transform parent)
    {
        Image bg = UiKit.Img(parent, "TraitRow", null, ROW_BG);
        Height(bg.gameObject, 104f);
        var row = bg.gameObject.AddComponent<EnemyTraitRow>();

        Image icon = UiKit.Img(bg.transform, "Icon", null, Color.white);
        ((RectTransform)icon.transform).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(72f, 72f));
        icon.preserveAspect = true;
        row.icon = icon;

        TextMeshProUGUI nameText = UiKit.Label(bg.transform, "Name", "질주", 32f, NAME_COLOR, TextAlignmentOptions.Left, true);
        var nrt = (RectTransform)nameText.transform;
        nrt.anchorMin = new Vector2(0f, 1f);
        nrt.anchorMax = new Vector2(1f, 1f);
        nrt.pivot = new Vector2(0f, 1f);
        nrt.offsetMin = new Vector2(100f, -46f);
        nrt.offsetMax = new Vector2(-14f, -6f);
        row.nameText = nameText;


        TextMeshProUGUI desc = UiKit.Label(bg.transform, "Desc", "냉기 슬로우 절반 및 빙결 시간 절반만 적용됩니다.", 22f, DESC_COLOR, TextAlignmentOptions.TopLeft);
        var drt = (RectTransform)desc.transform;
        drt.anchorMin = new Vector2(0f, 0f);
        drt.anchorMax = new Vector2(1f, 1f);
        drt.offsetMin = new Vector2(100f, 6f);
        drt.offsetMax = new Vector2(-14f, -48f);
        row.descText = desc;
        return row;
    }

    static void Height(GameObject go, float h)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        le.minHeight = h;
    }

    static void Finish(Component owner, GameObject go, string what)
    {
        UiKit.FixFonts(go);
        Undo.RegisterCreatedObjectUndo(go, what);
        EditorUtility.SetDirty(owner);
        EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[EnemyTraitUiBuilders] 생성: {what} (씬 저장은 직접)");
    }
}
