using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
namespace InGame
{
    public class LevelUpCanvas : CanvasUI<LevelUpCanvas>
{
    public LevelUpStatPanel[] levelUpStatPanels;
    // (2026-11-27) Lv.1 용사 선택 카드 = 일반 카드와 따로 (씬 LevelUpCanvas/Panel/Bg/HeroSelectContainer, 메뉴 Tools/InGame/Add Hero Select Cards To LevelUpCanvas)
    //   1장만 두면 모자란 만큼 복사. 비어 있으면 경고 + 일반 카드로 대신 보여 줌
    public HeroSelectCard[] heroSelectCards;
    public TMPro.TMP_Text headerText; // 비워도 됨. "레벨 업!"
    public TMPro.TMP_Text subText;    // 비워도 됨. 무엇을 고르는지 (종족을 선택하세요 …)
    // (2026-11-25) 이전 작은 능력치 변화 글씨. (2026-11-26) 스탯 변화 화면(statScreen*)으로 옮겨서 항상 숨김 (씬 연결 유지용)
    public TMPro.TMP_Text statChangeText;
    // (2026-11-26) 용사 스탯 변화 화면: 카드 대신 이번 레벨업 변화(슬라임 스탯·정예병 칸·미니언 수·스킬 해방) + 확인 버튼. 비우면 실행 중 생성
    public RectTransform statScreenRoot;
    public TMPro.TMP_Text statScreenText;
    public UnityEngine.UI.Button statScreenConfirmButton;
    // (2026-11-26) 스탯 변화 화면 안 "새 스킬" 칸 (씬 StatChangeScreen/NewSkill): 스킬이 해방되는 레벨에 얻은 스킬을 자세히. 비우면 스탯 글씨에 같이 씀
    public LevelUpNewSkillPanel newSkillPanel;
    // (2026-11-28) 스탯 변화 화면 = 이전 레벨 / 지금 레벨 두 줄 비교 (씬 StatChangeScreen/Contents/LevelStep·Stats, 사용자 UI, 연결 = 메뉴 Tools/InGame/Connect LevelUp Stat Compare UI)
    //   LevelStep = [PreLvText] ▶(BasicFrame_Chevron_01) [CurLvText], Stats = PreLvStat 줄 | CurLvStat 줄 (각 열 첫 글씨를 템플릿으로 스탯 수만큼 복사)
    //   (2026-12-15 사용자) preStatColumn을 비우면(PreLvStat 열 없는 후보) CurLvStat 한 열에 "공격력 10 > 12" 한 줄로
    //   첫 레벨업(용사를 고른 Lv.1)은 이전 레벨이 없어서 PreLvText·화살표·PreLvStat 열을 숨김. statScreenText(StatChangeText)는 이 칸에 못 넣는 추가 글씨(한 번에 둘 이상 해방된 스킬)만
    public TMPro.TMP_Text preLvText;
    public TMPro.TMP_Text curLvText;
    public GameObject levelChevron;
    public RectTransform preStatColumn;
    public RectTransform curStatColumn;
    // (2026-12-01) 정예 버프 설명 한 줄 (비교 칸 아래, 화면 너비 전부). 비교 칸엔 수치만 넣고 긴 설명은 여기 (씬 StatChangeScreen/Contents/EliteBuffDesc,
    //   메뉴 Tools/InGame/Add Elite Buff Desc To LevelUp Stat Screen). 비우면 설명 없이 수치만
    public TMPro.TMP_Text eliteBuffDescText;
    // (2026-11-25) 미니언 강화 카드 새로고침 (한 판 무료 2번 → 광고 3번, RerollCounter). 비우면 실행 중 카드 아래에 생성 (카드의 선택 버튼 모양 복사)
    public UnityEngine.UI.Button rerollButton;
    public TMPro.TMP_Text rerollText;   // 버튼 글씨 (rerollCount가 있으면 "다시 뽑기"만)
    public TMPro.TMP_Text rerollCount;  // (2026-11-28) 남은 횟수 "2/2" (무료 단계 = 무료 남은/2, 광고 단계 = 광고 남은/3). 비우면 횟수를 버튼 글씨에 붙임
    public UnityEngine.UI.Image rerollAdImage; // 광고 아이콘: 무료를 다 쓰고 광고를 봐야 할 때만

    // (2026-11-23) 창 하단 "레벨업 보상 [주사위 코인]+1" (지급은 Slime.AddExp). 비우면 실행 중 카드 아래에 기본 모양 생성(BuildRewardPanel)
    public RectTransform rewardPanel;
    public TMPro.TMP_Text rewardValueText; // "+1"

    // (2026-11-21) 레벨업 창은 전투 중엔 안 열림. (2026-11-22) 경험치가 다 차면 바로 OpenPending (Slime.AddExp, 레벨업 버튼 삭제)
    // 밀린 레벨업(Slime.pendingLevelUps)만큼 연속으로 열림: 하나 고르면 닫히고 남았으면 다시 열림. (2026-11-22) 시간은 멈추지 않음
    float prevTimeScale = 1f;
    bool isPausing;

    // (2026-11-26) 레벨업 한 번 = ① 용사 선택(Lv.1, 아직 안 골랐을 때만) → ② 용사 스탯 변화 화면(스킬 해방은 여기서 자동, 보여줄 게 없으면 건너뜀)
    //   → ③ 용사 강화 카드(그 레벨에 있을 때) → ④ 미니언 강화 카드. 한 단계를 마치면(CloseCanvas) 같은 레벨의 다음 단계로 다시 열림, ④까지 고르면 레벨업 소모
    // (이전 2026-11-25: ① 단계 카드(용사·스킬 해방 카드·용사 강화) → ② 미니언 강화)
    public enum Step { Hero, StatChange, HeroBoost, MinionEnhance }
    public Step CurrentStep { get; private set; } = Step.Hero;
    public bool IsStatStep => CurrentStep == Step.MinionEnhance; // 지금 창 = 미니언 강화 카드 단계 (이름은 이전 능력치 카드 단계 그대로)
    public bool IsStatChangeScreen => CurrentStep == Step.StatChange && statScreenRoot != null && statScreenRoot.gameObject.activeSelf;
    string statChangeScreenText; // 이번 레벨의 스탯 변화 화면 글씨 (스킬 해방은 한 번만 일어나서 저장해 둠)
    // (2026-11-28) 비교 칸 줄 (이름 · 이전 값 · 지금 값) + 비교 칸에 못 넣는 추가 글씨(스킬 해방)
    public struct StatRow { public string name, from, to; public string line; /* 있으면 이 글씨 그대로 (정예 버프 설명 줄) */ public StatRow(string n, string f, string t) { name = n; from = f; to = t; line = null; } public bool Changed => from != to; }
    readonly List<StatRow> statRows = new List<StatRow>();
    string statExtraText = "";
    string eliteBuffDescLine = ""; // "정예 버프 : 공격 시 13% 확률로 출혈 …" (정예 버프 줄이 있을 때만)
    // 스탯 변화 화면에 보이는 내용 전부 (비교 줄 "이름 : 이전 → 지금" + 추가 글씨 + 새 스킬 칸) — 테스트·로그용
    public string StatScreenSummary
    {
        get
        {
            var lines = statRows.Select(r => r.Changed ? $"{r.name} : {r.from} → {r.to}" : $"{r.name} : {r.to}").ToList();
            if (!string.IsNullOrEmpty(eliteBuffDescLine)) lines.Add(eliteBuffDescLine);
            if (!string.IsNullOrEmpty(statExtraText)) lines.Add(statExtraText);
            if (newSkillPanel != null && newSkillPanel.gameObject.activeSelf)
                lines.Add($"{newSkillPanel.headerText?.text}\n{newSkillPanel.titleText?.text}\n{newSkillPanel.descText?.text}");
            return string.Join("\n", lines);
        }
    }
    HeroSlimeAbility newSkillHero; // 이번 레벨에 해방한 스킬 (새 스킬 칸에 표시)
    int newSkillIdx = -1;

    // (2026-12-13 사용자) 멀티 = 브레이크타임이 없어서 게임 중 언제든 바로 열림 (게임은 멈추지 않음)
    public static bool CanOpen => !RuneRewardSystem.IsOpen && !RewardIntroCanvas.IsPlaying && Instance != null && Slime.Instance != null && Slime.Instance.pendingLevelUps > 0
        && MinionOfferSystem.CanUseOffersNow;

    public static void OpenPending()
    {
        if (!CanOpen || Instance.gameObject.activeSelf)
            return;
        Instance.OpenCanvas();
    }

    // (2026-11-26) 씬을 디자인하다 창을 켠 채 저장해도 게임 시작 때는 닫힌 상태로 (열려 있으면 OpenPending이 안 열림)
    bool openedByCode;
    void Start()
    {
        if (!openedByCode)
            gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (isPausing)
            Time.timeScale = prevTimeScale;
    }

    // (2026-12-12 사용자) 용사 변신 연출은 레벨업 창이 다 닫힌 뒤 한 번 (CloseCanvas 끝, UI는 그대로 둠)
    public static bool IsBusy => Instance != null && Instance.gameObject.activeSelf;

    public override void CloseCanvas()
    {
        base.CloseCanvas();
        if (CurrentStep != Step.MinionEnhance) // 같은 레벨의 다음 단계
        {
            CurrentStep++;
            OpenCanvas();
            return;
        }
        CurrentStep = Step.Hero;
        branchMinionKey = null;
        statChangeScreenText = null;
        statRows.Clear();
        statExtraText = "";
        eliteBuffDescLine = "";
        newSkillHero = null;
        newSkillIdx = -1;
        Slime.Instance?.ConsumeLevelUp();
        if (Slime.Instance != null && Slime.Instance.pendingLevelUps > 0)
        {
            OpenCanvas();
            return;
        }
        if (isPausing)
        {
            isPausing = false;
            Time.timeScale = prevTimeScale;
        }
        HeroSlimeAbility.RevealPendingTransform(); // (2026-12-12 사용자) 레벨업 창이 다 닫히면 이번에 고른 용사로 변신 (그림·이펙트·소리)
        GameEventBus.Publish(new LevelUpCanvasClosedEvent()); // (2026-11-25) 주사위 코인·최대 미니언 수 UI 갱신
        RuneRewardSystem.TryOpen(); // 레벨업 동안 기다린 룬 보상
        ItemSupplySystem.TryOpen(); // (2026-12-16) 아이템 보급 (룬 보상이 열렸으면 그게 끝난 뒤)
    }

    //뽑기
    public override void OpenCanvas(Action closeCallback = null)
    {
        // (2026-11-22) 시간은 멈추지 않음 (브레이크타임에만 열려서 멈출 필요 없음, 룬 타일 선택도 마찬가지)
        openedByCode = true;
        base.OpenCanvas(closeCallback);
        // (2026-11-26) 씬에서 카드를 지우면 배열에 빈 칸(null)이 남음 → 빼고 씀 (모자라면 EnsurePanels가 첫 카드를 복사)
        levelUpStatPanels = (levelUpStatPanels ?? new LevelUpStatPanel[0]).Where(p => p != null).ToArray();

        Slime slime = Slime.Instance;
        SlimeGrowthSetting setting = SlimeGrowthSetting.Instance;
        List<AbilityData> choices = new List<AbilityData>();
        AbilityCategory stage = AbilityCategory.Stat;
        // 이번 단계에 보여줄 게 없으면 다음 단계로 (용사 → 스탯 변화 → 용사 강화 → 미니언 강화)
        while (true)
        {
            if (CurrentStep == Step.Hero || CurrentStep == Step.HeroBoost)
            {
                stage = slime != null && setting != null ? LevelUpChoiceRule.GetStage(MakeChoiceInput(slime, setting)) : AbilityCategory.Stat;
                AbilityCategory want = CurrentStep == Step.Hero ? AbilityCategory.Hero : AbilityCategory.HeroBoost;
                if (stage == want)
                {
                    choices = LevelUpChoiceRule.GetChoices(MakeChoiceInput(slime, setting), rng);
                    if (choices.Count > 0)
                        break;
                }
                stage = AbilityCategory.Stat;
                CurrentStep++;
                continue;
            }
            if (CurrentStep == Step.StatChange)
            {
                if (statChangeScreenText == null)
                    statChangeScreenText = PrepareStatChange(slime, setting); // 스킬 해방도 여기서
                if (!string.IsNullOrEmpty(statChangeScreenText))
                    break;
                CurrentStep++;
                continue;
            }
            // (2026-12-28 사용자) Lv.4·8 = 미니언 기본 스탯 강화 대신 갈래 (미니언 고르기 → A/B). 고를 미니언이 없으면 평소 강화 카드
            IsBranchStep = slime != null && MinionBranchSystem.IsBranchLevel(slime.ChoiceLevel);
            choices = IsBranchStep ? PickBranchChoices() : new List<AbilityData>();
            if (choices.Count == 0)
            {
                IsBranchStep = false;
                choices = PickMinionEnhanceChoices();
            }
            break;
        }

        heroSelectCards = (heroSelectCards ?? new HeroSelectCard[0]).Where(c => c != null).ToArray();
        SetHeroContainerActive(false);
        if (CurrentStep == Step.StatChange)
        {
            ShowStatScreen(slime, statChangeScreenText);
            return;
        }
        if (statScreenRoot != null)
            statScreenRoot.gameObject.SetActive(false);

        // 버프 칸 확장 카드: 카드마다 추가 칸 (지금 버프 칸을 뺀 나머지 중 랜덤, 카드끼리 다르게)
        List<Vector2Int> currentTiles = slime != null ? slime.abilityInventory.GetBuffTileOffsets() : new List<Vector2Int>();
        List<Vector2Int> expandTiles = LevelUpChoiceRule.PickExpandTiles(currentTiles, choices.Count, rng);

        bool useHeroCards = stage == AbilityCategory.Hero && heroSelectCards.Length > 0;
        if (stage == AbilityCategory.Hero && !useHeroCards)
            Debug.LogWarning("[LevelUpCanvas] 용사 선택 카드(heroSelectCards)가 비어 있음 → 메뉴 Tools/InGame/Add Hero Select Cards To LevelUpCanvas");
        EnsurePanels(useHeroCards ? 0 : choices.Count);
        SetCardContainerActive(!useHeroCards);
        if (useHeroCards)
            ShowHeroCards(choices);
        ShowReward();
        HideOldStatChangeText();
        if (headerText != null)
            headerText.text = TranslateManager.GetText("LevelUp_Header"); // (2026-12-11 사용자) "레벨 업!"만 (Lv.N 뺌, 레벨은 비교 칸에)
        HeroSlimeAbility ownedHero = slime != null ? slime.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (subText != null)
        {
            subText.text = TranslateManager.GetText(IsBranchStep ? (branchMinionKey == null ? "LevelUp_Sub_BranchMinion" : "LevelUp_Sub_Branch")
                : IsStatStep ? "LevelUp_Sub_Minion"
                : stage == AbilityCategory.Hero ? "LevelUp_Sub_Hero"
                : stage == AbilityCategory.HeroSkill ? "LevelUp_Sub_HeroSkill"
                : stage == AbilityCategory.HeroBoost ? "LevelUp_Sub_HeroBoost"
                : stage == AbilityCategory.TileExpand ? "LevelUp_Sub_TileExpand"
                : "LevelUp_Sub_Ability");
        }
        int i = 0;
        foreach (var panel in useHeroCards ? new LevelUpStatPanel[0] : levelUpStatPanels)
        {
            bool active = i < choices.Count;
            panel.gameObject.SetActive(active);
            if (!active)
                continue;
            int nextLevel = choices[i].IsMinionEnhance ? choices[i].GetMinionEnhanceLevel() + choices[i].minionAmount : slime.abilityInventory.GetLevel(choices[i]) + 1;
            if (stage == AbilityCategory.Hero) // (2026-11-24) 용사 카드마다 정예병 칸 랜덤 2칸
                panel.SetHeroData(choices[i], LevelUpChoiceRule.PickHeroTiles(rng));
            else if (stage == AbilityCategory.HeroSkill && ownedHero != null)
                panel.SetHeroSkillData(ownedHero, ownedHero.NextSkillIndex);
            else if (choices[i].category == AbilityCategory.TileExpand && i < expandTiles.Count)
                panel.SetExpandData(choices[i], currentTiles, expandTiles[i], nextLevel);
            else
                panel.SetData(choices[i], nextLevel);
            RectTransform rTr = panel.GetComponent<RectTransform>();
            rTr.DOKill();
            rTr.localScale = Vector3.zero;
            rTr.DOScale(1.1f, 0.2f + i * 0.15f).SetUpdate(true).OnComplete(() =>
            {
                rTr.DOScale(1, 0.25f).SetUpdate(true);
            });
            i++;
        }

        UpdateRerollButton(IsStatStep && !IsBranchStep && choices.Count > 0);

        // 고를 카드가 없으면(모두 최대 레벨) 그냥 닫음
        if (choices.Count == 0)
            CloseCanvas();
    }

    #region 미니언 강화 카드 새로고침
    static RerollCounter Reroll => RerollCounter.MinionEnhance;
    bool rerollHooked;

    void UpdateRerollButton(bool show)
    {
        show &= Reroll.CanReroll;
        if (rerollButton == null)
            return; // 씬에 연결 (Tools/InGame/Add LevelUp Screens To LevelUpCanvas)
        if (!rerollHooked)
        {
            rerollHooked = true;
            rerollButton.onClick.AddListener(OnClickedReroll);
        }
        rerollButton.gameObject.SetActive(show);
        rerollButton.interactable = !Reroll.WaitingAd;
        if (rerollText != null)
            rerollText.text = rerollCount != null ? TranslateManager.GetText("HeroUpgrade_RerollButton") : Reroll.GetLabel(TranslateManager.GetText("Common_Refresh"));
        if (rerollCount != null)
            rerollCount.text = Reroll.GetCountText();
        if (rerollAdImage != null && rerollAdImage.gameObject.activeSelf != Reroll.ShowAdIcon)
            rerollAdImage.gameObject.SetActive(Reroll.ShowAdIcon);
    }

    // 무료 2번 → 광고 3번
    public void OnClickedReroll()
    {
        if (!IsStatStep)
            return;
        Reroll.TryReroll(RerollMinionEnhance, () =>
        {
            if (this != null)
                UpdateRerollButton(IsStatStep && gameObject.activeSelf);
        });
        UpdateRerollButton(IsStatStep && gameObject.activeSelf);
    }

    // 같은 레벨의 미니언 강화 카드를 다시 뽑음 (단계는 그대로)
    void RerollMinionEnhance()
    {
        if (this != null && gameObject.activeSelf && IsStatStep)
            OpenCanvas();
    }

    // 기본 모양: 첫 카드의 선택 버튼을 복사해 카드 줄 아래 가운데에
    // 에디터 빌더(LevelUpScreensBuilder)가 씬에 만들 때 씀
    public void BuildRerollButton()
    {
        LevelUpStatPanel first = levelUpStatPanels != null ? levelUpStatPanels.FirstOrDefault(p => p != null) : null;
        UnityEngine.UI.Button template = GetTemplateButton(first);
        if (template == null)
            return;
        // (2026-11-26) 카드 줄(LevelUpContainer) 맨 아래 칸 = 카드 아래에 붙어 같이 켜지고 꺼짐 (이전: 창 루트, 카드 아래 위치를 계산)
        Transform parent = first != null && first.transform.parent != null ? first.transform.parent : transform;
        UnityEngine.UI.Button btn = Instantiate(template, parent);
        btn.name = "MinionEnhanceRerollButton";
        btn.onClick = new UnityEngine.UI.Button.ButtonClickedEvent(); // 복사된 버튼 연결 제거
        btn.transform.SetAsLastSibling();
        RectTransform rt = (RectTransform)btn.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 320f), Mathf.Max(rt.sizeDelta.y, 90f));
        rerollText = btn.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (rerollText != null)
            rerollText.enableAutoSizing = true;
        rerollButton = btn;
    }
    #endregion

    static readonly System.Random rng = new System.Random();

    #region 미니언 갈래 (2026-12-28 사용자)
    public bool IsBranchStep { get; private set; }
    string branchMinionKey; // ①에서 고른 미니언 (null = 아직 미니언 고르는 중)

    List<AbilityData> PickBranchChoices()
    {
        var result = new List<AbilityData>();
        if (branchMinionKey != null && MinionBranchSystem.GetData(branchMinionKey, 0) != null && !MinionBranchSystem.HasBranch(branchMinionKey))
        {
            for (int b = 0; b < MinionBranchSystem.BRANCH_IDS.Length; b++)
                if (MinionBranchSystem.GetData(branchMinionKey, b) != null)
                    result.Add(AbilityData.CreateBranchCard(branchMinionKey, b));
            return result;
        }
        branchMinionKey = null;
        foreach (string key in MinionBranchSystem.GetSelectableMinions(GetEquippedMinionKeys()))
            result.Add(AbilityData.CreateBranchCard(key, -1));
        return result;
    }

    // ① 미니언 카드를 누름 → 같은 단계에서 그 미니언의 A/B 카드로 다시 열림
    public void SelectBranchMinion(string key)
    {
        branchMinionKey = key;
        OpenCanvas();
    }

    // ② A/B 카드를 누름 → 적용 후 이번 레벨업 끝
    public void SelectBranch(string key, int branch)
    {
        MinionBranchSystem.Choose(key, branch);
        branchMinionKey = null;
        CloseCanvas();
    }

    static List<string> GetEquippedMinionKeys()
    {
        var keys = new List<string>();
        UserMinion[] equipped = UserDataManager.Instance != null ? UserDataManager.Instance.userMinionManager.userMinionData.equiptedMinions : null;
        if (equipped != null)
            foreach (UserMinion m in equipped)
                if (m != null && !string.IsNullOrEmpty(m.key))
                    keys.Add(m.key);
        return keys;
    }
    #endregion

    // (2026-11-25) 미니언 강화 카드 3장 = 장착 미니언 × 스탯 (서로 다른 조합, 최대 레벨 제외)
    public static List<AbilityData> PickMinionEnhanceChoices()
    {
        var keys = new List<string>();
        UserMinion[] equipped = UserDataManager.Instance != null ? UserDataManager.Instance.userMinionManager.userMinionData.equiptedMinions : null;
        if (equipped != null)
            foreach (UserMinion m in equipped)
                if (m != null && !string.IsNullOrEmpty(m.key))
                    keys.Add(m.key);
        MinionData GetData(string key) => MinionManager.Instance != null && MinionManager.Instance.minionDataDic.TryGetValue(key, out MinionData d) ? d : null;
        var result = new List<AbilityData>();
        foreach (var (key, stat) in MinionEnhanceSystem.PickChoices(keys, GetData, LevelUpChoiceRule.CHOICE_COUNT, rng))
            result.Add(AbilityData.CreateMinionEnhanceCard(key, stat, MinionEnhanceSystem.RollAmount(key, stat, (float)rng.NextDouble() * 100f))); // 대박 1% (×3) · 행운 10% (×2)
        return result;
    }

    // 다음 레벨업 창의 카드 구성 입력 (ExpBar 버튼 글씨에도 사용)
    public static LevelUpChoiceRule.Input MakeChoiceInput(Slime slime, SlimeGrowthSetting setting)
    {
        // (2026-11-23) 룬은 레벨업에서 빠짐 (엘리트·보스 보상 RuneRewardSystem), 패시브 단계 없음
        // (2026-11-23) 종족·직업 → 용사 하나로. (2026-11-24) 버프 칸 확장 없음 → 스킬 해방·용사 강화
        // (2026-11-25) 용사 강화 수 = 용사 강화 카드(정예 칸 추가·충전 가속) 레벨 합
        SlimeAbilityInventory inv = slime.abilityInventory;
        HeroSlimeAbility hero = inv.Get<HeroSlimeAbility>();
        int boostCount = 0;
        if (setting.heroBoostAbilities != null)
            foreach (var d in setting.heroBoostAbilities.Distinct())
                if (d != null)
                    boostCount += inv.GetLevel(d);
        return new LevelUpChoiceRule.Input
        {
            level = slime.ChoiceLevel,
            ownedHero = hero != null ? hero.data : null,
            heroLevel = hero != null ? hero.level : 0,
            heroSkillCount = hero != null ? hero.UnlockedSkillCount : 0,
            boostCount = boostCount,
            heroPool = GetOwnedHeroPool(setting), // (2026-11-26) 보유한 용사만
            boostPool = setting.heroBoostAbilities,
            getLevel = inv.GetLevel,
        };
    }

    // (2026-11-26) 용사 선택 카드 후보 = 보유한 용사 (UserHeroManager). 보유 정보가 없거나 하나도 없으면 전체
    public static IList<AbilityData> GetOwnedHeroPool(SlimeGrowthSetting setting)
    {
        if (setting == null || setting.heroAbilities == null)
            return new List<AbilityData>();
        UserHeroManager heroes = UserDataManager.Instance != null ? UserDataManager.Instance.userHeroManager : null;
        if (heroes == null)
            return setting.heroAbilities;
        List<AbilityData> owned = setting.heroAbilities.Where(d => d != null && d.prefab is HeroSlimeAbility h && heroes.IsOwned(h.HeroDataKey)).ToList();
        return owned.Count > 0 ? owned : (IList<AbilityData>)setting.heroAbilities;
    }

    #region 레벨업 능력치 변화
    // 화면 표시 순서
    static readonly StatType[] HERO_STAT_DISPLAY = { StatType.AttackPower, StatType.AttackSpeed, StatType.CritChance, StatType.AttackRange, StatType.MaxHp };

    // 용사 레벨 toLevel-1 → toLevel 변화 ("공격력 : 15 → 23" 줄들). 용사가 없거나 바뀌는 게 없으면 ""
    // (2026-11-26) Lv.1(용사를 막 고름) = 슬라임 기본(SlimeData) → 용사 Lv.1 스탯 + 정예병 칸 버프
    public static string GetHeroLevelUpText(Slime slime, int toLevel)
    {
        HeroSlimeAbility hero = slime != null && slime.abilityInventory != null ? slime.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (hero == null || toLevel < 1 || slime.statMgr == null)
            return "";
        HeroDataTable.HeroData data = hero.HeroData;
        bool first = toLevel <= 1;
        var lines = new List<string>();
        if (data != null)
            foreach (StatType stat in HERO_STAT_DISPLAY)
            {
                float from = first ? slime.statMgr.GetHeroStat(null, stat, 1) : slime.statMgr.GetHeroStat(data, stat, toLevel - 1);
                float to = slime.statMgr.GetHeroStat(data, stat, toLevel);
                if (Mathf.Approximately(from, to))
                    continue;
                from = StatData.ToDisplay(stat, from);
                to = StatData.ToDisplay(stat, to);
                string unit = stat == StatType.CritChance ? "%" : "";
                lines.Add($"{GetStatName(stat)} : {SlimeAbility.FormatNumber(from)}{unit} → <color=#7CFF6B>{SlimeAbility.FormatNumber(to)}{unit}</color>");
            }
        string eliteTo = hero.GetEliteBuffText(toLevel);
        if (first)
        {
            if (!string.IsNullOrEmpty(eliteTo))
                lines.Add($"{TranslateManager.GetText("HeroSelect_EliteBuff")} : <color=#7CFF6B>{eliteTo}</color>");
            return string.Join("\n", lines);
        }
        string eliteFrom = hero.GetEliteBuffText(toLevel - 1);
        if (eliteFrom != eliteTo)
            lines.Add($"{TranslateManager.GetText("HeroSelect_EliteBuff")} : {eliteFrom} → <color=#7CFF6B>{eliteTo}</color>");
        return string.Join("\n", lines);
    }

    // (2026-11-28) 비교 칸 줄: 표시 스탯 전부(안 바뀐 것도) + 정예 버프. 첫 레벨업(toLevel 1)의 이전 값 = 용사 전 슬라임 기본
    public static List<StatRow> GetHeroLevelUpRows(Slime slime, int toLevel)
    {
        var rows = new List<StatRow>();
        HeroSlimeAbility hero = slime != null && slime.abilityInventory != null ? slime.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (hero == null || toLevel < 1 || slime.statMgr == null)
            return rows;
        HeroDataTable.HeroData data = hero.HeroData;
        bool first = toLevel <= 1;
        if (data != null)
            foreach (StatType stat in HERO_STAT_DISPLAY)
            {
                float from = first ? slime.statMgr.GetHeroStat(null, stat, 1) : slime.statMgr.GetHeroStat(data, stat, toLevel - 1);
                float to = slime.statMgr.GetHeroStat(data, stat, toLevel);
                // (2026-12-01) 첫 레벨업(용사 선택) 말고는 안 오른 스탯은 숨김
                if (!first && Mathf.Approximately(from, to))
                    continue;
                from = StatData.ToDisplay(stat, from);
                to = StatData.ToDisplay(stat, to);
                string unit = stat == StatType.CritChance ? "%" : "";
                rows.Add(new StatRow(GetStatName(stat), SlimeAbility.FormatNumber(from) + unit, SlimeAbility.FormatNumber(to) + unit));
            }
        // (2026-12-01) 비교 칸엔 수치만 ("10%"), 긴 설명은 GetEliteBuffDescLine → eliteBuffDescText 한 줄
        string eliteTo = hero.GetEliteBuffValueText(toLevel);
        if (!string.IsNullOrEmpty(eliteTo))
        {
            string eliteFrom = first ? "-" : hero.GetEliteBuffValueText(toLevel - 1);
            if (first || eliteFrom != eliteTo)
                rows.Add(new StatRow(TranslateManager.GetText("HeroSelect_EliteBuff"), eliteFrom, eliteTo));
        }
        return rows;
    }

    // (2026-12-01) 정예 버프 설명 한 줄 (지금 레벨 문장). 용사가 없으면 ""
    public static string GetEliteBuffDescLine(Slime slime, int toLevel)
    {
        HeroSlimeAbility hero = slime != null && slime.abilityInventory != null ? slime.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (hero == null || toLevel < 1)
            return "";
        // (2026-12-06 사용자) Lv.1(용사 선택) = 지금 설명 그대로, 그 뒤 = 수치 자리에 "이전 → 지금"
        string text = toLevel <= 1 ? hero.GetEliteBuffText(toLevel) : hero.GetEliteBuffChangeText(toLevel - 1, toLevel);
        return string.IsNullOrEmpty(text) ? "" : $"{TranslateManager.GetText("HeroSelect_EliteBuff")} : {text}";
    }

    static string GetStatName(StatType stat)
    {
        string title = TranslateManager.GetText($"{stat}_title");
        if (!title.StartsWith("*"))
            return title;
        switch (stat)
        {
            case StatType.AttackPower: return "공격력";
            case StatType.AttackSpeed: return "공속";
            case StatType.CritChance: return "치명타 확률";
            case StatType.AttackRange: return "공격 범위";
            case StatType.MaxHp: return "최대 체력";
            default: return stat.ToString();
        }
    }

    void HideOldStatChangeText()
    {
        if (statChangeText != null)
            statChangeText.gameObject.SetActive(false);
    }

    // (2026-11-26) 스탯 변화 화면 글씨. 밀린 스킬 해방(Lv.2·6·10)을 여기서 해방하고 같이 적음. 보여줄 게 없으면 ""
    string PrepareStatChange(Slime slime, SlimeGrowthSetting setting)
    {
        if (slime == null)
            return "";
        HeroSlimeAbility hero = slime.abilityInventory.Get<HeroSlimeAbility>();
        var lines = new List<string>();
        statRows.Clear();
        statRows.AddRange(GetHeroLevelUpRows(slime, slime.ChoiceLevel));
        string eliteTitle = TranslateManager.GetText("HeroSelect_EliteBuff");
        // (2026-12-06 사용자) 정예 버프는 비교 칸에 넣지 않고 EliteBuffDesc 한 줄로만 (오를 때·처음 고를 때)
        bool eliteChanged = statRows.RemoveAll(r => r.name == eliteTitle) > 0;
        eliteBuffDescLine = eliteChanged ? GetEliteBuffDescLine(slime, slime.ChoiceLevel) : "";
        var extras = new List<string>();
        string stats = GetHeroLevelUpText(slime, slime.ChoiceLevel);
        if (!string.IsNullOrEmpty(stats))
            lines.Add(stats);
        // 필드 최대 미니언 수 (Lv.3·5·7·9·11 +1, 적용은 레벨업을 마칠 때 HeroSlimeAbility.RefreshHeroLevel)
        int minionAdd = LevelUpChoiceRule.GetMinionCountAdd(slime.ChoiceLevel) - LevelUpChoiceRule.GetMinionCountAdd(slime.ChoiceLevel - 1);
        if (hero != null && minionAdd > 0 && MinionFieldController.Instance != null)
        {
            // (2026-12-20) 용사를 고른 Lv.1은 용사 장착 때 +2가 이미 들어가 있음 → 이전 레벨 기준 값으로 되돌려 "5 → 7"
            int cur = MinionFieldController.Instance.minionMaxCount - hero.AddedMinionCount + LevelUpChoiceRule.GetMinionCountAdd(slime.ChoiceLevel - 1);
            lines.Add($"{TranslateManager.GetText("LevelUp_FieldMaxMinion")} : {cur} → <color=#7CFF6B>{cur + minionAdd}</color>");
            statRows.Add(new StatRow(TranslateManager.GetText("LevelUp_FieldMaxMinion"), cur.ToString(), (cur + minionAdd).ToString()));
        }
        // 스킬 해방
        if (hero != null && setting != null)
        {
            int guard = 0;
            while (guard++ < HeroSlimeAbility.SKILL_COUNT && LevelUpChoiceRule.GetStage(MakeChoiceInput(slime, setting)) == AbilityCategory.HeroSkill)
            {
                int idx = hero.NextSkillIndex;
                if (idx < 0)
                    break;
                hero.UnlockNextSkill();
                if (newSkillPanel != null && newSkillIdx < 0) // 첫 해방 스킬은 새 스킬 칸에 자세히 (한 번에 둘 이상이면 나머지는 글씨로)
                {
                    newSkillHero = hero;
                    newSkillIdx = idx;
                    continue;
                }
                string stageName = HeroSlimeAbility.GetSkillStageName(idx);
                string skill = $"\n<color=#FFD54A><size=115%><b>{string.Format(TranslateManager.GetText("LevelUp_SkillUnlocked"), stageName, hero.GetSkillName(idx))}</b></size></color>\n<size=85%>{hero.GetSkillDesc(idx)}</size>\n{hero.GetSkillCostText(idx)}";
                lines.Add(skill);
                extras.Add(skill);
            }
        }
        statExtraText = string.Join("\n", extras).Trim('\n');
        string result = string.Join("\n", lines).Trim('\n');
        // 스탯 변화가 없어도 새 스킬이 있으면 화면을 보여 줘야 함 (빈 글씨 = 화면 건너뜀)
        return string.IsNullOrEmpty(result) && newSkillIdx >= 0 ? " " : result;
    }

    // (2026-11-27) 용사 선택 카드: 카드마다 정예 버프 칸 랜덤 2칸
    void ShowHeroCards(List<AbilityData> choices)
    {
        var cards = heroSelectCards.ToList();
        while (cards.Count < choices.Count)
        {
            HeroSelectCard copy = Instantiate(cards[0], cards[0].transform.parent);
            copy.name = $"{cards[0].name}_{cards.Count}";
            copy.transform.SetSiblingIndex(cards[cards.Count - 1].transform.GetSiblingIndex() + 1);
            cards.Add(copy);
        }
        heroSelectCards = cards.ToArray();
        SetHeroContainerActive(true);
        for (int i = 0; i < heroSelectCards.Length; i++)
        {
            bool active = i < choices.Count;
            heroSelectCards[i].gameObject.SetActive(active);
            if (!active)
                continue;
            heroSelectCards[i].Set(choices[i], LevelUpChoiceRule.PickHeroTiles(rng));
            heroSelectCards[i].PlayAppear(i);
        }
    }

    void SetHeroContainerActive(bool active)
    {
        HeroSelectCard first = heroSelectCards != null ? heroSelectCards.FirstOrDefault(c => c != null) : null;
        Transform container = first != null ? first.transform.parent : null;
        if (container != null && container != transform)
            container.gameObject.SetActive(active);
    }

    // 카드 줄(카드의 부모, 씬 LevelUpContainer): 카드 단계에선 켬, 스탯 변화 화면에선 끔 (씬에서 꺼 둔 채 저장해도 동작)
    void SetCardContainerActive(bool active)
    {
        LevelUpStatPanel first = levelUpStatPanels != null ? levelUpStatPanels.FirstOrDefault(p => p != null) : null;
        Transform container = first != null ? first.transform.parent : null;
        if (container != null && container != transform)
            container.gameObject.SetActive(active);
    }

    void ShowStatScreen(Slime slime, string text)
    {
        SetCardContainerActive(false);
        foreach (var panel in levelUpStatPanels ?? new LevelUpStatPanel[0])
            if (panel != null)
                panel.gameObject.SetActive(false);
        UpdateRerollButton(false);
        HideOldStatChangeText();
        ShowReward();
        if (headerText != null)
            headerText.text = TranslateManager.GetText("LevelUp_Header"); // (2026-12-11 사용자) "레벨 업!"만 (Lv.N 뺌, 레벨은 비교 칸에)
        if (subText != null)
            subText.text = TranslateManager.GetText(slime != null && slime.ChoiceLevel <= LevelUpChoiceRule.HERO_LEVEL ? "LevelUp_HeroStats" : "LevelUp_HeroStronger");
        if (statScreenRoot == null) // 씬에 연결 안 됨 → 건너뜀 (Tools/InGame/Add LevelUp Screens To LevelUpCanvas)
        {
            Debug.LogWarning("[LevelUpCanvas] 스탯 변화 화면(statScreenRoot) 연결 없음 → 메뉴 Tools/InGame/Add LevelUp Screens To LevelUpCanvas");
            CloseCanvas();
            return;
        }
        statScreenRoot.gameObject.SetActive(true);
        if (statScreenConfirmButton != null && !confirmHooked) // 씬에서 연결한 버튼도 코드에서 연결
        {
            confirmHooked = true;
            statScreenConfirmButton.onClick.RemoveListener(OnClickedStatScreenConfirm);
            statScreenConfirmButton.onClick.AddListener(OnClickedStatScreenConfirm);
        }
        bool compare = curStatColumn != null;
        if (statScreenText != null)
        {
            // 비교 칸이 있으면 글씨는 추가 내용(스킬 해방)만, 없으면 예전처럼 전부
            statScreenText.text = compare ? statExtraText : text;
            statScreenText.gameObject.SetActive(!compare || !string.IsNullOrEmpty(statExtraText));
        }
        if (compare)
            ShowStatCompare(slime);
        else
            Debug.LogWarning("[LevelUpCanvas] 스탯 비교 칸(curStatColumn) 연결 없음 → 메뉴 Tools/InGame/Connect LevelUp Stat Compare UI");
        if (newSkillPanel != null)
        {
            if (newSkillIdx >= 0)
                newSkillPanel.Show(newSkillHero, newSkillIdx);
            else
                newSkillPanel.Hide();
        }
        RebuildStatScreenLayout();
        statScreenRoot.DOKill();
        statScreenRoot.localScale = Vector3.one * 0.8f;
        statScreenRoot.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    bool confirmHooked;

    // (2026-11-28) 이전 레벨 / 지금 레벨 비교 칸 채우기. 첫 레벨업이면 이전 쪽(PreLvText·화살표·PreLvStat)을 숨김
    void ShowStatCompare(Slime slime)
    {
        int to = slime != null ? slime.ChoiceLevel : 1;
        bool first = to <= 1;
        if (preLvText != null)
        {
            preLvText.gameObject.SetActive(!first);
            preLvText.text = $"Lv.{to - 1}";
        }
        if (curLvText != null)
        {
            curLvText.text = $"Lv.{to}";
            CenterCurLvText(preLvText == null || !preLvText.gameObject.activeSelf);
        }
        if (levelChevron != null)
            levelChevron.SetActive(!first);
        if (preStatColumn != null)
            preStatColumn.gameObject.SetActive(!first);
        // (2026-12-20 사용자) 정예 버프 줄도 다른 스탯 줄과 같은 자리·같은 크기 (스탯 줄 템플릿 복사, 따로 있던 EliteBuffDesc 글씨는 숨김)
        var rows = new List<StatRow>(statRows);
        if (!string.IsNullOrEmpty(eliteBuffDescLine))
            rows.Add(new StatRow(TranslateManager.GetText("HeroSelect_EliteBuff"), "", "") { line = eliteBuffDescLine });
        if (preStatColumn != null)
        {
            FillStatColumn(preStatColumn, rows, r => r.line != null ? "" : $"{r.name} {r.from}");
            FillStatColumn(curStatColumn, rows, r => r.line ?? (r.Changed ? $"{r.name} <color=#7CFF6B>{r.to}</color>" : $"{r.name} {r.to}"));
        }
        else // (2026-12-15 사용자) 이전 열이 없는 모양 = 한 줄 "공격력 10 > 12" (첫 레벨업·안 바뀐 스탯은 "공격력 12")
            FillStatColumn(curStatColumn, rows, r => r.line ?? (!first && r.Changed ? FormatOneLine(r) : $"{r.name} {r.to}"));
        FitStatsBox(rows.Count);
        if (eliteBuffDescText != null && eliteBuffDescText.gameObject.activeSelf)
            eliteBuffDescText.gameObject.SetActive(false);
    }

    public static string FormatOneLine(StatRow r) => $"{r.name} {r.from} <color=#9AA3AE>></color> <color=#7CFF6B>{r.to}</color>";

    // (2026-12-12 사용자) PreLvText가 꺼져 있으면 CurLvText를 부모(Group) 정가운데 + 가운데 정렬. 켜지면 씬에 놓인 자리·정렬로 되돌림
    bool curLvLayoutSaved;
    Vector2 curLvAnchorMin, curLvAnchorMax, curLvPivot, curLvPos;
    TMPro.TextAlignmentOptions curLvAlign;
    void CenterCurLvText(bool center)
    {
        RectTransform rt = curLvText.rectTransform;
        if (!curLvLayoutSaved)
        {
            curLvLayoutSaved = true;
            curLvAnchorMin = rt.anchorMin;
            curLvAnchorMax = rt.anchorMax;
            curLvPivot = rt.pivot;
            curLvPos = rt.anchoredPosition;
            curLvAlign = curLvText.alignment;
        }
        if (center)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            curLvText.alignment = TMPro.TextAlignmentOptions.Center;
        }
        else
        {
            rt.anchorMin = curLvAnchorMin;
            rt.anchorMax = curLvAnchorMax;
            rt.pivot = curLvPivot;
            rt.anchoredPosition = curLvPos;
            curLvText.alignment = curLvAlign;
        }
    }

    // 줄 수만큼 비교 칸 바탕(Stats = 열의 부모) 높이를 늘림 (씬 높이보다 작아지지는 않음) → 창(Contents 크기 맞춤)도 같이 늘어남
    float statsBaseHeight = -1f;
    void FitStatsBox(int rowCount)
    {
        var stats = curStatColumn != null ? curStatColumn.parent as RectTransform : null;
        TMPro.TMP_Text row = curStatColumn != null ? curStatColumn.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
        if (stats == null || row == null)
            return;
        // (2026-12-24 사용자) 열이 Contents(VerticalLayoutGroup) 바로 아래 = 열이 자기 크기 맞춤(ContentSizeFitter) → 부모 높이는 건드리지 않음 (RebuildStatScreenLayout)
        if (stats.GetComponent<UnityEngine.UI.LayoutGroup>() != null)
            return;
        if (statsBaseHeight < 0f)
            statsBaseHeight = stats.sizeDelta.y;
        var vlg = curStatColumn.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        float rowH = row.rectTransform.rect.height + (vlg != null ? vlg.spacing : 0f);
        float need = rowCount * rowH + (vlg != null ? vlg.padding.vertical : 0f) + 40f;
        stats.sizeDelta = new Vector2(stats.sizeDelta.x, Mathf.Max(statsBaseHeight, need));
        if (stats.parent is RectTransform contents)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(contents);
    }

    // (2026-12-24 사용자) 스탯 변화 화면 = 화면 가운데, Contents 내용 크기 → 창(StatChangeScreen·Border) 크기 (메뉴 Tools/InGame/Fit LevelUp Stat Screen To Contents)
    //   줄·새 스킬 칸을 켜고 끈 뒤 바로 크기 맞춤: 안쪽 열(ContentSizeFitter) 먼저, 그다음 창 전체
    void RebuildStatScreenLayout()
    {
        if (curStatColumn != null)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(curStatColumn);
        if (preStatColumn != null && preStatColumn.gameObject.activeSelf)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(preStatColumn);
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(statScreenRoot);
    }

    // 열의 글씨 줄을 스탯 수만큼 (첫 글씨를 템플릿으로 복사, 남는 줄은 숨김)
    void FillStatColumn(RectTransform column, List<StatRow> rows, System.Func<StatRow, string> format)
    {
        if (column == null)
            return;
        var texts = new List<TMPro.TMP_Text>();
        foreach (Transform child in column)
            if (child.TryGetComponent(out TMPro.TMP_Text t))
                texts.Add(t);
        if (texts.Count == 0)
            return;
        while (texts.Count < rows.Count)
        {
            TMPro.TMP_Text copy = Instantiate(texts[0], column);
            copy.name = $"{texts[0].name}_{texts.Count}";
            texts.Add(copy);
        }
        for (int i = 0; i < texts.Count; i++)
        {
            bool active = i < rows.Count;
            texts[i].gameObject.SetActive(active);
            if (active)
                texts[i].text = format(rows[i]);
        }
    }

    // 확인 → 같은 레벨의 다음 단계 (용사 강화 / 미니언 강화)
    public void OnClickedStatScreenConfirm()
    {
        if (CurrentStep != Step.StatChange || !gameObject.activeSelf)
            return;
        statScreenRoot.gameObject.SetActive(false);
        CloseCanvas();
    }

    // 기본 모양: 카드 영역 가운데 어두운 판 + 큰 글씨 + 아래 확인 버튼(카드 선택 버튼 복사)
    // 에디터 빌더(LevelUpScreensBuilder)가 씬에 만들 때 씀
    public void BuildStatScreen()
    {
        LevelUpStatPanel first = levelUpStatPanels != null ? levelUpStatPanels.FirstOrDefault(p => p != null) : null;
        RectTransform container = first != null ? first.transform.parent as RectTransform : null;
        RectTransform parent = container != null ? container.parent as RectTransform : transform as RectTransform;
        if (parent == null)
            return;
        var go = new GameObject("StatChangeScreen", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        statScreenRoot = (RectTransform)go.transform;
        statScreenRoot.SetParent(parent, false);
        if (container != null)
        {
            statScreenRoot.anchorMin = container.anchorMin;
            statScreenRoot.anchorMax = container.anchorMax;
            statScreenRoot.pivot = container.pivot;
            statScreenRoot.anchoredPosition = container.anchoredPosition;
            statScreenRoot.SetSiblingIndex(container.GetSiblingIndex() + 1);
        }
        else
            statScreenRoot.anchorMin = statScreenRoot.anchorMax = statScreenRoot.pivot = new Vector2(0.5f, 0.5f);
        statScreenRoot.sizeDelta = new Vector2(900f, 760f);
        var bg = go.GetComponent<UnityEngine.UI.Image>();
        UnityEngine.UI.Image cardBg = first != null ? first.GetComponent<UnityEngine.UI.Image>() : null;
        if (cardBg != null && cardBg.sprite != null)
        {
            bg.sprite = cardBg.sprite;
            bg.type = cardBg.type;
        }
        bg.color = new Color(0.08f, 0.08f, 0.14f, 0.92f);

        TMPro.TMP_Text fontSrc = headerText != null ? headerText : GetComponentInChildren<TMPro.TMP_Text>(true);
        var textGo = new GameObject("StatChangeText", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(statScreenRoot, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(50f, 150f);
        trt.offsetMax = new Vector2(-50f, -50f);
        var t = textGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (fontSrc != null)
        {
            t.font = fontSrc.font;
            t.fontSharedMaterial = fontSrc.fontSharedMaterial;
        }
        t.fontSize = 42f;
        t.enableAutoSizing = true;
        t.fontSizeMin = 22f;
        t.fontSizeMax = 46f;
        t.color = Color.white;
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.raycastTarget = false;
        statScreenText = t;

        UnityEngine.UI.Button template = GetTemplateButton(first);
        if (template != null)
        {
            UnityEngine.UI.Button btn = Instantiate(template, statScreenRoot);
            btn.name = "StatChangeConfirmButton";
            btn.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            btn.gameObject.SetActive(true);
            RectTransform rt = (RectTransform)btn.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 320f), Mathf.Max(rt.sizeDelta.y, 90f));
            rt.anchoredPosition = new Vector2(0f, 40f);
            var label = btn.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label != null)
            {
                foreach (var tt in label.GetComponents<TranslateText>())
                    DestroyImmediate(tt);
                label.text = TranslateManager.GetText("Nickname_Confirm");
            }
            statScreenConfirmButton = btn;
        }
        else
            Debug.LogWarning("[LevelUpCanvas] 스탯 변화 화면 확인 버튼을 만들 카드 버튼이 없음");
    }
    #endregion

    void ShowReward()
    {
        if (rewardPanel == null)
            return; // 씬에 연결 (Tools/InGame/Add LevelUp Screens To LevelUpCanvas)
        rewardPanel.gameObject.SetActive(GameSetting.LEVEL_UP_DICE_COIN > 0);
        if (rewardValueText != null)
            rewardValueText.text = $"+{GameSetting.LEVEL_UP_DICE_COIN}";
        rewardPanel.DOKill();
        rewardPanel.localScale = Vector3.zero;
        rewardPanel.DOScale(1f, 0.3f).SetDelay(0.3f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    #region 레벨업 보상 기본 모양 (씬에 없을 때)
    // (2026-11-23) "레벨 업!" 제목 바로 위 가운데에 한 줄: "레벨업 보상 [주사위 코인 아이콘] +1"
    //   (이전: 카드 영역 아래 → 화면 아래쪽이라 눈에 안 띔)
    // 에디터 빌더(LevelUpScreensBuilder)가 씬에 만들 때 씀
    public void BuildRewardPanel()
    {
        RectTransform parent = headerText != null ? headerText.rectTransform
            : levelUpStatPanels != null && levelUpStatPanels.Length > 0 && levelUpStatPanels[0] != null
                ? levelUpStatPanels[0].transform.parent?.parent as RectTransform : null;
        if (parent == null)
            parent = transform as RectTransform;
        TMPro.TMP_FontAsset font = headerText != null ? headerText.font : GetComponentInChildren<TMPro.TMP_Text>(true)?.font;
        DiceCoinPanel dicePanel = FindFirstObjectByType<DiceCoinPanel>(FindObjectsInactive.Include);
        UnityEngine.UI.Image diceIcon = null;
        if (dicePanel != null) // 주사위 그림 우선 (패널 바탕 그림 말고)
        {
            var images = dicePanel.GetComponentsInChildren<UnityEngine.UI.Image>(true);
            diceIcon = images.FirstOrDefault(img => img.sprite != null && img.sprite.name.ToLower().Contains("dice"))
                ?? images.FirstOrDefault(img => img.sprite != null && img.gameObject != dicePanel.gameObject)
                ?? images.FirstOrDefault();
        }

        var go = new GameObject("LevelUpRewardPanel", typeof(RectTransform));
        rewardPanel = (RectTransform)go.transform;
        rewardPanel.SetParent(parent, false);
        rewardPanel.anchorMin = rewardPanel.anchorMax = new Vector2(0.5f, 1f);
        rewardPanel.pivot = new Vector2(0.5f, 0f);
        rewardPanel.sizeDelta = new Vector2(600f, 80f);
        rewardPanel.anchoredPosition = new Vector2(0f, 10f);

        var row = new GameObject("RewardRow", typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup));
        var rowRt = (RectTransform)row.transform;
        rowRt.SetParent(rewardPanel, false);
        rowRt.anchorMin = Vector2.zero;
        rowRt.anchorMax = Vector2.one;
        rowRt.offsetMin = rowRt.offsetMax = Vector2.zero;
        NewText("TitleText", rowRt, font, 44, TranslateManager.GetText("LevelUp_Reward"), Vector2.zero, new Vector2(240f, 70f), TMPro.TextAlignmentOptions.MidlineRight)
            .color = new Color(1f, 0.9f, 0.4f);
        var layout = row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 8f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        var iconGo = new GameObject("DiceCoinIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var iconRt = (RectTransform)iconGo.transform;
        iconRt.SetParent(rowRt, false);
        iconRt.sizeDelta = new Vector2(64f, 64f);
        var icon = iconGo.GetComponent<UnityEngine.UI.Image>();
        icon.sprite = diceIcon != null ? diceIcon.sprite : null;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.enabled = icon.sprite != null;

        rewardValueText = NewText("ValueText", rowRt, font, 56, "+1", Vector2.zero, new Vector2(90f, 70f), TMPro.TextAlignmentOptions.MidlineLeft);
        rewardValueText.fontStyle = TMPro.FontStyles.Bold;
    }

    static TMPro.TMP_Text NewText(string name, RectTransform parent, TMPro.TMP_FontAsset font, float size, string text,
        Vector2 pos, Vector2 sizeDelta, TMPro.TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = sizeDelta;
        rt.anchoredPosition = pos;
        var t = go.GetComponent<TMPro.TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = align;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }
    #endregion

    // 빌더가 버튼을 만들 때 복사할 모양: 카드 안 버튼 → (2026-11-26 카드 선택 버튼 삭제) 씬의 확인·새로고침 버튼
    UnityEngine.UI.Button GetTemplateButton(LevelUpStatPanel first)
    {
        UnityEngine.UI.Button b = first != null ? first.GetComponentsInChildren<UnityEngine.UI.Button>(true).LastOrDefault() : null;
        return b != null ? b : statScreenConfirmButton != null ? statScreenConfirmButton : rerollButton;
    }

    // 패널은 씬에 1개만 두어도 됨: 빈 칸(null)은 빼고, 모자라면 첫 패널을 같은 부모 아래에 복사
    void EnsurePanels(int count)
    {
        var panels = (levelUpStatPanels ?? new LevelUpStatPanel[0]).Where(p => p != null).ToList();
        if (panels.Count == 0)
        {
            Debug.LogWarning("[LevelUpCanvas] 레벨업 패널 없음");
            levelUpStatPanels = panels.ToArray();
            return;
        }
        while (panels.Count < count)
        {
            LevelUpStatPanel copy = Instantiate(panels[0], panels[0].transform.parent);
            copy.name = $"{panels[0].name}_{panels.Count}";
            // 카드 줄 안에 다른 것(새로고침 버튼 등)이 있어도 카드끼리 붙어 있게 마지막 카드 바로 뒤에
            copy.transform.SetSiblingIndex(panels[panels.Count - 1].transform.GetSiblingIndex() + 1);
            panels.Add(copy);
        }
        levelUpStatPanels = panels.ToArray();
    }
}
}
