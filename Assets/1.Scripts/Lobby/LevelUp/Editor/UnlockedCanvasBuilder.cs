using Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-01) 해금 창(미니언·용사 공용) = Lobby 씬 LevelUpCanvas(UserLevelUpCanvas)를 복사해 UnlockedCanvas로
// 제목 "미니언 해금!" · 레벨 배지 자리에 미니언 칸 줄(MinionCards) + 칸 템플릿(배지 틀 복사: Thum · NameText · StateText) · 아래 안내 글씨 · 닫기 버튼
// 다시 실행하면 지우고 새로 만듦 (모양은 씬에서 직접 수정)
public static class UnlockedCanvasBuilder
{
    const string NAME = "UnlockedCanvas";

    [MenuItem("Tools/Lobby/Add Unlocked Canvas To Lobby Scene")]
    public static void Build()
    {
        var levelUp = Object.FindFirstObjectByType<UserLevelUpCanvas>(FindObjectsInactive.Include);
        if (levelUp == null)
        {
            Debug.LogWarning("[UnlockedCanvasBuilder] UserLevelUpCanvas가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        var old = Object.FindFirstObjectByType<UnlockedCanvas>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject root = Object.Instantiate(levelUp.gameObject, levelUp.transform.parent);
        root.name = NAME;
        root.transform.SetSiblingIndex(levelUp.transform.GetSiblingIndex() + 1);
        Undo.RegisterCreatedObjectUndo(root, "Add UnlockedCanvas");
        Object.DestroyImmediate(root.GetComponent<UserLevelUpCanvas>());
        var canvas = root.AddComponent<UnlockedCanvas>();

        // 글씨: 제목 / 안내
        foreach (var t in root.GetComponentsInChildren<TranslateText>(true))
        {
            if (t.key == "LevelUp_Title")
            {
                t.key = "MinionUnlocked_Title";
                canvas.titleText = t;
            }
            else if (t.key == "LevelUp_Congrats")
                t.key = "MinionUnlocked_Body";
            TMP_Text label = t.text != null ? t.text : t.GetComponent<TMP_Text>();
            if (label != null) // 에디터 미리보기 글씨 (실행 중엔 번역문)
            {
                label.text = TranslateManager.GetText(t.key);
                EditorUtility.SetDirty(label);
            }
            EditorUtility.SetDirty(t);
        }

        // 닫기 버튼 → UnlockedCanvas.CloseCanvas
        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            if (!b.name.StartsWith("CloseButton"))
                continue;
            for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(b.onClick, i);
            UnityEventTools.AddPersistentListener(b.onClick, canvas.CloseCanvas);
        }

        // 레벨 배지 → 미니언 칸 줄 + 템플릿
        TMP_Text levelText = null;
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            if (t.name == "LevelText") levelText = t;
        Transform badge = levelText != null ? FindBadgeRoot(levelText.transform, root.transform) : null;
        if (badge == null)
        {
            Debug.LogWarning("[UnlockedCanvasBuilder] LevelText 배지를 못 찾음 → 칸 줄은 직접 만들 것");
        }
        else
        {
            var badgeRt = (RectTransform)badge;
            var container = new GameObject("MinionCards", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var crt = (RectTransform)container.transform;
            crt.SetParent(badge.parent, false);
            crt.SetSiblingIndex(badge.GetSiblingIndex());
            crt.anchorMin = badgeRt.anchorMin;
            crt.anchorMax = badgeRt.anchorMax;
            crt.pivot = badgeRt.pivot;
            crt.anchoredPosition = badgeRt.anchoredPosition;
            crt.sizeDelta = new Vector2(900f, 330f);
            var h = container.GetComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = 30f;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            // 칸 템플릿 (260×330) = 위 배지 틀(Frame) + 그 안 미니언 그림(Thum) + 아래 이름·상태 글씨
            var cardGo = new GameObject("MinionCard_Template", typeof(RectTransform));
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.SetParent(crt, false);
            cardRt.sizeDelta = new Vector2(260f, 330f);
            badge.SetParent(cardRt, false);
            badge.name = "Frame";
            SetRect(badgeRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(230f, 230f));
            StretchChildren(badge);
            Transform inner = cardRt;
            levelText.transform.SetParent(cardRt, false);
            levelText.name = "NameText";
            levelText.text = "미니언";
            levelText.enableAutoSizing = false;
            levelText.fontSize = 40f;
            levelText.alignment = TextAlignmentOptions.Center;
            SetRect((RectTransform)levelText.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 45f), new Vector2(0f, 50f));

            TMP_Text state = Object.Instantiate(levelText, inner);
            state.name = "StateText";
            state.text = "획득!";
            state.fontSize = 30f;
            state.color = new Color(1f, 0.85f, 0.3f);
            SetRect((RectTransform)state.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(0f, 40f));

            var thumGo = new GameObject("Thum", typeof(RectTransform), typeof(Image));
            thumGo.transform.SetParent(inner, false);
            thumGo.transform.SetSiblingIndex(badge.GetSiblingIndex() + 1); // 틀 위
            var img = thumGo.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var minion = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Minion/Base/Flame.png");
            if (minion != null)
                img.sprite = minion; // 미리보기용 (실행 중엔 미니언 그림으로 바뀜)
            SetRect((RectTransform)thumGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -115f), new Vector2(140f, 140f));

            cardGo.SetActive(false);
            canvas.cardContainer = crt;
            canvas.cardTemplate = cardGo;
        }

        root.SetActive(false);
        EditorUtility.SetDirty(canvas);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[UnlockedCanvasBuilder] UnlockedCanvas 생성 (씬 저장 필요)");
    }

    // LevelText에서 위로 올라가며 Bg (1) 바로 아래 자식(배지 루트)
    static Transform FindBadgeRoot(Transform t, Transform root)
    {
        while (t.parent != null && t.parent != root)
        {
            if (t.parent.name.StartsWith("Bg (1)"))
                return t;
            t = t.parent;
        }
        return null;
    }

    // 배지 안쪽 바탕(Bg)은 칸 크기를 꽉 채움
    static void StretchChildren(Transform badge)
    {
        foreach (Transform c in badge)
        {
            var rt = (RectTransform)c;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    static void SetRect(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
