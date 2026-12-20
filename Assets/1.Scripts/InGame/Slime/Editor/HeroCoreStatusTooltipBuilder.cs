using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-16 사용자) 아이템 줄 칸 누르면 정보 말풍선 + 브레이크타임에도 아이템 줄 — 열린(활성) 씬(SingleGameUI / MultiGameUI)에 만듦
//   1) Tools/Hero/Add Item Info Tooltip To Scene
//      = BottomGameCanvas/Panel/ItemInfoTooltip(HeroCoreStatusTooltip, 꺼 둠) 만들고 씬의 모든 HeroCoreStatusBar.tooltip에 연결
//        + 이미 있는 칸 템플릿에 눌림 판정(hitArea = Plate/Frame, Raycast Target 켬)
//   2) Tools/Hero/Add Breaktime Item Status Bar
//      = Panel/HeroCoreStatusBar(wave 중 줄, 씬에서 고친 모양 그대로)를 BreaktimePanel 아래로 복사, breaktimeOnly 켬
//        기본 자리 (2026-12-16 사용자): 싱글 = 자원 줄 위 왼쪽(wave 때와 같은 크기, wave 자리 = 스킬 바 바로 위 그대로) · 멀티 = wave 때와 같은 자리(카드 창 위)
//        다른 자리 = UI Picker "브레이크타임 아이템 줄 위치" (BreaktimeLayoutCandidates)
//   모양·위치는 씬에서 직접 수정, 씬 저장은 직접
public static class HeroCoreStatusTooltipBuilder
{
    public const string TOOLTIP = "ItemInfoTooltip";
    public const string BAR = "ItemStatusBar";

    // 브레이크타임 줄 기본 자리 (BreaktimePanel 가운데 기준)
    public static readonly Vector2 SINGLE_BREAK_POS = new(-289f, 390f);
    public const float SINGLE_BREAK_SCALE = 1f;
    public static readonly Vector2 MULTI_BREAK_POS = new(-289f, 341f);

    [MenuItem("Tools/Hero/Add Item Info Tooltip To Scene")]
    public static void AddTooltip()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        Transform panel = FindPanel(scene);
        if (panel == null)
        {
            EditorUtility.DisplayDialog("Item Info Tooltip", "열린(활성) 씬에 BottomGameCanvas/Panel이 없어요. SingleGameUI 또는 MultiGameUI 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        ClearCache();
        Transform old = panel.Find(TOOLTIP);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        HeroCoreStatusTooltip tip = BuildTooltip(panel);
        Undo.RegisterCreatedObjectUndo(tip.gameObject, "Add Item Info Tooltip");
        int linked = 0;
        foreach (HeroCoreStatusBar bar in Bars(scene))
        {
            Undo.RecordObject(bar, "Link Item Info Tooltip");
            bar.tooltip = tip;
            EnsureHitArea(bar);
            linked++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = tip.gameObject;
        Debug.Log($"[ItemStatusTooltipBuilder] {scene.name}: Panel/{TOOLTIP} 만듦, 아이템 줄 {linked}개 연결 (씬 저장은 직접)");
    }

    [MenuItem("Tools/Hero/Add Breaktime Item Status Bar")]
    public static void AddBreaktimeBar()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        Transform panel = FindPanel(scene);
        Transform hudBar = panel != null ? (panel.Find(BAR) ?? panel.Find($"HeroSkillHud/{BAR}")) : null; // (2026-12-16) HUD 밖으로 옮김, 예전 자리도
        Transform brk = panel != null ? panel.Find("BreaktimePanel") : null;
        if (hudBar == null || brk == null)
        {
            EditorUtility.DisplayDialog("Breaktime Item Status Bar",
                "열린(활성) 씬에 Panel/ItemStatusBar 또는 BreaktimePanel이 없어요.\nwave 중 줄이 없으면 먼저 Tools/Hero/Add Item Status Bar To Scene",
                "확인");
            return;
        }
        Transform old = brk.Find(BAR);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject go = Object.Instantiate(hudBar.gameObject, brk, false);
        go.name = BAR;
        go.SetActive(true);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        bool multi = scene.name == "MultiGameUI";
        rt.anchoredPosition = multi ? MULTI_BREAK_POS : SINGLE_BREAK_POS;
        rt.localScale = Vector3.one * (multi ? 1f : SINGLE_BREAK_SCALE);
        var bar = go.GetComponent<HeroCoreStatusBar>();
        bar.breaktimeOnly = true;
        bar.followHeroSkillHud = false;
        bar.tooltip = panel.Find(TOOLTIP)?.GetComponent<HeroCoreStatusTooltip>();
        EnsureHitArea(bar);
        Undo.RegisterCreatedObjectUndo(go, "Add Breaktime Item Status Bar");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Debug.Log($"[ItemStatusTooltipBuilder] {scene.name}: BreaktimePanel/{BAR} 만듦 ({(multi ? "카드 창 위" : "자원 줄 위")}){(bar.tooltip == null ? " — 말풍선 없음: Add Item Info Tooltip To Scene 실행" : "")} (씬 저장은 직접)");
    }

    static HeroCoreStatusBar[] Bars(Scene scene) => Object.FindObjectsByType<HeroCoreStatusBar>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .Where(b => b.gameObject.scene == scene).ToArray();

    static Transform FindPanel(Scene scene) => scene.GetRootGameObjects()
        .Select(r => r.transform.name == "BottomGameCanvas" ? r.transform : r.transform.Find("BottomGameCanvas"))
        .Where(t => t != null).Select(t => t.Find("Panel")).FirstOrDefault(t => t != null);

    // 예전에 만든 칸(전부 Raycast 끔)에 눌림 판정 넣기: Plate(칩) → Frame(네모·동그라미)
    static void EnsureHitArea(HeroCoreStatusBar bar)
    {
        HeroCoreStatusSlot slot = bar.slotTemplate;
        if (slot == null)
            return;
        Undo.RecordObject(slot, "Item Slot Hit Area");
        if (slot.hitArea == null)
        {
            Image[] imgs = slot.GetComponentsInChildren<Image>(true);
            slot.hitArea = imgs.FirstOrDefault(i => i.name == "Plate") ?? (Graphic)slot.frame ?? imgs.FirstOrDefault();
        }
        if (slot.hitArea != null)
        {
            Undo.RecordObject(slot.hitArea, "Item Slot Hit Area");
            slot.hitArea.raycastTarget = true;
        }
    }

    // 말풍선 기본 모양: 어두운 판 + 위 등급 띠 · [아이콘 | 이름 / 등급] · 설명 (세로 레이아웃, 높이 자동)
    public static HeroCoreStatusTooltip BuildTooltip(Transform parent)
    {
        const float W = 640;
        Image box = Img(parent, TOOLTIP, "Button_01_White_Bg", new Color(0.07f, 0.07f, 0.1f, 0.96f));
        RectTransform rt = box.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(W, 0));
        var tip = box.gameObject.AddComponent<HeroCoreStatusTooltip>();
        var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(24, 24, 22, 24);
        v.spacing = 12;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 위 등급 띠 (레이아웃 밖)
        tip.gradeImage = Img(rt, "GradeBar", null, Color.white);
        tip.gradeImage.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -6), new Vector2(W - 28, 6));
        tip.gradeImage.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        // 머리: 아이콘 + 이름·등급
        RectTransform head = Node(rt, "Header");
        var h = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 18;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        Image iconBg = Img(head, "IconBg", "Button_01_White_Bg", new Color(1f, 1f, 1f, 0.08f));
        var le = iconBg.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = le.preferredHeight = le.minWidth = le.minHeight = 96;
        tip.icon = Img(iconBg.transform, "Icon", null);
        tip.icon.rectTransform.Stretch(8, 8, 8, 8);
        tip.icon.preserveAspect = true;

        RectTransform col = Node(head, "Titles");
        var c = col.gameObject.AddComponent<VerticalLayoutGroup>();
        c.spacing = 2;
        c.childAlignment = TextAnchor.MiddleLeft;
        c.childControlWidth = c.childControlHeight = true;
        c.childForceExpandWidth = true;
        c.childForceExpandHeight = false;
        col.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        tip.nameText = Label(col, "Name", "아이템 이름", 38, Color.white, TextAlignmentOptions.Left, true);
        tip.nameText.fontStyle = FontStyles.Bold;
        tip.gradeText = Label(col, "Grade", "등급", 28, Color.white, TextAlignmentOptions.Left);

        tip.descText = Label(rt, "Desc", "설명", 30, new Color(0.92f, 0.92f, 0.95f), TextAlignmentOptions.TopLeft);
        tip.descText.richText = true;

        NoRaycast(box.gameObject);
        box.gameObject.SetActive(false);
        return tip;
    }
}
