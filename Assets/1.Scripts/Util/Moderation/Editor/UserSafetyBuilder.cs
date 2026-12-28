using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 신고·숨기기 UI를 실제 오브젝트로 만드는 메뉴 (모양·위치는 만든 뒤 프리팹/씬에서 직접 수정, 다시 실행하면 지우고 새로)
// 1) Tools/Safety/Make UserSafetyCanvas Prefab   = Resources/Init/YesOrNoCanvas 복사 → Resources/Init/UserSafetyCanvas (버튼 4개 + 숨긴 유저 목록)
// 2) Tools/Lobby/Add ClearTip More Button        = Lobby 씬 클리어 팁 띠지 오른쪽 끝 ⋯ 버튼 (ClearTipTicker.moreButton)
// 3) Tools/Lobby/Add Safety Row To SettingCanvas = Lobby 씬 설정 창 닉네임 줄 복사 → "신고·숨김 [관리]" 줄 (SettingCanvas.safetyButton)
// 4) Tools/Multi/Add Report Button To Player Rows = MultiGameUI 씬 참가자 줄 템플릿 닉네임 오른쪽 ⋯ 버튼 (MultiStatusRow.moreButton)
// 2~4는 해당 씬을 열고 실행, 씬 저장은 직접
public static class UserSafetyBuilder
{
    const string SRC_PREFAB = "Assets/Resources/Init/YesOrNoCanvas.prefab";
    const string DST_PREFAB = "Assets/Resources/Init/UserSafetyCanvas.prefab";
    const string MORE_NAME = "MoreButton";
    const string MORE_TEXT = "...";

    // ---------- 1) 창 프리팹 ----------
    [MenuItem("Tools/Safety/Make UserSafetyCanvas Prefab")]
    public static void MakePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SRC_PREFAB) == null)
        {
            Debug.LogWarning($"[UserSafetyBuilder] {SRC_PREFAB} 없음");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(SRC_PREFAB);
        try
        {
            root.name = "UserSafetyCanvas";
            YesOrNoCanvas yes = root.GetComponent<YesOrNoCanvas>();
            Transform titleT = yes != null && yes.titleText != null ? yes.titleText.transform : Find(root.transform, "TitleText");
            Transform bodyT = yes != null && yes.bodyText != null ? yes.bodyText.transform : Find(root.transform, "BodyText");
            Transform buttons = Find(root.transform, "Buttons");
            Transform yesBtn = buttons != null ? buttons.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("YesButton")) : null;
            Transform noBtn = buttons != null ? buttons.Find("NoButton") : null;
            if (titleT == null || bodyT == null || buttons == null || yesBtn == null || noBtn == null)
            {
                Debug.LogWarning("[UserSafetyBuilder] YesOrNoCanvas 안에 TitleText·BodyText·Buttons/YesButton·NoButton 중 없는 것이 있음 → 중단");
                return;
            }
            if (yes != null)
                Object.DestroyImmediate(yes);
            UserSafetyCanvas comp = root.AddComponent<UserSafetyCanvas>();
            Canvas canvas = root.GetComponent<Canvas>();
            if (canvas != null)
                canvas.sortingOrder = 4900; // 신고 확인(YesOrNoCanvas 5000)이 위에 보이게

            // 버튼: 빨강(예) = 신고하기, 파랑(아니요) = 숨기기 / 복사 2개 = 문의·신고, 닫기
            Button report = SetupButton(yesBtn, "ReportButton", "Safety_Report");
            Button hide = SetupButton(noBtn, "HideButton", "Safety_Hide");
            Button contact = SetupButton(Object.Instantiate(noBtn.gameObject, buttons).transform, "ContactButton", "Safety_Contact");
            Button close = SetupButton(Object.Instantiate(noBtn.gameObject, buttons).transform, "CloseButton", "Common_Close");
            report.transform.SetSiblingIndex(0);
            hide.transform.SetSiblingIndex(1);
            contact.transform.SetSiblingIndex(2);
            close.transform.SetSiblingIndex(3);
            foreach (Button b in new[] { report, hide, contact, close })
                ((RectTransform)b.transform).sizeDelta = new Vector2(280f, 150f);
            HorizontalLayoutGroup hl = buttons.GetComponent<HorizontalLayoutGroup>();
            if (hl != null)
            {
                hl.spacing = 24f;
                hl.padding = new RectOffset();
                hl.childAlignment = TextAnchor.MiddleCenter;
            }

            // 숨긴 유저 목록 (본문 자리보다 조금 크게, 제목과 버튼 사이)
            Transform panel = bodyT.parent;
            Transform oldList = panel.Find("List");
            if (oldList != null)
                Object.DestroyImmediate(oldList.gameObject);
            RectTransform list = UiKit.Node(panel, "List").Center(0f, 20f, 860f, 470f);
            list.SetSiblingIndex(bodyT.GetSiblingIndex() + 1);
            Image listBg = list.gameObject.AddComponent<Image>();
            listBg.color = new Color(0f, 0f, 0f, 0.18f);
            list.gameObject.AddComponent<RectMask2D>();
            ScrollRect scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            RectTransform content = UiKit.Node(list, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            UiKit.Layout<VerticalLayoutGroup>(content.gameObject, 10f, new RectOffset(16, 16, 16, 16), TextAnchor.UpperCenter, true, false);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = list;

            // 줄 템플릿: 닉네임 · [해제]
            RectTransform row = UiKit.Node(content, "RowTemplate");
            row.sizeDelta = new Vector2(0f, 96f);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;
            Image rowBg = row.gameObject.AddComponent<Image>();
            rowBg.color = new Color(1f, 1f, 1f, 0.08f);
            rowBg.raycastTarget = false;
            TextMeshProUGUI nick = UiKit.Label(row, "NicknameText", "닉네임", 40f, Color.white, TextAlignmentOptions.MidlineLeft, true);
            nick.rectTransform.Stretch(28f, 0f, 260f, 0f);
            nick.textWrappingMode = TextWrappingModes.NoWrap;
            nick.overflowMode = TextOverflowModes.Ellipsis;
            Button unhide = SetupButton(Object.Instantiate(noBtn.gameObject, row).transform, "UnhideButton", "Safety_Unhide");
            ((RectTransform)unhide.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(220f, 80f));
            TMP_Text unhideText = unhide.GetComponentInChildren<TMP_Text>(true);
            if (unhideText != null)
            {
                unhideText.enableAutoSizing = true;
                unhideText.fontSizeMin = 20f;
                unhideText.fontSizeMax = 38f;
            }
            UserSafetyRow rowComp = row.gameObject.AddComponent<UserSafetyRow>();
            rowComp.nicknameText = nick;
            rowComp.unhideButton = unhide;
            row.gameObject.SetActive(false);

            TextMeshProUGUI empty = UiKit.Label(list, "EmptyText", "숨긴 유저가 없어요.", 40f, new Color(0.85f, 0.86f, 0.9f), TextAlignmentOptions.Center);
            empty.rectTransform.Stretch(20f, 20f, 20f, 20f);
            list.gameObject.SetActive(false);

            comp.titleText = titleT.GetComponent<TMP_Text>();
            comp.bodyText = bodyT.GetComponent<TMP_Text>();
            comp.reportButton = report;
            comp.hideButton = hide;
            comp.contactButton = contact;
            comp.closeButton = close;
            comp.listRoot = list.gameObject;
            comp.rowContainer = content;
            comp.rowTemplate = rowComp;
            comp.emptyText = empty;
            root.SetActive(false); // 열 때만 켜짐

            PrefabUtility.SaveAsPrefabAsset(root, DST_PREFAB);
            Debug.Log($"[UserSafetyBuilder] 생성: {DST_PREFAB} (StartSetting이 시작할 때 만듦)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(DST_PREFAB);
    }

    // 버튼 정리: 이름 · 예전 고정 연결 지움 · 글씨 key
    static Button SetupButton(Transform t, string name, string key)
    {
        t.name = name;
        t.gameObject.SetActive(true);
        Button b = t.GetComponent<Button>();
        if (b == null)
            b = t.gameObject.AddComponent<Button>();
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(b.onClick, i);
        TMP_Text text = t.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            TranslateText tt = text.GetComponent<TranslateText>();
            if (tt == null)
                tt = text.gameObject.AddComponent<TranslateText>();
            tt.text = text;
            tt.key = key;
            tt.formatArg = null;
            text.text = TranslateManager.GetText(key);
        }
        return b;
    }

    // ---------- 2) 클리어 팁 띠지 ⋯ ----------
    [MenuItem("Tools/Lobby/Add ClearTip More Button")]
    public static void AddTickerMoreButton()
    {
        ClearTipTicker ticker = Object.FindFirstObjectByType<ClearTipTicker>(FindObjectsInactive.Include);
        if (ticker == null || ticker.band == null)
        {
            Debug.LogWarning("[UserSafetyBuilder] ClearTipTicker(띠지)가 열린 씬에 없음 → Lobby 씬을 열고, 띠지가 없으면 Tools/Lobby/Add ClearTip Band To Lobby Scene 먼저");
            return;
        }
        Undo.RecordObject(ticker, "Add ClearTip More Button");
        RemoveOld(ticker.band, ticker.moreButton);
        RectTransform btn = MakeMoreButton(ticker.band, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(72f, 0f));
        btn.anchorMin = new Vector2(1f, 0f);
        btn.anchorMax = new Vector2(1f, 1f);
        btn.sizeDelta = new Vector2(72f, 0f);
        // 글씨가 버튼 밑으로 안 들어가게 오른쪽 여백
        foreach (TMP_Text line in new[] { ticker.lineA, ticker.lineB })
            if (line != null)
            {
                Undo.RecordObject(line.rectTransform, "Add ClearTip More Button");
                line.rectTransform.offsetMax = new Vector2(-84f, line.rectTransform.offsetMax.y);
                line.rectTransform.offsetMin = new Vector2(84f, line.rectTransform.offsetMin.y); // 가운데 정렬 유지 (좌우 같게)
            }
        ticker.moreButton = btn.GetComponent<Button>();
        Finish(ticker, btn.gameObject, "BattleCanvas/ClearTipBand/MoreButton");
    }

    // ---------- 3) 설정 창 줄 ----------
    const string SAFETY_ROW = "Safety";
    static readonly string[] ROW_ORDER = { "BGM", "SFX", "Haptic", "Language", "Nickname", SAFETY_ROW };
    const float ROW_TOP_Y = 360f;
    const float ROW_STEP = 92f; // 6줄 (이전 5줄 105)

    [MenuItem("Tools/Lobby/Add Safety Row To SettingCanvas")]
    public static void AddSettingRow()
    {
        SettingCanvas setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        Transform nickRow = setting != null ? Find(setting.transform, "Nickname") : null;
        if (nickRow == null)
        {
            Debug.LogWarning("[UserSafetyBuilder] SettingCanvas의 Nickname 줄이 없음 → Lobby 씬을 열고, 없으면 Tools/Lobby/Add Nickname Change To Lobby Scene 먼저");
            return;
        }
        Transform bg = nickRow.parent;
        Transform old = bg.Find(SAFETY_ROW);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject row = Object.Instantiate(nickRow.gameObject, bg);
        row.name = SAFETY_ROW;
        row.transform.SetSiblingIndex(nickRow.GetSiblingIndex() + 1);
        Undo.RegisterCreatedObjectUndo(row, "Add Safety Row");

        Transform label = row.transform.Find("Text");
        if (label != null && label.TryGetComponent(out TMP_Text labelText))
            SetKey(labelText, "Setting_Safety");
        Button button = row.GetComponentsInChildren<Button>(true).FirstOrDefault();
        if (button != null)
        {
            button.name = "SafetyButton";
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
            if (t != null)
                SetKey(t, "Safety_Open");
        }
        else
            Debug.LogWarning("[UserSafetyBuilder] 복사한 줄에 버튼이 없음 → SettingCanvas.safetyButton 직접 연결");

        for (int i = 0; i < ROW_ORDER.Length; i++)
            if (bg.Find(ROW_ORDER[i]) is RectTransform rt)
            {
                Undo.RecordObject(rt, "Arrange Setting Rows");
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, ROW_TOP_Y - ROW_STEP * i);
            }

        Undo.RecordObject(setting, "Connect Safety Button");
        setting.safetyButton = button;
        Finish(setting, row, "SettingCanvas/…/Safety (줄 간격 105 → 92, 아래 로그인 칸과 겹치면 씬에서 조정)");
    }

    // ---------- 4) 멀티 참가자 줄 ⋯ ----------
    [MenuItem("Tools/Multi/Add Report Button To Player Rows")]
    public static void AddMultiRowButton()
    {
        MultiPlayersPanel panel = Object.FindFirstObjectByType<MultiPlayersPanel>(FindObjectsInactive.Include);
        MultiStatusRow row = panel != null ? panel.rowTemplate : null;
        if (row == null)
        {
            Debug.LogWarning("[UserSafetyBuilder] MultiPlayersPanel.rowTemplate이 열린 씬에 없음 → MultiGameUI 씬을 열고 실행");
            return;
        }
        Undo.RecordObject(row, "Add Report Button");
        RectTransform parent = row.nicknameText != null ? row.nicknameText.rectTransform : (RectTransform)row.transform;
        RemoveOld(row.transform, row.moreButton);
        // 닉네임 글씨 오른쪽 바로 옆 (글씨 칸이 넓으면 씬에서 옮기기)
        RectTransform btn = MakeMoreButton(parent, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(56f, 56f));
        row.moreButton = btn.GetComponent<Button>();
        Finish(row, btn.gameObject, "참가자 줄 템플릿/…/MoreButton");
    }

    // ---------- 공용 ----------
    static RectTransform MakeMoreButton(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform btn = UiKit.Node(parent, MORE_NAME).Place(anchor, pivot, pos, size);
        Image hit = UiKit.Hit(btn.gameObject);
        hit.color = new Color(1f, 1f, 1f, 0.12f);
        Button b = UiKit.OnClick(btn.gameObject, null, hit);
        b.transition = Selectable.Transition.ColorTint;
        TextMeshProUGUI t = UiKit.Label(btn, "Text", MORE_TEXT, 34f, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Stretch();
        t.fontStyle = FontStyles.Bold;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        Undo.RegisterCreatedObjectUndo(btn.gameObject, "Add More Button");
        return btn;
    }

    static void RemoveOld(Transform root, Button linked)
    {
        if (linked != null)
            Undo.DestroyObjectImmediate(linked.gameObject);
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == MORE_NAME).ToArray())
            Undo.DestroyObjectImmediate(t.gameObject);
    }

    static void SetKey(TMP_Text text, string key)
    {
        TranslateText tt = text.GetComponent<TranslateText>();
        if (tt == null)
            tt = text.gameObject.AddComponent<TranslateText>();
        tt.text = text;
        tt.key = key;
        tt.formatArg = null;
        text.text = TranslateManager.GetText(key);
    }

    static void Finish(Object comp, GameObject created, string where)
    {
        EditorUtility.SetDirty(comp);
        EditorSceneManager.MarkSceneDirty(created.scene);
        Selection.activeGameObject = created;
        Debug.Log($"[UserSafetyBuilder] 생성: {where} (씬 저장은 직접)");
    }

    static Transform Find(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
}
