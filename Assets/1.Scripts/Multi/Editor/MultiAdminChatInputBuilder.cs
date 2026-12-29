using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-29 사용자) 운영자 자유 채팅 입력 칸(MultiAdminChatInput)을 열린 씬의 채팅 메뉴 위에 붙임 — 다시 실행해도 됨(전에 만든 것 지우고 새로), Undo 가능
//   Lobby 씬 = MultiWaitingPanel.chatMenu, MultiGameUI 씬 = MultiPlayersPanel.chatMenu. 두 씬에서 각각 실행
//   운영자 빌드(ADMIN_CHAT) + 운영자 uid일 때만 보임 → 스토어 빌드에선 꺼짐. 운영자 도구라 글씨는 번역 key 없이 한글 고정
public static class MultiAdminChatInputBuilder
{
    const string NAME = "AdminChatInput";
    const float H = 110, GAP = 12, BTN_W = 200;
    static readonly Color BG = new(0.11f, 0.105f, 0.1f, 0.95f);
    static readonly Color FIELD = new(0.19f, 0.18f, 0.18f, 1f);
    static readonly Color ACCENT = Hex("5865F2"); // 디스코드 색

    [MenuItem("Tools/Multi/Add Admin Chat Input")]
    public static void Apply()
    {
        ClearCache();
        int added = 0;
        foreach (MultiWaitingPanel p in Object.FindObjectsByType<MultiWaitingPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            added += Add(p.chatMenu);
        foreach (MultiPlayersPanel p in Object.FindObjectsByType<MultiPlayersPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            added += Add(p.chatMenu);
        if (added == 0)
            Debug.LogWarning("[AdminChatInput] 열린 씬에 채팅 메뉴(MultiWaitingPanel·MultiPlayersPanel.chatMenu) 없음 → Lobby 또는 MultiGameUI 씬을 열고 실행");
        else
            Debug.Log($"[AdminChatInput] 채팅 메뉴 {added}곳에 추가 → 씬 저장");
    }

    public static int Add(GameObject menu)
    {
        if (menu == null || PrefabUtility.IsPartOfPrefabAsset(menu))
            return 0;
        var menuRt = menu.transform as RectTransform;
        Transform old = menuRt.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        float w = menuRt.rect.width > 0 ? menuRt.rect.width : 960;
        Image bg = Img(menuRt, NAME, "BasicFrame_Rectangle_01~04_Bg", BG, true);
        bg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, GAP), new Vector2(w, H));
        bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // 메뉴에 레이아웃이 있어도 끼지 않게
        var c = bg.gameObject.AddComponent<MultiAdminChatInput>();

        // 입력 칸 (TMP_DefaultControls는 씬을 먼저 건드려 직접 조립)
        RectTransform field = Node(bg.transform, "InputField");
        field.Stretch(14, 12, BTN_W + 26, 12);
        var fieldImg = field.gameObject.AddComponent<Image>();
        fieldImg.sprite = Sp("InputField_01~03_White_Bg");
        if (fieldImg.sprite != null) fieldImg.type = Image.Type.Sliced;
        fieldImg.color = FIELD;
        RectTransform area = Node(field, "Text Area").Stretch(20, 6, 20, 6);
        area.gameObject.AddComponent<RectMask2D>().padding = new Vector4(-8, -5, -8, -5);
        TMP_Text ph = Label(area, "Placeholder", $"운영자 채팅 ({MultiChat.ADMIN_TEXT_MAX}자)", 38, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Left);
        ph.textWrappingMode = TextWrappingModes.NoWrap;
        ph.rectTransform.Stretch();
        TMP_Text text = Label(area, "Text", "", 38, Color.white, TextAlignmentOptions.Left);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.richText = false;
        text.rectTransform.Stretch();
        var input = field.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = fieldImg;
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = ph;
        input.fontAsset = UiKit.Font;
        input.pointSize = 38;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.richText = false;
        input.characterLimit = MultiChat.ADMIN_TEXT_MAX;
        c.input = input;

        // [보내기]
        Image btnBg = Img(bg.transform, "SendButton", "BasicFrame_Rectangle_01~04_Bg", ACCENT, true);
        btnBg.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(BTN_W, H - 24));
        var btn = btnBg.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnBg;
        TMP_Text label = Label(btnBg.transform, "Text", "보내기", 38, Color.white, TextAlignmentOptions.Center, true);
        label.rectTransform.Stretch();
        c.sendButton = btn;

        Undo.RegisterCreatedObjectUndo(bg.gameObject, "Add Admin Chat Input");
        EditorUtility.SetDirty(menu);
        if (menu.scene.IsValid() && menu.scene.isLoaded)
            EditorSceneManager.MarkSceneDirty(menu.scene);
        return 1;
    }
}
