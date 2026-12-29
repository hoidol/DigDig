using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 미니언 장비 UI를 씬에 실제 오브젝트로 만드는 메뉴 (만든 뒤 모양·자리는 에디터에서 수정)
//   1) Tools/InGame/Add MinionGearCanvas To Scene = 룬 선택 창(SelectRuneCanvas)을 복사 → 장비 카드 3장 + 미니언 고르기 단계
//      (광고 다시 뽑기 = 장비 버튼으로 바꿈 · 룬 엿보기 기능은 뺌, 제목 글씨 = 번역 MinionGear_Title). 이미 있으면 건너뜀
//   2) Tools/UI/AllySettingPanel/Add Minion Gear Row To Open Scene = 미니언 정보 창 위쪽에 장비 줄 (칸 템플릿 1개). 이미 있으면 건너뜀
public static class MinionGearUiBuilder
{
    [MenuItem("Tools/InGame/Add MinionGearCanvas To Scene")]
    public static void AddMinionGearCanvas()
    {
        if (Object.FindObjectsByType<MinionGearCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0)
        {
            Debug.Log("[MinionGearUiBuilder] MinionGearCanvas 이미 있음 → 건너뜀 (다시 만들려면 지우고 실행)");
            return;
        }
        SelectRuneCanvas[] runes = Object.FindObjectsByType<SelectRuneCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (runes.Length == 0)
        {
            Debug.LogWarning("[MinionGearUiBuilder] 열린 씬에 SelectRuneCanvas 없음 (InGame 씬을 열고 실행)");
            return;
        }
        SelectRuneCanvas src = runes[0];
        GameObject copy = Object.Instantiate(src.gameObject, src.transform.parent);
        copy.name = "MinionGearCanvas";
        copy.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
        Undo.RegisterCreatedObjectUndo(copy, "Add MinionGearCanvas");

        SelectRuneCanvas old = copy.GetComponent<SelectRuneCanvas>();
        var canvas = copy.AddComponent<MinionGearCanvas>();
        canvas.selectGearContainer = old.selectRuneContainer;
        canvas.selectMinionContainer = old.selectTileContainer;
        canvas.titleRoot = old.titleRoot;
        canvas.cardFxScale = old.cardFxScale;
        canvas.guideText = old.selectTileGuideText;
        if (canvas.guideText == null && old.selectTileContainer != null)
            foreach (Transform child in old.selectTileContainer.transform)
                if (child.TryGetComponent(out TMP_Text t)) { canvas.guideText = t; break; }

        // 카드: SelectRunePanel → MinionGearPanel (같은 칸 연결 · 버튼 연결 바꿈)
        var panels = new List<MinionGearPanel>();
        foreach (SelectRunePanel p in copy.GetComponentsInChildren<SelectRunePanel>(true))
        {
            var np = p.gameObject.AddComponent<MinionGearPanel>();
            np.thumImage = p.thumImage;
            np.descText = p.descText;
            np.nameText = p.nameText;
            np.gradeText = p.gradeText;
            np.gradeImage = p.gradeImage;
            np.tileBgImage = p.tileBgImage;
            if (p.TryGetComponent(out Button button))
            {
                for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                    if (button.onClick.GetPersistentTarget(i) == p)
                        UnityEventTools.RemovePersistentListener(button.onClick, i);
                UnityEventTools.AddPersistentListener(button.onClick, np.OnClickedButton);
            }
            if (p == old.selectedPanel)
            {
                canvas.selectedPanel = np;
                FixSelectedPanel(np, old.selectTileContainer, canvas);
            }
            else
                panels.Add(np);
            Object.DestroyImmediate(p);
        }
        canvas.gearPanels = panels.ToArray();

        // 광고 다시 뽑기: 룬 버튼 → 장비 버튼 (모양 그대로, 남은 횟수 글씨 연결)
        foreach (AdRefreshRuneButton b in copy.GetComponentsInChildren<AdRefreshRuneButton>(true))
        {
            GameObject go = b.gameObject;
            TMP_Text remain = b.remainText;
            Object.DestroyImmediate(b);
            if (go.TryGetComponent(out Button btn))
                for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                    if (btn.onClick.GetPersistentTarget(i) == null)
                        UnityEventTools.RemovePersistentListener(btn.onClick, i);
            var gb = go.AddComponent<AdRefreshGearButton>();
            gb.remainText = remain;
            canvas.refreshButton = gb;
        }
        // 룬 전용 부품 빼기: 엿보기(누르고 있으면 투명) · 룬 상자
        foreach (RunePeekArea a in copy.GetComponentsInChildren<RunePeekArea>(true))
            Object.DestroyImmediate(a);
        if (old.rewardChestRoot != null)
            Object.DestroyImmediate(old.rewardChestRoot.gameObject);

        // 제목 = "미니언 장비" (선택 단계 컨테이너 바로 아래 TranslateText)
        if (canvas.selectGearContainer != null)
            foreach (Transform child in canvas.selectGearContainer.transform)
                if (child.TryGetComponent(out TranslateText tt))
                {
                    tt.key = "MinionGear_Title";
                    if (tt.text != null)
                        tt.text.text = "미니언 장비";
                    break;
                }
        Object.DestroyImmediate(old);
        copy.SetActive(false);

        EditorUtility.SetDirty(canvas);
        EditorSceneManager.MarkSceneDirty(copy.scene);
        Selection.activeGameObject = copy;
        Debug.Log($"[MinionGearUiBuilder] {copy.scene.name}: MinionGearCanvas 추가 (룬 선택 창 복사, 카드 {panels.Count}장)");
    }

    // 미니언 고르기 단계 카드: 룬 창은 설명 글씨가 안내 글씨에 연결돼 있던 적이 있음 → 카드 안 글씨·그림으로 바로잡음
    static void FixSelectedPanel(MinionGearPanel np, GameObject container, MinionGearCanvas canvas)
    {
        if (container == null)
            return;
        Transform c = container.transform;
        if (np.descText != null && np.descText.transform.parent == c)
        {
            if (canvas.guideText == null)
                canvas.guideText = np.descText;
            np.descText = null;
        }
        foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(true))
            if (t.transform.parent != c && t.name == "DescText") { np.descText = t; break; }
        if (np.thumImage == null || np.thumImage.transform.parent == c)
            foreach (Image img in c.GetComponentsInChildren<Image>(true))
                if (img.transform.parent != c && img.name.StartsWith("Image")) { np.thumImage = img; break; }
        if (np.tileBgImage == null)
            foreach (Image img in c.GetComponentsInChildren<Image>(true))
                if (img.name == "TileBg") { np.tileBgImage = img; break; }
    }

    const float ROW_H = 70f;
    const float SLOT_W = 270f;

    [MenuItem("Tools/UI/AllySettingPanel/Add Minion Gear Row To Open Scene")]
    public static void AddGearRow()
    {
        var panels = Object.FindObjectsByType<AllySettingPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (panels.Length == 0)
        {
            Debug.LogWarning("[MinionGearUiBuilder] 열린 씬에 AllySettingPanel 없음 (InGame 씬을 열고 실행)");
            return;
        }
        foreach (AllySettingPanel ally in panels)
        {
            if (ally.gearInfoPanel != null)
            {
                Debug.Log($"[MinionGearUiBuilder] {ally.gameObject.scene.name}: 장비 줄 이미 있음 → 건너뜀");
                continue;
            }
            Transform parent = ally.obj != null ? ally.obj.transform : ally.transform;
            TMP_FontAsset font = ally.attackTypePanel != null && ally.attackTypePanel.titleText != null ? ally.attackTypePanel.titleText.font : null;
            Undo.RecordObject(ally, "Add Minion Gear Row");

            // 줄 = 정보 창 위쪽 바깥 (위로 붙음), 칸은 왼쪽부터
            var row = new GameObject("MinionGearRow", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(row, "Add Minion Gear Row");
            var rt = (RectTransform)row.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 0);
            rt.anchoredPosition = new Vector2(0, 10);
            rt.sizeDelta = new Vector2(-68, ROW_H);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var info = row.AddComponent<MinionGearInfoPanel>();
            info.root = row;
            info.slotParent = rt;
            info.slotTemplate = MakeSlot(rt, font);
            row.SetActive(false); // 장비가 있는 미니언을 고르면 켜짐
            ally.gearInfoPanel = info;

            EditorUtility.SetDirty(ally);
            EditorSceneManager.MarkSceneDirty(ally.gameObject.scene);
            Debug.Log($"[MinionGearUiBuilder] {ally.gameObject.scene.name}: 미니언 장비 줄 추가 (정보 창 위, 칸 템플릿 GearSlot_Template)");
        }
    }

    static MinionGearSlot MakeSlot(RectTransform parent, TMP_FontAsset font)
    {
        var go = new GameObject("GearSlot_Template", typeof(RectTransform), typeof(Image), typeof(Button));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(SLOT_W, ROW_H - 6);
        var bg = go.GetComponent<Image>();
        bg.sprite = FindSprite("Button_01_White_Bg");
        bg.type = Image.Type.Sliced;
        var slot = go.AddComponent<MinionGearSlot>();
        slot.bgImage = bg;

        // 안쪽 어두운 칸 (계열 색 테두리만 보이게)
        var inner = new GameObject("Inner", typeof(RectTransform), typeof(Image));
        var irt = (RectTransform)inner.transform;
        irt.SetParent(rt, false);
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(4, 4);
        irt.offsetMax = new Vector2(-4, -4);
        var innerImg = inner.GetComponent<Image>();
        innerImg.sprite = bg.sprite;
        innerImg.type = Image.Type.Sliced;
        innerImg.color = new Color(0.12f, 0.12f, 0.14f, 0.95f);
        innerImg.raycastTarget = false;

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        var icrt = (RectTransform)icon.transform;
        icrt.SetParent(rt, false);
        icrt.anchorMin = icrt.anchorMax = new Vector2(0, 0.5f);
        icrt.pivot = new Vector2(0, 0.5f);
        icrt.anchoredPosition = new Vector2(10, 0);
        icrt.sizeDelta = new Vector2(ROW_H - 20, ROW_H - 20);
        slot.iconImage = icon.GetComponent<Image>();
        slot.iconImage.preserveAspect = true;
        slot.iconImage.raycastTarget = false;

        var name = new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI));
        var nrt = (RectTransform)name.transform;
        nrt.SetParent(rt, false);
        nrt.anchorMin = Vector2.zero;
        nrt.anchorMax = Vector2.one;
        nrt.offsetMin = new Vector2(ROW_H - 2, 4);
        nrt.offsetMax = new Vector2(-10, -4);
        var t = name.GetComponent<TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.text = "장비 이름";
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.enableAutoSizing = true;
        t.fontSizeMin = 18;
        t.fontSizeMax = 32;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        slot.nameText = t;

        // 잘 맞음 표시 (오른쪽 위 금색 점, 글꼴에 없는 기호를 피해서 그림으로)
        var mark = new GameObject("ResonanceMark", typeof(RectTransform), typeof(Image));
        var mrt = (RectTransform)mark.transform;
        mrt.SetParent(rt, false);
        mrt.anchorMin = mrt.anchorMax = new Vector2(1, 1);
        mrt.pivot = new Vector2(0.5f, 0.5f);
        mrt.anchoredPosition = new Vector2(-6, -6);
        mrt.sizeDelta = new Vector2(22, 22);
        var mi = mark.GetComponent<Image>();
        mi.sprite = bg.sprite;
        mi.type = Image.Type.Sliced;
        mi.color = new Color(1f, 0.83f, 0.3f);
        mi.raycastTarget = false;
        slot.resonanceMark = mark;

        UnityEventTools.AddPersistentListener(go.GetComponent<Button>().onClick, slot.OnClicked);
        go.SetActive(false);
        return slot;
    }

    static Sprite FindSprite(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets($"{name} t:Sprite"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }
}
