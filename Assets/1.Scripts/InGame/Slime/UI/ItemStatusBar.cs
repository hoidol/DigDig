using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) wave 중 HUD 아이템 줄: 보유 아이템 아이콘 + 발동 상태 + 쿨타임
//   씬 = HeroSkillHud/ItemStatusBar (메뉴 Tools/Hero/Add Item Status Bar To HeroSkillHud, 모양·위치는 씬에서 직접 수정)
//   - 칸 = slotTemplate(꺼 둠)을 보유 칸 수만큼 복사 (칸 순서 = 보유 칸 순서, 빈 칸은 숨김 → 레이아웃이 앞으로 당김)
//   - 발동 중(시간 버프·처치 창 등) = activeObject 켜짐 + activeFill(남은 비율) + 남은 초
//   - 쿨타임(다음 발동까지, 예: 맥박) = cooldownFill(어두운 덮개, 남은 비율) + 남은 초
//   - 남은 횟수·카운터(예: 방패 깨기 2회, 일곱 번째 일격 남은 타수) = countText
//   - 발동 순간(Item.Proc) = 칸이 통 커졌다 작아짐 (popScale·popDuration)
// (2026-12-16 사용자) 칸을 누르면 아이템 정보 말풍선(tooltip = 씬 BottomGameCanvas/Panel/ItemInfoTooltip), 다시 누르거나 다른 곳 = 닫힘
//   브레이크타임에도 보이게 = BreaktimePanel/ItemStatusBar 복사본(breaktimeOnly 켬, 메뉴 Tools/Hero/Add Breaktime Item Status Bar)
//     위치 후보 = UI Picker "브레이크타임 아이템 줄 위치" (BreaktimeLayoutCandidates)
public class ItemStatusBar : MonoBehaviour
{
    public ItemStatusSlot slotTemplate; // 꺼 둔 칸 하나 (같은 부모 아래 복사)
    public ItemStatusTooltip tooltip;   // 칸 누르면 정보 말풍선 (비우면 눌러도 아무 일 없음)
    [Tooltip("켜면 브레이크타임에만 칸을 보여줌 (멀티 카드 창처럼 wave 중에도 켜져 있는 곳에 둔 복사본용)")]
    public bool breaktimeOnly;

    [Header("발동 애니메이션")]
    public float popScale = 1.35f;
    public float popDuration = 0.28f;
    public float popMinInterval = 0.12f; // 너무 자주 터지는 아이템(타격마다)은 이 간격보다 자주 다시 안 튐

    readonly List<ItemStatusSlot> slots = new List<ItemStatusSlot>();

    void Awake()
    {
        if (tooltip == null)
            Debug.LogWarning($"[ItemStatusBar] {name}: tooltip 연결 안 됨 → 칸을 눌러도 정보가 안 뜸 (메뉴 Tools/Hero/Add Item Info Tooltip To Scene)");
        if (slotTemplate == null)
        {
            Debug.LogWarning("[ItemStatusBar] slotTemplate 연결 안 됨 → 메뉴 Tools/Hero/Add Item Status Bar To HeroSkillHud");
            enabled = false;
            return;
        }
        slotTemplate.gameObject.SetActive(false);
        for (int i = 0; i < ItemManager.MAX_SLOT_COUNT; i++)
        {
            ItemStatusSlot s = Instantiate(slotTemplate, slotTemplate.transform.parent);
            s.name = $"ItemSlot{i}";
            s.Owner = this;
            s.gameObject.SetActive(false);
            slots.Add(s);
        }
    }

    void Update()
    {
        ItemShop shop = Slime.Instance != null ? Slime.Instance.itemShop : null;
        if (breaktimeOnly && (GameManager.Instance == null || !GameManager.Instance.isBreakTime))
            shop = null; // wave 중엔 HUD 줄이 보여줌 → 이 줄은 비움
        for (int i = 0; i < slots.Count; i++)
        {
            Item item = shop?.GetOwnedItem(i);
            ItemStatusSlot s = slots[i];
            if (item == null || item.Data == null)
            {
                if (s.gameObject.activeSelf)
                    s.gameObject.SetActive(false);
                s.Bind(null);
                continue;
            }
            if (!s.gameObject.activeSelf)
                s.gameObject.SetActive(true);
            s.Bind(item);
            s.Refresh(this);
        }
    }

    void OnDisable()
    {
        if (tooltip == null)
            return;
        foreach (ItemStatusSlot s in slots)
            if (tooltip.IsOpenFor(s))
                tooltip.Close();
    }

    public void OnSlotClick(ItemStatusSlot slot)
    {
        if (tooltip == null || slot == null || slot.Item == null)
            return;
        SoundManager.Play(SFXType.Click);
        tooltip.Toggle(slot);
    }
}
