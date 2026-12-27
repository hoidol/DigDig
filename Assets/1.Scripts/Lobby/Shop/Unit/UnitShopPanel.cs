using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-26) 상점 [용사]·[미니언] 칸 하나 (다이아 상품 칸 모양을 복사해 씀, UnitShopBuilder)
// 상태: 보유 = 가격 자리에 "보유"(버튼 흐리게) / 해금 가능 = 광고·유료 아이콘 + "광고"·가격 / 잠김 = "Lv.N"
// (2026-11-27) 골드·다이아 구매 폐기 → 누르면 해금 가능일 때만 확인 팝업 → 광고 시청·결제 (용사 UserHeroManager.UnlockHero / 미니언 UserMinionManager.UnlockMinion, UnitUnlock)
public class UnitShopPanel : ProductPanel
{
    public enum UnitKind { Hero, Minion }

    public UnitKind kind;
    public string key;
    public TMP_Text titleText;
    public Image iconImage;
    public Button buyButton;
    public CurrencyDisplayPanel priceDisplay;
    // (2026-12-24 사용자) 보유·잠김 칸에 버튼이 그대로 보임 → 상태 표시를 따로: 연결돼 있으면 보유·잠김일 때 buyButton을 숨기고 이것을 켬
    //   씬에 만드는 메뉴 = Tools/Lobby/Add Owned·Locked State To Unit Shop Slots (UnitShopBuilder). 비어 있으면 예전처럼 버튼 글씨만 바꿈
    public GameObject ownedObject;   // "보유" + 체크
    public GameObject lockedObject;  // 자물쇠 + lockLevelText
    public TMP_Text lockLevelText;   // "Lv.N" (코드가 채움)

    bool hooked;

    void Awake() => HookButton();

    // (2026-12-24) 용사 패스 상태가 바뀌면(구매·스토어 확인·프리미엄 팩) 용사 칸 "용사 패스" ↔ "보유" 바로 갱신
    void OnEnable()
    {
        HeroPass.OnChanged += OnHeroPassChanged;
        InAppPurchaseManager.OnStoreInitialized += UpdatePanel; // (2026-12-27) 스토어 가격 도착
    }

    void OnDisable()
    {
        HeroPass.OnChanged -= OnHeroPassChanged;
        InAppPurchaseManager.OnStoreInitialized -= UpdatePanel;
    }

    void OnHeroPassChanged()
    {
        if (kind == UnitKind.Hero)
            UpdatePanel();
    }

    void HookButton()
    {
        if (hooked || buyButton == null)
            return;
        hooked = true;
        buyButton.onClick.AddListener(OnClickedBuy);
    }

    public void Setup(UnitKind unitKind, string unitKey)
    {
        kind = unitKind;
        key = unitKey;
        HookButton();
        UpdatePanel();
    }

    // ---- 표시용 정보
    string Title
    {
        get
        {
            if (kind == UnitKind.Hero)
            {
                AbilityData card = HeroCollectionContainer.GetHeroCard(key);
                return card != null && !string.IsNullOrEmpty(card.title) ? card.title : key;
            }
            MinionData data = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(key) : null;
            return data != null ? data.Title : key;
        }
    }

    Sprite Icon
    {
        get
        {
            if (kind == UnitKind.Hero)
                return HeroCollectionContainer.GetHeroCard(key)?.thum;
            MinionData data = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(key) : null;
            return data != null ? data.thum : null;
        }
    }

    (UnitUnlockType type, string productKey, int unlockLv) UnlockInfo
    {
        get
        {
            if (kind == UnitKind.Hero)
            {
                // (2026-12-24) 유료 용사 = 그 용사 개별 상품(key = 용사 key), 개별 상품이 없으면 용사 패스 / 무료 용사 = 레벨 해금
                HeroDataTable.HeroData h = HeroDataTable.Get(key);
                bool free = h == null || h.isFree;
                string product = UserHeroManager.HasHeroProduct(key) ? UserHeroManager.HeroProductKey(key) : InAppProductInfo.HERO_PASS_KEY;
                return (free ? UnitUnlockType.Auto : UnitUnlockType.InApp, product, h != null ? h.unlockLv : 0);
            }
            MinionData data = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(key) : null;
            return (data != null ? data.unlockType : UnitUnlockType.Auto, UnitUnlock.MinionProductKey(key), UserMinionManager.GetUnlockLevel(key));
        }
    }

    MinionBuyState State => kind == UnitKind.Hero
        ? UserDataManager.Instance.userHeroManager.GetBuyState(key)
        : UserDataManager.Instance.userMinionManager.GetBuyState(key);

    public override void UpdatePanel()
    {
        if (string.IsNullOrEmpty(key) || UserDataManager.Instance == null)
            return;
        if (titleText != null)
            titleText.text = Title;
        if (iconImage != null)
        {
            iconImage.sprite = Icon;
            iconImage.enabled = iconImage.sprite != null;
            iconImage.preserveAspect = true;
        }
        MinionBuyState state = State;
        var (type, productKey, unlockLv) = UnlockInfo;
        if (iconImage != null)
            iconImage.color = state == MinionBuyState.Locked ? new Color(0.25f, 0.25f, 0.3f, 1f) : Color.white;
        if (priceDisplay != null)
        {
            Sprite icon = state == MinionBuyState.Buyable ? UnitUnlock.GetIcon(type) : null;
            if (priceDisplay.currencyImage != null)
            {
                priceDisplay.currencyImage.gameObject.SetActive(icon != null);
                if (icon != null)
                    priceDisplay.currencyImage.sprite = icon;
            }
            if (priceDisplay.valueText != null)
            {
                priceDisplay.valueText.text = state == MinionBuyState.Owned ? TranslateManager.GetText("Shop_Owned")
                    : state == MinionBuyState.Locked ? $"Lv.{unlockLv}"
                    : IsPassOnly(type, productKey) ? TranslateManager.GetText("HeroPass_Label")
                    : UnitUnlock.GetPriceText(type, productKey);
                priceDisplay.valueText.color = Color.white;
            }
        }
        if (buyButton != null)
            buyButton.interactable = state == MinionBuyState.Buyable;
        bool stateUi = ownedObject != null || lockedObject != null;
        if (stateUi)
        {
            if (buyButton != null)
                buyButton.gameObject.SetActive(state == MinionBuyState.Buyable);
            if (ownedObject != null)
                ownedObject.SetActive(state == MinionBuyState.Owned);
            if (lockedObject != null)
                lockedObject.SetActive(state == MinionBuyState.Locked);
            if (lockLevelText != null)
                lockLevelText.text = $"Lv.{unlockLv}";
        }
    }

    public void OnClickedBuy()
    {
        MinionBuyState state = State;
        var (type, productKey, unlockLv) = UnlockInfo;
        if (state == MinionBuyState.Owned)
            return;
        if (state == MinionBuyState.Locked)
        {
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("Shop_UnlockLevel"), unlockLv));
            return;
        }
        if (IsPassOnly(type, productKey))
        {
            // 개별 상품이 없는 유료 용사 = 용사 패스: 사면 모든 유료 용사 이용
            YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("HeroPass_Title"),
                string.Format(TranslateManager.GetText("HeroPass_Confirm"), HeroPass.PriceText), yes =>
            {
                if (yes)
                    Buy();
            });
            return;
        }
        string titleKey = kind == UnitKind.Hero ? "Hero_BuyConfirm_Title" : "Minion_BuyConfirm_Title";
        string body = string.Format(TranslateManager.GetText(UnitUnlockConfirmKey(type)), Title, UnitUnlock.GetPriceText(type, productKey));
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText(titleKey), body, yes =>
        {
            if (yes)
                Buy();
        });
    }

    // 개별 상품 없이 용사 패스로만 살 수 있는 칸
    bool IsPassOnly(UnitUnlockType type, string productKey) =>
        kind == UnitKind.Hero && type == UnitUnlockType.InApp && productKey == InAppProductInfo.HERO_PASS_KEY;

    // 확인 팝업 글씨: 광고 = "광고를 보고 해금할까요?" / 유료 = "가격에 구매할까요?"
    public static string UnitUnlockConfirmKey(UnitUnlockType type) =>
        type == UnitUnlockType.Ad ? "Unlock_Confirm_Ad" : "Unlock_Confirm_InApp";

    // 확인 없이 바로 해금 (테스트·확인 팝업 Yes). 광고·결제 결과는 done으로
    public void Buy(System.Action<MinionBuyResult> done = null)
    {
        System.Action<MinionBuyResult> onResult = result =>
        {
            if (result == MinionBuyResult.Success)
            {
                SoundManager.Play(SFXType.PurchaseComplete);
                var info = UnlockInfo;
                bool pass = IsPassOnly(info.type, info.productKey);
                ToastCanvas.Toast(pass ? TranslateManager.GetText("HeroPass_Bought") : string.Format(TranslateManager.GetText("Minion_Bought"), Title));
            }
            if (this != null)
            {
                ShopCanvas shop = GetComponentInParent<ShopCanvas>(true);
                if (shop != null)
                    shop.UpdateCanvas();
                else
                    UpdatePanel();
            }
            done?.Invoke(result);
        };
        if (kind == UnitKind.Hero)
            UserDataManager.Instance.userHeroManager.UnlockHero(key, onResult);
        else
            UserDataManager.Instance.userMinionManager.UnlockMinion(key, onResult);
    }
}
