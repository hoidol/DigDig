using UnityEngine.Serialization;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

// SelectRune(랜덤 3개 중 선택, 화면 전체를 덮는 창) → SelectTile(타일을 눌러 설치)
// 아이템 하나 반드시 선택해야됌. 열려 있어도 게임은 멈추지 않음
// (2026-11-24) 뽑기 확률 연출(Draw 단계·DrawTileItemContainer·OpenDraw) 삭제: 룬은 엘리트·보스 보상·권능으로만 받음
public class SelectRuneCanvas : CanvasUI<SelectRuneCanvas>
{
    public const int SELECT_ITEM_COUNT = 3;

    [FormerlySerializedAs("selectItemContainer")] public GameObject selectRuneContainer; // 화면 전체를 덮음 (레벨업 창처럼)
    public GameObject selectTileContainer; // 타일을 눌러야 하므로 레이캐스트로 필드를 가리면 안 됨
    [FormerlySerializedAs("selectItemPanels")] public SelectRunePanel[] selectRunePanels;
    public SelectRunePanel selectedPanel;
    [NonSerialized] public SelectRuneStep step;
    public TMPro.TMP_Text selectTileGuideText; // 타일 선택 안내 글씨 (비우면 selectTileContainer 바로 아래 글씨)
    [Tooltip("(2026-12-05) 바탕을 누르고 있으면 창이 투명해지고 설치된 룬 칸 강조. 비우면 selectRuneContainer에 붙임")]
    public RunePeekArea peekArea;
    [Tooltip("(2026-12-20 사용자) 창이 열릴 때 위에서 떨어지는 제목 (RewardCardFx.TitleIn). 비워도 됨")]
    public RectTransform titleRoot;
    [Tooltip("(2026-12-28 사용자) [마계로 가는 길] 열쇠 카드 (카드 줄 맨 오른쪽, wave 10·30 룬 보상). 메뉴 Tools/DemonRoad/Add Demon Road To InGame Scene")]
    public DemonKeyCard demonKeyCard;
    [Tooltip("(2026-12-20 사용자) 카드 등장 이펙트 크기 (1 = 프리팹 그대로, 0 = 이펙트 없음). 너무 화려해서 작게")]
    public float cardFxScale = 0.6f;

    // (2026-11-25) 레벨업 룬 카드(OpenRuneTilePick) 삭제 → 룬은 엘리트·보스 보상(OpenRuneReward)만
    string defaultGuide;

    // (2026-11-23) 엘리트·보스 룬 보상 (RuneRewardSystem): 룬 3장 선택 → 칸 선택(레벨업 룬과 같은 규칙). 반드시 골라야 닫힘
    Action runeRewardDone;
    List<RuneData> runeRewards;
    bool finishing;
    public bool IsRuneRewardOpen => runeRewardDone != null;

    // (2026-11-23) 보상 상자: 엘리트·보스 처치 자리에 떨어지는 상자(RuneRewardChest)와 같은 그림을 룬 보상 창 제목 위에 보여 줌
    //   → "그 상자를 열어서 룬을 고르는 것"으로 이어짐. rewardChestRoot를 비우면 실행 중 selectItemContainer 제목 위에 기본 모양 생성
    public Sprite rewardChestSprite;
    [Tooltip("(2026-12-05) 엘리트·보스 처치 자리에 떨어지는 상자 프리팹 (크기 = 프리팹 루트 Scale). 비면 Resources/Rune/RuneRewardChest")]
    public RuneRewardChest rewardChestPrefab;
    public RectTransform rewardChestRoot;
    public UnityEngine.UI.Image rewardChestImage;
    public TMPro.TMP_Text rewardChestText;

    RuneData selectedRune;
    List<RuneData> shownRunes = new(); // 지금 선택지 (갱신 시 겹치지 않게)
    public IReadOnlyList<RuneData> shownRunesForTest => shownRunes;
    

    // 아이템 선택부터 시작 (사냥꾼의 부적 등)
    public override void OpenCanvas(Action closeCallback = null)
    {
        Open(closeCallback);
        ShowSelectRune();
        TryBeginRuneTutorial();
    }

    // (2026-12-07 사용자) 룬 선택 창이 처음 열리면 룬 튜토리얼 (완료 전이면 열릴 때마다 시도, 다른 튜토리얼 진행 중이면 다음 기회)
    void TryBeginRuneTutorial()
    {
        if (gameObject.activeInHierarchy && step == SelectRuneStep.SelectRune && TutorialManager.Instance != null)
            TutorialManager.Instance.TryBegin(TutorialType.Rune);
    }

    void Open(Action closeCallback)
    {
        base.OpenCanvas(closeCallback);
        selectRunePanels = GetComponentsInChildren<SelectRunePanel>(true);
        FixSelectedPanelRefs();
        if (peekArea == null && selectRuneContainer != null && !selectRuneContainer.TryGetComponent(out peekArea))
            peekArea = selectRuneContainer.AddComponent<RunePeekArea>();
        if (peekArea != null && peekArea.focus != null)
            peekArea.focus.Hide(true);
        else if (peekArea != null)
            Debug.LogWarning("[SelectRuneCanvas] RunePeekFocus 연결 없음 → 메뉴 Tools/InGame/Add Rune Peek Focus To SelectRuneCanvas");
        runeRewardDone = null;
        SetGuide(null);
        SetRewardChest(false);
        if (demonKeyCard != null)
            demonKeyCard.Show(0);
    }

    // fromIntro = 상자 연출(RewardIntroCanvas)에서 이미 상자를 열었음 → 창 안 상자는 안 보임
    public void OpenRuneReward(List<RuneData> runes, Action onDone, bool fromIntro = false)
    {
        Open(null);
        runeRewardDone = onDone;
        runeRewards = runes;
        ShowRuneRewards();
        SetRewardChest(!fromIntro);
        RewardCardFx.TitleIn(titleRoot);
        ShowDemonKey();
        TryBeginRuneTutorial();
    }

    // (2026-12-28 사용자) 방금 끝난 wave가 열쇠 wave(10·25)면 맨 오른쪽에 열쇠 카드 (브레이크타임 다음 wave 번호 = 끝난 wave 표시 번호)
    //   열쇠 = 룬 대신 고르는 카드 (고르면 룬 없이 보상 끝, 룬을 고르면 열쇠 없음)
    void ShowDemonKey()
    {
        GameManager gm = GameManager.Instance;
        int key = gm != null && gm.isBreakTime ? DemonRoad.GetKeyOfferFor(gm.breakTimeNextWaveIdx) : 0;
        if (key > 0 && demonKeyCard == null)
        {
            Debug.LogWarning("[SelectRuneCanvas] 열쇠 카드(demonKeyCard) 연결 없음 → 메뉴 Tools/DemonRoad/Add Demon Road To InGame Scene");
            return;
        }
        if (demonKeyCard != null)
            demonKeyCard.Show(key);
    }

    // 룬 보상일 때만 상자 표시. 열리면 상자가 튀어나오며 흔들림 (실제 시간)
    void SetRewardChest(bool show)
    {
        if (show)
            EnsureRewardChest();
        if (rewardChestRoot == null)
            return;
        rewardChestRoot.gameObject.SetActive(show);
        if (!show || rewardChestImage == null)
            return;

        if (rewardChestSprite != null)
            rewardChestImage.sprite = rewardChestSprite;
        if (rewardChestText != null)
            rewardChestText.text = TranslateManager.GetText("RuneReward_ChestTitle");

        Transform chest = rewardChestImage.transform;
        chest.DOKill();
        chest.localScale = Vector3.zero;
        chest.localRotation = Quaternion.identity;
        DOTween.Sequence()
            .Append(chest.DOScale(1f, 0.35f).SetEase(Ease.OutBack))
            .Append(chest.DOShakeRotation(0.4f, new Vector3(0, 0, 18f), 12, 90, true))
            .SetUpdate(true)
            .SetLink(chest.gameObject);
    }

    // 씬에 연결이 없으면 selectItemContainer의 제목 글씨 위에 상자 그림 + 설명 글씨를 만듦 (글씨는 제목을 복사해 폰트 유지)
    void EnsureRewardChest()
    {
        if (rewardChestRoot != null || selectRuneContainer == null)
            return;
        TMPro.TMP_Text title = null;
        foreach (Transform child in selectRuneContainer.transform)
            if (child.TryGetComponent(out TMPro.TMP_Text t)) { title = t; break; }

        var root = new GameObject("RewardChest", typeof(RectTransform));
        rewardChestRoot = (RectTransform)root.transform;
        rewardChestRoot.SetParent(selectRuneContainer.transform, false);
        rewardChestRoot.anchorMin = rewardChestRoot.anchorMax = new Vector2(0.5f, 0.5f);
        float titleY = title != null ? ((RectTransform)title.transform).anchoredPosition.y : 255f;
        rewardChestRoot.anchoredPosition = new Vector2(0, titleY + 150f);
        rewardChestRoot.sizeDelta = new Vector2(600, 220);

        var imgGo = new GameObject("ChestImage", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var imgRt = (RectTransform)imgGo.transform;
        imgRt.SetParent(rewardChestRoot, false);
        imgRt.anchoredPosition = new Vector2(0, -10);
        imgRt.sizeDelta = new Vector2(170, 170);
        rewardChestImage = imgGo.GetComponent<UnityEngine.UI.Image>();
        rewardChestImage.preserveAspect = true;
        rewardChestImage.raycastTarget = false;

        if (title != null)
        {
            rewardChestText = Instantiate(title, rewardChestRoot);
            rewardChestText.name = "ChestText";
            var textRt = (RectTransform)rewardChestText.transform;
            textRt.anchorMin = textRt.anchorMax = new Vector2(0.5f, 0.5f);
            textRt.anchoredPosition = new Vector2(0, 105);
            textRt.sizeDelta = new Vector2(600, 60);
            rewardChestText.fontSize = title.fontSize * 0.7f;
            rewardChestText.color = new Color(1f, 0.85f, 0.35f);
            rewardChestText.raycastTarget = false;
            if (rewardChestText.TryGetComponent(out TranslateText tt))
                Destroy(tt); // 복사한 제목의 번역 글씨 컴포넌트가 글씨를 덮지 않게
        }
    }

    void ShowRuneRewards(bool flip = false)
    {
        MinionFieldController.Instance.tilePickCallback = null;
        SetGuide(null);
        shownRunes = runeRewards;
        ShowPanels(runeRewards, flip);
    }

    // 선택 단계 + 카드 표시. (2026-12-20 사용자) 카드가 차례로 튀어나옴 + 등장 이펙트 / 다시 뽑기 = 뒤집힘 (RewardCardFx, 실제 시간)
    void ShowPanels(List<RuneData> runes, bool flip = false)
    {
        SetStep(SelectRuneStep.SelectRune);
        picking = false;
        for (int i = 0; i < selectRunePanels.Length; i++)
        {
            bool active = i < runes.Count;
            selectRunePanels[i].gameObject.SetActive(active);
            if (active)
                selectRunePanels[i].SetRuneData(runes[i]);
        }
        if (flip)
            RewardCardFx.CardsFlip(PanelTransforms());
        else
            RewardCardFx.CardsIn(PanelTransforms(), 0f, 0f, cardFxScale); // (2026-12-20 사용자) 3장 한꺼번에 + 이펙트 동시에, 이펙트는 작게
    }

    List<Transform> PanelTransforms()
    {
        var list = new List<Transform>(selectRunePanels.Length);
        foreach (SelectRunePanel p in selectRunePanels)
            if (p != null)
                list.Add(p.transform);
        return list;
    }

    // (2026-12-20 사용자) 카드를 누름 → 고른 카드 강조·나머지 사라짐(0.35초) → 칸 선택 단계. 그 사이 다른 카드는 안 눌림
    bool picking;

    // (2026-12-28 사용자) 열쇠 카드를 고름 = 룬 대신 열쇠 → 고르는 연출 뒤 보상 끝 (칸 선택 없음)
    public void SelectDemonKey(DemonKeyCard card)
    {
        if (picking || step != SelectRuneStep.SelectRune || runeRewardDone == null || card == null)
            return;
        picking = true;
        SoundManager.Play(SFXType.Click);
        var all = PanelTransforms();
        all.Add(card.transform);
        RewardCardFx.PickOut(card.transform, all, () =>
        {
            picking = false;
            if (this == null || !gameObject.activeSelf || step != SelectRuneStep.SelectRune)
                return;
            card.Obtain();
            FinishRunePick();
        });
    }
    public void SelectFromPanel(SelectRunePanel panel, RuneData data)
    {
        if (picking || step != SelectRuneStep.SelectRune || data == null)
            return;
        picking = true;
        SoundManager.Play(SFXType.Click);
        RewardCardFx.PickOut(panel != null ? panel.transform : null, PanelTransforms(), () =>
        {
            picking = false;
            if (this == null || !gameObject.activeSelf || step != SelectRuneStep.SelectRune)
                return;
            Selected(data);
        });
    }

    // (2026-11-22) 씬의 타일 선택 패널(selectedPanel)이 설명 글씨를 안내 문구에, 아이콘을 배경 그림에 연결하고 있어
    //   설명이 안내 문구에 덮이고 패널엔 "Lv.0"이 남던 문제 → 패널 안의 DescText·아이콘으로 바로잡음
    void FixSelectedPanelRefs()
    {
        if (selectedPanel == null || selectTileContainer == null)
            return;
        Transform container = selectTileContainer.transform;
        if (selectedPanel.descText != null && selectedPanel.descText.transform.parent == container)
        {
            if (selectTileGuideText == null)
                selectTileGuideText = selectedPanel.descText;
            foreach (var t in container.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.transform.parent != container) { selectedPanel.descText = t; break; }
        }
        if (selectedPanel.thumImage != null && selectedPanel.thumImage.transform.parent == container)
            foreach (var img in container.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (img.transform.parent != container && img.name.StartsWith("Image")) { selectedPanel.thumImage = img; break; }
    }

    void SetGuide(string text)
    {
        if (selectTileGuideText == null && selectTileContainer != null)
            foreach (Transform child in selectTileContainer.transform)
                if (child.TryGetComponent(out TMPro.TMP_Text t)) { selectTileGuideText = t; break; }
        if (selectTileGuideText == null)
            return;
        if (defaultGuide == null)
            defaultGuide = selectTileGuideText.text;
        selectTileGuideText.text = text ?? defaultGuide;
    }

    void OnRuneTilePicked(Tile tile)
    {
        if (tile == null || selectedRune == null)
            return;
        if (tile.tileRune is TileRune placed)
        {
            if (placed.key != selectedRune.key)
            {
                ShowPopup(TranslateManager.GetText("Rune_OtherInstalled"));
                return;
            }
            if (!placed.ForceUpgrade())
            {
                ShowPopup(TranslateManager.GetText("Rune_MaxLevel"));
                return;
            }
            SoundManager.Play(SFXType.TileItemUpgradeSuccess);
            ToastCanvas.Toast(TranslateManager.GetText("Rune_Upgraded"));
            EffectManager.PlayPopText(tile.transform.position, $"Lv.{placed.upgradeLevel}!", new Color(1f, 0.85f, 0.25f));
            if (IsRuneRewardOpen)
                HeroUpgradeSystem.OnRuneRewardPlaced(placed, tile.transform.position); // (2026-11-24) 용사 강화: 확률로 1레벨 더
            FinishRunePick();
            return;
        }
        TileRune prefab = selectedRune.runePrefab as TileRune;
        if (prefab != null && !prefab.CanPickTile(tile))
        {
            ToastCanvas.Toast(TranslateManager.GetText(prefab.PickFailMessageKey(tile)));
            return;
        }
        Slime.Instance.AddRune(selectedRune.key, tile).Forget();
        SoundManager.Play(SFXType.ItemInstall);
        ToastCanvas.Toast(TranslateManager.GetText(prefab is PioneerTileRune ? "Rune_TileRepaired" : "Rune_Applied"));
        if (IsRuneRewardOpen && tile.tileRune is TileRune installed)
            HeroUpgradeSystem.OnRuneRewardPlaced(installed, tile.transform.position); // (2026-11-24) 용사 강화: 확률로 Lv.2
        FinishRunePick();
    }

    static void ShowPopup(string body)
    {
        if (YesOrNoCanvas.Instance != null)
            YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Rune_PopupTitle"), body, true);
        else
            ToastCanvas.Toast(body);
    }

    // (2026-12-07) 룬을 칸에 새긴(또는 칸 없이 받은) 횟수 (튜토리얼이 "다 골랐는지" 판단, 보상이 연속이면 창이 바로 다시 열려서)
    public static int PickCount { get; private set; }

    void FinishRunePick()
    {
        PickCount++;
        if (demonKeyCard != null)
            demonKeyCard.Show(0); // 룬을 골랐으면 열쇠는 없음
        Action done = runeRewardDone;
        runeRewardDone = null;
        finishing = true;
        CloseCanvas();
        finishing = false;
        done?.Invoke();
    }

    public override void CloseCanvas()
    {
        // 룬 보상은 반드시 골라야 함: 닫으려 하면(칸 선택 취소 등) 룬 3장 화면으로 돌아감
        if (!finishing && runeRewardDone != null && gameObject.activeSelf)
        {
            ShowRuneRewards();
            return;
        }
        MinionFieldController.Instance.tilePickCallback = null;
        base.CloseCanvas();
    }

    void SetStep(SelectRuneStep step)
    {
        this.step = step;
        selectRuneContainer.SetActive(step == SelectRuneStep.SelectRune);
        selectTileContainer.SetActive(step == SelectRuneStep.SelectTile);
    }

    // 선택 단계에서 선택지 다시 뽑기 (AdRefreshRuneButton). 가능하면 지금 보이는 아이템은 빼고 뽑는다
    public bool RefreshRunes()
    {
        if (step != SelectRuneStep.SelectRune)
            return false;
        if (runeRewardDone != null) // 룬 보상: 룬 후보 안에서 다시 뽑기 (가능하면 지금 보이는 룬 제외)
        {
            runeRewards = RuneRewardSystem.PickChoices(runeRewards);
            ShowRuneRewards(true);
            return true;
        }
        ShowSelectRune(shownRunes);
        return true;
    }

    void ShowSelectRune(ICollection<RuneData> avoid = null)
    {
        List<RuneData> runes = RuneManager.Instance.GetDrawTileRunes(SELECT_ITEM_COUNT, avoid);
        if (runes.Count == 0)
        {
            CloseCanvas();
            return;
        }
        shownRunes = runes;
        ShowPanels(runes);
    }

    public void Selected(RuneData data)
    {
        selectedRune = data;
        if (runeRewardDone != null) // 룬 보상: 레벨업 룬과 같은 칸 선택 (빈 칸 = 새김, 같은 룬 칸 = 레벨 +1)
        {
            SetStep(SelectRuneStep.SelectTile);
            selectedPanel.SetRuneData(data);
            SetGuide(TranslateManager.GetText(data.runePrefab is PioneerTileRune ? "Rune_SelectBlockedTile" : "Rune_SelectTile"));
            MinionFieldController.Instance.tilePickCallback = OnRuneTilePicked;
            return;
        }
        if (data.runePrefab is TileRune tileRune && tileRune.NeedTile)
        {
            SetStep(SelectRuneStep.SelectTile);
            selectedPanel.SetRuneData(data);
            SetGuide(TranslateManager.GetText(data.runePrefab is PioneerTileRune ? "Rune_SelectBlockedTile" : "Rune_SelectTile"));
            MinionFieldController.Instance.tilePickCallback = OnTilePicked;
            return;
        }

        Install(null);
    }

    void OnTilePicked(Tile tile)
    {
        TileRune tileRune = selectedRune.runePrefab as TileRune;
        if (tileRune != null && !tileRune.CanPickTile(tile))
        {
            ToastCanvas.Toast(TranslateManager.GetText(tileRune.PickFailMessageKey(tile)));
            return;
        }
        Install(tile);
    }

    void Install(Tile tile)
    {
        PickCount++;
        Slime.Instance.AddRune(selectedRune.key, tile).Forget();
        SoundManager.Play(SFXType.ItemInstall);
        CloseCanvas();
    }
}

public enum SelectRuneStep
{
    SelectRune,
    SelectTile
}
