using UnityEngine;
using UnityEngine.UI;

// (2026-12-13 사용자) 하단 게임 UI = 싱글·멀티 씬 분리 (Next 버튼 유무 등 서로 달라서)
//   싱글 = SingleGameUI 씬, 멀티 = MultiGameUI 씬의 BottomGameCanvas(캔버스) 루트에 붙음. InGame 씬에 추가로 불러옴
//   (SingleGameUI = GameManager.Awake, MultiGameUI = MultiMatchManager). 메뉴 Tools/InGame/Split Game UI Scenes로 InGame 씬에서 옮겨 만듦
//   - offerButtonObject = BreaktimePanel (카드·주사위 코인·경험치 구매·다시 뽑기·Next)
//   - heroSkillHud = wave 중 슬라임 스킬 바 (+ 스킬 설명 말풍선 SkillTooltip도 같은 씬)
//   - 멀티만: 하단 탭 [성장](기본, BreaktimePanel) / [용사](HeroSkillHud) = multiTabBar, HUD 자리 = multiHeroSkillHudSlot (탭 줄 위)
// 싱글: 브레이크타임 = 카드 창, wave 중 = 스킬 바. 타일 선택 중엔 둘 다 숨김(InGame BottomGameCanvas의 유닛·칸 정보)
public class GameBottomUI : MonoBehaviour
{
    public static GameBottomUI Instance { get; private set; }

    public GameObject offerButtonObject;
    public HeroSkillHud heroSkillHud;

    [Header("멀티만 (MultiGameUI 씬)")]
    [Tooltip("(2026-12-13) 켜면 탭 없이 카드 창(BreaktimePanel)과 스킬 바(HeroSkillHud)를 함께 보여 줌 — 둘의 위치는 씬 그대로(UI Picker '멀티 하단 한눈에' 후보). 끄면 [성장]/[용사] 탭 전환")]
    public bool multiShowBoth;
    public RectTransform multiHeroSkillHudSlot;
    public GameObject multiTabBar;
    public Button multiGrowthTabButton;
    public Button multiHeroTabButton;
    public Color multiTabOnColor = Color.white;
    public Color multiTabOffColor = new Color(0.55f, 0.55f, 0.55f);
    public enum MultiTab { Growth, Hero }
    public MultiTab CurrentMultiTab { get; private set; } = MultiTab.Growth;

    bool offerReady; // 싱글: 브레이크타임에만 true / 멀티: 게임이 시작되면 계속 true
    bool waveActive;
    bool Multi => MultiGame.IsRuleActive;

    void Awake()
    {
        Instance = this;
        // 다른 씬(InGame)의 카메라는 씬에 연결해 둘 수 없음 → 카메라 캔버스면 실행 중에 메인 카메라
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera == null)
            canvas.worldCamera = Camera.main;
    }

    void Start()
    {
        BottomGameCanvas.TileSelectionChanged += OnTileSelectionChanged;
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStartEvent);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStartEvent);
        if (offerButtonObject == null)
            Debug.LogWarning("[GameBottomUI] offerButtonObject(BreaktimePanel) 연결 없음 → 메뉴 Tools/InGame/Split Game UI Scenes");
        if (heroSkillHud == null && offerButtonObject != null)
            heroSkillHud = HeroSkillHud.Create(offerButtonObject.transform as RectTransform);
        if (Multi && multiShowBoth)
        {
            if (multiTabBar != null)
                multiTabBar.SetActive(false);
        }
        else if (Multi)
            SetupMultiTabs();
        else if (multiTabBar != null)
            multiTabBar.SetActive(false);
        UpdateObjects();
    }

    void OnDestroy()
    {
        BottomGameCanvas.TileSelectionChanged -= OnTileSelectionChanged;
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStartEvent);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStartEvent);
        if (Instance == this)
            Instance = null;
    }

    void OnTileSelectionChanged(bool selected) => UpdateObjects();

    void OnWaveStartEvent(WaveStartEvent e)
    {
        offerReady = WaveFlow.IsContinuous; // 멀티: wave 중에도 카드 창 (탭으로 전환). (2026-12-24) 싱글 연속 진행도 wave 중 카드 창 + 스킬 바 함께
        waveActive = true;
        UpdateObjects();
    }

    void OnBreakTimeStartEvent(BreakTimeStartEvent e)
    {
        offerReady = true;
        waveActive = false;
        UpdateObjects();
    }

    #region 멀티 탭
    void SetupMultiTabs()
    {
        if (multiTabBar == null || multiGrowthTabButton == null || multiHeroTabButton == null)
            Debug.LogWarning("[GameBottomUI] 멀티 탭 연결 없음 → 메뉴 Tools/Multi/Add Multi Rule UI 실행 후 씬 저장");
        if (multiGrowthTabButton != null)
            multiGrowthTabButton.onClick.AddListener(() => SelectMultiTab(MultiTab.Growth));
        if (multiHeroTabButton != null)
            multiHeroTabButton.onClick.AddListener(() => SelectMultiTab(MultiTab.Hero));
        if (heroSkillHud != null && multiHeroSkillHudSlot != null)
        {
            var hud = (RectTransform)heroSkillHud.transform;
            hud.anchorMin = multiHeroSkillHudSlot.anchorMin;
            hud.anchorMax = multiHeroSkillHudSlot.anchorMax;
            hud.pivot = multiHeroSkillHudSlot.pivot;
            hud.anchoredPosition = multiHeroSkillHudSlot.anchoredPosition;
        }
        RefreshMultiTabLook();
    }

    // 멀티 게임 시작 (MinionOfferSystem.BeginMulti, 카드 지급 전): 탭 = [성장], 카드 창을 켜 둬야 슬롯머신이 돎
    public void BeginMulti()
    {
        offerReady = true;
        waveActive = true;
        CurrentMultiTab = MultiTab.Growth;
        RefreshMultiTabLook();
        UpdateObjects();
    }

    public void SelectMultiTab(MultiTab tab)
    {
        if (CurrentMultiTab == tab)
            return;
        // (2026-12-13 사용자) 슬롯이 도는 중엔 [용사] 탭으로 못 감 (버튼도 흐리게, Update)
        if (tab == MultiTab.Hero && MinionOfferSystem.Instance != null && MinionOfferSystem.Instance.IsSpinningOrPending)
            return;
        CurrentMultiTab = tab; // 소리는 공용 클릭 소리(UIClickSound)
        RefreshMultiTabLook();
        UpdateObjects();
    }

    void Update()
    {
        if (!Multi || multiShowBoth || multiHeroTabButton == null)
            return;
        bool canHero = MinionOfferSystem.Instance == null || !MinionOfferSystem.Instance.IsSpinningOrPending;
        if (multiHeroTabButton.interactable != canHero)
            multiHeroTabButton.interactable = canHero;
    }

    // 고른 탭 = 밝게·조금 크게, 다른 탭 = 어둡게 (작은 효과라 코드)
    void RefreshMultiTabLook()
    {
        SetTabLook(multiGrowthTabButton, CurrentMultiTab == MultiTab.Growth);
        SetTabLook(multiHeroTabButton, CurrentMultiTab == MultiTab.Hero);
    }

    void SetTabLook(Button button, bool on)
    {
        if (button == null)
            return;
        if (button.targetGraphic != null)
            button.targetGraphic.color = on ? multiTabOnColor : multiTabOffColor;
        button.transform.localScale = on ? Vector3.one * 1.05f : Vector3.one;
    }
    #endregion

    void UpdateObjects()
    {
        bool tileSelected = BottomGameCanvas.TileSelected;
        bool ready = offerReady && !tileSelected;
        if (Multi && multiShowBoth) // 한눈에: 카드 창 + 스킬 바 함께 (탭 없음)
        {
            if (offerButtonObject != null)
                offerButtonObject.SetActive(ready);
            if (heroSkillHud != null)
                heroSkillHud.gameObject.SetActive(ready && waveActive);
            if (multiTabBar != null)
                multiTabBar.SetActive(false);
            return;
        }
        if (Multi)
        {
            // 탭에 따라 카드 창 / 스킬 바 중 하나
            if (offerButtonObject != null)
                offerButtonObject.SetActive(ready && CurrentMultiTab == MultiTab.Growth);
            if (heroSkillHud != null)
                heroSkillHud.gameObject.SetActive(ready && waveActive && CurrentMultiTab == MultiTab.Hero);
            if (multiTabBar != null)
                multiTabBar.SetActive(ready);
            return;
        }
        if (offerButtonObject != null)
            offerButtonObject.SetActive(ready);
        // wave 중 하단 = 슬라임 체력·에너지·스킬 (타일 선택 중엔 유닛 정보에 자리를 내줌)
        if (heroSkillHud != null)
            heroSkillHud.gameObject.SetActive(waveActive && !tileSelected);
    }
}
