using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 설정 창 정리: 줄마다 같은 높이의 바탕 + 아이콘 · 왼쪽 글씨 · 오른쪽 끝을 맞춘 스위치/버튼, 아래 계정 칸, 창 밖 약관 글씨
//   있는 오브젝트의 자리·크기·색만 바꿈(새로 만들거나 지우지 않음, 버튼 연결 그대로). 여러 번 실행해도 같은 결과
//   이후 세부 모양은 씬에서 직접 수정 (다시 실행하면 아래 값으로 돌아감)
public static class SettingCanvasLayoutBuilder
{
    const string UNDO = "Tidy SettingCanvas";
    const string ICONS = "Assets/2.Sprites/UI/PictoIcon/";
    const float WIDTH = 900f;
    const float ROW_H = 94f, ROW_STEP = 102f, ROW_TOP = 402f;
    const float RIGHT = WIDTH / 2f - 24f; // 스위치·버튼 오른쪽 끝
    static readonly (string row, string icon)[] ROWS =
    {
        ("BGM", "music"), ("SFX", "sound"), ("Haptic", "vibration"), ("Language", "globe"), ("Nickname", "user"), ("Safety", "block"),
    };
    static readonly Color CARD = UiKit.Hex("2B2B2B"), TEXT = UiKit.Hex("D6D4D3"), SUB = UiKit.Hex("BEB2AD");

    [MenuItem("Tools/Lobby/Tidy SettingCanvas")]
    public static void Run()
    {
        SettingCanvas setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        if (setting == null)
        {
            Debug.LogWarning("[SettingCanvasLayoutBuilder] SettingCanvas가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Layout(setting);
        EditorSceneManager.MarkSceneDirty(setting.gameObject.scene);
        Debug.Log("[SettingCanvasLayoutBuilder] 설정 창 정리 (씬 저장은 직접)");
    }

    public static void Layout(SettingCanvas setting)
    {
        Transform bg = setting.transform.Find("Panel/Bg");
        if (bg == null)
        {
            Debug.LogWarning("[SettingCanvasLayoutBuilder] SettingCanvas/Panel/Bg 없음");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(bg.gameObject, UNDO);
        for (int i = 0; i < ROWS.Length; i++)
            Row(bg.Find(ROWS[i].row) as RectTransform, ROWS[i].icon, ROW_TOP - ROW_STEP * i);
        Account(bg);
        Footer(setting);
        foreach (TranslateText tt in bg.GetComponentsInChildren<TranslateText>(true))
            if (tt.text != null && !string.IsNullOrEmpty(tt.key) && TranslateManager.HasKey(tt.key))
                tt.text.text = TranslateManager.GetText(tt.key); // 에디터에서 보이는 글씨
    }

    static void Row(RectTransform row, string icon, float y)
    {
        if (row == null)
            return;
        row.Center(0f, y, WIDTH, ROW_H);
        Image card = row.GetComponent<Image>();
        if (card == null)
            card = Undo.AddComponent<Image>(row.gameObject);
        card.color = CARD;
        card.raycastTarget = false;

        if (row.Find("Icon") is RectTransform iconRt && iconRt.TryGetComponent(out Image img))
        {
            iconRt.Center(-WIDTH / 2f + 58f, 0f, 52f, 52f);
            img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ICONS}{icon}.png");
            img.preserveAspect = true;
            img.color = TEXT;
        }
        if (row.Find("Text") is RectTransform label)
            Text(label, 36f, TextAlignmentOptions.MidlineLeft, TEXT).Center(-170f, 0f, 340f, 64f); // 왼쪽 끝 -340
        foreach (Button b in row.GetComponentsInChildren<Button>(true))
        {
            var rt = (RectTransform)b.transform;
            if (b.GetComponent<SettingSwitch>() != null)
            {
                rt.Center(RIGHT - rt.sizeDelta.x / 2f, 0f, rt.sizeDelta.x, rt.sizeDelta.y);
                continue;
            }
            rt.Center(RIGHT - 160f, 0f, 320f, 78f);
            foreach (TMP_Text t in b.GetComponentsInChildren<TMP_Text>(true))
                t.fontSizeMax = 36f;
        }
    }

    // 계정 칸: [디스코드][저장][불러오기] / Player ID / 계정 삭제
    static void Account(Transform bg)
    {
        const float H = 300f, Y = -323f;
        if (bg.Find("Image") is RectTransform box)
        {
            box.Center(0f, Y, WIDTH, H);
            box.GetComponent<Image>().color = CARD;
        }
        if (!(bg.Find("LoginStatePanel") is RectTransform panel))
            return;
        panel.Center(0f, Y, WIDTH, H);
        if (panel.Find("Group_Button_2") is RectTransform group)
        {
            group.Center(0f, 71f, WIDTH - 48f, 110f);
            var layout = group.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            foreach (RectTransform b in group)
            {
                bool discord = b.name.StartsWith("Button_02");
                float w = discord ? 300f : 260f;
                b.sizeDelta = new Vector2(w, 110f);
                UiKit.Tint(b, "Bg", UiKit.Hex(discord ? "4752C4" : "4F4742"));
                UiKit.Tint(b, "Light", UiKit.Hex(discord ? "5865F2" : "6E635C"));
                UiKit.Tint(b, "HighLight", UiKit.Hex(discord ? "8B95FF" : "9A8C83"));
                if (b.Find("Image") is RectTransform icon)
                    icon.Center(-w / 2f + 54f, 2f, discord ? 68f : 54f, discord ? 68f : 54f);
                TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
                if (t != null)
                    Text(t.rectTransform, 34f, TextAlignmentOptions.Center, t.color).Center(38f, 2f, w - 112f, 64f);
            }
        }
        if (panel.Find("UID (1)") is RectTransform uid)
            uid.Center(0f, -34f, WIDTH - 48f, 48f);
        if (panel.Find("DeleteAccountButton") is RectTransform del)
            Text(del, 30f, TextAlignmentOptions.Center, UiKit.Hex("E06A5E")).Center(0f, -104f, 320f, 48f);
    }

    // 창 아래 2×2: 개인정보 처리방침 · 이용약관 / 버전 · 광고 개인정보(필요한 지역만)
    static void Footer(SettingCanvas setting)
    {
        FooterText(setting.privacyButton, -1, -40f);
        FooterText(setting.termsButton, 1, -40f);
        FooterText(setting.versionText, -1, -94f);
        FooterText(setting.adPrivacyOptionsButton, 1, -94f);
    }

    static void FooterText(Component c, int side, float y)
    {
        if (c != null)
            Text((RectTransform)c.transform, 30f, TextAlignmentOptions.Center, SUB)
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(side * 215f, y), new Vector2(400f, 50f));
    }

    static RectTransform Text(RectTransform rt, float max, TextAlignmentOptions align, Color color)
    {
        if (rt.TryGetComponent(out TMP_Text t))
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = Mathf.Min(t.fontSizeMin, 18f);
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        return rt;
    }
}
