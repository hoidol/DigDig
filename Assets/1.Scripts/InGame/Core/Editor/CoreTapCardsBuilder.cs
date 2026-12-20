using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) 씬에 있는 보급품 창(3_Banner 모양)을 "카드 키우기 + [선택] 버튼 없이 카드 누르면 바로 선택" 으로 맞춤
//   카드 높이 = CoreCanvasCandidates.BANNER_CARD_H, 설명 칸 = 오른쪽 끝까지, BuyButton 삭제, CoreCard.tapToPick = true
//   카드 줄·다시 뽑기·내 각인 칸 위치도 같이 내림. 그 밖에 씬에서 고친 것은 그대로. 씬 저장은 직접
public static class CoreTapCardsBuilder
{
    [MenuItem("Tools/InGame/Supply Cards Tap To Pick")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[CoreTapCards] 플레이 중에는 실행 안 함");
            return;
        }
        CoreCanvas c = Object.FindFirstObjectByType<CoreCanvas>(FindObjectsInactive.Include);
        if (c == null || c.cards == null || c.cards.Length == 0)
        {
            Debug.LogWarning("[CoreTapCards] InGame 씬을 열고 실행 (CoreCanvas·cards 연결 필요)");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(c.gameObject, "Supply Cards Tap To Pick");
        float h = CoreCanvasCandidates.BANNER_CARD_H, gap = CoreCanvasCandidates.BANNER_CARD_GAP;

        RectTransform column = c.cards[0].transform.parent as RectTransform;
        float w = ((RectTransform)c.cards[0].transform).sizeDelta.x;
        column.anchoredPosition = new Vector2(column.anchoredPosition.x, CoreCanvasCandidates.BANNER_CARDS_Y);
        column.sizeDelta = new Vector2(column.sizeDelta.x, 3 * h + 2 * gap);
        var layout = column.GetComponent<VerticalLayoutGroup>();
        if (layout != null)
            layout.spacing = gap;

        foreach (CoreCard card in c.cards)
        {
            if (card == null)
                continue;
            var rt = (RectTransform)card.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            Transform stripe = card.transform.Find("GradeStripe");
            if (stripe != null)
                ((RectTransform)stripe).sizeDelta = new Vector2(((RectTransform)stripe).sizeDelta.x, h);
            if (card.buyButton != null)
                Undo.DestroyObjectImmediate(card.buyButton.gameObject);
            card.buyButton = null;
            card.tapToPick = true;
            if (card.GetComponent<Button>() == null)
            {
                var press = Undo.AddComponent<Button>(card.gameObject); // 누를 때 색만 (선택 = CoreCard.OnPointerClick)
                press.targetGraphic = card.GetComponent<Image>();
            }
            if (card.contentGroup != null)
                CoreCanvasCandidates.LayoutTapCard(card, w, h);
            EditorUtility.SetDirty(card);
        }

        Transform panel = column.parent;
        SetY(panel.Find("RefreshRow"), CoreCanvasCandidates.BANNER_REFRESH_Y);
        SetY(panel.Find("EngraveSlotsPanel"), CoreCanvasCandidates.BANNER_ENGRAVE_Y);
        EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        Debug.Log("[CoreTapCards] 보급품 카드 = 누르면 선택 · 카드 키움 → 씬 저장");
    }

    static void SetY(Transform t, float y)
    {
        if (t is RectTransform rt)
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
    }
}
