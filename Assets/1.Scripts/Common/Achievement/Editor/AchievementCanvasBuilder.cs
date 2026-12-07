using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-07) 업적 창 만들기: Lobby 씬 HeroManagementCanvas(KSManagementCanvas)를 복사해 AchievementCanvas로
//   - 탭 줄(Category) = 탭 버튼 3개 [스테이지][용사][미니언] (Tab_03 모양 그대로, 레드닷 추가)
//   - HeroContainer(3열 그리드 스크롤)를 업적 목록으로 (HeroState 자리까지 늘림), 칸 템플릿 AchievementCell_Template
//     = 용사 칸 틀(CardFrame) + 타이틀 · 대상 · 설명 글씨 + 잠김(어둡게) · 달성 표시 + 레드닷
//   - 닫기 버튼 = MultiMenuCanvas 닫기 버튼 복사, 정렬 = MultiMenuCanvas와 같음, 뒤에 어두운 바탕
//   - 꺼져 있던 로비 AchievementButton을 켬
// 다시 실행하면 지우고 새로 만듦 (모양은 씬에서 직접 수정)
public static class AchievementCanvasBuilder
{
    const string NAME = "AchievementCanvas";
    static readonly (AchievementTab tab, string name, string key)[] TABS =
    {
        (AchievementTab.Stage, "StageTabButton", "Achievement_Tab_Stage"),
        (AchievementTab.Hero, "HeroTabButton", "Achievement_Tab_Hero"),
        (AchievementTab.Minion, "MinionTabButton", "Achievement_Tab_Minion"),
    };

    [MenuItem("Tools/Lobby/Add AchievementCanvas To Lobby Scene")]
    public static void Build()
    {
        KSManagementCanvas src = Object.FindFirstObjectByType<KSManagementCanvas>(FindObjectsInactive.Include);
        if (src == null)
        {
            Debug.LogWarning("[AchievementCanvasBuilder] HeroManagementCanvas(KSManagementCanvas)가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        foreach (AchievementCanvas old in Object.FindObjectsByType<AchievementCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);

        // 복사에 쓸 부품은 원본에서 먼저 찾아 둠
        AchievementButton lobbyButton = Object.FindFirstObjectByType<AchievementButton>(FindObjectsInactive.Include);
        Transform redDotSrc = lobbyButton != null ? FindChild(lobbyButton.transform, "RedDot") : null;
        Transform multiMenu = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.name == "MultiMenuCanvas")?.transform;
        Transform closeSrc = multiMenu != null ? FindChild(multiMenu, "CloseButton") : null;

        GameObject root = Object.Instantiate(src.gameObject, src.transform.parent);
        root.name = NAME;
        root.transform.SetAsLastSibling();
        Undo.RegisterCreatedObjectUndo(root, "Add AchievementCanvas");

        Transform heroState = FindChild(root.transform, "HeroState");
        Transform listRoot = FindChild(root.transform, "HeroContainer");
        Transform category = FindChild(root.transform, "Category");
        if (listRoot == null || category == null)
        {
            Debug.LogWarning("[AchievementCanvasBuilder] HeroContainer 또는 Category가 없음 → 중단");
            Object.DestroyImmediate(root);
            return;
        }

        // 목록을 HeroState 자리까지 위로 늘림
        if (heroState != null)
        {
            RectTransform listRt = (RectTransform)listRoot;
            float top = TopInParent((RectTransform)heroState, listRt.parent);
            float delta = top - TopInParent(listRt, listRt.parent);
            listRt.sizeDelta += new Vector2(0f, delta);
            listRt.anchoredPosition += new Vector2(0f, delta * (1f - listRt.pivot.y));
            // 안쪽(스크롤 등)도 위아래 여백을 그대로 두고 같이 늘림 (세로로 늘어나게 걸린 것은 자동)
            foreach (RectTransform child in listRt)
            {
                if (child.anchorMin.y != child.anchorMax.y)
                    continue;
                child.sizeDelta += new Vector2(0f, delta);
                child.anchoredPosition += new Vector2(0f, delta * (child.pivot.y - child.anchorMin.y));
            }
            Object.DestroyImmediate(heroState.gameObject);
        }
        Transform training = FindChild(root.transform, "TrainingContainer");
        if (training != null)
            Object.DestroyImmediate(training.gameObject);
        listRoot.name = "AchievementList";
        listRoot.gameObject.SetActive(true);

        // 용사 칸 템플릿 (틀·글씨 모양 빌려 씀)
        Transform heroSlot = FindChild(listRoot, "HeroSlot_Template");
        Transform frameSrc = heroSlot != null ? FindChild(heroSlot, "CardFrame_02_Gray") : null;
        TMP_Text textSrc = heroSlot != null ? heroSlot.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault() : null;

        // 게임 스크립트(1.Scripts) 컴포넌트는 전부 뗌 (Layer Lab 등 모양 스크립트는 유지, 글씨 번역은 유지)
        StripGameScripts(root);
        // (2026-12-07) 노치 대응: 복사해 온 Panel/SafeArea의 SafeAreaAdjuster는 위에서 같이 떼어지므로 다시 붙임
        Transform safeArea = FindChild(root.transform, "SafeArea");
        if (safeArea != null && safeArea.GetComponent<SafeAreaAdjuster>() == null)
            safeArea.gameObject.AddComponent<SafeAreaAdjuster>();

        Canvas canvasComp = root.GetComponent<Canvas>();
        Canvas multiCanvas = multiMenu != null ? multiMenu.GetComponent<Canvas>() : null;
        if (canvasComp != null && multiCanvas != null)
            canvasComp.sortingOrder = multiCanvas.sortingOrder;

        // 뒤 어두운 바탕 (로비가 비치지 않게 + 뒤 클릭 막기)
        GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(root.transform, false);
        dim.transform.SetAsFirstSibling();
        Stretch((RectTransform)dim.transform);
        dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);

        AchievementCanvas canvas = root.AddComponent<AchievementCanvas>();

        // ── 목록 ──
        ScrollRect scroll = listRoot.GetComponentInChildren<ScrollRect>(true);
        RectTransform content = scroll != null && scroll.content != null ? scroll.content : (RectTransform)FindChild(listRoot, "Contents");
        foreach (Transform c in content.Cast<Transform>().ToArray())
            Object.DestroyImmediate(c.gameObject);
        GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
        }
        Vector2 cellSize = grid != null ? grid.cellSize : new Vector2(300f, 300f);
        canvas.content = content;
        canvas.cellTemplate = BuildCell(content, cellSize, frameSrc, textSrc, redDotSrc);

        // ── 탭 ──
        Transform tabSrc = category.Cast<Transform>().FirstOrDefault(t => t.GetComponent<Button>() != null);
        var tabs = new List<AchievementCategoryTapButton>();
        if (tabSrc == null)
            Debug.LogWarning("[AchievementCanvasBuilder] Category에 탭 버튼이 없음");
        else
        {
            foreach (Transform old in category.Cast<Transform>().Where(t => t != tabSrc).ToArray())
                Object.DestroyImmediate(old.gameObject);
            // 수정하기 전에 복사본부터 (수정한 버튼을 복사하면 컴포넌트가 겹침)
            var tabGos = new List<GameObject> { tabSrc.gameObject };
            for (int i = 1; i < TABS.Length; i++)
                tabGos.Add(Object.Instantiate(tabSrc.gameObject, category));
            for (int i = 0; i < TABS.Length; i++)
            {
                GameObject go = tabGos[i];
                go.name = TABS[i].name;
                AchievementCategoryTapButton tb = go.AddComponent<AchievementCategoryTapButton>();
                tb.tab = TABS[i].tab;
                tb.button = go.GetComponent<Button>();
                Transform focus = FindChild(go.transform, "Focus");
                tb.focusObject = focus != null ? focus.gameObject : null;
                if (tb.focusObject != null)
                    tb.focusObject.SetActive(i == 0);
                TranslateText tt = go.GetComponentInChildren<TranslateText>(true);
                if (tt != null)
                {
                    tt.key = TABS[i].key;
                    tt.formatArg = null;
                    TMP_Text label = tt.text != null ? tt.text : tt.GetComponent<TMP_Text>();
                    if (label != null)
                        label.text = TranslateManager.GetText(TABS[i].key);
                }
                Transform alert = FindChild(go.transform, "Alert_Dot_01_Red"); // Tab_03에 원래 있는 레드닷
                if (alert != null)
                {
                    alert.gameObject.SetActive(false);
                    tb.redDot = alert.gameObject;
                }
                else if (redDotSrc != null)
                    tb.redDot = CopyRedDot(redDotSrc, go.transform);
                tabs.Add(tb);
            }
        }
        canvas.tabButtons = tabs.ToArray();

        // ── 닫기 ──
        Transform panel = safeArea != null ? safeArea : (FindChild(root.transform, "Panel") ?? root.transform);
        if (closeSrc != null)
        {
            GameObject close = Object.Instantiate(closeSrc.gameObject, panel);
            close.name = "CloseButton";
            StripGameScripts(close);
            RectTransform crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-30f, -30f);
            Button b = close.GetComponent<Button>();
            for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(b.onClick, i);
            UnityEventTools.AddPersistentListener(b.onClick, canvas.CloseCanvas);
        }
        else
            Debug.LogWarning("[AchievementCanvasBuilder] MultiMenuCanvas/CloseButton을 못 찾음 → 닫기 버튼은 직접 만들 것");

        // 로비 업적 버튼 켜기 + 레드닷 연결
        if (lobbyButton != null)
        {
            Undo.RecordObject(lobbyButton.gameObject, "Add AchievementCanvas");
            lobbyButton.gameObject.SetActive(true);
            Undo.RecordObject(lobbyButton, "Add AchievementCanvas");
            if (lobbyButton.redDot == null && redDotSrc != null)
                lobbyButton.redDot = redDotSrc.gameObject;
            EditorUtility.SetDirty(lobbyButton);
        }
        else
            Debug.LogWarning("[AchievementCanvasBuilder] 로비 AchievementButton이 없음 → 버튼을 만들고 AchievementButton을 붙일 것");

        root.SetActive(false);
        EditorUtility.SetDirty(canvas);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[AchievementCanvasBuilder] AchievementCanvas 생성 (씬 저장 필요)");
    }

    static AchievementCell BuildCell(RectTransform content, Vector2 size, Transform frameSrc, TMP_Text textSrc, Transform redDotSrc)
    {
        GameObject go = new GameObject("AchievementCell_Template", typeof(RectTransform), typeof(Image));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(content, false);
        rt.sizeDelta = size;
        Image hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f); // 누르는 판정용
        AchievementCell cell = go.AddComponent<AchievementCell>();

        if (frameSrc != null)
        {
            GameObject frame = Object.Instantiate(frameSrc.gameObject, rt);
            frame.name = "Frame";
            frame.SetActive(true);
            Stretch((RectTransform)frame.transform);
            foreach (Graphic g in frame.GetComponentsInChildren<Graphic>(true))
                g.raycastTarget = false;
        }

        GameObject achieved = new GameObject("Achieved", typeof(RectTransform), typeof(Image));
        achieved.transform.SetParent(rt, false);
        Stretch((RectTransform)achieved.transform, 10f);
        Image achievedImg = achieved.GetComponent<Image>();
        achievedImg.color = new Color(1f, 0.82f, 0.25f, 0.22f); // 달성 = 금빛
        achievedImg.raycastTarget = false;
        cell.achievedObject = achieved;

        cell.titleText = MakeText(rt, textSrc, "TitleText", 48f, new Color(1f, 0.85f, 0.3f), new Vector2(0f, 0.55f), new Vector2(1f, 0.85f), "참용사");
        cell.targetText = MakeText(rt, textSrc, "TargetText", 34f, Color.white, new Vector2(0f, 0.35f), new Vector2(1f, 0.55f), "기사");
        cell.descText = MakeText(rt, textSrc, "DescText", 24f, new Color(0.8f, 0.9f, 1f), new Vector2(0f, 0.08f), new Vector2(1f, 0.35f), "Lv.12 달성");

        GameObject locked = new GameObject("Locked", typeof(RectTransform), typeof(Image));
        locked.transform.SetParent(rt, false);
        Stretch((RectTransform)locked.transform, 6f);
        Image lockedImg = locked.GetComponent<Image>();
        lockedImg.color = new Color(0f, 0f, 0f, 0.55f); // 달성 전 = 어둡게
        lockedImg.raycastTarget = false;
        cell.lockedObject = locked;

        if (redDotSrc != null)
            cell.redDot = CopyRedDot(redDotSrc, rt);

        go.SetActive(false);
        return cell;
    }

    static TMP_Text MakeText(RectTransform parent, TMP_Text src, string name, float size, Color color, Vector2 min, Vector2 max, string preview)
    {
        TMP_Text t;
        if (src != null)
        {
            t = Object.Instantiate(src, parent);
            foreach (Component c in t.GetComponents<Component>())
                if (c is TranslateText)
                    Object.DestroyImmediate(c);
        }
        else
            t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        t.transform.SetParent(parent, false);
        t.gameObject.name = name;
        t.gameObject.SetActive(true);
        t.text = preview;
        t.enableAutoSizing = true;
        t.fontSizeMin = size * 0.5f;
        t.fontSizeMax = size;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        RectTransform rt = (RectTransform)t.transform;
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(14f, 0f);
        rt.offsetMax = new Vector2(-14f, 0f);
        return t;
    }

    static GameObject CopyRedDot(Transform src, Transform parent)
    {
        GameObject dot = Object.Instantiate(src.gameObject, parent);
        dot.name = "RedDot";
        RectTransform rt = (RectTransform)dot.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-12f, -12f);
        dot.transform.SetAsLastSibling();
        dot.SetActive(false);
        return dot;
    }

    // 1.Scripts 아래 스크립트(게임 코드) 컴포넌트만 뗌. 서로 의존할 수 있어 여러 번 돌림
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

    // 부모 기준 윗변 y (꺼진 캔버스는 월드 좌표가 안 잡혀서 로컬로 계산, 둘이 같은 부모일 때)
    static float TopInParent(RectTransform rt, Transform parent)
    {
        if (rt.parent == parent)
            return rt.localPosition.y + rt.rect.yMax * rt.localScale.y;
        Vector3 top = rt.TransformPoint(new Vector3(0f, rt.rect.yMax, 0f));
        return parent.InverseTransformPoint(top).y;
    }

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static Transform FindChild(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
}
