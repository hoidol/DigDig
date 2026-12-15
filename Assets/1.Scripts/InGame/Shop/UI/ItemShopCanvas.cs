using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 인게임 상점 창 (브레이크타임에 하단 상점 버튼 → 열기, wave가 시작되면 닫힘)
//   위 = 제목 · 보유 골드 / 가운데 = 진열 카드 3장(가로, ItemShopCard) + 갱신 버튼(가격) + 등급 확률 / 아래 = 보유 아이템 6칸(ItemShopSlot, 누르면 설명 창 ownedInfo → [버리기], 안 열린 칸 = 용사 Lv.N)
//   모양 후보 = Tools/UI/UI Picker "인게임 상점 (ItemShopCanvas)" (ItemShopCanvasCandidates)
//   규칙 = ItemShop (Slime.itemShop) · 데이터 = ItemManager / ItemData.csv
public class ItemShopCanvas : CanvasUI<ItemShopCanvas>
{
    public TMP_Text goldText;
    public TMP_Text ownedCountText;   // "1/2" (비워도 됨)
    public ItemShopCard[] cards;
    public ItemShopSlot[] slots;
    public Button refreshButton;
    public TMP_Text refreshPriceText;
    public Button closeButton;
    public Button dimButton;          // 바깥 누르면 닫힘 (비워도 됨)
    public ItemShopOwnedInfo ownedInfo; // (2026-12-15 사용자) 보유 아이템 설명 창 (UI Picker "상점 보유 아이템 설명")
    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);

    bool subscribed;

    void Awake()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseCanvas);
        if (dimButton != null)
            dimButton.onClick.AddListener(CloseCanvas);
        if (refreshButton != null)
            refreshButton.onClick.AddListener(OnClickRefresh);
        for (int i = 0; i < (cards?.Length ?? 0); i++)
            if (cards[i] != null)
                cards[i].Bind(this, i);
        for (int i = 0; i < (slots?.Length ?? 0); i++)
            if (slots[i] != null)
                slots[i].Bind(this, i);
        if (ownedInfo != null)
        {
            ownedInfo.Bind(this);
            ownedInfo.gameObject.SetActive(false);
        }
        else
            Debug.LogWarning("[ItemShopCanvas] ownedInfo 연결 없음 → Tools/UI/UI Picker '상점 보유 아이템 설명' [씬에 적용]");
        GameEventBus.Subscribe<ItemShopChangedEvent>(OnShopChanged);
        GameEventBus.Subscribe<CoinEvent>(OnCoin);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        subscribed = true;
    }

    void OnDestroy()
    {
        if (!subscribed)
            return;
        GameEventBus.Unsubscribe<ItemShopChangedEvent>(OnShopChanged);
        GameEventBus.Unsubscribe<CoinEvent>(OnCoin);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
    }

    static ItemShop Shop => Slime.Instance != null ? Slime.Instance.itemShop : null;

    public override void OpenCanvas(Action closeCallback = null)
    {
        if (GameManager.Instance != null && !GameManager.Instance.isBreakTime)
            return;
        base.OpenCanvas(closeCallback);
        if (ownedInfo != null && ownedInfo.IsOpen)
            ownedInfo.Close();
        Shop?.EnsureLineup();
        Refresh();
    }

    void OnShopChanged(ItemShopChangedEvent e) { if (gameObject.activeInHierarchy) Refresh(); }
    void OnCoin(CoinEvent e) { if (gameObject.activeInHierarchy) Refresh(); }
    void OnWaveStart(WaveStartEvent e) { if (gameObject.activeSelf) CloseCanvas(); }

    public void Refresh()
    {
        ItemShop shop = Shop;
        if (shop == null)
            return;
        int gold = Slime.Instance.coin;
        int maxOwned = shop.MaxOwnedCount;
        if (goldText != null)
            goldText.text = gold.ToString();
        if (ownedCountText != null)
            ownedCountText.text = $"{shop.OwnedCount}/{maxOwned}";
        for (int i = 0; i < (cards?.Length ?? 0); i++)
        {
            if (cards[i] == null)
                continue;
            ItemShop.Offer offer = i < shop.Offers.Count ? shop.Offers[i] : null;
            cards[i].Set(offer, offer != null && gold >= offer.item.price);
        }
        for (int i = 0; i < (slots?.Length ?? 0); i++)
        {
            if (slots[i] == null)
                continue;
            slots[i].gameObject.SetActive(i < ItemManager.MAX_SLOT_COUNT);
            slots[i].Set(shop.GetOwned(i), i >= maxOwned, ItemManager.GetSlotUnlockLevel(i));
        }
        // 설명 창의 아이템이 없어졌으면 닫음
        if (ownedInfo != null && ownedInfo.IsOpen && shop.GetOwned(ownedInfo.SlotIndex) != ownedInfo.Item)
            ownedInfo.Close();
        if (refreshPriceText != null)
        {
            refreshPriceText.text = shop.RefreshCost.ToString();
            refreshPriceText.color = gold >= shop.RefreshCost ? priceColor : priceNotEnoughColor;
        }
    }

    // 구매 확인 순서 (사용자): ① 골드 → ② 보유 칸이 꽉 찼는지
    public void OnClickBuy(int index)
    {
        ItemShop shop = Shop;
        if (shop == null)
            return;
        switch (shop.TryBuy(index))
        {
            case ItemShop.BuyResult.Ok:
                SoundManager.Play(SFXType.PurchaseComplete);
                if (cards != null && index < cards.Length && cards[index] != null)
                    cards[index].PlayBought();
                break;
            case ItemShop.BuyResult.NotEnoughGold:
                NotEnoughGold();
                break;
            case ItemShop.BuyResult.Full:
                SoundManager.Play(SFXType.Fail_NotEnough);
                ToastCanvas.Toast(TranslateManager.GetText("ItemShop_Full"));
                break;
        }
    }

    public void OnClickRefresh()
    {
        ItemShop shop = Shop;
        if (shop == null)
            return;
        switch (shop.TryRefresh())
        {
            case ItemShop.RefreshResult.Ok:
                SoundManager.Play(SFXType.CardFlip);
                for (int i = 0; i < (cards?.Length ?? 0); i++)
                    if (cards[i] != null && cards[i].gameObject.activeSelf)
                        cards[i].PlayRefresh(i * 0.06f);
                if (shop.LastRefreshFree)
                    ToastCanvas.Toast(TranslateManager.GetText("ItemShop_FreeRefresh")); // (2026-12-14) 도박꾼
                break;
            case ItemShop.RefreshResult.NotEnoughGold:
                NotEnoughGold();
                break;
        }
    }

    static void NotEnoughGold()
    {
        SoundManager.Play(SFXType.Fail_NotEnough);
        ToastCanvas.Toast(TranslateManager.GetText("ItemShop_NotEnoughGold"));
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
