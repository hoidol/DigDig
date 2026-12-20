using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-19 사용자) 타이틀 업데이트 안내 창을 Title 씬 TitleCanvas에 만들고 TitleManager.updatePopup에 연결
// 다시 실행하면 지우고 새로 만듦. 모양은 만든 뒤 에디터에서 직접 고치면 됨
public static class AppUpdatePopupBuilder
{
    const string NAME = "UpdatePopup";

    [MenuItem("Tools/Title/Add Update Popup To Title Scene")]
    public static void Build()
    {
        var manager = Object.FindFirstObjectByType<TitleManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogWarning("[AppUpdatePopup] TitleManager 없음 → Title 씬을 열고 실행");
            return;
        }
        Canvas canvas = null;
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.name == "TitleCanvas")
                canvas = c;
        if (canvas == null)
        {
            Debug.LogWarning("[AppUpdatePopup] TitleCanvas 없음");
            return;
        }
        Transform old = canvas.transform.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        RectTransform root = Node(canvas.transform, NAME).Stretch();
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Update Popup");
        root.SetAsLastSibling();
        Dim(root, 0.8f);

        RectTransform box = Part(root, "Popup_Box_02_DecoLine_Basic_Green", "Box").Center(0, 40, 940, 640);
        foreach (TMP_Text t in box.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject);
        Hit(box.gameObject);

        RectTransform ribbon = Part(box, "Title_01_Deco_Green", "TitleRibbon").Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(720, 130));
        foreach (TMP_Text t in ribbon.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject);
        NoRaycast(ribbon.gameObject);
        TMP_Text title = Label(ribbon, "TitleText", "업데이트 안내", 52, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Stretch(40, 10, 40, 14);
        title.Key("Update_Title");

        TMP_Text message = Label(box, "MessageText", "새 버전이 나왔어요!\n지금 업데이트할까요?", 44, Color.white);
        message.rectTransform.Top(0, -150, 820, 200);
        TMP_Text version = Label(box, "VersionText", "1.0.0 → 1.0.1", 34, Hex("B9C2BC"));
        version.rectTransform.Top(0, -335, 820, 50);

        RectTransform update = BigButton(box, "Button_01_Green", "UpdateButton", "Update_Button", "업데이트", new Vector2(380, 140), null);
        update.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(200, 70), new Vector2(380, 140));
        Button updateButton = OnClick(update.gameObject, null, Hit(update.gameObject));
        RectTransform later = BigButton(box, "Button_02_Gray", "LaterButton", "Update_Later", "나중에", new Vector2(380, 140), null);
        later.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-200, 70), new Vector2(380, 140));
        Button laterButton = OnClick(later.gameObject, null, Hit(later.gameObject));

        foreach (RectTransform b in new[] { update, later })
        {
            TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null)
            {
                t.enableAutoSizing = false; // Layer Lab 버튼 글씨가 작게 자동 맞춤돼 있음
                t.fontSize = 52;
            }
        }

        var popup = root.gameObject.AddComponent<AppUpdatePopup>();
        popup.messageText = message;
        popup.versionText = version;
        popup.updateButton = updateButton;
        popup.laterButton = laterButton;
        root.gameObject.SetActive(false);

        Undo.RecordObject(manager, "Update Popup");
        manager.updatePopup = popup;
        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Debug.Log("[AppUpdatePopup] TitleCanvas/UpdatePopup 만들고 TitleManager.updatePopup 연결 → 씬 저장");
    }
}
