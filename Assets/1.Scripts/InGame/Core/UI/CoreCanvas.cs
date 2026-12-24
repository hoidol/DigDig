using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 인게임 상점 창 → (2026-12-16) 아이템 보급 창 → (2026-12-19 사용자) 보급품 창 (ItemSupplySystem)
//   (2026-12-19 사용자) 보급품 = wave 10·20·30·40이 끝나면 지급 (보급 적·상자 없음) → 브레이크 시작에 자동으로 열림 / 하단 버튼으로도 열기
//   위 = 제목 / 가운데 = 보급 카드 3장(CoreCard, [선택] = 무료, 이미 가진 아이템 = "보유 ×n") + 다시 뽑기 버튼
//   아래 = "내 보급품" 칸 하나 (CoreOwnedPanel): 고른 아이템 능력이 전부 쌓인 것을 한눈에 (종류마다 한 줄 · ×개수 · 설명)
//     만들기 = 메뉴 Tools/InGame/Add Supply Owned Panel To Supply Canvas, 모양 후보 = UI Picker "보급품 창 · 내 보급품"
//   (2026-12-19 사용자) 칸 수 제한·합성·버리기 없음 (예전 보유 칸 slots / ownedCountText / 카드 합성 표시는 안 씀)
//   모양 후보 = Tools/UI/UI Picker "보급품 선택 창 (CoreCanvas)" (CoreCanvasCandidates)
//   규칙 = ItemSupply (Slime.itemSupply) · 데이터 = ItemManager / ItemData.csv
//   다시 뽑기 = 보급품마다 1번: 멀티 = 다이스 코인 · 싱글 = 광고 → 쓰면 숨김
//     버튼 안: refreshDiceGroup(다이스 그림 + 가격) / refreshAdGroup(광고 그림) 중 하나만 켜짐
//   (2026-12-18 사용자) 멀티 = wave 중에 열림 (게임은 안 멈춤, wave 시작에 닫히지 않음), 닫기 = 포기 확인 없이 그냥 닫힘 (보급은 남음)
//     → (2026-12-22 사용자) 다시 열기 버튼(CoreReopenButton) 삭제: 남은 코어는 다음 레벨업 창이 닫힐 때 다시 뜸 (ItemSupplySystem.TryOpen)
//   (2026-12-20 사용자) 이름 보급품 → "슬라임 코어 선택" (클래스 SupplyCanvas → CoreCanvas). 제목 = 받는 단계: wave 10 코어 개방 · 20 연마 · 30 개화 · 40 초월 (titleText, 번역 Core_Stage{N}_Title)
public class CoreCanvas : CanvasUI<CoreCanvas>
{
    public TMP_Text titleText;        // (2026-12-20 사용자) 단계별 제목 (TranslateText key를 바꿔 그림). 연결 = Tools/InGame/Apply Slime Core Names
    public TMP_Text goldText;         // (2026-12-16) 보유 다이스 코인 표시 (필드 이름은 씬 연결 때문에 그대로) · (2026-12-16 사용자) GoldPanel 뺌 → 비움
    public CoreCard[] cards;
    public CoreOwnedPanel ownedPanel; // (2026-12-19 사용자) "내 보급품" 칸 (쌓인 아이템 전부) · 각인이면 engravePanel이 대신
    public HeroCoreSlotsPanel engravePanel; // (2026-12-19 사용자) "내 각인" 4칸 (wave 10·20·30·40, UI Picker "보급품 창 · 내 각인")
    [Header("(2026-12-19 안 씀) 예전 보유 칸")]
    public TMP_Text ownedCountText;
    public CoreSlot[] slots;
    public Button refreshButton;
    public TMP_Text refreshPriceText;
    public GameObject refreshDiceGroup; // (2026-12-16) 다이스 코인 단계 표시 (비워도 됨)
    public GameObject refreshAdGroup;   // (2026-12-16) 광고 단계 표시 (비워도 됨)
    public Button closeButton;
    public Button dimButton;          // (2026-12-16 사용자) 바깥을 눌러도 안 닫힘 (닫기 버튼으로만). 연결은 남겨 둠
    public CoreOwnedInfo ownedInfo; // (2026-12-15 사용자) 보유 아이템 설명 창 (UI Picker "상점 보유 아이템 설명")
    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);
    [Tooltip("(2026-12-20 사용자) 창이 열릴 때 위에서 떨어지는 제목 (비우면 titleText의 부모)")]
    public RectTransform titleRoot;

    bool subscribed;
    bool waitingAd;
    bool picking; // (2026-12-20 사용자) 고르는 연출 중 (다른 카드·다시 뽑기 X)

    void Awake()
    {
        // (2026-12-23 사용자) 코어 창은 닫기 버튼 없음 = 코어를 골라야 닫힘 (싱글은 wave 시작 때 자동으로 닫힘)
        if (closeButton != null)
            closeButton.gameObject.SetActive(false);
        if (refreshButton != null)
            refreshButton.onClick.AddListener(OnClickRefresh);
        for (int i = 0; i < (cards?.Length ?? 0); i++)
            if (cards[i] != null)
                cards[i].Bind(this, i);
        if (cards == null || cards.Length == 0)
            Debug.LogWarning("[CoreCanvas] cards 연결 없음");
        if (engravePanel != null)
            engravePanel.Bind(this);
        if (ownedPanel == null && engravePanel == null)
            Debug.LogWarning("[CoreCanvas] ownedPanel 연결 없음 → Tools/InGame/Add Supply Owned Panel To Supply Canvas");
        if (ownedInfo != null)
        {
            ownedInfo.Bind(this);
            ownedInfo.gameObject.SetActive(false);
        }
        else
            Debug.LogWarning("[CoreCanvas] ownedInfo 연결 없음 → Tools/UI/UI Picker '상점 보유 아이템 설명' [씬에 적용]");
        GameEventBus.Subscribe<ItemSupplyChangedEvent>(OnShopChanged);
        GameEventBus.Subscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        subscribed = true;
    }

    void OnDestroy()
    {
        if (!subscribed)
            return;
        GameEventBus.Unsubscribe<ItemSupplyChangedEvent>(OnShopChanged);
        GameEventBus.Unsubscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
    }

    static ItemSupply Shop => Slime.Instance != null ? Slime.Instance.itemSupply : null;

    public override void OpenCanvas(Action closeCallback = null)
    {
        if (GameManager.Instance != null && !ItemSupplySystem.CanUseNow) // 싱글 = 브레이크타임, 멀티 = 게임 중
            return;
        bool wasOpen = gameObject.activeSelf;
        base.OpenCanvas(closeCallback);
        if (ownedInfo != null && ownedInfo.IsOpen)
            ownedInfo.Close();
        Shop?.EnsureLineup();
        Refresh();
        if (!wasOpen)
        {
            // (2026-12-20 사용자) 제목이 떨어지고 카드가 차례로 튀어나옴 (RewardCardFx)
            picking = false;
            RewardCardFx.TitleIn(titleRoot != null ? titleRoot : (titleText != null ? titleText.transform.parent as RectTransform : null));
            RewardCardFx.CardsIn(CardTransforms(), 0.08f);
        }
    }

    System.Collections.Generic.List<Transform> CardTransforms()
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (CoreCard c in cards ?? new CoreCard[0])
            if (c != null)
                list.Add(c.transform);
        return list;
    }

    void OnShopChanged(ItemSupplyChangedEvent e) { if (gameObject.activeInHierarchy) Refresh(); }
    void OnDiceCoin(DiceCoinEvent e) { if (gameObject.activeInHierarchy) Refresh(); }
    void OnWaveStart(WaveStartEvent e) { if (gameObject.activeSelf && !WaveFlow.IsContinuous) CloseCanvas(); } // 멀티·싱글 연속 진행은 wave 중에 쓰는 창

    // 고르는 중인 단계 제목 (다 골랐으면 "슬라임 코어 선택")
    void RefreshTitle(ItemSupply shop)
    {
        if (titleText == null)
            return;
        int wave = shop.CurrentSupplyWave;
        string key = HeroCoreManager.StageTitleKey(wave);
        string arg = HeroCoreManager.StageOf(wave) > 0 ? wave.ToString() : "";
        TranslateText tt = titleText.GetComponent<TranslateText>();
        if (tt != null)
        {
            tt.key = key; // 언어를 바꿔도 이 단계로 다시 그림
            tt.formatArg = arg;
            tt.UpdatePanel();
        }
        else
            titleText.text = string.IsNullOrEmpty(arg) ? TranslateManager.GetText(key) : string.Format(TranslateManager.GetText(key), arg);
    }

    public void Refresh()
    {
        ItemSupply shop = Shop;
        if (shop == null)
            return;
        int dice = Slime.Instance.diceCoin;
        RefreshTitle(shop);
        if (goldText != null)
            goldText.text = dice.ToString();
        for (int i = 0; i < (cards?.Length ?? 0); i++)
        {
            if (cards[i] == null)
                continue;
            ItemSupply.Offer offer = i < shop.Offers.Count ? shop.Offers[i] : null;
            cards[i].Set(offer, offer != null ? shop.CountOwned(offer.item.key) : 0); // 보급이 없으면 카드 숨김 · 이미 가진 수
        }
        if (ownedPanel != null)
            ownedPanel.Refresh(shop);
        if (engravePanel != null)
            engravePanel.Refresh(shop);
        ItemSupply.RerollMode mode = shop.CurrentRerollMode;
        if (refreshButton != null)
        {
            refreshButton.gameObject.SetActive(mode != ItemSupply.RerollMode.None);
            refreshButton.interactable = !waitingAd;
        }
        if (refreshDiceGroup != null)
            refreshDiceGroup.SetActive(mode == ItemSupply.RerollMode.DiceCoin);
        if (refreshAdGroup != null)
            refreshAdGroup.SetActive(mode == ItemSupply.RerollMode.Ad);
        if (refreshPriceText != null)
        {
            refreshPriceText.text = shop.RefreshCost.ToString();
            refreshPriceText.color = dice >= shop.RefreshCost ? priceColor : priceNotEnoughColor;
        }
    }

    // (2026-12-23 사용자) 닫기 버튼 숨김 → 지금은 안 불림 (되돌릴 때를 위해 남김)
    // (2026-12-16 사용자) 닫기 버튼으로만 닫힘. 고를 보급품이 남았으면 "보급품을 포기하시겠습니까?" → [예] 포기하고 닫기
    public void OnClickClose()
    {
        ItemSupply shop = Shop;
        if (shop == null || !shop.HasSupply || MultiGame.IsRuleActive) // (2026-12-18 사용자) 멀티 = 그냥 닫힘, 남은 코어는 다음 레벨업 뒤 다시 뜸
        {
            CloseCanvas();
            return;
        }
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Supply_GiveUpTitle"),
            TranslateManager.GetText("Supply_GiveUpBody").Replace("\\n", "\n"), yes =>
            {
                if (!yes || this == null || !gameObject.activeSelf)
                    return;
                Shop?.GiveUpSupply();
                CloseCanvas();
            });
    }

    // (2026-12-19 사용자) 마지막 보급을 고르면 바로 닫힘 (이전: 0.6초 동안 "내 보급품"에 쌓인 것을 보여 주고 닫힘)

    // (2026-12-16) [선택] = 무료 (2026-12-19 사용자) 칸·합성 없음 = 고른 아이템 능력이 계속 쌓임
    // (2026-12-20 사용자) 고른 카드 강조·나머지 사라짐(RewardCardFx.PickOut, 0.35초) → 그 뒤에 실제로 고름
    //   (먼저 고르면 카드 내용이 다음 보급으로 바뀌거나 숨겨져서 연출이 안 보임)
    public void OnClickBuy(int index)
    {
        ItemSupply shop = Shop;
        if (shop == null || picking || index < 0 || index >= shop.Offers.Count || cards == null || index >= cards.Length)
            return;
        picking = true;
        RewardCardFx.PickOut(cards[index] != null ? cards[index].transform : null, CardTransforms(), () =>
        {
            picking = false;
            if (this != null && gameObject.activeSelf)
                PickNow(index);
        });
    }

    void PickNow(int index)
    {
        ItemSupply shop = Shop;
        if (shop == null)
            return;
        ItemData picked = index < shop.Offers.Count ? shop.Offers[index].item : null;
        switch (shop.TryPick(index))
        {
            case ItemSupply.PickResult.Ok:
                SoundManager.Play(SFXType.PurchaseComplete);
                if (picked != null)
                    ToastCanvas.Toast(string.Format(TranslateManager.GetText("ItemSupply_Got"),
                        $"<color=#{ColorUtility.ToHtmlStringRGB(ItemManager.GetGradeColor(picked.grade))}>{picked.Name}</color>"));
                if (shop.HasSupply)
                {
                    RewardCardFx.TitleIn(titleRoot != null ? titleRoot : (titleText != null ? titleText.transform.parent as RectTransform : null));
                    RewardCardFx.CardsIn(CardTransforms(), 0.05f); // 다음 단계 코어 카드
                }
                else
                    CloseCanvas();
                break;
        }
    }

    public void OnClickRefresh()
    {
        ItemSupply shop = Shop;
        if (shop == null || waitingAd || picking)
            return;
        // (2026-12-16 사용자) 광고 단계: 광고를 다 보면 다시 뽑기
        if (shop.CurrentRerollMode == ItemSupply.RerollMode.Ad)
        {
            waitingAd = true;
            Refresh();
            AdManager.Show("item_loot_reroll", AdType.RA, async success =>
            {
                await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
                waitingAd = false;
                if (this == null)
                    return;
                if (success && Shop != null && Shop.RefreshByAd() == ItemSupply.RefreshResult.Ok)
                    PlayRefreshed();
                if (gameObject.activeInHierarchy)
                    Refresh();
            });
            return;
        }
        switch (shop.TryRefresh())
        {
            case ItemSupply.RefreshResult.Ok:
                PlayRefreshed();
                if (shop.LastRefreshFree)
                    ToastCanvas.Toast(TranslateManager.GetText("Supply_FreeRefresh")); // (2026-12-14) 도박꾼
                break;
            case ItemSupply.RefreshResult.NotEnoughDiceCoin:
                SoundManager.Play(SFXType.Fail_NotEnough);
                ToastCanvas.Toast(TranslateManager.GetText("ItemSupply_NotEnoughDiceCoin"));
                break;
        }
    }

    void PlayRefreshed()
    {
        SoundManager.Play(SFXType.CardFlip);
        RewardCardFx.CardsFlip(CardTransforms()); // (2026-12-20 사용자) 이전: CoreCard.PlayRefresh (작아졌다 커짐)
    }

    // (이전) 보유 칸 누름 → 설명 창 (2026-12-19 보유 칸 안 씀, CoreSlot 호환용)
    public void OnClickOwned(int index)
    {
        ItemData item = Shop?.GetOwned(index);
        if (item == null || ownedInfo == null)
            return;
        SoundManager.Play(SFXType.Click);
        ownedInfo.OpenOffer(item);
    }

    // (2026-12-15 사용자) 진열 카드 누름 → 설명 창 (판매 완료여도 보임, 버리기 없음)
    public void OnClickOfferInfo(int index)
    {
        ItemSupply shop = Shop;
        if (shop == null || ownedInfo == null || index < 0 || index >= shop.Offers.Count)
            return;
        SoundManager.Play(SFXType.Click);
        ownedInfo.OpenOffer(shop.Offers[index].item);
    }

    // 아이템 설명 창 (버리기 없음)
    public void OnClickItemInfo(ItemData item)
    {
        if (item == null || ownedInfo == null)
            return;
        SoundManager.Play(SFXType.Click);
        ownedInfo.OpenOffer(item);
    }
}
