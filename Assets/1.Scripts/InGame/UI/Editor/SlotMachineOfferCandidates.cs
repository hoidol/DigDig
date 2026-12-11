using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 카드 오퍼(브레이크타임 카드 3장, MinionOfferPanel)에 쓸 슬롯머신 모양 후보 3종 — **보기만 (씬 적용 안 함)**
//   지금 카드 지급 = 칸마다 미니언 그림이 릴처럼 돌다 왼쪽부터 멈춤 + 같은 종 3장이면 2·3번째 칸 다시 돌림(Lv.2, 또 3장이면 Lv.3)
//   (사용자) 오락실 기기 X, 중세 꾸밈(나무·돌·양피지)도 X → **지금 인게임 UI와 통일**:
//     판 = Button_03_White_Bg #242424 + Popup_Box_02_White_DecoLine #635D5A, 카드 = Button_01_White_Bg #2B2B2B + 빛 원 + 주사위 가격 알약 + 회색 다이아 Lv
//     슬롯 느낌은 릴 창(움푹 들어간 어두운 칸 + 위아래 그늘)과 가운데 줄 표시만으로
//   1_Reels  : 지금 판과 같은 크기(700x250) — 카드 칸마다 릴 창. 그대로 바꿔 끼우기 쉬움
//   2_Header : 1 + 위 제목 탭(스킬 설명 말풍선 2번과 같은 어두운 띠 + 금색 줄) "운명의 소환" + 양옆 가운데 표시
//   3_Window : 카드 3장을 한 개의 긴 릴 창에 (칸막이로 나눔, 위아래로 앞뒤 그림이 보임) + 판 양옆 화살표, 판이 조금 큼(740x310)
// 아직 연결 대상이 없음: UI Picker 대상 경로(BreaktimePanel/SlotMachineOffer)가 씬에 없어서 [씬에 적용]을 눌러도 바뀌지 않음(경고만)
//   쓰기로 하면: MinionOfferPanel 안 CardContainer·카드 템플릿을 릴 창 구조로 바꿈 (다시 뽑기 버튼 OfferButtons/RerollButton은 그대로)
public static class SlotMachineOfferCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/SlotMachineOffer";
    public const string SCENE_PATH = "BottomGameCanvas/Panel/BreaktimePanel/SlotMachineOffer"; // 씬에 없음 (보기 전용)

    static readonly (string file, string label)[] FILES =
    {
        ("SlotOffer_1_Reels", "1. 지금 판 + 카드마다 릴 창"),
        ("SlotOffer_2_Header", "2. 1 + 위 제목 탭"),
        ("SlotOffer_3_Window", "3. 긴 릴 창 하나 + 양옆 화살표"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "카드 오퍼 슬롯머신 (보기만, 씬 적용 안 됨)",
        scenePath = SCENE_PATH,
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
    };

    const float CARD = 200f;
    const float GAP = 30f;                       // 지금 CardContainer 간격 (카드 중심 230 간격)
    static readonly Color PANEL = Hex("242424");
    static readonly Color DECO = Hex("635D5A");
    static readonly Color CARD_BG = Hex("2B2B2B");
    static readonly Color REEL = Hex("151515");
    static readonly Color MARK = Hex("C9A24A");  // 가운데 줄 표시 (어두운 판 위 은은한 금색)
    static readonly Color HEADER = Hex("0E0D14");
    static readonly Color ACCENT = Hex("FFD45A");
    static readonly Vector2 ROOT_POS = new(0, -420);
    static TMP_FontAsset numFont;
    static Material numMat;

    enum Kind { Reels, Header, Window }

    [MenuItem("Tools/UI/SlotMachineOffer/Create Candidates (3)")]
    public static void BuildAll()
    {
        ClearCache();
        numFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/AfacadFlux-ExtraBold SDF.asset");
        numMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Font/AfacadFlux-ExtraBold Outline.mat");
        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
        }
        // 예전 후보(오락실 · 중세 꾸밈) 지움
        foreach (string old in new[] { "SlotOffer_1_Classic", "SlotOffer_2_Neon", "SlotOffer_3_Compact", "SlotOffer_1_Board", "SlotOffer_2_Castle", "SlotOffer_3_Scroll" })
            AssetDatabase.DeleteAsset($"{FOLDER}/{old}.prefab");
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            Save(scene, FILES[0].file, Kind.Reels);
            Save(scene, FILES[1].file, Kind.Header);
            Save(scene, FILES[2].file, Kind.Window);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[SlotMachineOffer] 후보 {FILES.Length}개 → {FOLDER} (보기 = Tools/UI/UI Picker, 씬 적용 안 됨)");
    }

    static void Save(Scene scene, string file, Kind k)
    {
        Vector2 size = k == Kind.Window ? new Vector2(740, 310) : new Vector2(700, 250);
        SavePart(scene, $"{FOLDER}/{file}.prefab", "SlotMachineOffer", root =>
        {
            root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), ROOT_POS, size);
            Build(root, k);
        });
    }

    static void Build(RectTransform root, Kind k)
    {
        // 판 (지금 MinionOfferPanel과 같은 모양)
        Image panel = Img(root, "Panel", "Button_03_White_Bg", PANEL);
        panel.rectTransform.Stretch();
        Image deco = Img(panel.transform, "DecoLine", "Popup_Box_02_White_DecoLine", DECO);
        deco.rectTransform.Stretch(10, 9, 10, 10);

        RectTransform reels = Node(panel.transform, "Reels").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(3 * CARD + 2 * GAP + 14, k == Kind.Window ? 274 : 226));

        if (k == Kind.Window)
        {
            // 긴 릴 창 하나 (칸막이로 나눔)
            Image win = Img(reels, "Window", "Button_01_White_Bg", REEL);
            win.rectTransform.Stretch(-6, -6, -6, -6);
            for (int i = 0; i < 3; i++)
                Reel(reels, i, CARD + GAP, reels.sizeDelta.y, false);
            for (int i = 0; i < 2; i++)
            {
                Image div = Img(reels, $"Divider{i}", null, Hex("3A3838"));
                div.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 0.5f) * (CARD + GAP), 0), new Vector2(4, reels.sizeDelta.y));
            }
            WindowShade(reels, true);
            WindowShade(reels, false);
            for (int s = 0; s < 2; s++)
            {
                Image arrow = Img(panel.transform, s == 0 ? "ArrowL" : "ArrowR", "Dropdown_01_Icon_Arrow", MARK);
                arrow.preserveAspect = true;
                arrow.rectTransform.Place(new Vector2(s, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s == 0 ? 2 : -2, 0), new Vector2(34, 34));
                arrow.rectTransform.localEulerAngles = new Vector3(0, 0, s == 0 ? 90 : -90);
                var o = arrow.gameObject.AddComponent<Outline>();
                o.effectColor = Color.black;
                o.effectDistance = new Vector2(2, -2);
            }
        }
        else
        {
            for (int i = 0; i < 3; i++)
                Reel(reels, i, CARD + 14, reels.sizeDelta.y, true);
            // 가운데 줄 표시 = 판 양끝 작은 마름모
            for (int s = 0; s < 2; s++)
            {
                Image gem = Img(panel.transform, s == 0 ? "MarkL" : "MarkR", null, MARK);
                gem.rectTransform.Place(new Vector2(s, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s == 0 ? 6 : -6, 0), new Vector2(14, 14));
                gem.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
                var o = gem.gameObject.AddComponent<Outline>();
                o.effectColor = Color.black;
                o.effectDistance = new Vector2(2, -2);
            }
        }

        if (k == Kind.Header)
            HeaderTab(root);
    }

    // 릴 창 한 칸 (마스크 + 앞뒤 흐린 그림 + 카드 + 위아래 그늘)
    static void Reel(RectTransform reels, int i, float width, float height, bool ownBg)
    {
        float x = (i - 1) * (CARD + GAP);
        RectTransform win = Node(reels, $"Reel{i}").Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(width, height));
        if (ownBg)
        {
            Image bg = Img(win, "Bg", "Button_01_White_Bg", REEL);
            bg.rectTransform.Stretch();
        }
        // 앞뒤 흐린 그림 = 창이 카드보다 충분히 클 때만 (3번), 카드는 마스크 밖 (가격 알약이 잘리지 않게)
        if (!ownBg)
        {
            RectTransform mask = Node(win, "Mask").Stretch(0, 4, 0, 4);
            mask.gameObject.AddComponent<RectMask2D>();
            RectTransform strip = Node(mask, "Strip").Stretch();
            ReelThum(strip, "Prev", CARD * 0.5f + 62 - 2);
            ReelThum(strip, "Next", -(CARD * 0.5f + 62 - 2));
        }
        Card(win, "Card");
        if (ownBg)
        {
            Shade(win, true);
            Shade(win, false);
        }
    }

    // 카드 (지금 MinionOfferCard_Template과 같은 모양·이름)
    static void Card(RectTransform parent, string name)
    {
        Image card = Img(parent, name, "Button_01_White_Bg", CARD_BG);
        card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CARD, CARD));
        Image glow = Img(card.transform, "Thum (1)", "ItemFrame_01_White_Glow");
        glow.type = Image.Type.Simple;
        glow.rectTransform.Stretch(16, 16, 16, 16);
        Image thum = Img(card.transform, "Thum", null);
        thum.preserveAspect = true;
        thum.rectTransform.Stretch(16, 16, 16, 16);
        Image price = Img(card.transform, "PricePanel", "RoundSquareBody", new Color(0, 0, 0, 0.68f));
        price.pixelsPerUnitMultiplier = 1.3f;
        price.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 44));
        Image coin = Img(price.transform, "Image", "DiceCoin");
        coin.preserveAspect = true;
        coin.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-23.8f, 0), new Vector2(35, 35));
        TMP_Text p = Label(price.transform, "PriceText", "2", 30, Color.white, TextAlignmentOptions.Center, true);
        p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18.1f, 0), new Vector2(61.6f, 44));
        Image lv = Img(card.transform, "MergeLv", "Slider_Hande_01_Handle", Hex("656565"));
        lv.type = Image.Type.Simple;
        lv.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(22, -22), new Vector2(65, 65));
        TMP_Text lvt = Label(lv.transform, "Text (TMP)", "1", 40, Color.white, TextAlignmentOptions.Center, true);
        if (numFont != null)
        {
            lvt.font = numFont;
            if (numMat != null)
                lvt.fontSharedMaterial = numMat;
        }
        lvt.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2.8f), new Vector2(100, 60));
    }

    static void ReelThum(RectTransform strip, string name, float y)
    {
        Image t = Img(strip, name, null, new Color(1, 1, 1, 0.28f));
        t.preserveAspect = true;
        t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(CARD * 0.62f, CARD * 0.62f));
    }

    static void Shade(RectTransform win, bool top)
    {
        Image sh = Img(win, top ? "ShadeTop" : "ShadeBottom", null, new Color(0, 0, 0, 0.45f));
        RectTransform r = sh.rectTransform;
        r.anchorMin = new Vector2(0, top ? 1 : 0);
        r.anchorMax = new Vector2(1, top ? 1 : 0);
        r.pivot = new Vector2(0.5f, top ? 1 : 0);
        r.sizeDelta = new Vector2(-8, 12);
        r.anchoredPosition = new Vector2(0, top ? -4 : 4);
    }

    static void WindowShade(RectTransform reels, bool top)
    {
        Image sh = Img(reels, top ? "ShadeTop" : "ShadeBottom", null, new Color(0, 0, 0, 0.45f));
        RectTransform r = sh.rectTransform;
        r.anchorMin = new Vector2(0, top ? 1 : 0);
        r.anchorMax = new Vector2(1, top ? 1 : 0);
        r.pivot = new Vector2(0.5f, top ? 1 : 0);
        r.sizeDelta = new Vector2(0, 14);
        r.anchoredPosition = Vector2.zero;
    }

    // 위 제목 탭 (스킬 설명 말풍선 2번 머리띠와 같은 색)
    static void HeaderTab(RectTransform root)
    {
        Image tab = Img(root, "TitleTab", "Button_03_White_Bg", PANEL);
        tab.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, -14), new Vector2(330, 66));
        tab.transform.SetAsFirstSibling();
        Image band = Img(tab.transform, "HeaderBar", "BasicFrame_Rectangle_01~04_Bg", HEADER);
        band.rectTransform.Stretch(10, 18, 10, 9);
        Image accent = Img(band.transform, "Accent", null, ACCENT);
        accent.rectTransform.anchorMin = new Vector2(0, 0);
        accent.rectTransform.anchorMax = new Vector2(1, 0);
        accent.rectTransform.pivot = new Vector2(0.5f, 0);
        accent.rectTransform.sizeDelta = new Vector2(-24, 3);
        accent.rectTransform.anchoredPosition = new Vector2(0, 2);
        TMP_Text title = Label(band.transform, "TitleText", "운명의 소환", 32, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(10, 4, 10, 0);
        title.enableAutoSizing = true;
        title.fontSizeMin = 20;
        title.fontSizeMax = 32;
        title.Key("Offer_SlotTitle");
    }

    // ================= 미리보기 예시 =================
    // 화면 배경 = 미리보기 기본색, 오른쪽에 지금 다시 뽑기 버튼 모양을 같이 그려 어울림 확인 (프리팹엔 저장 안 됨)
    public static void FillSample(GameObject go)
    {
        Transform screen = go.transform.parent;
        if (screen != null)
            RerollMock(screen, ROOT_POS + new Vector2(485, -59));
        ResultCanvasCandidates.TranslateAll(go);
        Sprite[] thums = AssetDatabase.FindAssets("t:MinionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && m.thum != null).Select(m => m.thum).Take(9).ToArray();
        if (thums.Length == 0)
            return;
        // 같은 종 3장 = 잭팟 예시 (2·3번째 칸 Lv.2)
        for (int i = 0; i < 3; i++)
        {
            Transform reel = go.transform.Find($"Panel/Reels/Reel{i}");
            if (reel == null)
                continue;
            SetThum(reel, "Mask/Strip/Prev", thums[(i * 2 + 1) % thums.Length]);
            SetThum(reel, "Card/Thum", thums[0]);
            SetThum(reel, "Mask/Strip/Next", thums[(i * 2 + 2) % thums.Length]);
            Transform lv = reel.Find("Card/MergeLv/Text (TMP)");
            if (lv != null) lv.GetComponent<TMP_Text>().text = i == 0 ? "1" : "2";
        }
    }

    static void RerollMock(Transform screen, Vector2 pos)
    {
        Image btn = Img(screen, "SampleReroll", "Button_01_White_Bg", Hex("524B4A"));
        btn.pixelsPerUnitMultiplier = 0.5f;
        btn.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(210, 130));
        Image inner = Img(btn.transform, "InnerBorder1", "Button_01_White_InnerBorder1", Hex("685D5B"));
        inner.pixelsPerUnitMultiplier = 0.6f;
        inner.rectTransform.Stretch(8.4f, 8.2f, 8.4f, 14.4f);
        TMP_Text t = Label(btn.transform, "Text", "다시 뽑기", 35, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 21.6f), new Vector2(210, 45));
        Image pill = Img(btn.transform, "PricePanel", "RoundSquareBody", new Color(0, 0, 0, 0.68f));
        pill.pixelsPerUnitMultiplier = 1.3f;
        pill.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(170, 40));
        TMP_Text c = Label(pill.transform, "CountText", "1/3", 25, Color.white, TextAlignmentOptions.Center, true);
        c.rectTransform.Stretch();
    }

    static void SetThum(Transform root, string path, Sprite s)
    {
        Transform t = root.Find(path);
        if (t != null && t.TryGetComponent(out Image img))
            img.sprite = s;
    }
}
