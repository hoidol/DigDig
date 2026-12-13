using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UiKit;

// (2026-12-13 사용자) Title 씬 닉네임 창(NicknamePanel)·로그인 창(LoginPanel) 모양 후보 — UI Picker로 비교·적용 (Title 씬을 열고)
// 닉네임 창 (componentType NicknamePanel, 화면 전체 루트) — 연결: inputField · confirmButton · errorText (확인 버튼 동작은 NicknamePanel.Awake가 붙임)
//   1_Popup  : 초록 리본 팝업 — 연필 아이콘 + 입력 칸 / 안내 / [확인]
//   2_Slime  : 슬라임 그림이 위로 튀어나온 카드 — "닉네임을 정해 주세요" / 입력 칸 / 넓은 [확인]
//   3_Sheet  : 아래 시트 (타이틀 그림이 위로 보임) — 왼쪽 정렬 제목 / 넓은 입력 칸 / 넓은 [확인]
// 로그인 창 (scenePath TitleCanvas/LoginPanel, 화면 전체 루트·클릭 막지 않음) — TitleManager.loginPanel·googleButton·appleButton 연결 유지
//   = Button_Sign_Google / Button_Sign_Apple 은 루트 바로 아래 같은 이름·같은 자리 (플랫폼마다 하나만 켜짐), Button_GusetLogin = 게스트
//   1_Popup    : 아래쪽 작은 팝업 — 제목 줄 / 플랫폼 버튼 / 게스트 버튼
//   2_Floating : 상자 없이 아래 어둠 띠 위에 넓은 플랫폼 버튼 + 밑줄 글씨 [게스트]
//   3_Ribbon   : 리본 제목 + 같은 크기 버튼 두 줄 (플랫폼 / 게스트)
public static class TitleUiCandidates
{
    public const string NICK_FOLDER = "Assets/3.Prefabs/UI/Candidates/NicknamePanel";
    public const string LOGIN_FOLDER = "Assets/3.Prefabs/UI/Candidates/LoginPanel";

    static readonly (string file, string label)[] NICK_FILES =
    {
        ("Nickname_1_Popup", "1. 초록 리본 팝업"),
        ("Nickname_2_Slime", "2. 슬라임 카드"),
        ("Nickname_3_Sheet", "3. 아래 시트 (그림이 보임)"),
    };

    static readonly (string file, string label)[] LOGIN_FILES =
    {
        ("Login_1_Popup", "1. 아래쪽 작은 팝업"),
        ("Login_2_Floating", "2. 상자 없이 넓은 버튼"),
        ("Login_3_Ribbon", "3. 리본 제목 + 버튼 두 줄"),
    };

    public static readonly UiPickerWindow.Target NicknameTarget = new()
    {
        title = "타이틀 닉네임 창 (NicknamePanel)",
        componentType = typeof(NicknamePanel),
        folder = NICK_FOLDER,
        candidates = NICK_FILES,
        build = BuildNickname,
        fillSample = FillNicknameSample,
    };

    public static readonly UiPickerWindow.Target LoginTarget = new()
    {
        title = "타이틀 로그인 창 (LoginPanel)",
        scenePath = "TitleCanvas/LoginPanel",
        folder = LOGIN_FOLDER,
        candidates = LOGIN_FILES,
        build = BuildLogin,
        fillSample = FillLoginSample,
    };

    static readonly Color GREEN = Hex("6BE07E");
    static readonly Color GRAY = Hex("B8B0A8");
    static readonly Color HINT = new Color(0.8f, 0.82f, 0.9f); // NicknamePanel.ShowHint 색과 같음
    static readonly Color SHEET = Hex("1E2220");

    [MenuItem("Tools/UI/Title/Create Nickname Candidates (3)")]
    public static void BuildNickname() => BuildAll(NICK_FOLDER, NICK_FILES, "NicknamePanel", new System.Action<RectTransform>[] { NickPopup, NickSlime, NickSheet });

    [MenuItem("Tools/UI/Title/Create Login Candidates (3)")]
    public static void BuildLogin() => BuildAll(LOGIN_FOLDER, LOGIN_FILES, "LoginPanel", new System.Action<RectTransform>[] { LoginPopup, LoginFloating, LoginRibbon });

    static void BuildAll(string folder, (string file, string label)[] files, string rootName, System.Action<RectTransform>[] builders)
    {
        ClearCache();
        if (!AssetDatabase.IsValidFolder(folder))
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            for (int i = 0; i < files.Length; i++)
            {
                System.Action<RectTransform> b = builders[i];
                SavePart(scene, $"{folder}/{files[i].file}.prefab", rootName, root =>
                {
                    root.Stretch();
                    b(root);
                });
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[TitleUi] {rootName} 후보 {files.Length}개 → {folder} (비교·적용 = Tools/UI/UI Picker, Title 씬)");
    }

    // ================= 닉네임 1. 초록 리본 팝업 =================
    static void NickPopup(RectTransform root)
    {
        NicknamePanel p = NickRoot(root, 0.8f);
        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Green", "Box").Center(0, 60, 980, 700);
        StripTexts(box);
        Hit(box.gameObject);
        RectTransform ribbon = Part(box, "Title_01_Deco_Green", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(760, 130));
        StripTexts(ribbon);
        NoRaycast(ribbon.gameObject);
        TitleText(ribbon, 52).rectTransform.Stretch(40, 10, 40, 14);

        Image pencil = Img(box, "Icon", "Icon_PencleEdit", GREEN);
        pencil.preserveAspect = true;
        pencil.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(-370, -200), new Vector2(90, 90));
        p.inputField = Input(box, new Vector2(50, -200), new Vector2(680, 130), Hex("141716"), GREEN);
        p.errorText = Hint(box, TextAlignmentOptions.Center);
        p.errorText.rectTransform.Top(0, -290, 860, 60);
        p.confirmButton = Confirm(box, "Button_01_Green", new Vector2(460, 150));
        ((RectTransform)p.confirmButton.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(460, 150));
    }

    // ================= 닉네임 2. 슬라임 카드 =================
    static void NickSlime(RectTransform root)
    {
        NicknamePanel p = NickRoot(root, 0.75f);
        RectTransform box = Part(root, "Popup_Box_01_DecoBorder", "Box").Center(0, -60, 940, 820);
        StripTexts(box);
        Hit(box.gameObject);
        Image glow = Img(box, "SlimeGlow", "FxCoreGlow", new Color(GREEN.r, GREEN.g, GREEN.b, 0.35f));
        glow.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(560, 560));
        Image slime = Img(box, "Slime", null, Color.white);
        slime.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Title/Slime2.png");
        slime.preserveAspect = true;
        slime.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, -120), new Vector2(330, 410));

        TitleText(box, 54).rectTransform.Top(0, -150, 860, 90);
        p.inputField = Input(box, new Vector2(0, -300), new Vector2(780, 140), Hex("141716"), GREEN);
        p.errorText = Hint(box, TextAlignmentOptions.Center);
        p.errorText.rectTransform.Top(0, -435, 860, 60);
        p.confirmButton = Confirm(box, "Button_02_Green", new Vector2(780, 150));
        ((RectTransform)p.confirmButton.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(780, 150));
    }

    // ================= 닉네임 3. 아래 시트 =================
    static void NickSheet(RectTransform root)
    {
        NicknamePanel p = NickRoot(root, 0.35f);
        Image sheet = Img(root, "Sheet", "BasicFrame_Rectangle_01~04_Bg", SHEET, true);
        sheet.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -30), new Vector2(1262, 860));
        Image edge = Img(sheet.transform, "TopLine", null, GREEN);
        edge.rectTransform.anchorMin = new Vector2(0, 1);
        edge.rectTransform.anchorMax = new Vector2(1, 1);
        edge.rectTransform.pivot = new Vector2(0.5f, 1);
        edge.rectTransform.offsetMin = new Vector2(0, -6);
        edge.rectTransform.offsetMax = Vector2.zero;
        RectTransform s = sheet.rectTransform;

        Image pencil = Img(s, "Icon", "Icon_PencleEdit", GREEN);
        pencil.preserveAspect = true;
        pencil.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(-490, -110), new Vector2(80, 80));
        TMP_Text title = TitleText(s, 58);
        title.alignment = TextAlignmentOptions.Left;
        title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 0.5f), new Vector2(-430, -110), new Vector2(920, 90));
        p.inputField = Input(s, new Vector2(0, -265), new Vector2(1080, 150), Hex("101211"), GREEN);
        p.errorText = Hint(s, TextAlignmentOptions.Left);
        p.errorText.rectTransform.Top(0, -420, 1060, 60);
        p.confirmButton = Confirm(s, "Button_01_Green", new Vector2(1080, 160));
        ((RectTransform)p.confirmButton.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1080, 160));
    }

    // ---------- 닉네임 공용 ----------
    static NicknamePanel NickRoot(RectTransform root, float dim)
    {
        Image d = root.gameObject.AddComponent<Image>(); // 루트 = 어둠 (뒤 클릭 막음)
        d.color = new Color(0, 0, 0, dim);
        d.raycastTarget = true;
        return root.gameObject.AddComponent<NicknamePanel>();
    }

    static TMP_Text TitleText(Transform parent, float size)
    {
        TMP_Text t = Label(parent, "TitleText", "닉네임을 정해 주세요", size, Color.white, TextAlignmentOptions.Center, true);
        t.enableAutoSizing = true;
        t.fontSizeMin = 30;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.Key("Nickname_Title");
        return t;
    }

    static TMP_Text Hint(Transform parent, TextAlignmentOptions align)
    {
        TMP_Text t = Label(parent, "ErrorText", "2~10자 · 글자·숫자", 38, HINT, align);
        t.enableAutoSizing = true;
        t.fontSizeMin = 22;
        t.fontSizeMax = 38;
        return t;
    }

    // 입력 칸: 어두운 바탕 + 색 테두리, 가운데 글씨 (TMP 기본 입력 칸에 그림만 입힘)
    static TMP_InputField Input(Transform parent, Vector2 pos, Vector2 size, Color bg, Color border)
    {
        GameObject go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        go.name = "InputField";
        go.layer = 5;
        SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene); // 열린 씬에 잠깐도 남지 않게
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), pos, size); // pos.y = 위에서 중심까지
        var img = go.GetComponent<Image>();
        img.sprite = Sp("InputField_01~03_White_Bg");
        img.type = Image.Type.Sliced;
        img.color = bg;
        Image line = Img(go.transform, "Border", "InputField_01~03_White_Border", border);
        line.rectTransform.Stretch();
        line.transform.SetAsFirstSibling();
        TMP_InputField input = go.GetComponent<TMP_InputField>();
        ((RectTransform)input.textViewport).Stretch(36, 10, 36, 10);
        foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
        {
            t.font = UiKit.Font;
            t.fontSharedMaterial = UiKit.Font.material;
            t.fontSize = 52;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        if (input.placeholder is TMP_Text ph)
        {
            ph.text = "닉네임 입력";
            ph.color = new Color(1, 1, 1, 0.35f);
            ph.fontStyle = FontStyles.Normal;
            ph.Key("Nickname_Placeholder");
        }
        input.characterLimit = UserMyInfoManager.NICKNAME_MAX;
        return input;
    }

    // [확인] (누름 연결은 NicknamePanel.Awake)
    static Button Confirm(Transform parent, string prefab, Vector2 size)
    {
        RectTransform b = BigButton(parent, prefab, "ConfirmButton", "Nickname_Confirm", "확인", size, null);
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            t.enableAutoSizing = false; // Layer Lab 버튼 글씨가 작게 자동 맞춤돼 있음
            t.fontSize = 56;
        }
        return OnClick(b.gameObject, null, Hit(b.gameObject));
    }

    // ================= 로그인 1. 아래쪽 작은 팝업 =================
    static void LoginPopup(RectTransform root)
    {
        RectTransform box = Part(root, "Popup_Box_01_DecoBorder", "Box").Center(0, -560, 820, 560);
        StripTexts(box);
        Hit(box.gameObject);
        TMP_Text title = LoginTitle(root, 48, Color.white);
        title.rectTransform.Center(0, -360, 700, 80);
        Img(root, "TitleLine", "LineFrame_01_s_White", Hex("4A4440")).rectTransform.Center(0, -410, 600, 9);
        PlatformButtons(root, "Button_02_OffWhite", new Vector2(0, -510), new Vector2(660, 130), Hex("2A2A2A"));
        LoginButton<FirebaseAnonyLoginButton>(root, "Button_02_Gray", "Button_GusetLogin", null, "Login_GuestButton", "게스트 로그인", new Vector2(0, -670), new Vector2(660, 120), Color.white);
    }

    // ================= 로그인 2. 상자 없이 넓은 버튼 =================
    static void LoginFloating(RectTransform root)
    {
        // 아래 어둠 띠 (두 겹 = 위로 갈수록 옅게)
        Image band = Img(root, "BottomShade", null, new Color(0, 0, 0, 0.35f));
        band.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(1600, 720));
        Img(band.transform, "Inner", null, new Color(0, 0, 0, 0.4f)).rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(1600, 520));
        TMP_Text title = LoginTitle(root, 44, Color.white);
        title.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 520), new Vector2(800, 70));
        PlatformButtons(root, "Button_01_OffWhite", new Vector2(0, 360), new Vector2(920, 160), Hex("2A2A2A"), new Vector2(0.5f, 0));
        // 게스트 = 밑줄 글씨 버튼
        RectTransform guest = Node(root, "Button_GusetLogin").Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(560, 110));
        TMP_Text gt = Label(guest, "Text (TMP)", "게스트 로그인", 44, GRAY, TextAlignmentOptions.Center);
        gt.rectTransform.Stretch();
        gt.fontStyle = FontStyles.Underline;
        gt.Key("Login_GuestButton");
        OnClick(guest.gameObject, null, Hit(guest.gameObject));
        guest.gameObject.AddComponent<FirebaseAnonyLoginButton>();
    }

    // ================= 로그인 3. 리본 제목 + 버튼 두 줄 =================
    static void LoginRibbon(RectTransform root)
    {
        RectTransform ribbon = Part(root, "Title_01_Deco_Blue", "TitleRibbon").Center(0, -380, 620, 120);
        StripTexts(ribbon);
        NoRaycast(ribbon.gameObject);
        LoginTitle(ribbon, 50, Color.white).rectTransform.Stretch(40, 10, 40, 14);
        PlatformButtons(root, "Button_02_Dark", new Vector2(0, -540), new Vector2(760, 140), Color.white);
        LoginButton<FirebaseAnonyLoginButton>(root, "Button_02_Blue", "Button_GusetLogin", null, "Login_GuestButton", "게스트 로그인", new Vector2(0, -710), new Vector2(760, 140), Color.white);
    }

    // ---------- 로그인 공용 ----------
    static TMP_Text LoginTitle(Transform parent, float size, Color color)
    {
        TMP_Text t = Label(parent, "TitleText", "로그인", size, color, TextAlignmentOptions.Center, size >= 40);
        t.Key("Title_LoginTitle");
        return t;
    }

    // Google·Apple: 같은 자리 (플랫폼마다 하나만 켜짐, TitleManager가 켜고 끔). pos = 화면 가운데 기준
    static void PlatformButtons(RectTransform root, string prefab, Vector2 pos, Vector2 size, Color textColor, Vector2? anchor = null)
    {
        LoginButton<FirebaseGoogleLoginButton>(root, prefab, "Button_Sign_Google", "Icon_Sns_Google", "Setting_SignInGoogle", "Google로 로그인", pos, size, textColor, anchor);
        LoginButton<FirebaseAppleLoginButton>(root, prefab, "Button_Sign_Apple", "Icon_Sns_Apple", "Setting_SignInApple", "Apple로 로그인", pos, size, textColor, anchor)
            .gameObject.SetActive(false); // 미리보기 = Google
    }

    // 버튼 루트(Button + 로그인 컴포넌트 + 투명 판) 아래 Layer Lab 버튼 그림 + 아이콘 + 글씨
    static RectTransform LoginButton<T>(RectTransform root, string prefab, string name, string icon, string key, string kr, Vector2 pos, Vector2 size, Color textColor, Vector2? anchor = null)
        where T : FirebaseLoginButtonBase
    {
        RectTransform b = Node(root, name).Place(anchor ?? new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        RectTransform look = Part(b, prefab, prefab).Stretch();
        StripTexts(look);
        NoRaycast(look.gameObject);
        OnClick(b.gameObject, null, Hit(b.gameObject));
        b.gameObject.AddComponent<T>();
        float h = size.y;
        if (icon != null)
        {
            Image ic = Img(b, "Icon", icon);
            ic.preserveAspect = true;
            ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(h * 0.62f, 3), new Vector2(h * 0.5f, h * 0.5f));
        }
        TMP_Text t = Label(b, "Text (TMP)", kr, 46, textColor, TextAlignmentOptions.Center, textColor.r > 0.5f);
        t.rectTransform.Stretch(icon != null ? h * 1.05f : 24, 8, icon != null ? h * 0.45f : 24, 12);
        t.enableAutoSizing = true;
        t.fontSizeMin = 26;
        t.fontSizeMax = 46;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.Key(key);
        return b;
    }

    static void StripTexts(Transform root)
    {
        foreach (TMP_Text old in root.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(old.gameObject);
    }

    // ================= 미리보기 예시 =================
    // 뒤에 지금 Title 씬 그림(배경·용사들·슬라임·로고)을 깔아 실제 화면처럼
    static void TitleBackdrop(GameObject go)
    {
        Transform screen = go.transform.parent;
        (string name, string path, Vector2 pos, Vector2 size)[] arts =
        {
            ("Logo", "Assets/2.Sprites/Title/Title/Title_kr.png", new Vector2(-35, 465), new Vector2(1268, 602)),
            ("Slime", "Assets/2.Sprites/Title/Slime2.png", new Vector2(-35, -361), new Vector2(797, 991)),
            ("Heros", "Assets/2.Sprites/Title/제목 없음-1 복사.png", new Vector2(19, 0), new Vector2(1204, 1234)),
        };
        foreach (var a in arts)
        {
            Image img = Img(screen, "Sample" + a.name, null, Color.white);
            img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(a.path);
            img.rectTransform.Center(a.pos.x, a.pos.y, a.size.x, a.size.y);
            img.transform.SetAsFirstSibling();
        }
        Image bg = Img(screen, "SampleBg", null, Color.white);
        bg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Title/Bg1.png");
        bg.rectTransform.Stretch();
        bg.transform.SetAsFirstSibling();
        ResultCanvasCandidates.TranslateAll(go);
    }

    public static void FillNicknameSample(GameObject go)
    {
        TitleBackdrop(go);
        var p = go.GetComponent<NicknamePanel>();
        if (p == null)
            return;
        if (p.errorText != null)
        {
            string fmt = "{0}~{1}자 · 글자·숫자";
            try { string s = TranslateManager.GetText("Nickname_Hint"); if (!string.IsNullOrEmpty(s) && !s.StartsWith("*")) fmt = s; } catch { }
            p.errorText.text = string.Format(fmt, UserMyInfoManager.NICKNAME_MIN, UserMyInfoManager.NICKNAME_MAX);
        }
        if (p.inputField != null && p.inputField.textComponent != null)
        {
            if (p.inputField.placeholder != null)
                p.inputField.placeholder.gameObject.SetActive(false);
            p.inputField.textComponent.text = "말랑용사";
            p.inputField.textComponent.gameObject.SetActive(true);
            p.inputField.textComponent.ForceMeshUpdate(true, true);
        }
    }

    public static void FillLoginSample(GameObject go) => TitleBackdrop(go);
}
