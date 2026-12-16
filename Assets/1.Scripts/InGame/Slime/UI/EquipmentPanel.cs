using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) 장비 창: 브레이크타임 [장비] 버튼(BreaktimePanel/EquipmentButton) → 지금 장착한 아이템 3×2 칸 + 누른 칸의 자세한 정보
//   씬 = BottomGameCanvas/Panel/EquipmentPanel (꺼 둠, 메뉴 Tools/Hero/Add Equipment Panel To Scene, SingleGameUI·MultiGameUI)
//   모양·위치는 씬에서 직접 수정
//   - 싱글: wave가 시작되면 닫힘 (버튼도 브레이크타임 카드 창 안이라 wave 중엔 안 보임)
//   - 멀티: 브레이크타임이 없고 카드 창이 계속 보임 → wave 중에도 열 수 있음
//   - 칸 = 보유 칸 순서 (ItemShop.GetOwnedItem), 안 열린 칸 = 용사 Lv.N, 열면 첫 장비를 골라 둠
public class EquipmentPanel : MonoBehaviour
{
    public EquipmentSlot[] slots;
    public TMP_Text countText;   // "2/4" (비워도 됨)
    public Button closeButton;
    public Button dimButton;     // 바깥 눌러 닫기 (비워도 됨)

    [Header("자세한 정보")]
    public GameObject detailRoot;  // 고른 장비가 있을 때
    public GameObject hintObj;     // 고른 장비가 없을 때 ("장비를 누르면 …")
    public Image detailIcon;
    public Image detailFrame;      // 등급 색 (비워도 됨)
    public TMP_Text detailName;
    public TMP_Text detailGrade;   // 비워도 됨
    public TMP_Text detailDesc;
    public TMP_Text detailState;   // 발동 중 · 재사용 대기 · 현재 횟수 (비워도 됨)

    int selected = -1;
    bool bound;

    void Awake() => Bind();

    void Bind()
    {
        if (bound)
            return;
        bound = true;
        for (int i = 0; i < (slots?.Length ?? 0); i++)
        {
            int idx = i;
            if (slots[i] != null && slots[i].button != null)
                slots[i].button.onClick.AddListener(() => Select(idx));
        }
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
        if (dimButton != null)
            dimButton.onClick.AddListener(Close);
        if (slots == null || slots.Length == 0)
            Debug.LogWarning("[EquipmentPanel] slots 연결 안 됨 → 메뉴 Tools/Hero/Add Equipment Panel To Scene");
    }

    static ItemShop Shop => Slime.Instance != null ? Slime.Instance.itemShop : null;

    // 씬 버튼(EquipmentButton) onClick
    public void Open()
    {
        Bind();
        SoundManager.Play(SFXType.Click);
        selected = -1;
        ItemShop shop = Shop;
        for (int i = 0; shop != null && i < ItemManager.MAX_SLOT_COUNT; i++)
            if (shop.GetOwnedItem(i) != null)
            {
                selected = i;
                break;
            }
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        Refresh();
    }

    public void Close()
    {
        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    void Select(int idx)
    {
        SoundManager.Play(SFXType.Click);
        selected = idx;
        Refresh();
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (!MultiGame.IsRuleActive && gm != null && !gm.isBreakTime)
        {
            Close(); // wave 시작
            return;
        }
        Refresh(); // 상태(남은 횟수·쿨타임)가 계속 바뀜
    }

    void Refresh()
    {
        ItemShop shop = Shop;
        int maxOwned = shop != null ? shop.MaxOwnedCount : 0;
        if (countText != null)
            countText.text = shop != null ? $"{shop.OwnedCount}/{maxOwned}" : "";
        if (shop != null && shop.GetOwnedItem(selected) == null)
            selected = -1; // 버림·합성으로 없어짐
        for (int i = 0; i < (slots?.Length ?? 0); i++)
        {
            if (slots[i] == null)
                continue;
            bool show = i < ItemManager.MAX_SLOT_COUNT;
            if (slots[i].gameObject.activeSelf != show)
                slots[i].gameObject.SetActive(show);
            slots[i].Set(shop?.GetOwnedItem(i), i >= maxOwned, ItemManager.GetSlotUnlockLevel(i), i == selected);
        }
        RefreshDetail(shop?.GetOwnedItem(selected));
    }

    void RefreshDetail(Item item)
    {
        ItemData d = item != null ? item.Data : null;
        if (detailRoot != null && detailRoot.activeSelf != (d != null))
            detailRoot.SetActive(d != null);
        if (hintObj != null && hintObj.activeSelf != (d == null))
            hintObj.SetActive(d == null);
        if (d == null)
            return;
        Color gc = ItemManager.GetGradeColor(d.grade);
        if (detailIcon != null)
        {
            detailIcon.sprite = d.icon;
            detailIcon.enabled = d.icon != null;
        }
        if (detailFrame != null)
            detailFrame.color = gc;
        if (detailName != null)
            detailName.text = d.Name;
        if (detailGrade != null)
        {
            detailGrade.text = ItemManager.GetGradeName(d.grade);
            detailGrade.color = gc;
        }
        if (detailDesc != null)
            detailDesc.text = d.Description;
        if (detailState != null)
            detailState.text = StateText(item.GetStatus());
    }

    static string StateText(ItemStatus st)
    {
        if (st.IsActive && st.activeRemain > 0f)
            return string.Format(TranslateManager.GetText("Equip_StateActive"), Seconds(st.activeRemain));
        if (st.IsCooling && st.cooldownRemain > 0f)
            return string.Format(TranslateManager.GetText("Equip_StateCooldown"), Seconds(st.cooldownRemain));
        if (!string.IsNullOrEmpty(st.count))
            return string.Format(TranslateManager.GetText("Equip_StateCount"), st.count);
        return "";
    }

    static string Seconds(float t) => t < 10f ? t.ToString("0.0") : Mathf.CeilToInt(t).ToString();
}
