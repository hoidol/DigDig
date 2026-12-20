using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) 보급품 창 아래 "내 보급품" 칸 하나: 지금까지 고른 아이템 능력이 전부 쌓인 것을 한눈에 자세히
//   줄 하나 = 아이템 종류 하나 (얻은 순서, ItemSupply.GetOwnedStacks): 아이콘 · 등급 · 이름 ×개수 · 설명
//   줄은 씬에 만든 rowTemplate 1개를 복사 (rowTemplate은 꺼 둠), content = 줄 부모 (세로 Layout + 스크롤)
//   보유가 없으면 emptyObj("아직 받은 보급품이 없어요") · countText = 총 개수
//   만들기 = Tools/InGame/Add Supply Owned Panel To Supply Canvas, 모양 후보 = Tools/UI/UI Picker "보급품 창 · 내 보급품" (CoreOwnedPanelCandidates)
public class CoreOwnedPanel : MonoBehaviour
{
    public TMP_Text countText;          // "3개" (비워도 됨)
    public RectTransform content;       // 줄 부모
    public CoreOwnedRow rowTemplate;  // 꺼 둔 줄 1개 (복사해서 씀)
    public GameObject emptyObj;         // 보유 없음 안내 (비워도 됨)
    public ScrollRect scroll;           // (비워도 됨) 새로 얻으면 맨 아래로

    readonly List<CoreOwnedRow> rows = new List<CoreOwnedRow>();
    int lastTotal = -1;

    public void Refresh(ItemSupply supply) =>
        Show(supply != null ? supply.GetOwnedStacks() : new List<(ItemData data, int count)>());

    // 미리보기(UI Picker)에서도 씀
    public void Show(List<(ItemData data, int count)> stacks)
    {
        int total = 0;
        foreach (var s in stacks)
            total += s.count;
        if (countText != null)
            countText.text = string.Format(TranslateManager.GetText("Supply_OwnedCount"), total);
        if (emptyObj != null && emptyObj.activeSelf != (stacks.Count == 0))
            emptyObj.SetActive(stacks.Count == 0);
        if (rowTemplate == null || content == null)
        {
            Debug.LogWarning("[CoreOwnedPanel] rowTemplate·content 연결 없음 → Tools/InGame/Add Supply Owned Panel To Supply Canvas");
            return;
        }
        if (rowTemplate.gameObject.activeSelf)
            rowTemplate.gameObject.SetActive(false);
        while (rows.Count < stacks.Count)
        {
            CoreOwnedRow r = Instantiate(rowTemplate, content);
            r.name = $"Row ({rows.Count})";
            rows.Add(r);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            bool on = i < stacks.Count;
            if (rows[i].gameObject.activeSelf != on)
                rows[i].gameObject.SetActive(on);
            if (on)
                rows[i].Set(stacks[i].data, stacks[i].count);
        }
        if (scroll != null && lastTotal >= 0 && total > lastTotal)
        {
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f; // 새로 얻은 아이템(맨 아래)이 보이게
        }
        lastTotal = total;
    }
}
