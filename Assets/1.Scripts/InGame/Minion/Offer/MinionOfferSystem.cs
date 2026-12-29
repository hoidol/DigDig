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
    // (2026-12-09 사용자) 같은 종 장수 제한(이전 MAX_SAME_OFFER 2) 삭제 → 같은 종 3장이 나오면 슬롯머신 보너스(IsJackpot)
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
    // (2026-12-09 사용자) 카드 머지 레벨 = 슬롯머신 보너스만 (이전: 슬라임 레벨 × 1% 확률로 장마다 Lv.2 → 삭제)
    // (2026-12-12 사용자) 장착 미니언 중 랜덤 3장 → 3장이 모두 같은 종이면 그대로 세 칸 모두 머지 레벨 1(표시 Lv.2) + 대박 연출
    //   (이전: 2·3번째 칸만 다시 돌려 Lv.2, 또 같으면 Lv.3 → 다시 돌기·Lv.3 삭제). 장착 5종이면 1/25 = 4% (한 번 지급마다)
    public const int JACKPOT_MERGE_LEVEL = 1;

    // 랜덤 3장. rand(n) = 0 ~ n-1 (테스트에서 바꿔 넣음)
    public static string[] RollHand(IList<string> pool, System.Func<int, int> rand = null)
    {
        if (rand == null)
            rand = n => Random.Range(0, n);
        if (pool == null || pool.Count == 0)
            return new string[0];
        string[] hand = new string[OFFER_COUNT];
        for (int i = 0; i < OFFER_COUNT; i++)
            hand[i] = pool[rand(pool.Count)];
        return hand;
    }

    // (2026-12-16 사용자) 잭팟 다시 돌기 결과: 첫 칸 = 3장 맞은 미니언, 나머지 2칸 = 장착 미니언 중 완전 랜덤 (세 칸 모두 머지 레벨 1)
    public static string[] RollJackpotHand(string first, IList<string> pool, System.Func<int, int> rand = null)
    {
        if (rand == null)
            rand = n => Random.Range(0, n);
        string[] hand = new string[OFFER_COUNT];
        hand[0] = first;
        for (int i = 1; i < OFFER_COUNT; i++)
            hand[i] = pool != null && pool.Count > 0 ? pool[rand(pool.Count)] : first;
        // (2026-12-20 사용자) 다시 돈 결과가 또 3장 같은 종이면 안 됨 → 마지막 칸을 다른 종으로 (장착 미니언이 한 종뿐이면 그대로)
        if (IsAllSame(hand) && pool != null)
        {
            List<string> others = new List<string>();
            foreach (string k in pool)
                if (k != first)
                    others.Add(k);
            if (others.Count > 0)
                hand[OFFER_COUNT - 1] = others[rand(others.Count)];
        }
        return hand;
    }

    public static bool IsAllSame(string[] keys)
    {
        for (int i = 1; i < keys.Length; i++)
            if (keys[i] != keys[0])
                return false;
        return keys.Length > 0;
    }

    public static bool IsJackpot(string[] hand) => hand != null && hand.Length == OFFER_COUNT && IsAllSame(hand);
    public static int GetHandMergeLevel(string[] hand) => IsJackpot(hand) ? JACKPOT_MERGE_LEVEL : 0;

    public readonly List<OfferCard> hand = new List<OfferCard>(); // 들고 있는 카드. 사용한 칸은 null (카드 자리가 밀리지 않게)

    [Header("씬 연결 (비우면 실행 중 생성)")]
    public Canvas canvas;                 // 드래그 그림을 그릴 캔버스 (비우면 상위 캔버스)
    public RectTransform cardContainer;   // 카드가 놓일 곳 (HorizontalLayoutGroup 권장)
    public MinionOfferCard cardTemplate;  // 카드 하나 (꺼 둔 채로 두면 복사해서 씀)
    public Button nextButton;             // 브레이크타임 Next 버튼
    public MinionOfferCardInfo cardInfo;  // (2026-11-21) 카드를 누르면 위에 미니언 설명 (비우면 하위에서 찾고, 없으면 생성)
    public SlimeExpBuyPanel expBuyPanel;   // (2026-11-22) 카드 줄 왼쪽 슬라임 레벨·경험치 구매 (비우면 하위에서 찾고, 없으면 생성)
    [Tooltip("카드 다시 뽑기 버튼. (2026-11-25) 브레이크타임 내내 보임: 용사 강화 보너스 무료 → 한 판 무료 2번 → 광고 3번 (RerollCounter.BreakOffer), 다 쓰면 숨김. 씬 OfferButtons/RerollButton (메뉴 Tools/InGame/Add Offer Reroll Button으로 생성, 모양·위치는 씬에서 수정)")]
    public Button rerollButton;
    [Tooltip("(2026-12-12) 같은 종 3장 = '확정' 배너 + 축하 연출 (씬 MinionOfferPanel/JackpotFx, 메뉴 Tools/InGame/Add Offer Jackpot Fx)")]
    public OfferJackpotFx jackpotFx;
    [Tooltip("(2026-12-28) 잭팟 카드 2장을 쓰면 오른쪽에서 나오는 [광고 보고 주사위 코인 +3] (싱글, 메뉴 Tools/InGame/Add Jackpot Ad Coin Panel)")]
    public JackpotAdCoinPanel jackpotAdCoinPanel;
    public TMPro.TMP_Text rerollCount; // 남은 횟수 "2/2" (무료 단계 = 무료 남은/2, 광고 단계 = 광고 남은/3, 용사 강화 보너스면 "무료"). 비우면 횟수를 버튼 글씨에 붙임
    [Tooltip("(2026-12-13) 멀티: 다시 뽑기 값 칸(PricePanel)의 주사위 코인 아이콘 → [아이콘] 2 (횟수 없음). 싱글은 숨김. 메뉴 Tools/Multi/Add Reroll Dice Icon")]
    public Image rerollDiceIcon;
    public Image rerollAdImage;  // 광고 아이콘: 무료를 다 쓰고 광고를 봐야 할 때만 보임 (보너스 무료면 숨김)
    [Header("(2026-12-17) 멀티 슬롯 잠금 (메뉴 Tools/Multi/Add Slot Lock Button)")]
    [Tooltip("잠그기 버튼: 주사위 코인 MULTI_SLOT_LOCK_DICE_COIN개 → 다음 wave 시작 때 한 번 슬롯이 안 돌고 풀림. 잠긴 상태에서 누르면 풀림. 싱글은 숨김")]
    public Button slotLockButton;
    public TMPro.TMP_Text slotLockText;     // "잠그기" / "잠금 해제" (번역 Offer_SlotLock·Offer_SlotUnlock)
    public GameObject slotLockPrice;        // 값 칸 [주사위 코인] 1 (잠긴 상태에선 숨김)
    public GameObject slotLockMark;         // 카드 줄 위 자물쇠 표시 (잠긴 동안만 켬)
    public int freeRerolls;   // 용사 강화 BreakRerollChance 보너스 무료 다시 뽑기 (최대 1, 쌓이지 않음, 먼저 씀)
    TMPro.TMP_Text rerollText;
    string rerollLabel;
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
        // (2026-12-13) Next 버튼은 없어도 됨 (멀티 MultiGameUI = Next 없음). 예전엔 비어 있으면 기본 UI(MinionOfferCanvas)를 통째로 새로 만들어 씬 UI와 겹쳤음
        if (cardContainer == null || cardTemplate == null)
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
                nextButton != null ? nextButton.GetComponent<Image>()?.sprite : null, diceIcon != null ? diceIcon.sprite : null);
        }
        expBuyPanel.Init();
        if (nextButton != null)
        {
            nextButton.onClick.AddListener(OnClickedNext);
            nextButton.gameObject.SetActive(false);
        }
        else if (!MultiGame.IsRuleActive)
            Debug.LogWarning("[MinionOfferSystem] nextButton(Next) 연결 없음 → 싱글은 wave를 시작할 수 없음 (SingleGameUI 씬 확인)");
        // (2026-11-26) 다시 뽑기 버튼은 씬 오브젝트만 씀 (실행 중 생성 안 함, CLAUDE.md UI 작성 규칙)
        if (rerollButton == null)
        {
            if (!MultiGame.IsRuleActive) // (2026-12-22 사용자) 멀티 = 다시 뽑기 버튼 뺌 (카드를 다 쓰면 자동 새로 뽑기만)
                Debug.LogWarning("[MinionOfferSystem] rerollButton 연결 없음 → 메뉴 Tools/InGame/Add Offer Reroll Button 실행 후 씬 저장");
        }
        else
        {
            rerollButton.onClick.AddListener(OnClickedReroll);
            rerollButton.gameObject.SetActive(false);
            if (rerollDiceIcon != null) // 싱글 = 횟수 표시 (멀티는 UpdateMultiRerollButton이 켬)
                rerollDiceIcon.gameObject.SetActive(false);
        }
        if (slotLockButton != null)
        {
            slotLockButton.onClick.AddListener(OnClickedSlotLock);
            slotLockButton.gameObject.SetActive(false);
        }
        else if (MultiGame.IsRuleActive)
            Debug.LogWarning("[MinionOfferSystem] slotLockButton 연결 없음 → 메뉴 Tools/Multi/Add Slot Lock Button 실행 후 MultiGameUI 씬 저장");
        if (slotLockMark != null)
            slotLockMark.SetActive(false);
        SetPanelActive(GameManager.Instance != null && GameManager.Instance.isBreakTime);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<DiceCoinEvent>(OnDiceCoin);
        GameEventBus.Subscribe<DragStartEvent>(OnFieldDragStart);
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
        if (Instance == this)
            Instance = null;
    }

    int lastDealtWaveIdx = -1; // 부활로 같은 wave 브레이크타임가 다시 와도 카드를 또 주지 않음
    // 테스트 전용(웨이브 전환): 다음 브레이크타임에 카드·주사위 코인을 다시 지급하게
    public void ResetDealForTest() => lastDealtWaveIdx = -1;

    // 지금 브레이크타임의 주사위 코인 초기화(WAVE_DICE_COIN + 보너스)가 끝났는지 → 이후 얻은 보상 코인은 즉시 지급 (Slime.AddRewardDiceCoin)
    // (2026-12-13) 멀티: 브레이크타임이 없어서 게임이 시작된 뒤엔 항상 즉시
    public static bool IsBreakDiceGranted =>
        Instance != null && GameManager.Instance != null
        && (MultiGame.IsRuleActive ? Instance.multiBegun
            : GameManager.Instance.isBreakTime && Instance.lastDealtWaveIdx == GameManager.Instance.breakTimeNextWaveIdx);

    #region (2026-12-13 사용자) 멀티 진행 방식: 브레이크타임 없이 카드·코인 UI를 계속 보여 줌 (MultiGame 상수)
    bool multiBegun;
    int multiDiceWaveIdx; // 주사위 코인 +3을 마지막으로 준 wave (부활로 같은 wave가 다시 시작돼도 한 번만)

    // 지금 카드를 놓고·다시 뽑고·새로 받을 수 있는 때 (싱글 = 브레이크타임, 멀티 = 게임 중 언제나)
    public static bool CanUseOffersNow => GameManager.Instance != null
        && (MultiGame.IsRuleActive ? Instance != null && Instance.multiBegun && GameManager.Instance.isPlaying && !MultiMarketController.IsOpen : GameManager.Instance.isBreakTime);

    // GameManager.StartGame (wave 1 시작 직전): 주사위 코인 MULTI_START_DICE_COIN(+ 용사 강화 시작 코인 등 모아 둔 보너스) + 카드 3장
    public void BeginMulti()
    {
        multiBegun = true;
        multiDiceWaveIdx = 0;
        slotLocked = false;
        // (2026-12-13) 하단 카드 창을 먼저 켬 → 꺼진 채 카드를 주면 슬롯머신이 안 돌고(PlaySpin은 켜진 카드만) 대박 연출 코루틴도 못 시작했음
        GameBottomUI.Instance?.BeginMulti();
        SetPanelActive(true);
        Slime slime = Slime.Instance;
        int bonus = slime.bonusDiceCoinNextBreak;
        slime.bonusDiceCoinNextBreak = 0;
        slime.AddDiceCoin(MultiGame.MULTI_START_DICE_COIN + bonus - slime.diceCoin);
        DealOffers();
        RuneRewardSystem.TryOpen();
        MinionGearRewardSystem.TryOpen();
    }

    // wave 시작 (wave 2부터): 주사위 코인 +MULTI_WAVE_DICE_COIN, 코인 칸에 "+3"
    void OnMultiWaveStart(WaveStartEvent e)
    {
        SetPanelActive(true);
        if (e.waveIdx <= multiDiceWaveIdx)
            return;
        ItemSupplySystem.OnWavesCleared(Mathf.Max(multiDiceWaveIdx, 0), e.waveIdx); // (2026-12-19 사용자) 끝난 wave = 룬·보급품 (wave idx = 끝난 wave 수)
        multiDiceWaveIdx = e.waveIdx;
        int gained = Slime.Instance.AddDiceCoin(MultiGame.MULTI_WAVE_DICE_COIN); // 최대 보유 수까지만
        DiceCoinPanel panel = FindFirstObjectByType<DiceCoinPanel>();
        if (panel != null && gained > 0)
            panel.ShowGain(gained);
        // (2026-12-17 사용자) wave 시작 = 슬롯 자동 스핀 (잠겨 있으면 카드 그대로). 끌고 있던 카드는 손에서 떨어져 나가 놓을 때까지 들고 있음 (EndCardDrag)
        // (2026-12-27 사용자) 잠금은 wave 시작 한 번만 막고 풀림 → 계속 지키려면 wave마다 다시 잠금
        if (slotLocked)
        {
            slotLocked = false;
        }
        else
        {
            SoundManager.Play(SFXType.CardFlip);
            DealOffers();
        }
    }

    // ---- (2026-12-17 사용자) 슬롯 잠금: 코인 1개로 잠그기 → 다음 wave 시작 때 한 번 안 돌고 자동으로 풀림. 다시 누르면 풀림 (코인 안 돌려줌). 새로 받으면(다 씀·다시 뽑기) 풀림
    public bool slotLocked { get; private set; }

    public void OnClickedSlotLock()
    {
        if (!MultiGame.IsRuleActive || !CanUseOffersNow)
            return;
        if (slotLocked)
        {
            slotLocked = false;
            SoundManager.Play(SFXType.CardFlip);
            return;
        }
        if (Slime.Instance.diceCoin < MultiGame.MULTI_SLOT_LOCK_DICE_COIN)
        {
            ToastCanvas.Toast(TranslateManager.GetText("ItemSupply_NotEnoughDiceCoin")); // (2026-12-19) "주사위 코인이 부족합니다." (이전 영어 고정)
            return;
        }
        if (!hand.Exists(c => c != null))
            return;
        FinishAllSpins(); // 도는 중이면 결과를 바로 보여 주고 잠금
        Slime.Instance.AddDiceCoin(-MultiGame.MULTI_SLOT_LOCK_DICE_COIN);
        slotLocked = true;
        SoundManager.Play(SFXType.CardFlip);
    }

    // 잠금 버튼·자물쇠 표시 (Update에서, 멀티만)
    void UpdateSlotLockUI(bool show)
    {
        bool showButton = show && MultiGame.IsRuleActive && slotLockButton != null;
        if (slotLockButton != null && slotLockButton.gameObject.activeSelf != showButton)
            slotLockButton.gameObject.SetActive(showButton);
        bool mark = MultiGame.IsRuleActive && multiBegun && slotLocked;
        if (slotLockMark != null && slotLockMark.activeSelf != mark)
            slotLockMark.SetActive(mark);
        if (!showButton)
            return;
        slotLockButton.interactable = slotLocked
            || (Slime.Instance != null && Slime.Instance.diceCoin >= MultiGame.MULTI_SLOT_LOCK_DICE_COIN && hand.Exists(c => c != null));
        if (slotLockText != null)
        {
            string label = TranslateManager.GetText(slotLocked ? "Offer_SlotUnlock" : "Offer_SlotLock");
            if (slotLockText.text != label)
                slotLockText.text = label;
        }
        if (slotLockPrice != null && slotLockPrice.activeSelf == slotLocked)
            slotLockPrice.SetActive(!slotLocked);
    }

    // 다시 뽑기 = 주사위 코인 MULTI_REROLL_DICE_COIN개 (횟수 제한·광고 없음)
    void MultiReroll()
    {
        if (!CanUseOffersNow)
            return;
        if (Slime.Instance.diceCoin < MultiGame.MULTI_REROLL_DICE_COIN)
        {
            ToastCanvas.Toast(TranslateManager.GetText("ItemSupply_NotEnoughDiceCoin")); // (2026-12-19) "주사위 코인이 부족합니다." (이전 영어 고정)
            return;
        }
        Slime.Instance.AddDiceCoin(-MultiGame.MULTI_REROLL_DICE_COIN);
        SoundManager.Play(SFXType.CardFlip);
        DealOffers();
    }
    #endregion

    // wave 클리어(또는 게임 시작) → 다음 wave 브레이크타임: 카드 3장 + 주사위 코인 WAVE_DICE_COIN개
    void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        if (MultiGame.IsRuleActive)
            return; // 멀티는 브레이크타임 없음 (테스트 이동 등으로 와도 코인을 다시 맞추지 않음)
        SetPanelActive(true); // 부활로 같은 wave 브레이크타임가 다시 와도 패널은 켬
        if (e.nextWaveIdx > lastDealtWaveIdx)
            ItemSupplySystem.OnWavesCleared(e.nextWaveIdx - 1, e.nextWaveIdx); // (2026-12-19 사용자) 방금 끝난 wave(= nextWaveIdx번) = 룬(5·15…)·보급품(10·20…) 지급. 이어하기도 그 wave만
        RuneRewardSystem.TryOpen(); // 룬 보상
        MinionGearRewardSystem.TryOpen(); // (2026-12-29) 미니언 장비 (룬 보상이 있으면 그게 끝난 뒤, 밀린 것도 여기서 다시)
        ItemSupplySystem.TryOpen(); // 보급품 창 (룬 보상이 있으면 그게 끝난 뒤)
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
        if (MultiGame.IsRuleActive)
        {
            MultiReroll();
            return;
        }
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
        if (!CanUseOffersNow)
            return;
        SoundManager.Play(SFXType.CardFlip);
        DealOffers();
    }

    public bool CanReroll => MultiGame.IsRuleActive || freeRerolls > 0 || RerollCounter.BreakOffer.CanReroll;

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
        if (MultiGame.IsRuleActive)
        {
            OnMultiWaveStart(e); // 멀티: 패널은 계속 켜 둠
            return;
        }
        SetPanelActive(false);
        HideCardInfo();
        HideJackpotAdCoin(false);
        if (nextButton != null)
            nextButton.gameObject.SetActive(false); // Next 표시는 이 오브젝트의 Update가 하므로 꺼지기 전에 직접 숨김
        if (rerollButton != null)
            rerollButton.gameObject.SetActive(false);
    }

    // 패널 = 이 오브젝트(MinionOfferPanel). 실행 중 기본 모양(BuildUI)이면 Next 버튼이 하위에 있으므로 카드 줄만
    void SetPanelActive(bool active)
    {
        GameObject panel = nextButton != null && nextButton.transform.IsChildOf(transform) ? cardContainer.gameObject : gameObject;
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
        if (!inited || GameManager.Instance == null)
            return;
        bool multi = MultiGame.IsRuleActive;
        bool show = GameManager.Instance.isPlaying && (multi ? multiBegun : GameManager.Instance.isBreakTime)
            && !IsCardDragging && !MinionFieldController.Instance.IsDragging
            && !RuneRewardSystem.IsOpen // (2026-11-23) 룬 보상을 고르는 중엔 숨김
            && !MinionGearRewardSystem.IsOpen; // (2026-12-29) 미니언 장비를 고르는 중에도
        bool showNext = show && !multi; // (2026-12-13) 멀티: Next 버튼 없음 (wave는 방이 넘김)
        if (nextButton != null && nextButton.gameObject.activeSelf != showNext)
            nextButton.gameObject.SetActive(showNext);
        UpdateSlotLockUI(show);
        bool showReroll = show && CanReroll && rerollButton != null;
        if (showReroll && multi)
        {
            UpdateMultiRerollButton();
            return;
        }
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

    // (2026-12-13) 멀티 다시 뽑기 버튼: "다시 뽑기" + 값 "-1"(주사위 코인), 코인이 모자라면 누를 수 없음, 광고 아이콘 없음
    void UpdateMultiRerollButton()
    {
        if (!rerollButton.gameObject.activeSelf) // (2026-12-13) 켜는 줄이 빠져 멀티에선 버튼이 안 보였음
            rerollButton.gameObject.SetActive(true);
        rerollButton.interactable = Slime.Instance != null && Slime.Instance.diceCoin >= MultiGame.MULTI_REROLL_DICE_COIN;
        if (rerollText == null)
            foreach (TMPro.TMP_Text t in rerollButton.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t != rerollCount) { rerollText = t; break; }
        string label = TranslateManager.GetText("HeroUpgrade_RerollButton");
        if (rerollCount == null)
            label += $" (-{MultiGame.MULTI_REROLL_DICE_COIN})";
        if (rerollText != null && label != rerollLabel)
        {
            rerollLabel = label;
            rerollText.text = label;
        }
        if (rerollDiceIcon != null && !rerollDiceIcon.gameObject.activeSelf)
            rerollDiceIcon.gameObject.SetActive(true);
        if (rerollCount != null)
        {
            // (2026-12-13 사용자) 멀티 = 횟수 제한 없음 → 값만: [주사위 코인 아이콘] 2 (아이콘 연결이 없으면 "-2")
            string count = rerollDiceIcon != null ? MultiGame.MULTI_REROLL_DICE_COIN.ToString() : $"-{MultiGame.MULTI_REROLL_DICE_COIN}";
            if (rerollCount.text != count)
                rerollCount.text = count;
        }
        if (rerollAdImage != null && rerollAdImage.gameObject.activeSelf)
            rerollAdImage.gameObject.SetActive(false);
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

    // 장착 미니언 중 랜덤 OFFER_COUNT장 (같은 종이 겹칠 수 있음, 3장이 같으면 모두 Lv.2 = 잭팟)
    public void DealOffers() => DealOffers(null);

    // (2026-12-15 사용자) 판 이어하기: 브레이크 시작 때 받은 카드를 그대로 되돌림 (슬롯은 돌리지 않고 바로 보임, 잭팟이면 축하 연출)
    public void RestoreHand(IList<OfferCard> cards)
    {
        HideCardInfo();
        hand.Clear();
        pendingJackpot = false;
        pendingSpinFinal = null;
        HideJackpotAdCoin(true);
        jackpotHandActive = false; // 이어하기로 되돌린 카드는 광고 창 대상 아님
        jackpotAdCoinOffered = false;
        if (jackpotFx != null)
            jackpotFx.HideAll();
        if (cards != null)
            foreach (OfferCard c in cards)
                hand.Add(c != null ? new OfferCard(c.key, c.mergeLevel, c.discount) : null);
        FinishAllSpins();
        RefreshCards();
        ArrangeCards();
        jackpotHandStart = 0;
        foreach (MinionOfferCard card in this.cards)
            card.PlayDealPop();
    }

    // (2026-12-12) 테스트: 슬롯 3장이 같은 연출 강제
    public void DealJackpotForTest()
    {
        List<string> pool = new List<string>();
        foreach (UserMinion m in InGameDeck.Minions)
            if (m != null && !string.IsNullOrEmpty(m.key) && !pool.Contains(m.key))
                pool.Add(m.key);
        if (pool.Count == 0)
            return;
        string same = pool[Random.Range(0, pool.Count)];
        string[] forced = new string[OFFER_COUNT];
        for (int i = 0; i < OFFER_COUNT; i++)
            forced[i] = same;
        DealOffers(forced);
    }

    void DealOffers(string[] forced)
    {
        HideCardInfo();
        slotLocked = false; // (2026-12-17) 새 카드 = 잠금 풀림 (멀티)
        if (!KEEP_UNUSED_OFFERS)
            hand.Clear();
        else
            hand.RemoveAll(k => k == null);
        UserMinion[] equipped = InGameDeck.Minions;
        List<string> pool = new List<string>();
        foreach (UserMinion m in equipped)
            if (m != null && !string.IsNullOrEmpty(m.key))
                pool.Add(m.key);
        string[] rolled = forced ?? RollHand(pool);
        bool jackpot = IsJackpot(rolled);
        int mergeLevel = GetHandMergeLevel(rolled);
        string[] final = jackpot ? RollJackpotHand(rolled[0], pool) : rolled; // 잭팟: 다시 돈 결과가 실제 카드
        pendingJackpot = false; // 이전 지급의 대기 중 축하는 버림
        pendingSpinFinal = null; // 이전 지급의 안 돈 슬롯도 버림
        HideJackpotAdCoin(true);
        jackpotHandActive = jackpot;
        jackpotAdCoinOffered = false;
        if (jackpotFx != null)
            jackpotFx.HideAll();
        int handStart = hand.Count;
        for (int i = 0; i < final.Length; i++)
            hand.Add(new OfferCard(final[i], mergeLevel, RollCardDiscount(final[i])));
        FinishAllSpins();
        RefreshCards();
        ArrangeCards();
        jackpotHandStart = handStart;
        if (BuildSetting.SlotMachineOffer)
            StartSpins(equipped, final, jackpot, handStart);
        else
        {
            foreach (MinionOfferCard card in cards)
                card.PlayDealPop(); // 일반: 바로 나오고 높은 머지 레벨 카드만 튀어오름
            if (jackpot)
                PlayJackpotNow();
        }
    }

    // (2026-12-28 사용자) 잭팟 카드 3장 중 2장을 쓰면(남은 1장) 오른쪽에서 [광고 보고 주사위 코인 +3] 창 (JackpotAdCoinPanel)
    //   슬라임 체력이 JackpotAdCoinPanel.MIN_HP_LOST 이상 깎였을 때만, 잭팟 한 번에 한 번, 싱글만(튜토리얼 제외)
    bool jackpotHandActive;
    bool jackpotAdCoinOffered;

    void CheckJackpotAdCoin()
    {
        if (!jackpotHandActive || jackpotAdCoinOffered || MultiGame.IsRuleActive || !CanUseOffersNow)
            return;
        if (TutorialManager.Instance != null && TutorialManager.Instance.IsPlaying)
            return;
        int used = 0, left = 0;
        for (int i = 0; i < OFFER_COUNT; i++)
        {
            int idx = jackpotHandStart + i;
            if (idx >= hand.Count)
                break;
            if (hand[idx] == null) used++;
            else left++;
        }
        if (used < 2 || left == 0) // 다 쓰면 새 카드가 나오므로 남은 1장이 있을 때
            return;
        Slime slime = Slime.Instance;
        if (slime == null || slime.MaxHp - slime.CurHp < JackpotAdCoinPanel.MIN_HP_LOST)
            return;
        jackpotAdCoinOffered = true;
        if (jackpotAdCoinPanel == null)
        {
            Debug.LogWarning("[MinionOfferSystem] jackpotAdCoinPanel 미연결 (메뉴 Tools/InGame/Add Jackpot Ad Coin Panel)");
            return;
        }
        jackpotAdCoinPanel.Show();
    }

    void HideJackpotAdCoin(bool immediate)
    {
        if (jackpotAdCoinPanel == null)
            return;
        if (immediate)
            jackpotAdCoinPanel.HideImmediate();
        else
            jackpotAdCoinPanel.Hide();
    }

    // (2026-12-12) 잭팟: 마지막 칸이 멈추면 세 칸 모두 Lv.2 + "확정" 배너 + 대박 연출
    int jackpotHandStart;
    bool pendingJackpot;

    void PlayJackpotNow()
    {
        if (jackpotFx == null)
        {
            Debug.LogWarning("[MinionOfferSystem] jackpotFx 미연결 (메뉴 Tools/InGame/Add Offer Jackpot Fx)");
            return;
        }
        PlayJackpotCelebration();
    }

    void PlayJackpotCelebration()
    {
        if (jackpotFx == null)
            return;
        var rts = new List<RectTransform>();
        for (int i = 0; i < OFFER_COUNT; i++)
        {
            int idx = jackpotHandStart + i;
            if (idx < cards.Count && cards[idx] != null && cards[idx].gameObject.activeInHierarchy)
                rts.Add((RectTransform)cards[idx].transform);
        }
        jackpotFx.Play(rts);
    }


    // 튜토리얼이 손을 바꿀 때: 대기 중 축하 버림
    void CancelJackpot()
    {
        pendingJackpot = false;
        if (jackpotFx != null)
            jackpotFx.HideAll();
    }


    // 테스트·고르기 창: 축하 연출만 (카드 그대로)
    public void PreviewJackpotFx(OfferJackpotFxStyle style)
    {
        if (jackpotFx == null)
            return;
        jackpotFx.style = style;
        jackpotHandStart = 0;
        PlayJackpotNow();
    }

    // (2026-12-07) 슬롯머신 연출: 칸마다 장착 미니언 그림이 릴처럼 돌다가 왼쪽부터 차례로 멈춤.
    // (2026-12-16 사용자) 같은 종 3장이면 각 칸은 Lv.1로 멈춤 → 잠깐 뒤 대박 연출 + 통통 + 릴 소리와 함께 세 칸이 금색 프레임(Lv.2) 상태로 다시 돎
    //   → 첫 칸 = 맞은 미니언, 나머지 2칸 = 완전 랜덤 (RollJackpotHand)
    public const float SPIN_FIRST_STOP = 0.55f;      // 첫 칸이 멈추는 시간 (실제 시간)
    public const float SPIN_STOP_STEP = 0.28f;       // 다음 칸까지 간격
    public const float JACKPOT_RESPIN_DELAY = 0.45f; // 3장이 같게 멈춘 뒤 다시 돌기까지
    public const float JACKPOT_RESPIN_FIRST_STOP = 0.6f; // 다시 돈 뒤 첫 칸이 멈추는 시간
    public const float JACKPOT_RESPIN_STOP_STEP = 0.2f;  // 다시 돌 때 다음 칸까지 간격

    Coroutine jackpotCueCo;

    // (2026-12-13 사용자) 카드 줄이 꺼진 채 지급되면(싱글: 카드 창이 켜지기 전 브레이크타임 지급, 타일 선택 중 / 멀티: 용사 탭)
    // 슬롯을 건너뛰지 않고 켜질 때(OnEnable) 돌림 → 싱글은 브레이크타임마다 3칸 슬롯
    UserMinion[] pendingSpinEquipped;
    string[] pendingSpinFinal;
    bool pendingSpinJackpot;
    int pendingSpinHandStart;
    bool HasPendingSpin => pendingSpinFinal != null;
    public bool IsSpinningOrPending => HasPendingSpin || IsSpinning;

    void StartSpins(UserMinion[] equipped, string[] final, bool jackpot, int handStart)
    {
        pendingSpinFinal = null;
        if (!cardContainer.gameObject.activeInHierarchy)
        {
            pendingSpinEquipped = equipped;
            pendingSpinFinal = final;
            pendingSpinJackpot = jackpot;
            pendingSpinHandStart = handStart;
            return;
        }
        List<Sprite> pool = new List<Sprite>();
        foreach (UserMinion m in equipped)
        {
            MinionData d = m != null ? MinionManager.Instance.GetMinionData(m.key) : null;
            if (d != null && d.thum != null && !pool.Contains(d.thum))
                pool.Add(d.thum);
        }
        Sprite[] poolArr = pool.ToArray();
        if (final.Length == 0)
            return;
        float end = SPIN_FIRST_STOP + (OFFER_COUNT - 1) * SPIN_STOP_STEP + MinionOfferCard.STOP_DROP_TIME; // 마지막 칸이 자리 잡는 때
        float respin = end + JACKPOT_RESPIN_DELAY; // 잭팟: 세 칸이 다시 돌기 시작하는 때

        bool any = false;
        for (int i = 0; i < OFFER_COUNT && i < final.Length; i++)
        {
            int idx = handStart + i;
            if (idx >= cards.Count || idx >= hand.Count || hand[idx] == null || !cards[idx].gameObject.activeInHierarchy)
                continue;
            float stop = SPIN_FIRST_STOP + i * SPIN_STOP_STEP;
            var list = new List<MinionOfferCard.SpinStop> { new MinionOfferCard.SpinStop { spinStart = 0f, stopTime = stop } };
            if (jackpot) // 맞은 미니언 Lv.1로 멈춤 → respin에 금색 프레임 Lv.2인 채로 세 칸 다시 돎 → 왼쪽부터 멈춤
            {
                MinionData d = MinionManager.Instance.GetMinionData(final[0]); // 첫 결과는 세 칸 모두 맞은 미니언
                list[0] = new MinionOfferCard.SpinStop { spinStart = 0f, stopTime = stop, sprite = d != null ? d.thum : null, mergeLevel = 0 };
                list.Add(new MinionOfferCard.SpinStop { spinStart = respin, stopTime = respin + JACKPOT_RESPIN_FIRST_STOP + i * JACKPOT_RESPIN_STOP_STEP, spinMergeLevel = JACKPOT_MERGE_LEVEL });
            }
            cards[idx].PlaySpin(poolArr, list);
            any = true;
        }
        if (any)
            SoundManager.Play(SFXType.DrawItemRoll);
        if (jackpot && handStart < cards.Count)
        {
            pendingJackpot = true;
            if (isActiveAndEnabled) // 꺼져 있으면 코루틴을 못 시작 → 켜지거나 카드를 누를 때 FinishAllSpins가 바로 축하
                jackpotCueCo = StartCoroutine(JackpotCue(respin, handStart));
        }
    }

    // 잭팟: 3장이 같게 멈춘 뒤 = 대박 연출 + 세 칸 통통 + 릴 소리, 그 순간 카드는 금색 프레임으로 다시 돎 (MinionOfferCard.SpinRoutine)
    System.Collections.IEnumerator JackpotCue(float respin, int handStart)
    {
        float t = 0f;
        while (t < respin)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        for (int i = 0; i < OFFER_COUNT; i++)
        {
            int idx = handStart + i;
            if (idx < cards.Count && cards[idx] != null && cards[idx].IsSpinning)
                cards[idx].PlayJackpotCue();
        }
        SoundManager.Play(SFXType.DrawItemRoll);
        jackpotCueCo = null;
        pendingJackpot = false;
        PlayJackpotNow();
    }

    public bool IsSpinning => cards.Exists(c => c.IsSpinning);

    // (2026-12-12 사용자) 카드 그림 숨 쉬기 = 모든 칸이 멈춘 뒤 다같이 같은 박자로 시작 (MinionOfferCard.UpdateThumBreathe)
    // 칸이 멈출 때마다 갱신 → 마지막으로 멈춘 칸의 시간이 남음
    public float BreatheStartTime { get; private set; }
    public void MarkBreatheStart() => BreatheStartTime = Time.unscaledTime;

    // 도는 칸을 모두 바로 멈춤 (카드를 누르거나 끌 때, wave 시작·튜토리얼이 카드를 바꿀 때)
    public void FinishAllSpins()
    {
        if (HasPendingSpin) // 아직 안 돈 슬롯 = 결과 그대로 (잭팟이면 아래에서 바로 축하)
        {
            pendingJackpot |= pendingSpinJackpot;
            pendingSpinFinal = null;
        }
        if (jackpotCueCo != null)
        {
            StopCoroutine(jackpotCueCo);
            jackpotCueCo = null;
        }
        foreach (MinionOfferCard card in cards)
            card.FinishSpin(false);
        if (pendingJackpot) // 도는 중에 건너뜀 → 확정·축하를 바로
        {
            pendingJackpot = false;
            PlayJackpotNow();
        }
    }

    void OnEnable()
    {
        if (HasPendingSpin) // 대기 슬롯은 LateUpdate에서 (잭팟 축하는 슬롯이 멈출 때)
            return;
        // (2026-12-13) 도는 중에 카드 창이 꺼졌으면(타일 선택·멀티 탭 전환) 대박 연출 코루틴도 멈춤 → 다시 켜질 때 바로 축하
        if (pendingJackpot)
        {
            jackpotCueCo = null;
            pendingJackpot = false;
            PlayJackpotNow();
        }
    }

    // 카드 줄이 꺼진 채 지급됐으면 켜진 프레임에 대기 슬롯 시작 (렌더 전)
    void LateUpdate()
    {
        if (HasPendingSpin && cardContainer != null && cardContainer.gameObject.activeInHierarchy)
            StartSpins(pendingSpinEquipped, pendingSpinFinal, pendingSpinJackpot, pendingSpinHandStart);
    }

    // (2026-12-13) 카드 자리 = HorizontalLayoutGroup 설정(간격·여백·정렬)대로 코드가 직접 계산 (카드 줄이 꺼져 있어도 바로)
    //   예전엔 레이아웃을 잠깐 켜서 다시 계산했는데, 카드 창이 막 켜지는 순간 등엔 레이아웃이 조용히 건너뛰어 3장이 한 자리에 겹쳤음
    //   레이아웃 컴포넌트는 꺼 둠 → 카드를 쓰거나 드래그해도 나머지 카드는 제자리
    void ArrangeCards()
    {
        HorizontalLayoutGroup layout = cardContainer.GetComponent<HorizontalLayoutGroup>();
        if (layout == null)
            return;
        layout.enabled = false;
        var list = new List<RectTransform>();
        for (int i = 0; i < cards.Count && i < hand.Count; i++)
            if (hand[i] != null && cards[i] != null)
                list.Add((RectTransform)cards[i].transform);
        if (list.Count == 0)
            return;
        Rect area = cardContainer.rect;
        RectOffset pad = layout.padding;
        float total = layout.spacing * (list.Count - 1);
        foreach (RectTransform rt in list)
            total += rt.sizeDelta.x;
        int align = (int)layout.childAlignment;
        float hFactor = (align % 3) * 0.5f;   // 왼 0, 가운데 0.5, 오른 1
        float vFactor = (align / 3) * 0.5f;   // 위 0, 가운데 0.5, 아래 1
        float innerW = area.width - pad.horizontal;
        float innerH = area.height - pad.vertical;
        float x = pad.left + (innerW - total) * hFactor;
        foreach (RectTransform rt in list)
        {
            Vector2 size = rt.sizeDelta;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); // 레이아웃 그룹과 같은 기준 (왼쪽 위)
            float top = pad.top + (innerH - size.y) * vFactor;
            rt.anchoredPosition = new Vector2(x + size.x * rt.pivot.x, -(top + size.y * (1f - rt.pivot.y)));
            x += size.x + layout.spacing;
        }
    }

    // ---- (2026-12-17 사용자) 카드 드래그: 끄는 동안 손이 새로 바뀌면(멀티 wave 시작 스핀) 끌던 카드는 손에서 떨어져 나감
    //   → 놓은 곳이 칸이면 그 카드로 소환·합성(코인 차감), 아니면 사라짐 (손의 새 카드는 그대로)
    OfferCard dragCard;
    int dragHandIdx = -1;

    public void BeginCardDrag(int handIdx)
    {
        dragHandIdx = handIdx;
        dragCard = handIdx >= 0 && handIdx < hand.Count ? hand[handIdx] : null;
        if (dragCard != null) // (2026-12-21 사용자) 끄는 동안 그 종이 강해지는 칸 표시 (레이 = 가운데 칸)
            TileManager.Instance?.ShowBonusTiles(MinionData.GetMinionData(dragCard.key));
    }

    public void EndCardDrag(Vector2 worldPos)
    {
        TileManager.Instance?.HideBonusTiles();
        OfferCard card = dragCard;
        int idx = dragHandIdx;
        dragCard = null;
        dragHandIdx = -1;
        if (card == null)
            return;
        if (idx >= 0 && idx < hand.Count && hand[idx] == card)
        {
            TryPlace(idx, worldPos); // 실패하면 카드는 그대로 남음
            return;
        }
        if (CanUseOffersNow)
            PlaceCard(card, -1, worldPos); // 떨어져 나간 카드: 실패하면 그냥 사라짐
    }

    // 카드를 worldPos에 놓기. 성공하면 카드 사용
    public bool TryPlace(int handIdx, Vector2 worldPos)
    {
        if (handIdx < 0 || handIdx >= hand.Count || hand[handIdx] == null)
            return false;
        if (!PlaceCard(hand[handIdx], handIdx, worldPos))
            return false;
        hand[handIdx] = null; // 자리 유지 (RemoveAt하면 뒤 카드가 앞으로 당겨짐)
        RefreshCards(); // (코인 0장 카드면 DiceCoinEvent가 안 옴)
        CheckJackpotAdCoin();
        // (2026-11-23) 카드를 모두 쓰면 (브레이크타임 중) 새 카드 OFFER_COUNT장 (2026-12-17 멀티: 잠겨 있어도 → 잠금 풀림)
        if (hand.TrueForAll(c => c == null) && CanUseOffersNow)
            DealOffers();
        return true;
    }

    // 카드 한 장을 칸에 소환·합성 + 코인 차감 (손은 건드리지 않음). handIdx = 튜토리얼 칸 제한용 (-1이면 제한 없음)
    bool PlaceCard(OfferCard card, int handIdx, Vector2 worldPos)
    {
        string key = card.key;
        int cardLevel = card.mergeLevel;
        // (2026-12-06) 칸 콜라이더 밖(칸 사이 틈)이어도 칸 간격 × 드롭 비율 안이면 가장 가까운 칸
        TileManager tm = TileManager.Instance;
        float snap = tm.TileSpacing * (MinionFieldController.Instance != null ? MinionFieldController.Instance.dropSnapRatio : 0.7f);
        Tile tile = tm.GetNearestTile(worldPos) ?? tm.GetClosestTileWithin(worldPos, snap);
        if (tile == null)
            return false;
        if (handIdx >= 0 && cardDropFilter != null && !cardDropFilter(handIdx, tile)) // 튜토리얼: 지정한 칸에만
            return false;
        int price = card.Price;
        if (Slime.Instance.diceCoin < price)
        {
            ToastCanvas.Toast(TranslateManager.GetText("ItemSupply_NotEnoughDiceCoin")); // (2026-12-19) "주사위 코인이 부족합니다." (이전 영어 고정)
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

        Slime.Instance.AddDiceCoin(-price); // DiceCoinEvent → RefreshCards
        SlimeManageCanvas.Instance?.UpdateCanvas(); // (2026-11-28) 씬에서 지워도 됨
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
        CancelJackpot();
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
        CancelJackpot();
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

    // (2026-12-15 사용자) 골드(CoinPanel) 숨기기 삭제: 처치 골드로 아이템 상점 구매 → 브레이크타임 자원 줄에 다시 표시
}
