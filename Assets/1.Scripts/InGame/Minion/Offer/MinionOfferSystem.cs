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
    // (2026-12-09 사용자) 같은 종 장수 제한(이전 MAX_SAME_OFFER 2) 삭제 → 같은 종 3장이 나오면 슬롯머신 보너스(RollHandStages)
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
    //   장착 미니언 중 랜덤 3장 → 3장이 모두 같은 종이면 첫 칸은 그대로(Lv.1), 2·3번째 칸만 다시 돌림 = 머지 레벨 1(표시 Lv.2)
    //   → 다시 돌린 결과도 3장이 모두 같은 종이면 한 번 더 = 머지 레벨 2(표시 Lv.3), 여기서 끝 (JACKPOT_MAX_MERGE_LEVEL)
    //   장착 5종이면 Lv.2 확률 = 1/25 × 24/25 = 3.84%, Lv.3 = 1/25 × 1/25 = 0.16% (한 번 지급마다)
    public const int JACKPOT_MAX_MERGE_LEVEL = 2;

    // 지급 단계: [0] = 처음 3장, [k] = k번째 다시 돌린 결과 (첫 칸은 계속 같음). 마지막 단계가 실제 카드,
    // 2·3번째 칸의 머지 레벨 = 단계 수 - 1. rand(n) = 0 ~ n-1 (테스트에서 바꿔 넣음)
    public static List<string[]> RollHandStages(IList<string> pool, System.Func<int, int> rand = null)
    {
        if (rand == null)
            rand = n => Random.Range(0, n);
        var stages = new List<string[]>();
        if (pool == null || pool.Count == 0)
            return stages;
        string[] cur = new string[OFFER_COUNT];
        for (int i = 0; i < OFFER_COUNT; i++)
            cur[i] = pool[rand(pool.Count)];
        stages.Add(cur);
        while (stages.Count - 1 < JACKPOT_MAX_MERGE_LEVEL && IsAllSame(cur))
        {
            string[] next = (string[])cur.Clone();
            for (int i = 1; i < OFFER_COUNT; i++)
                next[i] = pool[rand(pool.Count)];
            stages.Add(next);
            cur = next;
        }
        return stages;
    }

    public static bool IsAllSame(string[] keys)
    {
        for (int i = 1; i < keys.Length; i++)
            if (keys[i] != keys[0])
                return false;
        return keys.Length > 0;
    }

    // 단계 결과의 칸별 머지 레벨 (첫 칸 0, 나머지 = 다시 돌린 횟수)
    public static int GetStageMergeLevel(int cardIdx, int stageIdx) => cardIdx == 0 ? 0 : stageIdx;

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
    public TMPro.TMP_Text rerollCount; // 남은 횟수 "2/2" (무료 단계 = 무료 남은/2, 광고 단계 = 광고 남은/3, 용사 강화 보너스면 "무료"). 비우면 횟수를 버튼 글씨에 붙임
    public Image rerollAdImage;  // 광고 아이콘: 무료를 다 쓰고 광고를 봐야 할 때만 보임 (광고 제거 구매자·보너스 무료면 숨김)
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

    // 장착 미니언 중 랜덤 OFFER_COUNT장 (같은 종이 겹칠 수 있음, 3장이 같으면 다시 돌림 = RollHandStages)
    public void DealOffers()
    {
        HideCardInfo();
        if (!KEEP_UNUSED_OFFERS)
            hand.Clear();
        else
            hand.RemoveAll(k => k == null);
        UserMinion[] equipped = UserDataManager.Instance.userMinionManager.userMinionData.equiptedMinions;
        List<string> pool = new List<string>();
        foreach (UserMinion m in equipped)
            if (m != null && !string.IsNullOrEmpty(m.key))
                pool.Add(m.key);
        List<string[]> stages = RollHandStages(pool);
        int handStart = hand.Count;
        if (stages.Count > 0)
        {
            string[] final = stages[stages.Count - 1];
            for (int i = 0; i < final.Length; i++)
                hand.Add(new OfferCard(final[i], GetStageMergeLevel(i, stages.Count - 1), RollCardDiscount(final[i])));
        }
        FinishAllSpins();
        RefreshCards();
        ArrangeCards();
        if (BuildSetting.SlotMachineOffer)
            StartSpins(equipped, stages, handStart);
        else
            foreach (MinionOfferCard card in cards)
                card.PlayDealPop(); // 일반: 바로 나오고 높은 머지 레벨 카드만 튀어오름
    }

    // (2026-12-07) 슬롯머신 연출: 칸마다 장착 미니언 그림이 릴처럼 돌다가 왼쪽부터 차례로 멈춤.
    // (2026-12-09) 같은 종 3장이면 잠깐 멈춘 뒤 첫 칸이 통통 → 2·3번째 칸만 다시 돌아 Lv.2(또 3장이면 Lv.3)로 멈춤
    public const float SPIN_FIRST_STOP = 0.55f;      // 첫 칸이 멈추는 시간 (실제 시간)
    public const float SPIN_STOP_STEP = 0.28f;       // 다음 칸까지 간격
    public const float SPIN_RESPIN_PAUSE = 0.5f;     // 3장이 같게 멈춘 뒤 다시 돌기 전 쉬는 시간
    public const float SPIN_RESPIN_FIRST_STOP = 0.8f; // 다시 돌기 시작부터 2번째 칸이 멈출 때까지

    Coroutine jackpotCueCo;

    void StartSpins(UserMinion[] equipped, List<string[]> stages, int handStart)
    {
        List<Sprite> pool = new List<Sprite>();
        foreach (UserMinion m in equipped)
        {
            MinionData d = m != null ? MinionManager.Instance.GetMinionData(m.key) : null;
            if (d != null && d.thum != null && !pool.Contains(d.thum))
                pool.Add(d.thum);
        }
        Sprite[] poolArr = pool.ToArray();
        if (stages.Count == 0)
            return;

        // 단계마다 칸별 (도는 시작, 멈추는 시간)
        var starts = new List<float> { 0f };
        var stops = new List<float[]>();
        float[] first = new float[OFFER_COUNT];
        for (int i = 0; i < OFFER_COUNT; i++)
            first[i] = SPIN_FIRST_STOP + i * SPIN_STOP_STEP;
        stops.Add(first);
        for (int k = 1; k < stages.Count; k++)
        {
            float start = stops[k - 1][OFFER_COUNT - 1] + SPIN_RESPIN_PAUSE;
            float[] st = new float[OFFER_COUNT];
            for (int i = 1; i < OFFER_COUNT; i++)
                st[i] = start + SPIN_RESPIN_FIRST_STOP + (i - 1) * SPIN_STOP_STEP;
            starts.Add(start);
            stops.Add(st);
        }

        bool any = false;
        for (int i = 0; i < OFFER_COUNT; i++)
        {
            int idx = handStart + i;
            if (idx >= cards.Count || idx >= hand.Count || hand[idx] == null || !cards[idx].gameObject.activeInHierarchy)
                continue;
            var list = new List<MinionOfferCard.SpinStop>();
            int lastStage = i == 0 ? 0 : stages.Count - 1; // 첫 칸은 처음 한 번만 돎
            for (int k = 0; k <= lastStage; k++)
            {
                MinionData d = MinionManager.Instance.GetMinionData(stages[k][i]);
                list.Add(new MinionOfferCard.SpinStop
                {
                    spinStart = starts[k],
                    stopTime = stops[k][i],
                    sprite = d != null ? d.thum : null,
                    mergeLevel = GetStageMergeLevel(i, k),
                });
            }
            cards[idx].PlaySpin(poolArr, list);
            any = true;
        }
        if (any)
            SoundManager.Play(SFXType.DrawItemRoll);
        if (stages.Count > 1 && handStart < cards.Count)
            jackpotCueCo = StartCoroutine(JackpotCue(cards[handStart], starts));
    }

    // 다시 돌기 시작할 때마다: 첫 칸(같은 종의 기준) 통통 + 릴 소리
    System.Collections.IEnumerator JackpotCue(MinionOfferCard firstCard, List<float> starts)
    {
        float t = 0f;
        for (int k = 1; k < starts.Count; k++)
        {
            while (t < starts[k])
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            SoundManager.Play(SFXType.DrawItemRoll);
            if (firstCard != null && firstCard.gameObject.activeInHierarchy)
                firstCard.PlayJackpotCue();
        }
        jackpotCueCo = null;
    }

    public bool IsSpinning => cards.Exists(c => c.IsSpinning);

    // 도는 칸을 모두 바로 멈춤 (카드를 누르거나 끌 때, wave 시작·튜토리얼이 카드를 바꿀 때)
    public void FinishAllSpins()
    {
        if (jackpotCueCo != null)
        {
            StopCoroutine(jackpotCueCo);
            jackpotCueCo = null;
        }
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
