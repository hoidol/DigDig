using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-28 사용자) InGame 오른쪽 위 HUD 정리
//   - 햄버거 버튼(MenuButton, HudMenuButton)을 피해 집계 버튼 자리에 → 누르면 피해 집계·미션 버튼이 아래로 보이고, 다시 누르면 숨김(열린 피해 집계 창도 닫음)
//   - 피해 집계 창은 지금처럼 버튼 줄 왼쪽에 열림 (버튼이 내려간 만큼 같이 내려감)
//   - 미션은 큰 창(MissionPopup): 어두운 배경 + 가운데 창 + 닫기(X·배경 누르기), 게임 속도 그대로
//     MissionPopup = 자식 Canvas(정렬 MISSION_POPUP_ORDER)라 하단 UI(BottomGameCanvas 10) 위, 레벨업 창(100) 아래
// 다시 실행하면 MenuButton·MissionPopup을 새로 만듦 (버튼 자리는 MenuButton 기준으로 다시 맞춤). 씬 저장은 직접
public static class HudMenuBuilder
{
    const string MENU_ICON = "Assets/2.Sprites/UI/PictoIcon/menu_1.png";
    const string MISSION_ICON = "UI_Common_Mission_01_Blue";
    const float STEP = 126f;                 // 버튼 사이 간격 (지금 피해 집계 → 미션 간격)
    const int MISSION_POPUP_ORDER = 90;
    const float WINDOW_WIDTH = 940f;
    static readonly Color PANEL = new(0.11f, 0.105f, 0.1f, 0.96f);

    [MenuItem("Tools/InGame/Add Hud Menu (Hamburger) To InGame Scene")]
    public static string Build()
    {
        ClearCache();
        var damageButton = Object.FindFirstObjectByType<DamageMeterSystemButton>(FindObjectsInactive.Include);
        var missionButton = Object.FindFirstObjectByType<InGameMissionButton>(FindObjectsInactive.Include);
        if (damageButton == null || missionButton == null)
            return Log("DamageMeterSystemButton / InGameMissionButton이 열린 씬에 없음 (InGame 씬을 열고 실행)");

        RectTransform damageRt = (RectTransform)damageButton.transform;
        RectTransform missionRt = (RectTransform)missionButton.transform;
        Transform parent = damageRt.parent;
        RectTransform containerRt = damageButton.container != null ? (RectTransform)damageButton.container.transform : null;
        Undo.RecordObjects(new Object[] { damageRt, missionRt, missionButton }, "Add Hud Menu");
        if (containerRt != null)
            Undo.RecordObject(containerRt, "Add Hud Menu");

        // 기준 자리 = 기존 MenuButton(다시 실행) 또는 지금 피해 집계 버튼 자리
        Vector2 menuPos = damageRt.anchoredPosition;
        var oldMenu = Object.FindFirstObjectByType<HudMenuButton>(FindObjectsInactive.Include);
        if (oldMenu != null)
        {
            menuPos = ((RectTransform)oldMenu.transform).anchoredPosition;
            Undo.DestroyObjectImmediate(oldMenu.gameObject);
        }
        Vector2 containerOffset = containerRt != null ? containerRt.anchoredPosition - damageRt.anchoredPosition : Vector2.zero;

        // 1) 햄버거 버튼: 피해 집계 버튼 복사 → 기능 제거 → 아이콘 교체
        GameObject menuGo = Object.Instantiate(damageButton.gameObject, parent);
        menuGo.name = "MenuButton";
        menuGo.SetActive(true);
        Undo.RegisterCreatedObjectUndo(menuGo, "Add Hud Menu");
        Object.DestroyImmediate(menuGo.GetComponent<DamageMeterSystemButton>());
        RectTransform menuRt = (RectTransform)menuGo.transform;
        menuRt.anchoredPosition = menuPos;
        menuRt.SetSiblingIndex(damageRt.GetSiblingIndex());
        Image icon = FindChildImage(menuGo.transform, "Icon");
        Sprite menuSprite = AssetDatabase.LoadAssetAtPath<Sprite>(MENU_ICON);
        if (icon != null && menuSprite != null)
        {
            icon.sprite = menuSprite;
            icon.preserveAspect = true;
            icon.rectTransform.offsetMin = new Vector2(26, 26);
            icon.rectTransform.offsetMax = new Vector2(-26, -26);
        }

        // 2) 피해 집계·미션 버튼은 햄버거 아래로, 피해 집계 창은 버튼을 따라감
        damageRt.anchoredPosition = menuPos + new Vector2(0, -STEP);
        missionRt.anchoredPosition = menuPos + new Vector2(0, -STEP * 2);
        if (containerRt != null)
            containerRt.anchoredPosition = damageRt.anchoredPosition + containerOffset;

        var menu = menuGo.AddComponent<HudMenuButton>();
        menu.items = new[] { damageButton.gameObject, missionButton.gameObject };
        menu.closeOnHide = containerRt != null ? new[] { containerRt.gameObject } : new GameObject[0];
        menu.icon = icon;
        menu.openSprite = menuSprite;

        // 3) 미션 큰 창 (이전 작은 MissionPanel은 삭제)
        if (missionButton.panel != null)
            Undo.DestroyObjectImmediate(missionButton.panel);
        Transform leftover = parent.Find("MissionPopup");
        if (leftover != null)
            Undo.DestroyObjectImmediate(leftover.gameObject);
        GameObject popup = BuildMissionPopup(parent, missionButton);
        Undo.RegisterCreatedObjectUndo(popup, "Add Hud Menu");
        missionButton.panel = popup;

        EditorUtility.SetDirty(missionButton);
        EditorSceneManager.MarkSceneDirty(menuGo.scene);
        Selection.activeGameObject = menuGo;
        return Log("햄버거 메뉴 + 미션 큰 창 추가: GameCanvas/Panel/MenuButton, MissionPopup (씬 저장은 직접)");
    }

    static GameObject BuildMissionPopup(Transform parent, InGameMissionButton missionButton)
    {
        RectTransform root = Node(parent, "MissionPopup").Stretch();
        root.SetAsLastSibling();
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = MISSION_POPUP_ORDER;
        root.gameObject.AddComponent<GraphicRaycaster>();

        // 배경: 노치·홈 바 영역까지 덮게 넉넉히, 누르면 닫힘
        Image dim = Img(root, "Dim", null, new Color(0, 0, 0, 0.6f), true);
        dim.rectTransform.Stretch(-600, -600, -600, -600);
        OnClick(dim.gameObject, missionButton.Hide, dim);

        // 가운데 창 (내용 높이에 맞게)
        Image window = Img(root, "Window", "BasicFrame_Rectangle_01~04_Bg", PANEL, true);
        window.rectTransform.Center(0, 80, WINDOW_WIDTH, 400);
        var layout = window.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(56, 56, 40, 56);
        layout.spacing = 22;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        window.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Image border = Img(window.transform, "Border", "BasicFrame_Rectangle_01~04_Border2", new Color(1, 1, 1, 0.12f));
        border.rectTransform.Stretch();
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        // 제목: 미션 아이콘 + "미션"
        RectTransform header = Node(window.transform, "Header");
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 90;
        Image hIcon = Img(header, "Icon", MISSION_ICON);
        hIcon.preserveAspect = true;
        hIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(80, 80));
        TMP_Text title = Label(header, "Title", "미션", 52, Color.white, TextAlignmentOptions.Left, true);
        title.rectTransform.Stretch(100, 0, 100, 0);
        title.Key("Mission_Title");

        Image line = Img(window.transform, "Line", null, new Color(1, 1, 1, 0.15f));
        line.gameObject.AddComponent<LayoutElement>().preferredHeight = 4;

        TMP_Text template = Label(window.transform, "MissionLine_Template", "미션 내용 0/5", 38, Color.white, TextAlignmentOptions.Left);
        template.gameObject.SetActive(false);

        // 닫기 X (오른쪽 위, 정렬 제외)
        RectTransform close = Part(window.transform, "Button_Close_01", "CloseButton");
        close.Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-62, -62), new Vector2(84, 84));
        close.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        NoRaycast(close.gameObject);
        Image hit = Img(close, "Hit", null, new Color(0, 0, 0, 0), true);
        hit.rectTransform.Center(0, 0, 140, 140);
        Button closeButton = close.GetComponent<Button>() ?? close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = hit;
        UnityEventTools.AddPersistentListener(closeButton.onClick, missionButton.Hide);

        var panel = window.gameObject.AddComponent<InGameMissionPanel>();
        panel.lineTemplate = template;

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    static Image FindChildImage(Transform root, string name)
    {
        foreach (Image img in root.GetComponentsInChildren<Image>(true))
            if (img.name == name)
                return img;
        return null;
    }

    static string Log(string msg)
    {
        Debug.Log("[HudMenuBuilder] " + msg);
        return msg;
    }
}
