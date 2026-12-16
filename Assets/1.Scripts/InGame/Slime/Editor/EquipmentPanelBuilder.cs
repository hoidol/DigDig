using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-16 사용자) 장비 창 — 열린(활성) 씬(SingleGameUI / MultiGameUI)에 만듦 (이미 있으면 지우고 다시)
//   1) BottomGameCanvas/Panel/EquipmentPanel (EquipmentPanel, 꺼 둠): 어둡게 + 가운데 창(제목 "장착 장비", 보유 수, 닫기)
//        3×2 칸(EquipmentSlot: 아이콘·등급 테두리·이름·상태 배지·빈 칸·잠김·고름) + 아래 자세한 정보(아이콘·등급·이름·상태·설명)
//   2) BottomGameCanvas/Panel/BreaktimePanel/EquipmentButton: 다시 뽑기 버튼 모양 복사, 자원 줄 오른쪽 → EquipmentPanel.Open
//   모양·위치는 씬에서 직접 수정, 씬 저장은 직접
public static class EquipmentPanelBuilder
{
    const string PANEL = "EquipmentPanel";
    const string BUTTON = "EquipmentButton";
    const string BOX = "BasicFrame_Rectangle_01~04_Bg";
    const string BORDER = "Popup_Box_01~03_White_Border";
    const int SORTING_ORDER = 110; // 레벨업(100) 위, 전리품(120) 아래
    static readonly Color CARD = Hex("2A2828");
    static readonly Color DETAIL = Hex("1F1D1D");
    static readonly Color SUB = Hex("C9C2BA");
    static readonly Color GOLD = Hex("FFD35A");
    static readonly Color GRAY = Hex("8C857E");

    [MenuItem("Tools/Hero/Add Equipment Panel To Scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        Transform panel = null;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            Transform c = r.name == "BottomGameCanvas" ? r.transform : r.transform.Find("BottomGameCanvas");
            if (c != null && c.Find("Panel") != null)
                panel = c.Find("Panel");
        }
        Transform brk = panel != null ? panel.Find("BreaktimePanel") : null;
        if (panel == null || brk == null)
        {
            EditorUtility.DisplayDialog("Equipment Panel", "열린(활성) 씬에 BottomGameCanvas/Panel/BreaktimePanel이 없어요. SingleGameUI 또는 MultiGameUI 씬을 활성으로 두고 실행하세요.", "확인");
            return;
        }
        ClearCache();
        foreach (Transform old in new[] { panel.Find(PANEL), brk.Find(BUTTON) })
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);

        EquipmentPanel p = BuildPanel(panel);
        Undo.RegisterCreatedObjectUndo(p.gameObject, "Add Equipment Panel");
        GameObject button = BuildButton(brk, p);
        if (button != null)
            Undo.RegisterCreatedObjectUndo(button, "Add Equipment Button");
        p.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = button != null ? button : p.gameObject;
        Debug.Log($"[EquipmentPanelBuilder] {scene.name}: Panel/{PANEL} + BreaktimePanel/{BUTTON} 만듦 (씬 저장은 직접)");
    }

    // ================= [장비] 버튼 (다시 뽑기 버튼 모양, 자원 줄 오른쪽) =================
    static GameObject BuildButton(Transform brk, EquipmentPanel p)
    {
        Transform src = brk.Find("RerollButton");
        RectTransform res = brk.Find("ResourceBarBg") as RectTransform;
        float y = res != null ? res.anchoredPosition.y : 280f;
        RectTransform b;
        TMP_Text text;
        if (src != null)
        {
            b = (RectTransform)Object.Instantiate(src.gameObject, brk, false).transform;
            b.name = BUTTON;
            Transform price = b.Find("PricePanel");
            if (price != null)
                Object.DestroyImmediate(price.gameObject);
            foreach (MonoBehaviour m in b.GetComponents<MonoBehaviour>())
                if (!(m is Button) && !(m is Graphic))
                    Object.DestroyImmediate(m); // 다시 뽑기 전용 스크립트가 있으면 뺌
            Button btn = b.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent(); // 다시 뽑기 연결 지움
            UnityEventTools.AddPersistentListener(btn.onClick, p.Open);
            text = b.Find("Text")?.GetComponent<TMP_Text>();
        }
        else
        {
            b = BigButton(brk, "Button_01_Gray", BUTTON, "Equip_Button", "장비", new Vector2(210, 84), p.Open);
            text = b.GetComponentInChildren<TMP_Text>(true);
        }
        b.gameObject.SetActive(true);
        b.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(485, y), new Vector2(210, 84));
        if (text != null)
        {
            text.rectTransform.Stretch(8, 10, 8, 6);
            text.text = "장비";
            text.fontSize = 38;
            text.enableAutoSizing = false;
            text.alignment = TextAlignmentOptions.Center;
            TranslateText tt = text.GetComponent<TranslateText>();
            if (tt != null)
                tt.key = "Equip_Button";
            else
                text.Key("Equip_Button");
        }
        return b.gameObject;
    }

    // ================= 장비 창 =================
    static EquipmentPanel BuildPanel(Transform panel)
    {
        RectTransform root = Node(panel, PANEL).Stretch();
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = SORTING_ORDER;
        root.gameObject.AddComponent<GraphicRaycaster>();
        var p = root.gameObject.AddComponent<EquipmentPanel>();

        Image dim = Dim(root, 0.75f);
        p.dimButton = dim.gameObject.AddComponent<Button>();
        p.dimButton.targetGraphic = dim;
        p.dimButton.transition = Selectable.Transition.None;

        const float W = 960, H = 1260;
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic", "Window").Center(0, 140, W, H);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Orange", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(560, 120));
        foreach (TMP_Text old in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(ribbon.gameObject);
        TMP_Text title = Label(ribbon, "TitleText", "장착 장비", 56, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(40, 10, 40, 14);
        title.Key("Equip_Title");
        p.closeButton = CloseButton(box, new Vector2(1, 1), new Vector2(-50, -50), 92);

        p.countText = Label(box, "CountText", "2/4", 36, GOLD, TextAlignmentOptions.Left, true);
        p.countText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(70, -110), new Vector2(200, 50));

        // 3×2 칸
        const float CELL = 240, GAP = 24;
        RectTransform grid = Node(box, "Slots").Top(0, -150, 3 * CELL + 2 * GAP, 2 * CELL + GAP);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CELL, CELL);
        g.spacing = new Vector2(GAP, GAP);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        g.childAlignment = TextAnchor.UpperCenter;
        p.slots = new EquipmentSlot[ItemManager.MAX_SLOT_COUNT];
        for (int i = 0; i < p.slots.Length; i++)
            p.slots[i] = Slot(grid, i, CELL);

        Detail(p, box, -150 - (2 * CELL + GAP) - 36, W - 100, 470);
        return p;
    }

    static EquipmentSlot Slot(Transform parent, int i, float size)
    {
        RectTransform rt = Node(parent, i == 0 ? "EquipmentSlot" : $"EquipmentSlot ({i})");
        Image bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = Sp(BOX);
        bg.type = Image.Type.Sliced;
        bg.color = CARD;
        var s = rt.gameObject.AddComponent<EquipmentSlot>();

        s.selectedObj = Img(rt, "Selected", BORDER, GOLD).gameObject;
        s.selectedObj.GetComponent<RectTransform>().Stretch(-12, -12, -12, -12);
        s.frame = Img(rt, "GradeFrame", BORDER, Color.white);
        s.frame.rectTransform.Stretch(-4, -4, -4, -4);

        s.icon = Img(rt, "Icon", null);
        s.icon.preserveAspect = true;
        s.icon.rectTransform.Center(0, 18, size * 0.6f, size * 0.6f);
        s.nameText = Label(rt, "NameText", "아이템", 26, Color.white, TextAlignmentOptions.Center, true);
        s.nameText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(size - 20, 44));
        s.nameText.enableAutoSizing = true;
        s.nameText.fontSizeMin = 16;
        s.nameText.fontSizeMax = 26;
        s.nameText.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform badge = Img(rt, "CountBg", "BasicFrame_Circle_H70_White_Bg", new Color(0.12f, 0.12f, 0.15f, 0.95f)).rectTransform
            .Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-30, -30), new Vector2(52, 52));
        s.countObject = badge.gameObject;
        s.countText = Label(badge, "Count", "2", 26, new Color(1f, 0.92f, 0.5f), TextAlignmentOptions.Center, true);
        s.countText.rectTransform.Stretch();
        s.countText.textWrappingMode = TextWrappingModes.NoWrap;
        s.countText.enableAutoSizing = true;
        s.countText.fontSizeMin = 14;
        s.countText.fontSizeMax = 26;
        badge.gameObject.SetActive(false);

        TMP_Text empty = Label(rt, "Empty", "빈 칸", 30, GRAY, TextAlignmentOptions.Center);
        empty.rectTransform.Stretch();
        empty.Key("Equip_Empty");
        s.emptyObj = empty.gameObject;

        Image lockBg = Img(rt, "Lock", BOX, new Color(0, 0, 0, 0.55f));
        lockBg.rectTransform.Stretch();
        s.lockObj = lockBg.gameObject;
        s.lockText = Label(lockBg.transform, "LockText", "용사 Lv.7", 30, GRAY, TextAlignmentOptions.Center, true);
        s.lockText.rectTransform.Stretch(10, 0, 10, 0);
        lockBg.gameObject.SetActive(false);

        NoRaycast(rt.gameObject);
        bg.raycastTarget = true;
        s.button = rt.gameObject.AddComponent<Button>();
        s.button.targetGraphic = bg;
        s.selectedObj.SetActive(false);
        return s;
    }

    static void Detail(EquipmentPanel p, RectTransform box, float y, float w, float h)
    {
        Image bg = Img(box, "Detail", BOX, DETAIL);
        bg.rectTransform.Top(0, y, w, h);
        RectTransform d = bg.rectTransform;

        TMP_Text hint = Label(d, "Hint", "장비를 누르면 자세한 정보를 볼 수 있어요.", 32, GRAY, TextAlignmentOptions.Center);
        hint.rectTransform.Stretch(30, 0, 30, 0);
        hint.Key("Equip_Hint");
        p.hintObj = hint.gameObject;

        RectTransform info = Node(d, "Info").Stretch();
        p.detailRoot = info.gameObject;
        const float ICON = 170;
        Image iconBg = Img(info, "IconBg", BOX, CARD);
        iconBg.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(ICON, ICON));
        p.detailFrame = Img(iconBg.transform, "GradeFrame", BORDER, Color.white);
        p.detailFrame.rectTransform.Stretch(-4, -4, -4, -4);
        p.detailIcon = Img(iconBg.transform, "Icon", null);
        p.detailIcon.preserveAspect = true;
        p.detailIcon.rectTransform.Center(0, 0, ICON * 0.74f, ICON * 0.74f);

        float x = 36 + ICON + 30, tw = w - x - 36;
        p.detailGrade = Label(info, "GradeText", "희귀", 30, GOLD, TextAlignmentOptions.Left, true);
        p.detailGrade.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -40), new Vector2(tw, 40));
        p.detailName = Label(info, "NameText", "아이템 이름", 46, Color.white, TextAlignmentOptions.Left, true);
        p.detailName.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -84), new Vector2(tw, 62));
        p.detailName.enableAutoSizing = true;
        p.detailName.fontSizeMin = 24;
        p.detailName.fontSizeMax = 46;
        p.detailName.textWrappingMode = TextWrappingModes.NoWrap;
        p.detailState = Label(info, "StateText", "현재 2", 30, GOLD, TextAlignmentOptions.Left, true);
        p.detailState.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -152), new Vector2(tw, 44));

        Image line = Img(info, "Line", "LineFrame_01_s_White", new Color(1, 1, 1, 0.2f));
        line.rectTransform.Top(0, -36 - ICON - 22, w - 72, 5);
        p.detailDesc = Label(info, "DescText", "아이템 설명", 32, SUB, TextAlignmentOptions.TopLeft);
        p.detailDesc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -36 - ICON - 44), new Vector2(w - 72, h - ICON - 100));
        p.detailDesc.enableAutoSizing = true;
        p.detailDesc.fontSizeMin = 20;
        p.detailDesc.fontSizeMax = 32;
        NoRaycast(d.gameObject);
    }

    static Button CloseButton(RectTransform parent, Vector2 anchor, Vector2 pos, float size)
    {
        RectTransform b = Node(parent, "CloseButton").Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 30, size + 30));
        RectTransform art = Part(b, "Button_Close_Circle_01", "Art");
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = Vector2.zero;
        art.localScale = Vector3.one * (size / Mathf.Max(1f, art.sizeDelta.y));
        foreach (Button inner in art.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(inner);
        NoRaycast(art.gameObject);
        Image hit = Hit(b.gameObject);
        Button btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        return btn;
    }
}
