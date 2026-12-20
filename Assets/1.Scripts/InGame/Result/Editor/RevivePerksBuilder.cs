using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) 실패 창 부활 보상 줄: FailCanvas/Panel/SafeArea/RevivePerks (부활 버튼 바로 위)
//   [에너지 아이콘] 에너지 가득   [주사위 코인 아이콘] +5   → FailCanvas.revivePerks·reviveEnergyIcon·reviveEnergyText·reviveDiceText
//   InGame 씬을 열고 실행. 이미 있으면 새로 만들지 않고 연결만 (자리·모양은 씬에서 고친 그대로). 씬 저장은 직접
public static class RevivePerksBuilder
{
    const string ROOT_NAME = "RevivePerks";
    const float ROW_Y = -112f, ROW_W = 900f, ROW_H = 84f, ICON = 72f, FONT = 50f;

    [MenuItem("Tools/InGame/Add Revive Perks To FailCanvas")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[RevivePerks] 플레이 중에는 실행 안 함");
            return;
        }
        FailCanvas fail = Object.FindFirstObjectByType<FailCanvas>(FindObjectsInactive.Include);
        if (fail == null || fail.adRetryButton == null)
        {
            Debug.LogWarning("[RevivePerks] InGame 씬을 열고 실행 (FailCanvas·adRetryButton 연결 필요)");
            return;
        }
        Transform parent = fail.adRetryButton.transform.parent;
        Transform root = parent.Find(ROOT_NAME);
        if (root == null)
            root = Create(parent, fail);

        Undo.RecordObject(fail, "Add Revive Perks");
        fail.revivePerks = root.gameObject;
        fail.reviveEnergyIcon = root.Find("EnergyIcon")?.GetComponent<Image>();
        fail.reviveEnergyText = root.Find("EnergyText")?.GetComponent<TMP_Text>();
        fail.reviveDiceText = root.Find("DiceText")?.GetComponent<TMP_Text>();
        EditorUtility.SetDirty(fail);
        EditorSceneManager.MarkSceneDirty(fail.gameObject.scene);
        Debug.Log("[RevivePerks] FailCanvas 부활 보상 줄 연결 → 씬 저장");
    }

    static Transform Create(Transform parent, FailCanvas fail)
    {
        var go = new GameObject(ROOT_NAME, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        go.layer = 5;
        Undo.RegisterCreatedObjectUndo(go, "Add Revive Perks");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.SetSiblingIndex(fail.adRetryButton.transform.GetSiblingIndex());
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, ROW_Y);
        rt.sizeDelta = new Vector2(ROW_W, ROW_H);
        var layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 14f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        TMP_Text fontSrc = fail.leftResurrectionText;
        AddIcon(rt, "EnergyIcon", Resources.Load<Sprite>($"{HeroEnergyInfo.ICON_FOLDER}/Mana"));
        AddText(rt, "EnergyText", "에너지 가득", fontSrc, 330f);
        AddSpace(rt, 40f);
        AddIcon(rt, "DiceIcon", Resources.Load<Sprite>("Icons/Currency/DiceCoin"));
        AddText(rt, "DiceText", $"+{FailCanvas.REVIVE_DICE_COIN}", fontSrc, 110f);
        return rt;
    }

    static void AddIcon(RectTransform parent, string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(ICON, ICON);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    static void AddText(RectTransform parent, string name, string text, TMP_Text fontSrc, float width)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(width, ROW_H);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (fontSrc != null)
        {
            t.font = fontSrc.font;
            t.fontSharedMaterial = fontSrc.fontSharedMaterial;
        }
        t.text = text;
        t.fontSize = FONT;
        t.enableAutoSizing = true;
        t.fontSizeMin = 28f;
        t.fontSizeMax = FONT;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.color = new Color(1f, 0.92f, 0.45f, 1f);
        t.raycastTarget = false;
    }

    static void AddSpace(RectTransform parent, float width)
    {
        var go = new GameObject("Space", typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(width, ROW_H);
    }
}
