using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 인게임 상점 창 → (2026-12-16 사용자) 아이템 보급 창 (ItemSupplySystem)
//   보급 적을 잡으면 브레이크 시작에 자동으로 열림 / 하단 버튼으로도 열기 (보급이 없으면 보유 아이템만), wave가 시작되면 닫힘
//   위 = 제목 · 보유 다이스 코인(goldText 칸) / 가운데 = 보급 카드 3장(가로, ItemShopCard, [선택] = 무료) + 다시 뽑기 버튼(다이스 코인)
//   (2026-12-18 사용자) 아래 보유 아이템 칸 다시 넣음 (최대 ItemManager.MAX_SLOTS 5개, 메뉴 Tools/InGame/Add Owned Items To Loot Canvas)
//   ~~(2026-12-17 사용자) 보유 아이템 영역 없음 = 고를 아이템만~~
//   (이전) 아래 = 보유 아이템 칸(ItemShopSlot, 누르면 설명 창 ownedInfo → [버리기])
//     (2026-12-17 사용자) 칸 수 제한 없음: 보유가 칸보다 많으면 마지막 칸을 복사 (칸 부모 = 줄바꿈 Grid), 보유 수 = ownedCountText
//   (2026-12-17 사용자) 카드 합성 표시 = ItemShop.GetMergePreview (최종 결과·같이 쓰이는 보유 재료·연쇄), 모양 = UI Picker "전리품 카드 합성 표시"
//   골드 그림 → 다이스 그림, 카드 가격 칸 끄기 = 메뉴 Tools/InGame/Convert Item Shop To Supply (열린 InGame 씬)
//   모양 후보 = Tools/UI/UI Picker "인게임 상점 (LootCanvas)" (LootCanvasCandidates)
//   규칙 = ItemShop (Slime.itemShop) · 데이터 = ItemManager / ItemData.csv
//   (2026-12-16 사용자) 제목 = "전리품". (2026-12-18 사용자) 다시 뽑기 = 전리품마다 1번: 멀티 = 다이스 코인 · 싱글 = 광고 → 쓰면 숨김
//     버튼 안: refreshDiceGroup(다이스 그림 + 가격) / refreshAdGroup(광고 그림) 중 하나만 켜짐
//   (2026-12-18 사용자) 멀티 = wave 중에 열림 (게임은 안 멈춤, wave 시작에 닫히지 않음), 닫기 = 포기 확인 없이 그냥 닫힘 (보급은 남음)
//     → 하단 [전리품] 버튼(LootReopenButton)으로 다시 열기
public class LootCanvas : CanvasUI<LootCanvas>
{
    public TMP_Text goldText;         // (2026-12-16) 보유 다이스 코인 표시 (필드 이름은 씬 연결 때문에 그대로) · (2026-12-16 사용자) GoldPanel 뺌 → 비움
    public TMP_Text ownedCountText;   // 보유 수 "3" (비워도 됨)
    public ItemShopCard[] cards;
    public ItemShopSlot[] slots;
    public Button refreshButton;
    public TMP_Text refreshPriceText;
    public GameObject refreshDiceGroup; // (2026-12-16) 다이스 코인 단계 표시 (비워도 됨)
    public GameObject refreshAdGroup;   // (2026-12-16) 광고 단계 표시 (비워도 됨)
    public Button closeButton;
    public Button dimButton;          // (2026-12-16 사용자) 바깥을 눌러도 안 닫힘 (닫기 버튼으로만). 연결은 남겨 둠
    public ItemShopOwnedInfo ownedInfo; // (2026-12-15 사용자) 보유 아이템 설명 창 (UI Picker "상점 보유 아이템 설명")
    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);

    bool subscribed;
    bool waitingAd;
    int baseSlotCount; // 씬에 만들어 둔 칸 수 = 빈 칸도 보이는 수 (넘으면 복사한 칸은 아이템이 있을 때만)

    void Awake()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(OnClickClose);
        if (refreshButton != null)
            refreshButton.onClick.AddListener(OnClickRefresh);
        for (int i = 0; i < (cards?.Length ?? 0); i++)
            if (cards[i] != null)
                cards[i].Bind(this, i);
        for (int i = 0; i < (slots?.Length ?? 0); i++)
            if (slots[i] != null)
                slots[i].Bind(this, i);
        baseSlotCount = slots?.Length ?? 0;
        if (cards == null || cards.Length == 0)
            Debug.LogWarning("[LootCanvas] cards 연결 없음");
        if (ownedInfo != null)
        {
            ownedInfo.Bind(this);
            ownedInfo.gameObject.SetActive(false);
        }
        else
            Debug.LogWarning("[LootCanvas] ownedInfo 연결 없음 → Tools/UI/UI Picker '상점 보유 아이템 설명' [씬에 적용]");
        GameEventBus.Subscribe<ItemShopChangedEvent>(OnShopChanged);
        GameEventBus.Subscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        subscribed = true;
    }

    void OnDestroy()
    {
        if (!subscribed)
            return;
        GameEventBus.Unsubscribe<ItemShopChangedEvent>(OnShopChanged);
        GameEventBus.Unsubscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
    }

    static ItemShop Shop => Slime.Instance != null ? Slime.Instance.itemShop : null;

    public override void OpenCanvas(Action closeCallback = null)
    {
        if (GameManager.Instance != null && !ItemSupplySystem.CanUseNow) // 싱글 = 브레이크타임, 멀티 = 게임 중
            return;
        base.OpenCanvas(closeCallback);
        if (ownedInfo != null && ownedInfo.IsOpen)
            ownedInfo.Close();
        Shop?.EnsureLineup();
        Refresh();
    }

    void OnShopChanged(ItemShopChangedEvent e) { if (gameObject.activeInHierarchy) Refresh(); }
    void OnDiceCoin(DiceCoinEvent e) { if (gameObject.activeInHierarchy) Refresh(); }
    void OnWaveStart(WaveStartEvent e) { if (gameObject.activeSelf && !MultiGame.IsRuleActive) CloseCanvas(); } // 멀티는 wave 중에 쓰는 창

    public void Refresh()
    {
        ItemShop shop = Shop;
        if (shop == null)
            return;
        int dice = Slime.Instance.diceCoin;
        int ownedCount = shop.OwnedCount;
        if (goldText != null)
            goldText.text = dice.ToString();
        if (ownedCountText != null)
            ownedCountText.text = $"{ownedCount}/{ItemManager.MAX_SLOTS}"; // (2026-12-18 사용자) 보유 최대 5개
        for (int i = 0; i < (cards?.Length ?? 0); i++)
        {
            if (cards[i] == null)
                continue;
            ItemShop.Offer offer = i < shop.Offers.Count ? shop.Offers[i] : null;
            cards[i].Set(offer, shop.GetMergePreview(offer?.item)); // 보급이 없으면 카드 숨김 · 고르면 합성되는 아이템
        }
        EnsureSlots(ownedCount);
        for (int i = 0; i < (slots?.Length ?? 0); i++)
        {
            if (slots[i] == null)
                continue;
            bool show = i < Mathf.Max(ownedCount, baseSlotCount); // 씬에 만든 칸까지는 빈 칸도 보임
            if (slots[i].gameObject.activeSelf != show)
                slots[i].gameObject.SetActive(show);
            slots[i].Set(shop.GetOwned(i));
        }
        // 설명 창의 아이템이 없어졌으면 닫음
        if (ownedInfo != null && ownedInfo.IsOpen && shop.GetOwned(ownedInfo.SlotIndex) != ownedInfo.Item)
            ownedInfo.Close();
        ItemShop.RerollMode mode = shop.CurrentRerollMode;
        if (refreshButton != null)
        {
            refreshButton.gameObject.SetActive(mode != ItemShop.RerollMode.None);
            refreshButton.interactable = !waitingAd;
        }
        if (refreshDiceGroup != null)
            refreshDiceGroup.SetActive(mode == ItemShop.RerollMode.DiceCoin);
        if (refreshAdGroup != null)
            refreshAdGroup.SetActive(mode == ItemShop.RerollMode.Ad);
        if (refreshPriceText != null)
        {
            refreshPriceText.text = shop.RefreshCost.ToString();
            refreshPriceText.color = dice >= shop.RefreshCost ? priceColor : priceNotEnoughColor;
        }
    }

    // 보유 수만큼 칸 확보 (마지막 칸 복사, 같은 부모 = Grid가 줄을 바꿈)
    void EnsureSlots(int count)
    {
        if (slots == null || slots.Length == 0 || slots[slots.Length - 1] == null || slots.Length >= count)
            return;
        int old = slots.Length;
        ItemShopSlot template = slots[old - 1];
        System.Array.Resize(ref slots, count);
        for (int i = old; i < count; i++)
        {
            slots[i] = Instantiate(template, template.transform.parent);
            slots[i].name = $"ItemShopSlot ({i})";
            slots[i].button?.onClick.RemoveAllListeners();
            slots[i].Bind(this, i);
        }
    }

    // (2026-12-16 사용자) 닫기 버튼으로만 닫힘. 고를 전리품이 남았으면 "전리품을 포기하시겠습니까?" → [예] 포기하고 닫기
    public void OnClickClose()
    {
        ItemShop shop = Shop;
        if (shop == null || !shop.HasSupply || MultiGame.IsRuleActive) // (2026-12-18 사용자) 멀티 = 그냥 닫힘, 하단 [전리품] 버튼으로 다시 열기
        {
            CloseCanvas();
            return;
        }
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Loot_GiveUpTitle"),
            TranslateManager.GetText("Loot_GiveUpBody").Replace("\\n", "\n"), yes =>
            {
                if (!yes || this == null || !gameObject.activeSelf)
                    return;
                Shop?.GiveUpSupply();
                CloseCanvas();
            });
    }

    const float CLOSE_AFTER_PICK = 0.6f; // 마지막 보급을 고르면 합성·칸 변화를 잠깐 보여 주고 닫힘

    // (2026-12-16) [선택] = 무료 (2026-12-17 칸 제한 없음)
    public void OnClickBuy(int index)
    {
        ItemShop shop = Shop;
        if (shop == null)
            return;
        ItemData picked = index < shop.Offers.Count ? shop.Offers[index].item : null;
        switch (shop.TryPick(index))
        {
            case ItemShop.PickResult.Ok:
                SoundManager.Play(SFXType.PurchaseComplete);
                if (picked != null && shop.LastMerged == null)
                    ToastCanvas.Toast(string.Format(TranslateManager.GetText("ItemSupply_Got"),
                        $"<color=#{ColorUtility.ToHtmlStringRGB(ItemManager.GetGradeColor(picked.grade))}>{picked.Name}</color>"));
                if (shop.HasSupply)
                {
                    for (int i = 0; i < (cards?.Length ?? 0); i++)
                        if (cards[i] != null && cards[i].gameObject.activeSelf)
                            cards[i].PlayRefresh(i * 0.06f);
                }
                else
                    DOVirtual.DelayedCall(CLOSE_AFTER_PICK, () => { if (this != null && gameObject.activeSelf && !Shop.HasSupply) CloseCanvas(); }, true).SetLink(gameObject);
                break;
            case ItemShop.PickResult.Full: // (2026-12-18 사용자) 칸이 꽉 참 → 아래 보유 칸을 눌러 버린 뒤 고름
                ToastCanvas.Toast(TranslateManager.GetText("ItemShop_Full"));
                break;
        }
    }

    public void OnClickRefresh()
    {
        ItemShop shop = Shop;
        if (shop == null || waitingAd)
            return;
        // (2026-12-16 사용자) 광고 단계: 광고를 다 보면 다시 뽑기
        if (shop.CurrentRerollMode == ItemShop.RerollMode.Ad)
        {
            waitingAd = true;
            Refresh();
            AdManager.Show("item_loot_reroll", AdType.RA, async success =>
            {
                await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
                waitingAd = false;
                if (this == null)
                    return;
                if (success && Shop != null && Shop.RefreshByAd() == ItemShop.RefreshResult.Ok)
                    PlayRefreshed();
                if (gameObject.activeInHierarchy)
                    Refresh();
            });
            return;
        }
        switch (shop.TryRefresh())
        {
            case ItemShop.RefreshResult.Ok:
                PlayRefreshed();
                if (shop.LastRefreshFree)
                    ToastCanvas.Toast(TranslateManager.GetText("ItemShop_FreeRefresh")); // (2026-12-14) 도박꾼
                break;
            case ItemShop.RefreshResult.NotEnoughDiceCoin:
                SoundManager.Play(SFXType.Fail_NotEnough);
                ToastCanvas.Toast(TranslateManager.GetText("ItemSupply_NotEnoughDiceCoin"));
                break;
        }
    }

    void PlayRefreshed()
    {
        SoundManager.Play(SFXType.CardFlip);
        for (int i = 0; i < (cards?.Length ?? 0); i++)
            if (cards[i] != null && cards[i].gameObject.activeSelf)
                cards[i].PlayRefresh(i * 0.06f);
    }

    // (2026-12-15 사용자) 보유 아이템 누름 → 설명 창 (연결이 없으면 예전처럼 바로 버리기 확인)
    public void OnClickOwned(int index)
    {
        ItemData item = Shop?.GetOwned(index);
        if (item == null)
            return;
        SoundManager.Play(SFXType.Click);
        if (ownedInfo != null)
            ownedInfo.Open(index, item);
        else
            OnClickDiscard(index, item);
    }

    // (2026-12-15 사용자) 진열 카드 누름 → 설명 창 (판매 완료여도 보임, 버리기 없음)
    public void OnClickOfferInfo(int index)
    {
        ItemShop shop = Shop;
        if (shop == null || ownedInfo == null || index < 0 || index >= shop.Offers.Count)
            return;
        SoundManager.Play(SFXType.Click);
        ownedInfo.OpenOffer(shop.Offers[index].item);
    }

    // (2026-12-17 사용자) 카드 합성 공식의 아이콘(보유 재료·이 아이템·결과) 누름 → 그 아이템 설명 창 (버리기 없음)
    public void OnClickItemInfo(ItemData item)
    {
        if (item == null || ownedInfo == null)
            return;
        SoundManager.Play(SFXType.Click);
        ownedInfo.OpenOffer(item);
    }

    // 설명 창 [버리기] → 확인 팝업 → 버림
    public void OnClickDiscard(int index, ItemData item)
    {
        ItemShop shop = Shop;
        if (shop == null || item == null || shop.GetOwned(index) != item)
            return;
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("ItemShop_DiscardTitle"),
            string.Format(TranslateManager.GetText("ItemShop_DiscardBody"), item.Name).Replace("\\n", "\n"), yes =>
            {
                // 팝업 중 순서가 바뀌었을 수 있어 같은 아이템인지 다시 확인
                if (yes && shop.GetOwned(index) == item)
                {
                    shop.Discard(index);
                    if (ownedInfo != null && ownedInfo.IsOpen)
                        ownedInfo.Close();
                }
            });
    }
}
