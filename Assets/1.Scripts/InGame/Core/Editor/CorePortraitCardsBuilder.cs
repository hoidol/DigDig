using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-20 사용자) 보급품 창(속성 고르기) 카드 = 세로형: 세로로 긴 카드를 가로로 나란히 (1단계 3장 · 2단계 2장 · 3·4단계 1장 → 가운데 정렬)
//   카드 안 = 위 아이콘 → 등급 → 이름 → 설명 (모두 가운데), 등급 색 띠 = 카드 위쪽 가로
//   "내 각인(속성)" 칸(HeroCoreSlotsPanel)은 카드를 고를 때 안 보이게 꺼 둠 (지금 속성은 wave 중 HUD 줄 HeroCoreStatusBar에서 보임)
//   다시 뽑기 줄은 카드 바로 아래로. 씬에 있는 CoreCanvas 전부 (InGame·MultiGame) 적용, 씬 저장은 직접
//   이전 모양(가로 긴 카드 위아래로 쌓기) = 메뉴 Tools/InGame/Supply Cards Tap To Pick
public static class CorePortraitCardsBuilder
{
    const float CARD_W = 350f, CARD_H = 760f, GAP = 30f, STRIPE = 18f;
    const float ICON = 230f, PAD = 24f;

    [MenuItem("Tools/InGame/Supply Cards Portrait (Hide HeroCore Slots)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[CorePortraitCards] 플레이 중에는 실행 안 함");
            return;
        }
        int n = 0;
        foreach (CoreCanvas c in Object.FindObjectsByType<CoreCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.cards == null || c.cards.Length == 0 || c.cards[0] == null)
                continue;
            Undo.RegisterFullObjectHierarchyUndo(c.gameObject, "Supply Cards Portrait");
            Apply(c);
            EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
            n++;
        }
        Debug.Log(n > 0 ? $"[CorePortraitCards] 보급품 창 {n}개 세로형 카드 + 내 각인 칸 숨김 (씬 저장은 직접)" : "[CorePortraitCards] 열린 씬에 CoreCanvas(cards 연결)가 없음");
    }

    static void Apply(CoreCanvas c)
    {
        var column = c.cards[0].transform.parent as RectTransform;
        // 세로 쌓기 → 가로 나란히
        var vlg = column.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
            Object.DestroyImmediate(vlg);
        var hlg = column.GetComponent<HorizontalLayoutGroup>();
        if (hlg == null)
            hlg = column.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = GAP;
        hlg.childAlignment = TextAnchor.UpperCenter;
        hlg.childControlWidth = hlg.childControlHeight = false;
        hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;
        hlg.padding = new RectOffset();
        column.sizeDelta = new Vector2(Mathf.Max(column.sizeDelta.x, 3 * CARD_W + 2 * GAP), CARD_H);

        foreach (CoreCard card in c.cards)
            if (card != null)
                ShapeCard(card);

        // 다시 뽑기 = 카드 바로 아래
        Transform panel = column.parent;
        var refresh = panel.Find("RefreshRow") as RectTransform;
        if (refresh != null)
            refresh.anchoredPosition = new Vector2(refresh.anchoredPosition.x, column.anchoredPosition.y - CARD_H - 40f);

        if (c.engravePanel != null && c.engravePanel.gameObject.activeSelf)
            c.engravePanel.gameObject.SetActive(false);
    }

    static void ShapeCard(CoreCard card)
    {
        var rt = (RectTransform)card.transform;
        rt.sizeDelta = new Vector2(CARD_W, CARD_H);

        var stripe = card.transform.Find("GradeStripe") as RectTransform;
        if (stripe != null)
        {
            stripe.anchorMin = new Vector2(0f, 1f);
            stripe.anchorMax = new Vector2(1f, 1f);
            stripe.pivot = new Vector2(0.5f, 1f);
            stripe.anchoredPosition = Vector2.zero;
            stripe.sizeDelta = new Vector2(0f, STRIPE);
        }

        float w = CARD_W - PAD * 2f;
        float y = -(STRIPE + 36f);
        var iconBg = card.thumImage != null ? card.thumImage.transform.parent as RectTransform : null;
        if (iconBg != null && iconBg != rt)
        {
            Top(iconBg, y, ICON, ICON);
            y -= ICON + 22f;
        }
        if (card.gradeText != null)
        {
            Top(card.gradeText.rectTransform, y, w, 38f);
            card.gradeText.alignment = TMPro.TextAlignmentOptions.Center;
            y -= 42f;
        }
        if (card.nameText != null)
        {
            Top(card.nameText.rectTransform, y, w, 64f);
            card.nameText.alignment = TMPro.TextAlignmentOptions.Center;
            y -= 76f;
        }
        if (card.descText != null)
        {
            Top(card.descText.rectTransform, y, w, CARD_H + y - PAD);
            card.descText.alignment = TMPro.TextAlignmentOptions.Top;
        }
        if (card.ownedStackText != null) // "보유 ×n" = 카드 아래
        {
            var o = card.ownedStackText.rectTransform;
            o.anchorMin = o.anchorMax = o.pivot = new Vector2(0.5f, 0f);
            o.anchoredPosition = new Vector2(0f, PAD);
            card.ownedStackText.alignment = TMPro.TextAlignmentOptions.Center;
        }
        EditorUtility.SetDirty(card);
    }

    // 위 가운데 기준 자리
    static void Top(RectTransform t, float y, float w, float h)
    {
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 1f);
        t.anchoredPosition = new Vector2(0f, y);
        t.sizeDelta = new Vector2(w, h);
    }
}
