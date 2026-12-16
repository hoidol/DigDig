using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-15 사용자) 상점 보유 아이템 설명 창: 보유 칸을 누르면 바로 버리기 팝업 대신 이 창이 열림
//   썸네일 · 등급 · 이름 · [버리기] 버튼(설명 칸 위) · 설명 칸. 바깥(dim)·X 누르면 닫힘
//   [버리기] → ItemShopCanvas.OnClickDiscard (확인 팝업 → 버림)
//   ItemShopCanvas 루트의 자식(맨 뒤, 꺼 둠), ItemShopCanvas.ownedInfo에 연결
//   모양 후보 = Tools/UI/UI Picker "상점 보유 아이템 설명 (ItemShopOwnedInfo)" (ItemShopOwnedInfoCandidates)
// (2026-12-15 사용자) 합성 정보: 등급마다 보이는 칸이 다름 (칸 순서는 프리팹 세로 레이아웃 = 이름·썸네일 → 재료 → 설명 → 만들 수 있는 것)
//   일반 = 설명 + [이 아이템으로 만들 수 있는 아이템]
//   레어 = [이 아이템을 만들기 위한 아이템들(재료)] + 설명 + [만들 수 있는 아이템]
//   에픽(최종) = 설명만
//   목록 칸(ItemInfoCell)을 누르면 그 아이템 정보로 바뀜, [뒤로] = 이전 아이템. [버리기]는 처음 연 보유 아이템을 볼 때만
//   목록이 비면 그 칸 묶음을 숨김. 보유 중인 아이템 칸 = 체크 표시 (재료가 같은 아이템 여러 개면 가진 개수만큼)
// (2026-12-15 사용자) 진열(판매 중) 카드를 눌러도 이 창이 열림 (OpenOffer, [버리기] 없음)
//   [만들 수 있는 아이템] 칸 아래 = 그 아이템의 재료 작은 그림 + 보유 체크 (ItemInfoCell.SetMaterials)
public class ItemShopOwnedInfo : MonoBehaviour
{
    public Image thumImage;
    public Image gradeImage;      // 등급 색 (테두리 등, 비워도 됨)
    public TMP_Text gradeText;    // 비워도 됨
    public TMP_Text nameText;
    public TMP_Text descText;
    public Button discardButton;
    public Button closeButton;    // 비워도 됨
    public Button dimButton;      // 바깥 누르면 닫힘 (비워도 됨)

    [Header("합성 정보 (2026-12-15)")]
    public GameObject recipeGroup;      // [이 아이템을 만들기 위한 아이템들] 묶음 (제목 + 목록), 레어·에픽·레전드
    public Transform recipeContainer;
    public GameObject craftGroup;       // [이 아이템으로 만들 수 있는 아이템] 묶음, 일반·레어·에픽
    public Transform craftContainer;
    public ItemInfoCell cellTemplate;   // 목록 칸 템플릿 (꺼 둠, 복사해서 씀)
    public Button backButton;           // 목록으로 넘어간 뒤 이전 아이템으로 (비워도 됨)

    ItemShopCanvas owner;
    ItemData item;      // 보유 칸의 아이템 (버리기 대상)
    ItemData shown;     // 지금 보이는 아이템
    bool fromOffer;     // 진열 카드로 열었으면 true ([버리기] 없음)
    readonly Stack<ItemData> history = new Stack<ItemData>();
    readonly List<ItemInfoCell> recipeCells = new List<ItemInfoCell>();
    readonly List<ItemInfoCell> craftCells = new List<ItemInfoCell>();

    public int SlotIndex { get; private set; } = -1;
    public ItemData Item => item;
    public ItemData Shown => shown;
    public bool IsOpen => gameObject.activeSelf;

    public void Bind(ItemShopCanvas owner)
    {
        this.owner = owner;
        if (discardButton != null)
            discardButton.onClick.AddListener(() => this.owner.OnClickDiscard(SlotIndex, item));
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
        if (dimButton != null)
            dimButton.onClick.AddListener(Close);
        if (backButton != null)
            backButton.onClick.AddListener(Back);
        if (cellTemplate != null)
            cellTemplate.gameObject.SetActive(false);
        else
            Debug.LogWarning("[ItemShopOwnedInfo] cellTemplate 연결 없음 → 재료·만들 수 있는 아이템 목록 안 보임 (UI Picker '상점 보유 아이템 설명' [씬에 적용])");
    }

    public void Open(int slotIndex, ItemData item)
    {
        SlotIndex = slotIndex;
        this.item = item;
        fromOffer = false;
        history.Clear();
        Set(item);
        gameObject.SetActive(true);
    }

    // (2026-12-15 사용자) 진열(판매 중) 아이템 설명 — 버리기 없음
    public void OpenOffer(ItemData item)
    {
        SlotIndex = -1;
        this.item = null;
        fromOffer = true;
        history.Clear();
        Set(item);
        gameObject.SetActive(true);
    }

    // 미리보기에서도 씀
    public void Set(ItemData item)
    {
        shown = item;
        if (item == null)
            return;
        if (thumImage != null)
        {
            thumImage.sprite = item.icon;
            thumImage.enabled = item.icon != null;
        }
        Color gradeColor = ItemManager.GetGradeColor(item.grade);
        if (gradeImage != null)
            gradeImage.color = gradeColor;
        if (gradeText != null)
        {
            gradeText.text = ItemManager.GetGradeName(item.grade);
            gradeText.color = gradeColor;
        }
        if (nameText != null)
            nameText.text = item.Name;
        if (descText != null)
            descText.text = item.Description;

        // 버리기 = 처음 연 보유 아이템일 때만 (미리보기 = this.item 없음 → 보임)
        if (discardButton != null)
            discardButton.gameObject.SetActive(!fromOffer && (this.item == null || item == this.item));
        if (backButton != null)
            backButton.gameObject.SetActive(history.Count > 0);

        // (2026-12-16) 4등급: 재료 = 에픽·레전드 (레어는 뽑기로만 → 재료 목록 없음), 만들 수 있는 것 = 레전드 빼고 (지금 용사가 얻을 수 있는 결과만)
        List<ItemData> recipe = item.grade >= ItemGrade.Epic ? ItemManager.GetRecipe(item) : new List<ItemData>();
        List<ItemData> craft = item.grade != ItemGrade.Legend ? ItemManager.GetCraftableFrom(item) : new List<ItemData>();
        HeroSlimeAbility hero = Slime.Instance != null ? Slime.Instance.abilityInventory?.Get<HeroSlimeAbility>() : null;
        craft.RemoveAll(c => c == null || !c.CanAppearFor(hero));
        SetLists(recipe, craft, OwnedCounts());
    }

    // UI Picker 미리보기 전용: 레시피 데이터 없이 목록을 직접 채움
    public void SetPreview(ItemData item, List<ItemData> recipe, List<ItemData> craft, Dictionary<string, int> owned)
    {
        Set(item);
        SetLists(recipe, craft, owned);
    }

    void SetLists(List<ItemData> recipe, List<ItemData> craft, Dictionary<string, int> owned)
    {
        Fill(recipeGroup, recipeContainer, recipeCells, recipe, owned, consume: true);
        Fill(craftGroup, craftContainer, craftCells, craft, owned, consume: false);
    }

    // 목록 칸 채우기 (모자라면 템플릿 복사, 남으면 끔). consume = 재료처럼 같은 아이템이 여러 칸이면 가진 개수만큼만 체크
    void Fill(GameObject group, Transform container, List<ItemInfoCell> cells, List<ItemData> list, Dictionary<string, int> owned, bool consume)
    {
        if (group != null)
            group.SetActive(list.Count > 0);
        if (container == null || cellTemplate == null)
            return;
        var left = consume ? new Dictionary<string, int>(owned) : owned;
        for (int i = 0; i < list.Count; i++)
        {
            if (i >= cells.Count)
            {
                ItemInfoCell c = Instantiate(cellTemplate, container, false);
                c.name = $"Cell_{i}";
                cells.Add(c);
            }
            ItemData d = list[i];
            bool has = left.TryGetValue(d.key, out int n) && n > 0;
            if (has && consume)
                left[d.key] = n - 1;
            cells[i].gameObject.SetActive(true);
            cells[i].Set(d, has, ShowLinked);
            cells[i].SetMaterials(consume ? null : ItemManager.GetRecipe(d), owned); // [만들 수 있는 아이템] 칸만 재료 줄
        }
        for (int i = list.Count; i < cells.Count; i++)
            cells[i].gameObject.SetActive(false);
    }

    // 지금 보유 중인 아이템 Key → 개수 (게임 밖 미리보기면 비어 있음)
    static Dictionary<string, int> OwnedCounts()
    {
        var counts = new Dictionary<string, int>();
        ItemShop shop = Slime.Instance != null ? Slime.Instance.itemShop : null;
        if (shop == null)
            return counts;
        foreach (Item it in shop.Owned)
        {
            if (it?.Data == null)
                continue;
            counts.TryGetValue(it.Data.key, out int n);
            counts[it.Data.key] = n + 1;
        }
        return counts;
    }

    // 목록 칸 누름 → 그 아이템 정보로 (지금 아이템은 [뒤로]용으로 기억)
    void ShowLinked(ItemData target)
    {
        if (target == null || target == shown)
            return;
        SoundManager.Play(SFXType.Click);
        history.Push(shown);
        Set(target);
    }

    public void Back()
    {
        if (history.Count == 0)
            return;
        SoundManager.Play(SFXType.Click);
        Set(history.Pop());
    }

    public void Close()
    {
        SlotIndex = -1;
        item = null;
        shown = null;
        fromOffer = false;
        history.Clear();
        gameObject.SetActive(false);
    }
}
