using System.IO;
using System.Linq;
using Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-10 사용자) 미니언 장착(교체) 창(MinionEquipCanvas) 모양 후보 3종 — Layer Lab 부품 조립
//   고민 포인트 = "새 미니언을 넣으려면 지금 쓰는 5마리 중 누구를 뺄까" → 새 미니언과 현재 5칸을 한 화면에서 비교
//   1_Sheet : 미니언 정보 창(시트)과 같은 자리·틀. 위 = 새 미니언 카드 + 이름·설명, ↓ 안내, 아래 = 사용 중 5칸(카드 + 이름), [취소]
//   2_Popup : 가운데 팝업. 초록 리본 제목 · 새 미니언 그림(정보 창 MinionCard처럼 빛·그림자) · ↓ · 목록 머리글(랭킹 Text_Members처럼) · 사용 중 5칸(입체 버튼) · 닫기 X · 작은 [취소]  ← 2026-12-10 사용자 선택
//   3_List  : 목록. 위 안내 + 새 미니언 줄, 아래 사용 중 5줄(그림·이름·[교체]) — 줄 전체를 눌러도 교체, [취소]
// 셋 다 MinionEquipCanvas.minionPanel(새 미니언)·slotPanels(5칸 순서대로)·닫기 연결 끝.
//   슬롯 클릭은 MinionEquipedSlotPanel.slotButton(코드에서 연결)이라 OnClick 고정 연결 없음
// 비교·적용 = Tools/UI/UI Picker
public static class MinionEquipCanvasCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MinionEquipCanvas";

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "미니언 교체 창 (MinionEquipCanvas)",
        componentType = typeof(MinionEquipCanvas),
        folder = FOLDER,
        candidates = new[]
        {
            ("MinionEquip_1_Sheet", "1. 시트 (정보 창과 같은 자리)"),
            ("MinionEquip_2_Popup", "2. 팝업 (리본 제목)"),
            ("MinionEquip_3_List", "3. 목록 (줄마다 [교체])"),
        },
        build = BuildAll,
        fillSample = FillSample,
    };

    static int SlotCount => GameSetting.MINION_SLOT_COUNT;

    static readonly Color DARK = Hex("1D1C1D");
    static readonly Color PANEL2 = Hex("3A3838");
    static readonly Color LINE = Hex("413939");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color GREEN = Hex("7BE08F");

    [MenuItem("Tools/UI/MinionEquipCanvas/Create Candidates (3)")]
    public static void BuildAll()
    {
        ClearCache();
        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
        }
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            Save(scene, "MinionEquip_1_Sheet", BuildSheet);
            Save(scene, "MinionEquip_2_Popup", BuildPopup);
            Save(scene, "MinionEquip_3_List", BuildList);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionEquipCanvas] 후보 3개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker)");
    }

    static void Save(Scene scene, string file, System.Action<MinionEquipCanvas, RectTransform> build)
    {
        var go = new GameObject("MinionEquipCanvas", typeof(RectTransform));
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000; // 미니언 정보 창(500) 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242, 2208);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var c = go.AddComponent<MinionEquipCanvas>();
        build(c, (RectTransform)go.transform);
        PrefabUtility.SaveAsPrefabAsset(go, $"{FOLDER}/{file}.prefab");
        Object.DestroyImmediate(go);
    }

    // ================= 1. 시트 =================
    static void BuildSheet(MinionEquipCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.75f); // 바깥 누르면 취소
        // 미니언 정보 창 Sheet와 같은 기준(가운데, 아래 피벗 y -854) → 정보 창 위로 겹쳐 열려도 같은 자리
        RectTransform sheet = Node(root, "Sheet").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0, -854), new Vector2(1242, 1200));
        Hit(sheet.gameObject);
        Part(sheet, "Popup_Box_01_DecoBorder", "Frame").Stretch();
        CloseOnClick(c, Part(sheet, "Button_Close_Square_02", "CloseButton")
            .Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-80, -70), new Vector2(100, 103)).gameObject);

        RectTransform content = Node(sheet, "Content").Stretch(70, 50, 70, 60);

        // 새 미니언: 카드 + 이름 + 설명
        RectTransform newRoot = Node(content, "NewMinion").Top(0, -30, 1102, 330);
        Lobby.MinionPanel panel = newRoot.gameObject.AddComponent<Lobby.MinionPanel>();
        c.minionPanel = panel;
        RectTransform card = GreenCard(newRoot, "MinionCard", 280, 330, out Image thum);
        card.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(280, 330));
        panel.thumImge = thum;
        ThumBackdropBuilder.Install(thum, false);
        Badge(newRoot, "Label_Tapered_01_Green", "MinionEquip_New", "새 미니언", new Vector2(0, 1), new Vector2(420, -28), new Vector2(240, 54));
        panel.titleText = Name(newRoot, 60, TextAlignmentOptions.Left);
        panel.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(310, -62), new Vector2(792, 86));
        Image descBg = Img(newRoot, "DescriptionBg", "BasicFrame_Rectangle_01~04_Bg", DARK);
        descBg.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(310, -158), new Vector2(792, 172));
        panel.descText = DescText(descBg.transform, 26, new Vector4(20, 12, 20, 12));

        // ↓ 안내
        Prompt(content, -400, 1102);

        // 사용 중 5칸
        SectionHeader(content, -560, 1102, "MinionEquip_Current", "사용 중인 미니언", LINE);
        RectTransform row = Node(content, "Slots").Top(0, -640, 1102, 290);
        c.slotPanels = new MinionEquipedSlotPanel[SlotCount];
        float w = 1102f / SlotCount;
        for (int i = 0; i < SlotCount; i++)
        {
            RectTransform slot = Node(row, $"Slot_{i + 1}").Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(w * (i + 0.5f), 0), new Vector2(w - 12, 290));
            c.slotPanels[i] = CardSlot(slot, 196, 230);
        }

        CancelButton(c, content, new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(420, 130));
    }

    // ================= 2. 팝업 =================
    static void BuildPopup(MinionEquipCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.85f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Deco", "Box").Center(0, 0, 1120, 1300);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Green", "TitleRibbon")
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(780, 136));
        TMP_Text ribbonText = ribbon.GetComponentInChildren<TMP_Text>(true);
        if (ribbonText != null)
        {
            ribbonText.text = "미니언 교체";
            ribbonText.fontSize = 56;
            ribbonText.Key("MinionEquip_Title");
        }
        CloseOnClick(c, Part(box, "Button_Close_02", "CloseButton")
            .Place(Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-62, -66), new Vector2(110, 113)).gameObject);

        RectTransform body = Node(box, "Body").Stretch(50, 50, 50, 120);

        // 새 미니언 초상화 + 이름
        // (2026-12-10 사용자) 그림 = 미니언 정보 창 MinionCard처럼 (테두리 없이 뒤 빛·발밑 그림자, 색 자동)
        RectTransform newRoot = Node(body, "NewMinion").Top(0, -10, 1020, 420);
        Lobby.MinionPanel panel = newRoot.gameObject.AddComponent<Lobby.MinionPanel>();
        c.minionPanel = panel;
        RectTransform portrait = GlowPortrait(newRoot, "MinionCard", 300, 330, out Image thum);
        portrait.Top(0, 0, 300, 330);
        panel.thumImge = thum;
        Badge(newRoot, "Label_Tapered_01_Green", "MinionEquip_New", "새 미니언", new Vector2(0.5f, 1f), new Vector2(0, -318), new Vector2(230, 56));
        panel.titleText = Name(newRoot, 54, TextAlignmentOptions.Center);
        panel.titleText.rectTransform.Top(0, -345, 900, 80);

        // ↓ 안내
        // ↓ + 목록 머리글 (2026-12-10 사용자: 랭킹 창 RankingCanvas/Panel/Bg/Text_Members처럼 — 목록 위 왼쪽 작은 회색 글씨)
        Image arrow = Img(body, "Arrow", "Dropdown_01_Icon_Arrow", GREEN);
        arrow.rectTransform.Top(0, -440, 64, 44);
        arrow.preserveAspect = true;
        ListHeader(body, "Text_Select", "Minion_SelectToSwap", "교체할 미니언을 선택해주세요.", 8, -500, 1004);

        // 사용 중 5칸
        RectTransform row = Node(body, "Slots").Top(0, -572, 1020, 330);
        c.slotPanels = new MinionEquipedSlotPanel[SlotCount];
        float w = 1020f / SlotCount;
        for (int i = 0; i < SlotCount; i++)
        {
            RectTransform slot = Node(row, $"Slot_{i + 1}").Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(w * (i + 0.5f), 0), new Vector2(w - 16, 330));
            c.slotPanels[i] = ButtonSlot(slot);
        }

        CancelButton(c, body, new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(300, 110), 38);
    }

    // ================= 3. 목록 =================
    static void BuildList(MinionEquipCanvas c, RectTransform root)
    {
        DimClose(c, root, 0.88f);
        RectTransform frame = Node(root, "Frame").Center(0, 0, 1100, 1700);
        Hit(frame.gameObject);

        // 위 안내
        TMP_Text title = Label(frame, "TitleText", "교체할 미니언을 선택해주세요.", 52, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Top(0, 0, 1100, 90);
        title.Key("Minion_SelectToSwap");
        Img(frame, "LineDeco", "Title_LineDeco_01_l_White", LINE).rectTransform.Top(0, -92, 674, 39);

        // 새 미니언 줄
        RectTransform newRoot = Node(frame, "NewMinion").Top(0, -160, 1100, 250);
        Lobby.MinionPanel panel = newRoot.gameObject.AddComponent<Lobby.MinionPanel>();
        c.minionPanel = panel;
        RectTransform bg = Part(newRoot, "ListFrame_02", "Bg").Stretch();
        Transform focus = bg.Find("Focus");
        if (focus != null)
        {
            Tint(focus, "Border2", GREEN);
            focus.gameObject.SetActive(true); // 새 미니언 = 초록 테두리 강조
        }
        NoRaycast(bg.gameObject);
        RectTransform card = GreenCard(newRoot, "MinionCard", 190, 220, out Image thum);
        card.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(190, 220));
        panel.thumImge = thum;
        ThumBackdropBuilder.Install(thum, false);
        Badge(newRoot, "Label_Tapered_01_Green", "MinionEquip_New", "새 미니언", new Vector2(0, 1), new Vector2(345, -36), new Vector2(220, 50));
        panel.titleText = Name(newRoot, 50, TextAlignmentOptions.Left);
        panel.titleText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(470, -6), new Vector2(600, 64));
        panel.descText = Label(newRoot, "DescText", "미니언 설명", 26, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        panel.descText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(236, -76), new Vector2(840, 160));
        panel.descText.enableAutoSizing = true;
        panel.descText.fontSizeMin = 18;
        panel.descText.fontSizeMax = 26;

        // ↓ + 사용 중 5줄
        Image arrow = Img(frame, "Arrow", "Dropdown_01_Icon_Arrow", GREEN);
        arrow.rectTransform.Top(0, -425, 64, 44);
        arrow.preserveAspect = true;
        SectionHeader(frame, -480, 1100, "MinionEquip_Current", "사용 중인 미니언", LINE);
        RectTransform list = Node(frame, "Slots").Top(0, -550, 1100, 5 * 190);
        c.slotPanels = new MinionEquipedSlotPanel[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            RectTransform slot = Node(list, $"Slot_{i + 1}").Top(0, -i * 190, 1100, 174);
            c.slotPanels[i] = RowSlot(slot, i);
        }

        CancelButton(c, frame, new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(420, 130));
    }

    // ================= 공용 =================
    static void CloseOnClick(MinionEquipCanvas c, GameObject go) => OnClick(go, c.CloseCanvas, Hit(go));

    // 어두운 바탕 = 바깥 누르면 취소 (Hit는 색을 투명하게 바꾸므로 Dim 이미지를 그대로 눌림 대상으로)
    static void DimClose(MinionEquipCanvas c, RectTransform root, float alpha)
    {
        Image dim = Dim(root, alpha);
        OnClick(dim.gameObject, c.CloseCanvas, dim);
    }

    // ↓ + "교체할 미니언을 선택해주세요."
    static void Prompt(Transform parent, float y, float width)
    {
        RectTransform p = Node(parent, "Prompt").Top(0, y, width, 130);
        Image arrow = Img(p, "Arrow", "Dropdown_01_Icon_Arrow", GREEN);
        arrow.rectTransform.Top(0, 0, 64, 44);
        arrow.preserveAspect = true;
        TMP_Text t = Label(p, "Text", "교체할 미니언을 선택해주세요.", 42, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Top(0, -52, width, 70);
        t.Key("Minion_SelectToSwap");
    }

    // 랭킹 창 Text_Members와 같은 머리글: AfacadFlux-ExtraBold(한글은 대체 글꼴) · 38 자동 크기 · 회색 BEB0AD · 왼쪽 정렬
    static TMP_Text ListHeader(Transform parent, string name, string key, string kr, float x, float y, float width)
    {
        TMP_Text t = Label(parent, name, kr, 38, new Color(0.745f, 0.690f, 0.678f), TextAlignmentOptions.Left);
        TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/AfacadFlux-ExtraBold SDF.asset");
        if (f != null)
        {
            t.font = f;
            t.fontSharedMaterial = f.material;
        }
        t.enableAutoSizing = true;
        t.fontSizeMin = 24;
        t.fontSizeMax = 38;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(-width / 2 + x, y), new Vector2(width - x, 58));
        t.Key(key);
        return t;
    }

    static TMP_Text Name(Transform parent, float size, TextAlignmentOptions align)
    {
        TMP_Text t = Label(parent, "NameText", "미니언 이름", size, Color.white, align, true);
        t.enableAutoSizing = true;
        t.fontSizeMin = 30;
        t.fontSizeMax = size;
        return t;
    }

    static TMP_Text DescText(Transform parent, float size, Vector4 pad)
    {
        TMP_Text t = Label(parent, "DescText", "미니언 설명", size, Hex("E8E2DA"), TextAlignmentOptions.TopLeft);
        t.rectTransform.Stretch(pad.x, pad.y, pad.z, pad.w);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = size;
        return t;
    }

    // 미니언 그림: ThumSizeFitter가 칸 크기 기억 → 가운데 고정 크기
    static Image Thum(Transform parent, float w, float h)
    {
        Image img = Img(parent, "Thum", null);
        img.rectTransform.Center(0, 0, w, h);
        img.preserveAspect = true;
        img.gameObject.AddComponent<ThumSizeFitter>().box = new Vector2(w, h);
        return img;
    }

    // 초록 카드 (정보 창과 같은 CardFrame_02, 색은 ThumColorBackdrop가 그림 따라 자동)
    static RectTransform GreenCard(Transform parent, string name, float w, float h, out Image thum)
    {
        RectTransform card = Part(parent, "CardFrame_02_Yellow", name);
        card.sizeDelta = new Vector2(w, h);
        Tint(card, "Bg(Mask)", Hex("3E8F57"));
        Tint(card, "InnerBorder", Hex("5FC07A"));
        Tint(card, "HightLight", Hex("B8F0C4"));
        Tint(card, "BorderHightLight", Hex("B8F0C4"));
        Transform old = card.Find("Bg(Mask)/Image");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(card.gameObject);
        Transform mask = card.Find("Bg(Mask)") ?? card;
        thum = Thum(mask, w * 0.85f, h * 0.85f);
        return card;
    }

    // 슬롯 공통: MinionEquipedSlotPanel + 누르는 판(slotButton) + 이름(titleText)
    static MinionEquipedSlotPanel SlotPanel(RectTransform slot)
    {
        var p = slot.gameObject.AddComponent<MinionEquipedSlotPanel>();
        p.slotButton = OnClick(slot.gameObject, null, Hit(slot.gameObject)); // 클릭은 코드(Awake)에서 연결
        return p;
    }

    // 1번: 카드 + 아래 이름
    static MinionEquipedSlotPanel CardSlot(RectTransform slot, float w, float h)
    {
        MinionEquipedSlotPanel p = SlotPanel(slot);
        RectTransform card = Part(slot, "CardFrame_02_Gray", "Card").Top(0, 0, w, h);
        Transform old = card.Find("Bg(Mask)/Image");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        NoRaycast(card.gameObject);
        p.thumImage = Thum(card.Find("Bg(Mask)") ?? card, w * 0.85f, h * 0.85f);
        ThumBackdropBuilder.Install(p.thumImage, false);
        p.titleText = Name(slot, 30, TextAlignmentOptions.Top);
        p.titleText.fontSizeMin = 20;
        p.titleText.rectTransform.Top(0, -h - 8, slot.sizeDelta.x, slot.sizeDelta.y - h - 8);
        return p;
    }

    // 3번: 줄 = 번호 · 그림 · 이름 · [교체]
    static MinionEquipedSlotPanel RowSlot(RectTransform slot, int index)
    {
        RectTransform bg = Part(slot, "ListFrame_02", "Bg").Stretch();
        Transform focus = bg.Find("Focus");
        if (focus != null)
            focus.gameObject.SetActive(false);
        NoRaycast(bg.gameObject);
        MinionEquipedSlotPanel p = SlotPanel(slot);
        TMP_Text num = Label(slot, "Index", (index + 1).ToString(), 40, GRAY, TextAlignmentOptions.Center, true);
        num.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52, 0), new Vector2(70, 80));
        RectTransform frame = Part(slot, "ItemFrame_01_Normal_Gray", "Frame").Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180, 0), new Vector2(140, 140));
        NoRaycast(frame.gameObject);
        p.thumImage = Thum(frame, 112, 112);
        p.titleText = Name(slot, 44, TextAlignmentOptions.Left);
        p.titleText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(280, 0), new Vector2(500, 70));
        // [교체]는 보이기만 (줄 전체가 버튼)
        RectTransform swap = BigButton(slot, "Button_01_Green", "SwapButton", "MinionEquip_Swap", "교체", new Vector2(220, 104), null);
        swap.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, 0), new Vector2(220, 104));
        TMP_Text st = swap.GetComponentInChildren<TMP_Text>(true);
        if (st != null)
            st.fontSize = 40;
        return p;
    }

    static void CancelButton(MinionEquipCanvas c, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize = 52)
    {
        RectTransform b = BigButton(parent, "Button_03_Dark", "CancelButton", "Common_Cancel", "취소", size, c.CloseCanvas);
        b.Place(anchor, new Vector2(0.5f, anchor.y), pos, size);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.enableAutoSizing = false; // Layer Lab 글씨는 자동 크기라 버튼 높이만큼 커짐
            t.fontSize = fontSize;
        }
    }

    // 미니언 정보 창 MinionCard와 같은 그림 칸: 테두리 없이 뒤 빛(Glow) · 발밑 그림자(Shadow) · 그림(Thum), ThumColorBackdrop가 그림 색으로 빛을 칠함
    static RectTransform GlowPortrait(Transform parent, string name, float w, float h, out Image thum)
    {
        RectTransform card = Node(parent, name);
        card.sizeDelta = new Vector2(w, h);
        RectTransform area = Node(card, "Bg(Mask)").Stretch(1, 1, 1, 1);
        Image glow = Img(area, "Glow", "FxCoreGlow", new Color(1f, 0.72f, 0.43f, 0.6f));
        float g = Mathf.Max(w, h) * 1.15f;
        glow.rectTransform.Center(0, h * 0.04f, g, g);
        Image shadow = Img(area, "Shadow", "FxCoreGlow", new Color(0, 0, 0, 0.5f));
        shadow.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, h * 0.14f), new Vector2(w * 0.62f, h * 0.1f));
        thum = Thum(area, w * 0.83f, h * 0.84f);
        thum.rectTransform.anchoredPosition = new Vector2(0, h * 0.01f);
        var backdrop = card.gameObject.AddComponent<ThumColorBackdrop>();
        backdrop.thumImage = thum;
        backdrop.glowImage = glow;
        backdrop.borderImages = new Image[0];
        backdrop.highlightImages = new Image[0];
        return card;
    }

    // 2번 (2026-12-10 사용자): 누르는 버튼처럼 — Layer Lab 입체 버튼(Button_02_Gray) 위에 빛 그림 + 아래 이름, 누르면 어두워짐
    static MinionEquipedSlotPanel ButtonSlot(RectTransform slot)
    {
        var p = slot.gameObject.AddComponent<MinionEquipedSlotPanel>();
        RectTransform btn = Part(slot, "Button_02_Gray", "Button").Stretch();
        TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            Object.DestroyImmediate(label.gameObject);
        NoRaycast(btn.gameObject);
        Image bg = btn.Find("Bg")?.GetComponent<Image>();
        Button b = OnClick(slot.gameObject, null, Hit(slot.gameObject)); // 클릭은 코드(Awake)에서 연결
        if (bg != null)
        {
            b.targetGraphic = bg; // 눌림 색은 버튼 바탕에 (누르는 판은 투명 그대로)
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f);
            cb.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
        }
        p.slotButton = b;
        if (bg != null)
        {
            var depth = bg.gameObject.AddComponent<UnityEngine.UI.Shadow>(); // 아래로 두께 → 떠 있는 버튼
            depth.effectColor = new Color(0, 0, 0, 0.55f);
            depth.effectDistance = new Vector2(0, -8);
        }
        float w = slot.sizeDelta.x, h = slot.sizeDelta.y;
        RectTransform portrait = GlowPortrait(btn, "MinionCard", w - 30, 165, out Image thum);
        portrait.Top(0, -12, w - 30, 165);
        p.thumImage = thum;
        p.titleText = Name(btn, 30, TextAlignmentOptions.Center);
        p.titleText.fontSizeMin = 20;
        p.titleText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(w - 20, 50));
        // 아래 초록 [교체] 띠 (보이기만, 누르는 건 칸 전체)
        RectTransform swap = BigButton(btn, "Button_01_Green", "SwapLabel", "MinionEquip_Swap", "교체", new Vector2(w - 34, 60), null);
        swap.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(w - 34, 60));
        TMP_Text st = swap.GetComponentInChildren<TMP_Text>(true);
        if (st != null)
            st.fontSize = 32;
        return p;
    }

    // ================= 미리보기 예시 (실행 중 매니저 없이) =================
    public static void FillSample(GameObject go)
    {
        MinionEquipCanvas c = go.GetComponent<MinionEquipCanvas>();
        var all = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && m.thum != null).ToList();
        MinionData fresh = all.FirstOrDefault(m => m.key == "Flame") ?? all.FirstOrDefault();
        if (c == null || fresh == null)
            return;
        Fill(c.minionPanel, fresh);
        var others = all.Where(m => m != fresh).Take(c.slotPanels.Length).ToList();
        for (int i = 0; i < c.slotPanels.Length; i++)
        {
            MinionEquipedSlotPanel s = c.slotPanels[i];
            bool has = i < others.Count;
            s.gameObject.SetActive(has);
            if (!has)
                continue;
            s.thumImage.SetThum(others[i].thum);
            if (s.titleText != null)
                s.titleText.text = others[i].Title;
        }
    }

    static void Fill(Lobby.MinionPanel p, MinionData d)
    {
        if (p.titleText != null)
            p.titleText.text = d.Title;
        if (p.descText != null)
            p.descText.text = d.GetDescription();
        p.thumImge.SetThum(d.thum);
    }
}
