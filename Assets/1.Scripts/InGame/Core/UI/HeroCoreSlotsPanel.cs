using TMPro;
using UnityEngine;

// (2026-12-19 사용자) 보급품 창 "내 각인" 4칸: wave 10·20·30·40에 받은 각인이 칸마다 따로 (ItemManager.SUPPLY_WAVES 순서)
//   칸 = 씬에 만든 HeroCoreSlotView 4개 (slots[0] = wave 10 …). 아직 안 받은 칸 = "wave N에 획득", 지금 고르는 칸 = 강조(HeroCoreSlotView.currentObj)
//   만들기 = Tools/InGame/Add HeroCore Panel To Supply Canvas, 모양 후보 = Tools/UI/UI Picker "보급품 창 · 내 각인" (HeroCoreSlotsPanelCandidates)
public class HeroCoreSlotsPanel : MonoBehaviour
{
    public TMP_Text countText;      // "2 / 4" (비워도 됨)
    public HeroCoreSlotView[] slots; // wave 순서

    // (2026-12-19 사용자) 칸 누름 → 보급품 창 설명 창(CoreCanvas.OnClickItemInfo)
    public void Bind(CoreCanvas canvas)
    {
        foreach (HeroCoreSlotView v in slots ?? new HeroCoreSlotView[0])
            if (v != null && v.button != null)
            {
                HeroCoreSlotView view = v;
                v.button.onClick.AddListener(() => canvas.OnClickItemInfo(view.Data));
            }
    }

    public void Refresh(ItemSupply supply)
    {
        int current = supply != null ? supply.CurrentSupplyWave : 0;
        Show(w => supply?.GetHeroCoreOfWave(w)?.Data, current);
    }

    // 미리보기(UI Picker)에서도 씀. dataOfWave = 그 wave에 받은 각인 카드 (없으면 null)
    public void Show(System.Func<int, ItemData> dataOfWave, int currentWave)
    {
        int[] waves = ItemManager.SUPPLY_WAVES;
        if (slots == null || slots.Length == 0)
        {
            Debug.LogWarning("[HeroCoreSlotsPanel] slots 연결 없음 → Tools/InGame/Add HeroCore Panel To Supply Canvas");
            return;
        }
        int have = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null)
                continue;
            bool on = i < waves.Length;
            if (slots[i].gameObject.activeSelf != on)
                slots[i].gameObject.SetActive(on);
            if (!on)
                continue;
            ItemData data = dataOfWave?.Invoke(waves[i]);
            if (data != null)
                have++;
            slots[i].Set(waves[i], data, waves[i] == currentWave);
        }
        if (countText != null)
            countText.text = $"{have} / {Mathf.Min(slots.Length, waves.Length)}";
    }
}
