using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) 닉네임 변경 (변경권 $0.99) UI를 Lobby 씬에 만듦. 다시 실행하면 지우고 새로 (모양·위치는 씬에서 직접 수정)
// 1) 설정 창 줄 SettingCanvas/Panel/Bg/Nickname = Language 줄 복사: 아이콘 · "닉네임" · [지금 닉네임] 버튼
//    → 줄 간격을 130 → 105로 줄여 BGM·SFX·진동·언어·닉네임 5줄이 로그인 칸 위에 들어가게 함
// 2) 변경 창 NicknameChangeCanvas = MultiMenuCanvas 복사 → 멀티 메뉴(Box)는 지우고 코드 입력 창(MultiCodeInputPanel)을 닉네임 입력 창으로
//    제목 · 지금 닉네임 · 입력칸 · 안내/오류 · [취소] [변경 $0.99 / 변경(변경권 N)], 정렬 = 설정 창 위
public static class NicknameChangeBuilder
{
    const string CANVAS_NAME = "NicknameChangeCanvas";
    const string ROW_NAME = "Nickname";
    static readonly string[] ROW_ORDER = { "BGM", "SFX", "Haptic", "Language", ROW_NAME };
    const float ROW_TOP_Y = 360f;
    const float ROW_STEP = 105f;

    [MenuItem("Tools/Lobby/Add Nickname Change To Lobby Scene")]
    public static void Build()
    {
        SettingCanvas setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        Canvas multi = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.name == "MultiMenuCanvas");
        if (setting == null || multi == null)
        {
            Debug.LogWarning("[NicknameChangeBuilder] SettingCanvas · MultiMenuCanvas 중 없는 것이 있음 (Lobby 씬을 열고 실행)");
            return;
        }
        if (!BuildSettingRow(setting))
            return;
        BuildCanvas(setting, multi);
        EditorSceneManager.MarkSceneDirty(setting.gameObject.scene);
        Debug.Log("[NicknameChangeBuilder] 설정 창 닉네임 줄 + NicknameChangeCanvas 생성 (씬 저장 필요)");
    }

    // ---------- 1) 설정 창 줄 ----------
    static bool BuildSettingRow(SettingCanvas setting)
    {
        Transform language = FindChild(setting.transform, "Language");
        if (language == null)
        {
            Debug.LogWarning("[NicknameChangeBuilder] SettingCanvas에 Language 줄이 없음 → 중단");
            return false;
        }
        Transform bg = language.parent;
        Transform old = bg.Find(ROW_NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject row = Object.Instantiate(language.gameObject, bg);
        row.name = ROW_NAME;
        row.transform.SetSiblingIndex(language.GetSiblingIndex() + 1);
        Undo.RegisterCreatedObjectUndo(row, "Add Nickname Row");
        StripGameScripts(row);

        // 왼쪽 글씨 = "닉네임"
        Transform label = row.transform.Find("Text");
        if (label != null)
            SetTranslate(label.GetComponent<TMP_Text>(), "Setting_Nickname");

        // 오른쪽 버튼 = 지금 닉네임 (글씨는 SettingCanvas.Refresh가 채움)
        Button button = row.GetComponentsInChildren<Button>(true).FirstOrDefault();
        TMP_Text nickText = null;
        if (button != null)
        {
            button.name = "NicknameButton";
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            nickText = button.GetComponentInChildren<TMP_Text>(true);
            if (nickText != null)
            {
                foreach (TranslateText tt in nickText.GetComponents<TranslateText>())
                    Object.DestroyImmediate(tt);
                nickText.text = "Slime";
                nickText.enableAutoSizing = true;
                nickText.fontSizeMin = 20f;
                nickText.fontSizeMax = Mathf.Max(20f, nickText.fontSize);
            }
        }
        else
            Debug.LogWarning("[NicknameChangeBuilder] Language 줄에 버튼이 없음 → nicknameChangeButton을 직접 연결할 것");

        // 줄 간격 정리
        for (int i = 0; i < ROW_ORDER.Length; i++)
        {
            Transform t = bg.Find(ROW_ORDER[i]);
            if (t is RectTransform rt)
            {
                Undo.RecordObject(rt, "Arrange Setting Rows");
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, ROW_TOP_Y - ROW_STEP * i);
            }
        }

        Undo.RecordObject(setting, "Connect Nickname Button");
        setting.nicknameChangeButton = button;
        setting.nicknameText = nickText;
        EditorUtility.SetDirty(setting);
        return true;
    }

    // ---------- 2) 변경 창 ----------
    static void BuildCanvas(SettingCanvas setting, Canvas multi)
    {
        foreach (NicknameChangeCanvas old in Object.FindObjectsByType<NicknameChangeCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject root = Object.Instantiate(multi.gameObject, multi.transform.parent);
        root.name = CANVAS_NAME;
        if (root.scene != multi.gameObject.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, multi.gameObject.scene);
        root.transform.SetAsLastSibling();
        Undo.RegisterCreatedObjectUndo(root, "Add NicknameChangeCanvas");
        StripGameScripts(root);

        // 멀티 메뉴 본문·바깥 닫기 버튼 지움 (코드 입력 창만 남김)
        foreach (string n in new[] { "Box", "CloseButton" })
        {
            Transform t = root.transform.Find(n);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }
        Transform panel = root.transform.Find("MultiCodeInputPanel");
        Transform box = panel != null ? panel.Find("Box") : null;
        if (box == null)
        {
            Debug.LogWarning("[NicknameChangeBuilder] MultiCodeInputPanel/Box가 없음 → 창 만들기 중단");
            Object.DestroyImmediate(root);
            return;
        }
        panel.name = "NicknameChangePanel";
        panel.gameObject.SetActive(true);

        NicknameChangeCanvas comp = root.AddComponent<NicknameChangeCanvas>();

        // 제목
        Transform title = box.Find("TitleText");
        if (title != null)
            SetTranslate(title.GetComponent<TMP_Text>(), "NicknameChange_Title");

        // 안내/오류 (원래 오류 글씨) → 아래로
        Transform error = box.Find("ErrorText");
        if (error != null)
        {
            TMP_Text t = error.GetComponent<TMP_Text>();
            RemoveTranslate(t);
            if (t != null)
                t.text = "2~10자 · 글자·숫자";
            ((RectTransform)error).anchoredPosition = new Vector2(0f, -340f);
            comp.hintText = t;

            // 지금 닉네임 = 안내 글씨 복사, 제목 아래
            GameObject cur = Object.Instantiate(error.gameObject, box);
            cur.name = "CurrentText";
            ((RectTransform)cur.transform).anchoredPosition = new Vector2(0f, -130f);
            comp.currentText = cur.GetComponent<TMP_Text>();
            if (comp.currentText != null)
                comp.currentText.text = "지금 닉네임 : Slime";
        }

        // 입력칸 → 지금 닉네임 아래
        TMP_InputField input = box.GetComponentInChildren<TMP_InputField>(true);
        if (input != null)
        {
            ((RectTransform)input.transform).anchoredPosition = new Vector2(0f, -235f);
            input.onValueChanged.RemoveAllListeners();
            input.onSubmit.RemoveAllListeners();
            input.onEndEdit.RemoveAllListeners();
            input.text = "";
            input.characterLimit = UserMyInfoManager.NICKNAME_MAX;
            input.contentType = TMP_InputField.ContentType.Standard;
            if (input.placeholder is TMP_Text ph)
                SetTranslate(ph, "Nickname_Placeholder");
            comp.inputField = input;
        }

        // [변경] (원래 입장 버튼)
        Transform enter = box.Find("EnterButton");
        if (enter != null)
        {
            enter.name = "ConfirmButton";
            comp.confirmButton = ClearButton(enter);
            comp.confirmText = enter.GetComponentInChildren<TMP_Text>(true);
            RemoveTranslate(comp.confirmText);
            if (comp.confirmText != null)
            {
                comp.confirmText.text = "변경 $0.99";
                comp.confirmText.enableAutoSizing = true;
                comp.confirmText.fontSizeMin = 20f;
                comp.confirmText.fontSizeMax = Mathf.Max(20f, comp.confirmText.fontSize);
            }
        }

        // [취소] (원래 닫기 버튼)
        Transform close = box.Find("CloseButton");
        if (close != null)
        {
            close.name = "CancelButton";
            comp.closeButton = ClearButton(close);
            SetTranslate(close.GetComponentInChildren<TMP_Text>(true), "Common_Cancel");
        }

        // 정렬 = 설정 창 위
        Canvas canvas = root.GetComponent<Canvas>();
        Canvas settingCanvas = setting.GetComponent<Canvas>();
        if (canvas != null && settingCanvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = settingCanvas.sortingOrder + 10;
        }

        if (comp.confirmButton == null || comp.inputField == null)
            Debug.LogWarning("[NicknameChangeBuilder] 입력칸·변경 버튼 중 못 찾은 것이 있음 → NicknameChangeCanvas 칸을 직접 연결할 것");
        root.SetActive(false);
        EditorUtility.SetDirty(comp);
    }

    static Button ClearButton(Transform t)
    {
        Button b = t.GetComponent<Button>();
        if (b == null)
            return null;
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(b.onClick, i);
        return b;
    }

    static void SetTranslate(TMP_Text text, string key)
    {
        if (text == null)
            return;
        TranslateText tt = text.GetComponent<TranslateText>() ?? text.gameObject.AddComponent<TranslateText>();
        tt.text = text;
        tt.key = key;
        tt.formatArg = null;
        text.text = TranslateManager.GetText(key);
    }

    static void RemoveTranslate(TMP_Text text)
    {
        if (text == null)
            return;
        foreach (TranslateText tt in text.GetComponents<TranslateText>())
            Object.DestroyImmediate(tt);
    }

    // 1.Scripts 아래 게임 스크립트 컴포넌트만 뗌 (TranslateText는 유지). 서로 의존할 수 있어 여러 번
    static void StripGameScripts(GameObject root)
    {
        for (int pass = 0; pass < 5; pass++)
        {
            bool removed = false;
            foreach (MonoBehaviour m in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (m == null || m is TranslateText)
                    continue;
                MonoScript script = MonoScript.FromMonoBehaviour(m);
                string path = script != null ? AssetDatabase.GetAssetPath(script) : "";
                if (!path.StartsWith("Assets/1.Scripts/"))
                    continue;
                Object.DestroyImmediate(m);
                removed = true;
            }
            if (!removed)
                return;
        }
    }

    static Transform FindChild(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
}
