using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) wave 중 HUD 아이템 줄: 보유 아이템 아이콘 + 발동 상태 + 쿨타임
//   씬 = BottomGameCanvas/Panel/ItemStatusBar (메뉴 Tools/Hero/Add Item Status Bar To Scene, 모양·위치는 씬에서 직접 수정)
//   (2026-12-16 사용자) HeroSkillHud 안에 두면 HUD 자동 정렬(레이아웃)이 위치를 바꿔서 → HUD 밖(Panel 아래, 화면 아래 기준)으로
//     대신 HUD가 꺼질 때(브레이크타임·칸 선택) 칸도 숨김 = followHeroSkillHud (예전엔 HUD 자식이라 같이 꺼졌음)
//   - 칸 = slotTemplate(꺼 둠)을 보유 수만큼 복사 (칸 순서 = 보유 순서, 2026-12-17 칸 수 제한 없음 → 보유가 늘면 그때 더 복사)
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
    [Tooltip("켜면 HeroSkillHud가 꺼져 있을 때(브레이크타임·칸 선택 중) 칸을 숨김. breaktimeOnly 복사본엔 안 씀")]
    public bool followHeroSkillHud = true;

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
            Debug.LogWarning("[ItemStatusBar] slotTemplate 연결 안 됨 → 메뉴 Tools/Hero/Add Item Status Bar To Scene");
            enabled = false;
            return;
        }
        slotTemplate.gameObject.SetActive(false);
        EnsureSlots(ItemManager.UI_SLOT_COUNT);
    }

    void EnsureSlots(int count)
    {
        while (slots.Count < count)
        {
            ItemStatusSlot s = Instantiate(slotTemplate, slotTemplate.transform.parent);
            s.name = $"ItemSlot{slots.Count}";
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
        else if (!breaktimeOnly && followHeroSkillHud)
        {
            HeroSkillHud hud = GameBottomUI.Instance != null ? GameBottomUI.Instance.heroSkillHud : null;
            if (hud != null && !hud.gameObject.activeInHierarchy)
                shop = null; // HUD가 꺼짐 → 같이 숨김
        }
        if (shop != null)
            EnsureSlots(shop.OwnedCount);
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

    // (2026-12-17 사용자) 마우스를 올리면 보이고 내리면 닫힘 (눌러서 고정한 건 유지)
    public void OnSlotHover(ItemStatusSlot slot, bool enter)
    {
        if (tooltip == null || slot == null)
            return;
        if (enter)
            tooltip.Hover(slot);
        else
            tooltip.Unhover(slot);
    }
}
