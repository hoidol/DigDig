using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-09) 설정 창 언어 선택 팝업 만들기: Lobby 씬 MultiMenuCanvas(작은 창)를 복사해 LanguageSelectCanvas로
//   - 창 틀·제목(TitleBg/TitleText = "언어")·닫기 버튼만 남기고 멀티 내용(아이콘·전적·버튼·코드 입력·안내 글씨)은 지움
//   - 제목 아래 LanguageList(세로 레이아웃) + 언어 칸 템플릿 LanguageButton_Template
//     = 상점 탭 버튼(PackageCategoryButton: Tab_03, 선택 = Focus) 복사 + LanguageTapButton
//   - 정렬 = SettingCanvas 위
// 다시 실행하면 지우고 새로 만듦 (모양·위치는 씬에서 직접 수정)
public static class LanguageSelectCanvasBuilder
{
    const string NAME = "LanguageSelectCanvas";
    const string TAB_SOURCE = "PackageCategoryButton";
    static readonly Vector2 BUTTON_SIZE = new Vector2(600f, 110f);

    [MenuItem("Tools/Lobby/Add LanguageSelectCanvas To Lobby Scene")]
    public static void Build()
    {
        Canvas multi = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.name == "MultiMenuCanvas");
        SettingCanvas setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        TapButton tabSrc = Resources.FindObjectsOfTypeAll<TapButton>()
            .FirstOrDefault(b => b.gameObject.scene.IsValid() && b.name == TAB_SOURCE);
        if (multi == null || setting == null || tabSrc == null)
        {
            Debug.LogWarning("[LanguageSelectCanvasBuilder] MultiMenuCanvas · SettingCanvas · PackageCategoryButton 중 없는 것이 있음 (Lobby 씬을 열고 실행)");
            return;
        }
        foreach (LanguageSelectCanvas old in Object.FindObjectsByType<LanguageSelectCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject root = Object.Instantiate(multi.gameObject, multi.transform.parent);
        root.name = NAME;
        // 루트 오브젝트 복사는 활성 씬에 생기므로 MultiMenuCanvas가 있는 씬(Lobby)으로 옮김
        if (root.scene != multi.gameObject.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, multi.gameObject.scene);
        root.transform.SetAsLastSibling();
        Undo.RegisterCreatedObjectUndo(root, "Add LanguageSelectCanvas");
        StripGameScripts(root);

        // 멀티 내용 지움
        foreach (string n in new[] { "ThumSlot", "RecordBg", "CreateRoomButton", "EnterCodeButton", "PlayButton", "InfoText", "MultiCodeInputPanel" })
        {
            Transform t = FindChild(root.transform, n);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }
        Transform box = FindChild(root.transform, "MultiMenuPanel");
        if (box == null)
        {
            Debug.LogWarning("[LanguageSelectCanvasBuilder] MultiMenuPanel이 없음 → 중단");
            Object.DestroyImmediate(root);
            return;
        }
        box.name = "LanguagePanel";

        // 제목 = "언어"
        Transform title = FindChild(box, "TitleText");
        if (title != null)
        {
            TranslateText tt = title.GetComponent<TranslateText>() ?? title.gameObject.AddComponent<TranslateText>();
            tt.key = "Setting_Language";
            tt.formatArg = null;
            TMP_Text label = title.GetComponent<TMP_Text>();
            if (label != null)
                label.text = TranslateManager.GetText("Setting_Language");
        }

        // 정렬 = 설정 창 위
        Canvas canvas = root.GetComponent<Canvas>();
        Canvas settingCanvas = setting.GetComponent<Canvas>();
        if (canvas != null && settingCanvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = settingCanvas.sortingOrder + 10;
        }

        LanguageSelectCanvas comp = root.AddComponent<LanguageSelectCanvas>();

        // 언어 목록 (제목 아래 ~ 창 아래)
        GameObject list = new GameObject("LanguageList", typeof(RectTransform), typeof(VerticalLayoutGroup));
        RectTransform listRt = (RectTransform)list.transform;
        listRt.SetParent(box, false);
        listRt.anchorMin = new Vector2(0f, 0f);
        listRt.anchorMax = new Vector2(1f, 1f);
        listRt.pivot = new Vector2(0.5f, 0.5f);
        listRt.offsetMin = new Vector2(60f, 60f);
        listRt.offsetMax = new Vector2(-60f, -290f);
        VerticalLayoutGroup vlg = list.GetComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.spacing = 16f;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        comp.listRoot = listRt;

        // 언어 칸 템플릿 = 상점 탭 버튼 복사
        GameObject tpl = Object.Instantiate(tabSrc.gameObject, listRt);
        tpl.name = "LanguageButton_Template";
        StripGameScripts(tpl);
        foreach (TranslateText tt in tpl.GetComponentsInChildren<TranslateText>(true))
            Object.DestroyImmediate(tt);
        RectTransform tplRt = (RectTransform)tpl.transform;
        tplRt.anchorMin = tplRt.anchorMax = new Vector2(0.5f, 1f);
        tplRt.pivot = new Vector2(0.5f, 0.5f);
        tplRt.sizeDelta = BUTTON_SIZE;
        tplRt.localScale = Vector3.one;
        LanguageTapButton lb = tpl.AddComponent<LanguageTapButton>();
        lb.button = tpl.GetComponent<Button>();
        Transform focus = FindChild(tpl.transform, "Focus");
        lb.focusObject = focus != null ? focus.gameObject : null;
        if (lb.focusObject != null)
            lb.focusObject.SetActive(false);
        Transform alert = FindChild(tpl.transform, "Alert_Dot_01_Red");
        if (alert != null)
            alert.gameObject.SetActive(false);
        lb.label = tpl.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault();
        if (lb.label != null)
            lb.label.text = "한국어";
        tpl.SetActive(false);
        comp.buttonTemplate = lb;

        // 닫기 버튼 (MultiMenuCanvas 것 그대로, 연결만 바꿈)
        Transform closeTr = root.transform.Cast<Transform>().SelectMany(t => t.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "CloseButton" && t.GetComponent<Button>() != null);
        if (closeTr != null)
        {
            Button b = closeTr.GetComponent<Button>();
            for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(b.onClick, i);
            comp.closeButton = b;
        }
        else
            Debug.LogWarning("[LanguageSelectCanvasBuilder] CloseButton을 못 찾음 → 닫기 버튼을 직접 연결할 것");

        root.SetActive(false);
        EditorUtility.SetDirty(comp);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[LanguageSelectCanvasBuilder] LanguageSelectCanvas 생성 (씬 저장 필요)");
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
