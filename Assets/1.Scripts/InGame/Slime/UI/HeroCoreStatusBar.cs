using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) wave 중 HUD 아이템 줄: 보유 아이템 아이콘 + 발동 상태 + 쿨타임
//   씬 = BottomGameCanvas/Panel/HeroCoreStatusBar (메뉴 Tools/Hero/Add Item Status Bar To Scene, 모양·위치는 씬에서 직접 수정)
//   (2026-12-21 사용자) 브레이크타임에도 보임 (HUD가 꺼져도), 칸 선택 중엔 숨김
//   (2026-12-16 사용자) HeroSkillHud 안에 두면 HUD 자동 정렬(레이아웃)이 위치를 바꿔서 → HUD 밖(Panel 아래, 화면 아래 기준)으로
//     대신 HUD가 꺼질 때(브레이크타임·칸 선택) 칸도 숨김 = followHeroSkillHud (예전엔 HUD 자식이라 같이 꺼졌음)
//   - 칸 = slotTemplate(꺼 둠)을 보유 수만큼 복사 (칸 순서 = 보유 순서, 2026-12-17 칸 수 제한 없음 → 보유가 늘면 그때 더 복사)
//   - 발동 중(시간 버프·처치 창 등) = activeObject 켜짐 + activeFill(남은 비율) + 남은 초
//   - 쿨타임(다음 발동까지, 예: 맥박) = cooldownFill(어두운 덮개, 남은 비율) + 남은 초
//   - 남은 횟수·카운터(예: 방패 깨기 2회, 일곱 번째 일격 남은 타수) = countText
//   - 발동 순간(Item.Proc) = 칸이 통 커졌다 작아짐 (popScale·popDuration)
// (2026-12-16 사용자) 칸을 누르면 아이템 정보 말풍선(tooltip = 씬 BottomGameCanvas/Panel/ItemInfoTooltip), 다시 누르거나 다른 곳 = 닫힘
//   브레이크타임에도 보이게 = BreaktimePanel/HeroCoreStatusBar 복사본(breaktimeOnly 켬, 메뉴 Tools/Hero/Add Breaktime Item Status Bar)
//     위치 후보 = UI Picker "브레이크타임 아이템 줄 위치" (BreaktimeLayoutCandidates)
// (2026-12-19 사용자) 각인 = 아이템과 같은 것 → 이름 ItemStatusBar → HeroCoreStatusBar (Slot·Tooltip도). 각인 칸 = ItemSupply.owned 그대로 (아이콘 = HeroCoreData.csv Icon)
//   씬 오브젝트 이름·후보 프리팹 경로(ItemStatusBar)는 그대로 둠 (빌더·UI Picker가 이름으로 찾음)
// (2026-12-20 사용자) 칸 1개만(singleSlot) = 슬라임 코어 칸: 아이콘 = 마지막으로 연 단계, 누르면 말풍선에 연 단계를 순서대로 (개방 → 연마 → 개화 → 초월)
//   어느 단계가 발동해도 칸이 튐
// (2026-12-22 사용자) 싱글 브레이크타임 = 레벨업 버튼(HeroExpBuyPanel)과 겹침 → moveInBreaktime 켜면 breaktimeAnchoredPosition으로 (SingleGameUI만 켬)
public class HeroCoreStatusBar : MonoBehaviour
{
    public HeroCoreStatusSlot slotTemplate; // 꺼 둔 칸 하나 (같은 부모 아래 복사)
    public HeroCoreStatusTooltip tooltip;   // 칸 누르면 정보 말풍선 (비우면 눌러도 아무 일 없음)
    [Tooltip("켜면 브레이크타임에만 칸을 보여줌 (멀티 카드 창처럼 wave 중에도 켜져 있는 곳에 둔 복사본용)")]
    public bool breaktimeOnly;
    [Tooltip("켜면 HeroSkillHud가 꺼져 있을 때(브레이크타임·칸 선택 중) 칸을 숨김. breaktimeOnly 복사본엔 안 씀")]
    public bool followHeroSkillHud = true;
    [Tooltip("(2026-12-20 사용자) 켜면 칸 1개만 (마지막 단계 아이콘), 말풍선에 연 단계를 모두 순서대로")]
    public bool singleSlot = true;
    [Tooltip("(2026-12-22 사용자) 켜면 브레이크타임에 칸 줄을 아래 위치로 옮김 (싱글 = 레벨업 버튼과 겹쳐서). wave 중엔 씬에 놓인 위치")]
    public bool moveInBreaktime;
    public Vector2 breaktimeAnchoredPosition = new Vector2(24f, 575f);

    [Header("발동 애니메이션")]
    public float popScale = 1.35f;
    public float popDuration = 0.28f;
    public float popMinInterval = 0.12f; // 너무 자주 터지는 아이템(타격마다)은 이 간격보다 자주 다시 안 튐

    readonly List<HeroCoreStatusSlot> slots = new List<HeroCoreStatusSlot>();
    Vector2 wavePosition;

    void Awake()
    {
        wavePosition = ((RectTransform)transform).anchoredPosition;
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
            HeroCoreStatusSlot s = Instantiate(slotTemplate, slotTemplate.transform.parent);
            s.name = $"ItemSlot{slots.Count}";
            s.Owner = this;
            s.gameObject.SetActive(false);
            slots.Add(s);
        }
    }

    void Update()
    {
        ItemSupply shop = Slime.Instance != null ? Slime.Instance.itemSupply : null;
        if (breaktimeOnly && (GameManager.Instance == null || !GameManager.Instance.isBreakTime))
            shop = null; // wave 중엔 HUD 줄이 보여줌 → 이 줄은 비움
        else if (!breaktimeOnly && followHeroSkillHud)
        {
            // (2026-12-21 사용자) 브레이크타임에도 보이게: 브레이크타임엔 HUD가 꺼져도 칸은 보임 (칸 선택 중엔 유닛 정보 자리라 숨김)
            bool breakTime = GameManager.Instance != null && GameManager.Instance.isBreakTime;
            HeroSkillHud hud = GameBottomUI.Instance != null ? GameBottomUI.Instance.heroSkillHud : null;
            if (BottomGameCanvas.TileSelected)
                shop = null;
            else if (!breakTime && hud != null && !hud.gameObject.activeInHierarchy)
                shop = null; // wave 중 HUD가 꺼짐 → 같이 숨김
        }
        if (moveInBreaktime)
        {
            bool inBreak = GameManager.Instance != null && GameManager.Instance.isBreakTime;
            ((RectTransform)transform).anchoredPosition = inBreak ? breaktimeAnchoredPosition : wavePosition;
        }
        Shop = shop;
        if (shop != null)
            EnsureSlots(singleSlot ? 1 : shop.OwnedCount);
        for (int i = 0; i < slots.Count; i++)
        {
            Item item = singleSlot ? (i == 0 && shop != null ? shop.GetOwnedItem(shop.OwnedCount - 1) : null) : shop?.GetOwnedItem(i);
            HeroCoreStatusSlot s = slots[i];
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

    // 지금 칸이 보여주는 보유 목록 (말풍선이 단계 목록을 만들 때)
    public ItemSupply Shop { get; private set; }

    // 칸이 튈 기준 발동 시각: 칸 1개면 보유 중 가장 최근 발동
    public float ProcTimeFor(Item item)
    {
        if (!singleSlot || Shop == null)
            return item != null ? item.LastProcTime : -999f;
        float t = -999f;
        for (int i = 0; i < Shop.OwnedCount; i++)
        {
            Item it = Shop.GetOwnedItem(i);
            if (it != null && it.LastProcTime > t)
                t = it.LastProcTime;
        }
        return t;
    }

    void OnDisable()
    {
        if (tooltip == null)
            return;
        foreach (HeroCoreStatusSlot s in slots)
            if (tooltip.IsOpenFor(s))
                tooltip.Close();
    }

    public void OnSlotClick(HeroCoreStatusSlot slot)
    {
        if (tooltip == null || slot == null || slot.Item == null)
            return;
        SoundManager.Play(SFXType.Click);
        tooltip.Toggle(slot);
    }

    // (2026-12-17 사용자) 마우스를 올리면 보이고 내리면 닫힘 (눌러서 고정한 건 유지)
    public void OnSlotHover(HeroCoreStatusSlot slot, bool enter)
    {
        if (tooltip == null || slot == null)
            return;
        if (enter)
            tooltip.Hover(slot);
        else
            tooltip.Unhover(slot);
    }
}
