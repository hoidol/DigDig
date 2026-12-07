using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-19) wave 카드 소환: 골드 소환 대신 wave가 시작될 때마다 장착 5종 중 랜덤 OFFER_COUNT장(중복 가능)을 하단에 지급.
// 카드를 원하는 타일로 드래그 → 빈 칸이면 0레벨 소환, 같은 종·0레벨 미니언 위면 바로 합성(같은 종 +1).
// wave 중에는 새 카드를 받을 수 없음(다음 wave 시작 때 지급). 쓰지 않은 카드는 새 카드를 줄 때 지움(KEEP_UNUSED_OFFERS).
// (2026-11-23) 브레이크타임 중 카드를 모두 쓰면 바로 새 카드 지급 (TryPlace)
// 카드를 놓으려면 주사위 코인 OFFER_MINION_DICE_COIN_PRICE(2)개 필요. 브레이크타임마다 WAVE_DICE_COIN(5)개 지급, 남은 코인은 이월.
// UI = 씬 InGame의 BottomGameCanvas/Panel/Buttons_Hor/MinionOfferPanel (카드 템플릿·Next 버튼을 인스펙터에서 연결).
// 씬에 없거나 연결이 비면 실행 중에 기본 모양을 만든다(BuildUI)
public class MinionOfferSystem : MonoBehaviour
{
    public const int OFFER_COUNT = 3;
    public const int MAX_SAME_OFFER = 2; // 한 번에 나오는 카드 중 같은 종 최대 장수 (2026-11-19)
    public const bool KEEP_UNUSED_OFFERS = false; // (2026-11-19) 새 카드를 줄 때 남은 카드는 지움. true면 남은 카드에 3장 추가

    public static MinionOfferSystem Instance { get; private set; }

    // (2026-11-22) 카드 = 미니언 key + 머지 레벨 (놓으면 그 머지 레벨로 소환, 같은 종·같은 머지 레벨 미니언 위면 +1 합성)
    public class OfferCard
    {
        public string key;
        public int mergeLevel;
        public int discount; // (2026-11-25) 용사 강화 MinionCostDownChance로 깎인 가격 (지급할 때 정함, 카드에 깎인 가격 표시)
        public OfferCard(string key, int mergeLevel, int discount = 0) { this.key = key; this.mergeLevel = mergeLevel; this.discount = discount; }
        public int Price => Mathf.Max(0, GetCardPrice(key) - discount);
    }
    // 카드 가격 할인: 가격이 2 이상이고 확률에 걸리면 1 (공짜 카드는 안 나오게)
    public static int RollCardDiscount(string key) =>
        GetCardPrice(key) > 1 && HeroUpgradeSystem.Roll(HeroUpgradeAbility.MinionCostDownChance) ? 1 : 0;
    // (2026-11-23) 카드 머지 레벨 확률 = 슬라임 레벨 × OFFER_LEVEL_UP_CHANCE_PER_SLIME_LEVEL(%) → 머지 레벨 1(표시 Lv.2), 나머지 0
    //   슬라임 Lv.0 = 0%, Lv.1 = 1%, Lv.2 = 2% … (카드 줄 위에 작게 표시, Lv.0이면 숨김)
    public const float OFFER_LEVEL_UP_CHANCE_PER_SLIME_LEVEL = 1f;
    public static float GetOfferLevelUpChance(int slimeLevel) => Mathf.Max(0, slimeLevel) * OFFER_LEVEL_UP_CHANCE_PER_SLIME_LEVEL;
    // 지금 Lv.2 카드 확률 = 슬라임 레벨 확률 + 용사 강화(OfferLv2Chance, 첫 지급이면 FirstOfferLv2Chance도)
    public static float GetCurrentLevelUpChance(bool firstDeal) =>
        GetOfferLevelUpChance(Slime.Instance != null ? Slime.Instance.lv : 0) + HeroUpgradeSystem.GetOfferLv2Bonus(firstDeal);
    public static int RollOfferMergeLevel(bool firstDeal = false)
    {
        float chance = GetCurrentLevelUpChance(firstDeal);
        return chance > 0f && Random.Range(0f, 100f) < chance ? 1 : 0;
    }

    public readonly List<OfferCard> hand = new List<OfferCard>(); // 들고 있는 카드. 사용한 칸은 null (카드 자리가 밀리지 않게)

    [Header("씬 연결 (비우면 실행 중 생성)")]
    public Canvas canvas;                 // 드래그 그림을 그릴 캔버스 (비우면 상위 캔버스)
    public RectTransform cardContainer;   // 카드가 놓일 곳 (HorizontalLayoutGroup 권장)
    public MinionOfferCard cardTemplate;  // 카드 하나 (꺼 둔 채로 두면 복사해서 씀)
    public Button nextButton;             // 브레이크타임 Next 버튼
    public MinionOfferCardInfo cardInfo;  // (2026-11-21) 카드를 누르면 위에 미니언 설명 (비우면 하위에서 찾고, 없으면 생성)
    public SlimeExpBuyPanel expBuyPanel;   // (2026-11-22) 카드 줄 왼쪽 슬라임 레벨·경험치 구매 (비우면 하위에서 찾고, 없으면 생성)
    public TMPro.TMP_Text levelUpChanceText; // (2026-11-23) 카드 줄 위 "Lv.2 카드 확률 N%" (비우면 실행 중 생성, 슬라임 Lv.0이면 숨김)
    [Tooltip("카드 다시 뽑기 버튼. (2026-11-25) 브레이크타임 내내 보임: 용사 강화 보너스 무료 → 한 판 무료 2번 → 광고 3번 (RerollCounter.BreakOffer), 다 쓰면 숨김. 씬 OfferButtons/RerollButton (메뉴 Tools/InGame/Add Offer Reroll Button으로 생성, 모양·위치는 씬에서 수정)")]
    public Button rerollButton;
    public TMPro.TMP_Text rerollCount; // 남은 횟수 "2/2" (무료 단계 = 무료 남은/2, 광고 단계 = 광고 남은/3, 용사 강화 보너스면 "무료"). 비우면 횟수를 버튼 글씨에 붙임
    public Image rerollAdImage;  // 광고 아이콘: 무료를 다 쓰고 광고를 봐야 할 때만 보임 (광고 제거 구매자·보너스 무료면 숨김)
    public int freeRerolls;   // 용사 강화 BreakRerollChance 보너스 무료 다시 뽑기 (최대 1, 쌓이지 않음, 먼저 씀)
    TMPro.TMP_Text rerollText;
    string rerollLabel;
    int dealCount;            // 이번 판 카드 지급 횟수 (첫 지급 = 용사 강화 FirstOfferLv2Chance)
    readonly List<MinionOfferCard> cards = new List<MinionOfferCard>();

    // GameManager.Start에서 호출: 씬에 있으면 그것, 없으면 새로 만들어 준비
    public static MinionOfferSystem Create()
    {
        MinionOfferSystem system = Instance != null ? Instance : FindFirstObjectByType<MinionOfferSystem>(FindObjectsInactive.Include);
        if (system == null)
            system = new GameObject("MinionOfferSystem").AddComponent<MinionOfferSystem>();
        system.gameObject.SetActive(true);
        system.Init();
        return system;
    }

    bool inited;

    // 이벤트 구독은 Awake가 아니라 여기서 (씬 Awake의 GameEventBus.Clear보다 늦게)
    void Init()
    {
        if (inited)
            return;
        inited = true;
        Instance = this;
        if (cardContainer == null || cardTemplate == null || nextButton == null)
            BuildUI();
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>()?.rootCanvas;
        cardTemplate.gameObject.SetActive(false);
        if (cardInfo == null)
            cardInfo = GetComponentInChildren<MinionOfferCardInfo>(true);
        if (cardInfo == null)
            cardInfo = MinionOfferCardInfo.Build(transform, GetComponentInChildren<TMPro.TMP_Text>(true)?.font);
        if (expBuyPanel == null)
            expBuyPanel = GetComponentInChildren<SlimeExpBuyPanel>(true);
        if (expBuyPanel == null)
        {
            DiceCoinPanel dicePanel = FindFirstObjectByType<DiceCoinPanel>(FindObjectsInactive.Include);
            Image diceIcon = dicePanel != null ? dicePanel.GetComponentInChildren<Image>(true) : null;
            expBuyPanel = SlimeExpBuyPanel.Build(transform as RectTransform ?? (RectTransform)cardContainer.parent, GetComponentInChildren<TMPro.TMP_Text>(true)?.font,
                nextButton.GetComponent<Image>()?.sprite, diceIcon != null ? diceIcon.sprite : null);
        }
        expBuyPanel.Init();
        // (2026-11-30) Lv.2 확률 글씨도 씬 오브젝트만 씀 (실행 중 생성 안 함, CLAUDE.md UI 작성 규칙)
        if (levelUpChanceText == null)
            Debug.LogWarning("[MinionOfferSystem] levelUpChanceText 연결 없음 → 메뉴 Tools/InGame/Add Offer LevelUp Chance Text 실행 후 씬 저장");
        RefreshLevelUpChance();
        nextButton.onClick.AddListener(OnClickedNext);
        nextButton.gameObject.SetActive(false);
        // (2026-11-26) 다시 뽑기 버튼은 씬 오브젝트만 씀 (실행 중 생성 안 함, CLAUDE.md UI 작성 규칙)
        if (rerollButton == null)
            Debug.LogWarning("[MinionOfferSystem] rerollButton 연결 없음 → 메뉴 Tools/InGame/Add Offer Reroll Button 실행 후 씬 저장");
        else
        {
            rerollButton.onClick.AddListener(OnClickedReroll);
            rerollButton.gameObject.SetActive(false);
        }
        HideGoldUI();
        SetPanelActive(GameManager.Instance != null && GameManager.Instance.isBreakTime);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Subscribe<DragStartEvent>(OnFieldDragStart);
        GameEventBus.Subscribe<ExpChangedEvent>(OnExpChanged);
    }

    void OnExpChanged(ExpChangedEvent e) => RefreshLevelUpChance();

    public void RefreshLevelUpChance()
    {
        if (levelUpChanceText == null)
            return;
        float chance = GetCurrentLevelUpChance(false);
        levelUpChanceText.gameObject.SetActive(chance > 0f);
        levelUpChanceText.text = string.Format(TranslateManager.GetText("Offer_Lv2Chance"), chance.ToString("0.#"));
    }

    // 카드 줄(cardContainer) 위 가운데 작은 글씨. 카드 줄과 같이 켜지고 꺼짐 (레이아웃은 무시). 에디터 메뉴에서만 만듦
    public TMPro.TMP_Text BuildLevelUpChanceTextForEditor()
    {
        var go = new GameObject("LevelUpChanceText", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI), typeof(LayoutElement));
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var rt = (RectTransform)go.transform;
        rt.SetParent(cardContainer, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(500f, 44f);
        rt.anchoredPosition = new Vector2(0f, 6f);
        var t = go.GetComponent<TMPro.TextMeshProUGUI>();
        TMPro.TMP_FontAsset font = GetComponentInChildren<TMPro.TMP_Text>(true)?.font;
        if (font != null)
            t.font = font;
        t.fontSize = 30;
        t.color = new Color(1f, 0.85f, 0.35f);
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    // 카드 설명: 카드를 누르면 토글, 드래그(카드·필드 유닛)·wave 시작·카드 사용 시 닫힘
    public void ToggleCardInfo(int handIdx, MinionData data, RectTransform card)
    {
        if (cardInfo != null)
            cardInfo.Toggle(handIdx, data, card);
    }

    public void HideCardInfo()
    {
        if (cardInfo != null)
            cardInfo.Hide();
    }

    void OnFieldDragStart(DragStartEvent e) => HideCardInfo();

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Unsubscribe<DragStartEvent>(OnFieldDragStart);
        GameEventBus.Unsubscribe<ExpChangedEvent>(OnExpChanged);
        if (Instance == this)
            Instance = null;
    }

    int lastDealtWaveIdx = -1; // 부활로 같은 wave 브레이크타임가 다시 와도 카드를 또 주지 않음
    // 테스트 전용(웨이브 전환): 다음 브레이크타임에 카드·주사위 코인을 다시 지급하게
    public void ResetDealForTest() => lastDealtWaveIdx = -1;

    // 지금 브레이크타임의 주사위 코인 초기화(WAVE_DICE_COIN + 보너스)가 끝났는지 → 이후 얻은 보상 코인은 즉시 지급 (Slime.AddRewardDiceCoin)
    public static bool IsBreakDiceGranted =>
        Instance != null && GameManager.Instance != null && GameManager.Instance.isBreakTime
        && Instance.lastDealtWaveIdx == GameManager.Instance.breakTimeNextWaveIdx;

    // wave 클리어(또는 게임 시작) → 다음 wave 브레이크타임: 카드 3장 + 주사위 코인 WAVE_DICE_COIN개
    void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        SetPanelActive(true); // 부활로 같은 wave 브레이크타임가 다시 와도 패널은 켬
        RuneRewardSystem.TryOpen(); // (2026-11-23) 엘리트·보스 처치 룬 보상
        if (e.nextWaveIdx <= lastDealtWaveIdx)
            return;
        lastDealtWaveIdx = e.nextWaveIdx;
        // (2026-11-20) 브레이크타임마다 주사위 코인을 WAVE_DICE_COIN개로 초기화 (남은 코인은 이월하지 않음)
        // (2026-11-20) + 보너스 엘리트 처치로 모아 둔 코인 (받으면 0으로)
        Slime slime = Slime.Instance;
        int bonus = slime.bonusDiceCoinNextBreak;
        slime.bonusDiceCoinNextBreak = 0;
        slime.AddDiceCoin(GameSetting.WAVE_DICE_COIN + bonus - slime.diceCoin);
        DealOffers();
        // (2026-11-24) 용사 강화 BreakRerollChance: 확률로 카드 다시 뽑기 무료 1회 (남아 있으면 그대로, 쌓이지 않음)
        if (freeRerolls < 1 && HeroUpgradeSystem.Roll(HeroUpgradeAbility.BreakRerollChance))
        {
            freeRerolls = 1;
            EffectManager.PlayPopText((Vector2)slime.transform.position + Vector2.up, TranslateManager.GetText("HeroUpgrade_RerollGained"), new Color(0.6f, 1f, 0.8f));
        }
    }

    // 카드 다시 뽑기: 손의 카드를 버리고 새로 OFFER_COUNT장 (보너스 무료 → 한 판 무료 → 광고)
    public void OnClickedReroll()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isBreakTime)
            return;
        if (freeRerolls > 0)
        {
            freeRerolls--;
            RerollOffers();
            return;
        }
        RerollCounter.BreakOffer.TryReroll(RerollOffers);
    }

    void RerollOffers()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isBreakTime)
            return;
        SoundManager.Play(SFXType.CardFlip);
        DealOffers();
    }

    public bool CanReroll => freeRerolls > 0 || RerollCounter.BreakOffer.CanReroll;

    string GetRerollLabel() => freeRerolls > 0
        ? $"{TranslateManager.GetText("HeroUpgrade_RerollButton")} ({TranslateManager.GetText("Shop_Free")})"
        : RerollCounter.BreakOffer.GetLabel(TranslateManager.GetText("HeroUpgrade_RerollButton"));

    // 에디터 메뉴(Tools/InGame/Add Offer Reroll Button) 전용: Next 버튼을 복사해 그 위에 "다시 뽑기" 버튼을 씬에 만듦
    public Button BuildRerollButtonForEditor()
    {
        GameObject go = Instantiate(nextButton.gameObject, nextButton.transform.parent, false);
        go.name = "RerollButton";
        go.SetActive(true);
        foreach (TranslateText t in go.GetComponentsInChildren<TranslateText>(true))
            DestroyImmediate(t);
        Button button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        RectTransform rt = (RectTransform)go.transform;
        RectTransform nextRt = (RectTransform)nextButton.transform;
        rt.anchoredPosition = nextRt.anchoredPosition + new Vector2(0f, nextRt.rect.height + 16f);
        TMPro.TMP_Text text = go.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (text != null)
        {
            text.text = "다시 뽑기"; // 실행 중엔 남은 횟수와 함께 코드가 바꿈
            text.enableAutoSizing = true;
        }
        Image bg = go.GetComponent<Image>();
        if (bg != null)
            bg.color = new Color(0.45f, 0.85f, 0.6f);
        return button;
    }

    // (2026-11-19) wave 중엔 카드 패널을 끄고(카드 사용 불가), wave가 끝나 브레이크타임가 되면 다시 켬
    void OnWaveStart(WaveStartEvent e)
    {
        SetPanelActive(false);
        HideCardInfo();
        nextButton.gameObject.SetActive(false); // Next 표시는 이 오브젝트의 Update가 하므로 꺼지기 전에 직접 숨김
        if (rerollButton != null)
            rerollButton.gameObject.SetActive(false);
    }

    // 패널 = 이 오브젝트(MinionOfferPanel). 실행 중 기본 모양(BuildUI)이면 Next 버튼이 하위에 있으므로 카드 줄만
    void SetPanelActive(bool active)
    {
        GameObject panel = nextButton.transform.IsChildOf(transform) ? cardContainer.gameObject : gameObject;
        if (panel.activeSelf != active)
            panel.SetActive(active);
    }

    // 카드 가격 = 미니언마다 MinionData.offerDiceCoinPrice (주사위 코인)
    public static int GetCardPrice(string key)
    {
        MinionData data = MinionManager.Instance.GetMinionData(key);
        return data != null ? data.offerDiceCoinPrice : GameSetting.OFFER_MINION_DICE_COIN_PRICE;
    }
    public static bool CanAffordCard(string key) => Slime.Instance.diceCoin >= GetCardPrice(key);
    public static bool CanAffordCard(OfferCard card) => Slime.Instance.diceCoin >= card.Price;

    // 코인이 바뀌면 카드 표시(가격·흐림) 갱신
    void OnDiceCoin(DiceCoinEvent e) => RefreshCards();

    public bool IsCardDragging { get; set; } // MinionOfferCard가 드래그 중

    // Next 버튼: 브레이크타임 + 카드·유닛 드래그 중이 아닐 때만
    void Update()
    {
        if (!inited || nextButton == null || GameManager.Instance == null)
            return;
        bool show = GameManager.Instance.isPlaying && GameManager.Instance.isBreakTime
            && !IsCardDragging && !MinionFieldController.Instance.IsDragging
            && !RuneRewardSystem.IsOpen; // (2026-11-23) 룬 보상을 고르는 중엔 숨김
        if (nextButton.gameObject.activeSelf != show)
            nextButton.gameObject.SetActive(show);
        bool showReroll = show && CanReroll && rerollButton != null;
        if (rerollButton != null && rerollButton.gameObject.activeSelf != showReroll)
            rerollButton.gameObject.SetActive(showReroll);
        if (showReroll)
        {
            rerollButton.interactable = !RerollCounter.BreakOffer.WaitingAd;
            if (rerollText == null) // 버튼 글씨 = 횟수 글씨(rerollCount)가 아닌 첫 글씨
                foreach (TMPro.TMP_Text t in rerollButton.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    if (t != rerollCount) { rerollText = t; break; }
            // (2026-11-28) 횟수 글씨가 따로 있으면 버튼 글씨는 "다시 뽑기"만, 횟수·광고 아이콘은 각자
            string label = rerollCount != null ? TranslateManager.GetText("HeroUpgrade_RerollButton") : GetRerollLabel();
            if (rerollText != null && label != rerollLabel)
            {
                rerollLabel = label;
                rerollText.text = label;
            }
            if (rerollCount != null)
            {
                string count = freeRerolls > 0 ? TranslateManager.GetText("Shop_Free") : RerollCounter.BreakOffer.GetCountText();
                if (rerollCount.text != count)
                    rerollCount.text = count;
            }
            if (rerollAdImage != null)
            {
                bool ad = freeRerolls <= 0 && RerollCounter.BreakOffer.ShowAdIcon;
                if (rerollAdImage.gameObject.activeSelf != ad)
                    rerollAdImage.gameObject.SetActive(ad);
            }
        }
    }

    // Next: 하지 않은 게 있으면 확인 팝업 → Yes면 wave 시작
    // - (2026-11-21) 레벨업을 하지 않음 (밀린 레벨업: 레벨업 창을 고르지 않음)
    // - 아직 살 수 있는 카드가 남음 (주사위 코인으로 살 수 있는 카드)
    void OnClickedNext()
    {
        SoundManager.Play(SFXType.NextWaveButton);
        string body = skipNextWarning ? null : GetNextWaveWarning(Slime.Instance != null && Slime.Instance.pendingLevelUps > 0, HasAffordableCard());
        if (body != null && YesOrNoCanvas.Instance != null)
        {
            YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("NextWave_DiceCoinLeft_Title"), body, yes =>
            {
                if (yes)
                    GameManager.Instance.EndBreakTime();
            });
            return;
        }
        GameManager.Instance.EndBreakTime();
    }

    // 경고 문구 (없으면 null): 해당하는 줄들 + "그래도 웨이브를 시작할까요?"
    public static string GetNextWaveWarning(bool levelUpLeft, bool diceCoinLeft)
    {
        if (!levelUpLeft && !diceCoinLeft)
            return null;
        var lines = new List<string>();
        if (levelUpLeft)
            lines.Add(TranslateManager.GetText("NextWave_LevelUpLeft"));
        if (diceCoinLeft)
            lines.Add(TranslateManager.GetText("NextWave_DiceCoinLeft"));
        lines.Add(TranslateManager.GetText("NextWave_Confirm"));
        return string.Join("\n", lines);
    }

    // 손에 남은 카드 중 지금 주사위 코인으로 살 수 있는 카드가 있음 (= 코인을 다 쓰지 않음)
    public bool HasAffordableCard()
    {
        foreach (OfferCard card in hand)
            if (card != null && CanAffordCard(card))
                return true;
        return false;
    }

    // 장착 5종 중 랜덤 OFFER_COUNT장 (같은 종이 겹칠 수 있음)
    public void DealOffers()
    {
        HideCardInfo();
        if (!KEEP_UNUSED_OFFERS)
            hand.Clear();
        else
            hand.RemoveAll(k => k == null);
        UserMinion[] equipped = UserDataManager.Instance.userMinionManager.userMinionData.equiptedMinions;
        // 같은 종은 한 번에 MAX_SAME_OFFER장까지 (라이트닝 3장 같은 건 안 나옴)
        Dictionary<string, int> dealt = new Dictionary<string, int>();
        List<string> candidates = new List<string>();
        for (int i = 0; i < OFFER_COUNT; i++)
        {
            candidates.Clear();
            foreach (UserMinion m in equipped)
                if (m != null && (!dealt.TryGetValue(m.key, out int c) || c < MAX_SAME_OFFER))
                    candidates.Add(m.key);
            if (candidates.Count == 0)
                break;
            string key = candidates[Random.Range(0, candidates.Count)];
            dealt[key] = dealt.TryGetValue(key, out int n) ? n + 1 : 1;
            hand.Add(new OfferCard(key, RollOfferMergeLevel(dealCount == 0), RollCardDiscount(key)));
        }
        dealCount++;
        FinishAllSpins();
        RefreshCards();
        ArrangeCards();
        if (BuildSetting.SlotMachineOffer)
            StartSpins(equipped);
        else
            foreach (MinionOfferCard card in cards)
                card.PlayDealPop(); // 일반: 바로 나오고 높은 머지 레벨 카드만 튀어오름
    }

    // (2026-12-07) 슬롯머신 연출: 칸마다 장착 미니언 그림이 릴처럼 돌다가 왼쪽부터 차례로 멈춤.
    // Lv.2(높은 머지 레벨) 카드는 조금 더 늦게 멈추고 반짝임. 뽑기 규칙·가격은 그대로 (연출만)
    public const float SPIN_FIRST_STOP = 0.55f;      // 첫 칸이 멈추는 시간 (실제 시간)
    public const float SPIN_STOP_STEP = 0.28f;       // 다음 칸까지 간격
    public const float SPIN_HIGH_LEVEL_EXTRA = 0.45f; // Lv.2 카드는 이만큼 더 돌다가 멈춤 (뒤 칸도 같이 밀림)

    void StartSpins(UserMinion[] equipped)
    {
        List<Sprite> pool = new List<Sprite>();
        foreach (UserMinion m in equipped)
        {
            MinionData d = m != null ? MinionManager.Instance.GetMinionData(m.key) : null;
            if (d != null && d.thum != null && !pool.Contains(d.thum))
                pool.Add(d.thum);
        }
        Sprite[] poolArr = pool.ToArray();
        bool any = false;
        float stop = SPIN_FIRST_STOP;
        for (int i = 0; i < cards.Count && i < hand.Count; i++)
        {
            if (hand[i] == null || !cards[i].gameObject.activeInHierarchy)
                continue;
            if (hand[i].mergeLevel >= 1)
                stop += SPIN_HIGH_LEVEL_EXTRA;
            cards[i].PlaySpin(poolArr, stop);
            stop += SPIN_STOP_STEP;
            any = true;
        }
        if (any)
            SoundManager.Play(SFXType.DrawItemRoll);
    }

    public bool IsSpinning => cards.Exists(c => c.IsSpinning);

    // 도는 칸을 모두 바로 멈춤 (카드를 누르거나 끌 때, wave 시작·튜토리얼이 카드를 바꿀 때)
    public void FinishAllSpins()
    {
        foreach (MinionOfferCard card in cards)
            card.FinishSpin(false);
    }

    // 카드 배치: 지급할 때만 HorizontalLayoutGroup으로 자리를 잡고 바로 끔 → 카드를 쓰거나 드래그해도 나머지 카드는 제자리
    bool needArrange; // 카드 줄이 꺼져 있을 때 지급되면 켜질 때 배치 (꺼진 자식은 레이아웃이 무시함)

    void OnEnable()
    {
        if (needArrange)
            ArrangeCards();
    }

    void ArrangeCards()
    {
        HorizontalLayoutGroup layout = cardContainer.GetComponent<HorizontalLayoutGroup>();
        if (layout == null)
            return;
        needArrange = !cardContainer.gameObject.activeInHierarchy;
        if (needArrange)
            return;
        layout.enabled = true;
        LayoutRebuilder.ForceRebuildLayoutImmediate(cardContainer);
        layout.enabled = false;
    }

    // 카드를 worldPos에 놓기. 성공하면 카드 사용
    public bool TryPlace(int handIdx, Vector2 worldPos)
    {
        if (handIdx < 0 || handIdx >= hand.Count || hand[handIdx] == null)
            return false;
        string key = hand[handIdx].key;
        int cardLevel = hand[handIdx].mergeLevel;
        // (2026-12-06) 칸 콜라이더 밖(칸 사이 틈)이어도 칸 간격 × 드롭 비율 안이면 가장 가까운 칸
        TileManager tm = TileManager.Instance;
        float snap = tm.TileSpacing * (MinionFieldController.Instance != null ? MinionFieldController.Instance.dropSnapRatio : 0.7f);
        Tile tile = tm.GetNearestTile(worldPos) ?? tm.GetClosestTileWithin(worldPos, snap);
        if (tile == null)
            return false;
        if (cardDropFilter != null && !cardDropFilter(handIdx, tile)) // 튜토리얼: 지정한 칸에만
            return false;
        int price = hand[handIdx].Price;
        if (Slime.Instance.diceCoin < price)
        {
            ToastCanvas.Toast("Not enough dice coin");
            return false;
        }

        if (tile.IsEmpty)
        {
            MinionFieldController field = MinionFieldController.Instance;
            if (field.minionMaxCount <= field.CountedMinionCount)
            {
                ToastCanvas.Toast(TranslateManager.GetText("Minion_MaxCountReached"));
                return false;
            }
            Minion minion = Slime.Instance.AddMinion(key, cardLevel);
            tile.SetTileObject(minion);
            SoundManager.Play(SFXType.MinionAppear);
            GameResultStats.RecordCardPlaced();
        }
        else if (tile.tileObject is Minion target && CanMergeCard(key, cardLevel, target))
        {
            Minion merged = MinionFieldController.Instance.ReplaceMinion(target, key, target.mergeLevel + 1);
            merged.PlayMergeHop();
            if (EffectManager.Instance != null)
                EffectManager.Instance.Play(EffectType.Merge, merged.transform.position);
            SoundManager.Play(SFXType.MinionMerge);
            MinionFieldController.Instance.mergeCount++;
            GameResultStats.RecordCardPlaced();
            MinionFieldController.PublishMerged(merged);
        }
        else
        {
            return false;
        }

        hand[handIdx] = null; // 자리 유지 (RemoveAt하면 뒤 카드가 앞으로 당겨짐)
        Slime.Instance.AddDiceCoin(-price); // DiceCoinEvent → RefreshCards
        SlimeManageCanvas.Instance?.UpdateCanvas(); // (2026-11-28) 씬에서 지워도 됨
        // (2026-11-23) 카드를 모두 쓰면 (브레이크타임 중) 새 카드 OFFER_COUNT장
        if (hand.TrueForAll(c => c == null) && GameManager.Instance.isBreakTime)
            DealOffers();
        return true;
    }

    #region 튜토리얼 (2026-11-30, FirstPlay: 카드 드래그 소환·합성 배우기)
    public System.Func<int, bool> cardDragFilter;       // 있으면 통과한 카드(handIdx)만 드래그
    public System.Func<int, Tile, bool> cardDropFilter; // 있으면 통과한 칸에만 놓음 (아니면 카드는 그대로)
    public bool skipNextWarning;                        // Next 확인 팝업(코인·레벨업 남음) 없이 바로 wave 시작

    public bool CanDragCard(int handIdx) => cardDragFilter == null || cardDragFilter(handIdx);

    // 손의 카드를 지정한 종(머지 0, 할인 없음)으로 바꿈
    public void SetHandForTutorial(IList<string> keys)
    {
        HideCardInfo();
        FinishAllSpins();
        hand.Clear();
        foreach (string key in keys)
            hand.Add(new OfferCard(key, 0));
        RefreshCards();
        ArrangeCards();
    }

    // 손에서 key·머지 레벨이 같은 카드 위치 (없으면 -1)
    public int FindHandIdx(string key, int mergeLevel = 0)
    {
        for (int i = 0; i < hand.Count; i++)
            if (hand[i] != null && hand[i].key == key && hand[i].mergeLevel == mergeLevel)
                return i;
        return -1;
    }

    // 손의 handIdx 칸을 key 카드(머지 0)로 바꿈 (칸이 없으면 뒤에 추가) → 그 위치
    public int ForceCardForTutorial(int handIdx, string key)
    {
        if (handIdx < 0 || handIdx >= hand.Count)
        {
            hand.Add(null);
            handIdx = hand.Count - 1;
        }
        FinishAllSpins();
        hand[handIdx] = new OfferCard(key, 0);
        RefreshCards();
        ArrangeCards();
        return handIdx;
    }

    public MinionOfferCard GetCardObject(int handIdx) => handIdx >= 0 && handIdx < cards.Count ? cards[handIdx] : null;
    #endregion

    // 카드는 같은 종·같은 머지 레벨 미니언과 합성
    static bool CanMergeCard(string key, int cardLevel, Minion target)
    {
        MinionData data = MinionManager.Instance.GetMinionData(key);
        return Minion.CanMerge(key, cardLevel, data.growth, target.key, target.mergeLevel, target.MinionData.growth);
    }

    #region UI 기본 모양 (씬에 연결이 없을 때만 실행 중 생성)
    const float CARD_SIZE = 200f;
    const float PANEL_HEIGHT = 240f;
    const float PANEL_BOTTOM = 40f;

    void BuildUI()
    {
        GameObject canvasGo = new GameObject("MinionOfferCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("CardContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        cardContainer = panel.GetComponent<RectTransform>();
        cardContainer.SetParent(canvasGo.transform, false);
        cardContainer.anchorMin = new Vector2(0, 0);
        cardContainer.anchorMax = new Vector2(1, 0);
        cardContainer.pivot = new Vector2(0.5f, 0);
        cardContainer.sizeDelta = new Vector2(0, PANEL_HEIGHT);
        cardContainer.anchoredPosition = new Vector2(0, PANEL_BOTTOM);
        HorizontalLayoutGroup layout = panel.GetComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 24;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        cardTemplate = BuildDefaultCard(cardContainer, canvas);
        nextButton = BuildDefaultNextButton(canvasGo.transform, new Vector2(0, PANEL_BOTTOM + PANEL_HEIGHT + 20));
    }

    // 기본 카드 (흰 판 + 미니언 그림). 에디터에서 씬 UI를 만들 때도 사용
    public static MinionOfferCard BuildDefaultCard(Transform parent, Canvas rootCanvas, Sprite bgSprite = null)
    {
        GameObject go = new GameObject("MinionOfferCard", typeof(RectTransform), typeof(Image), typeof(MinionOfferCard));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(CARD_SIZE, CARD_SIZE);
        Image bg = go.GetComponent<Image>();
        bg.sprite = bgSprite;
        bg.type = bgSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = new Color(1f, 1f, 1f, 0.9f);

        GameObject thumGo = new GameObject("Thum", typeof(RectTransform), typeof(Image));
        RectTransform thumRt = thumGo.GetComponent<RectTransform>();
        thumRt.SetParent(rt, false);
        thumRt.anchorMin = Vector2.zero;
        thumRt.anchorMax = Vector2.one;
        thumRt.offsetMin = new Vector2(16, 16);
        thumRt.offsetMax = new Vector2(-16, -16);
        Image thum = thumGo.GetComponent<Image>();
        thum.preserveAspect = true;
        thum.raycastTarget = false;

        MinionOfferCard card = go.GetComponent<MinionOfferCard>();
        card.thumImage = thum;
        card.rootCanvas = rootCanvas;
        return card;
    }

    // 기본 Next 버튼 (주황 판 + "Next")
    public static Button BuildDefaultNextButton(Transform parent, Vector2 pos, Sprite bgSprite = null, TMPro.TMP_FontAsset font = null)
    {
        GameObject go = new GameObject("NextWaveButton", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(300, 150);
        rt.anchoredPosition = pos;
        Image bg = go.GetComponent<Image>();
        bg.sprite = bgSprite;
        bg.type = bgSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = new Color(1f, 0.75f, 0.2f);

        GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.SetParent(rt, false);
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = textRt.offsetMax = Vector2.zero;
        TMPro.TextMeshProUGUI text = textGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.text = "Next";
        text.fontSize = 64;
        text.color = Color.white;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return go.GetComponent<Button>();
    }
    #endregion

    // 카드는 템플릿을 복사해서 씀 (모자라면 추가)
    void RefreshCards()
    {
        while (cards.Count < hand.Count)
        {
            MinionOfferCard card = Instantiate(cardTemplate, cardContainer);
            card.name = $"MinionOfferCard_{cards.Count}";
            if (card.rootCanvas == null)
                card.rootCanvas = canvas;
            cards.Add(card);
        }
        for (int i = 0; i < cards.Count; i++)
        {
            bool active = i < hand.Count && hand[i] != null;
            cards[i].gameObject.SetActive(active);
            if (active)
                cards[i].SetData(this, i, MinionManager.Instance.GetMinionData(hand[i].key), hand[i].mergeLevel, hand[i].Price, CanAffordCard(hand[i]), hand[i].discount > 0);
        }
    }

    // 골드 개념 삭제: 코인 표시를 숨김 (씬은 그대로, 실행 중에만). 골드 소환 버튼·인게임 강화는 2026-11-20 코드 삭제
    static void HideGoldUI()
    {
        foreach (CoinPanel p in FindObjectsByType<CoinPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            p.gameObject.SetActive(false);
    }
}
