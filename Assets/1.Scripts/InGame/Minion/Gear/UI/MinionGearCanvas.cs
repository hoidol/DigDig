using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// (2026-12-29 사용자) 미니언 장비 선택 창: 장비 3장 중 1장 → 필드 미니언을 눌러 장착 (MinionGearRewardSystem)
//   씬 오브젝트 = 메뉴 Tools/InGame/Add MinionGearCanvas To Scene (룬 선택 창 SelectRuneCanvas를 복사해 만듦 → 모양은 에디터에서 수정)
//   반드시 골라야 닫힘 (미니언 고르기 단계에서 닫으려 하면 카드 화면으로). 열려 있어도 게임은 안 멈춤
public class MinionGearCanvas : CanvasUI<MinionGearCanvas>
{
    public GameObject selectGearContainer;   // 카드 3장 (화면 전체를 덮음)
    public GameObject selectMinionContainer; // 미니언 고르기 (필드를 눌러야 하므로 레이캐스트로 가리면 안 됨)
    public MinionGearPanel[] gearPanels;
    public MinionGearPanel selectedPanel;    // 미니언 고르기 단계에서 고른 장비를 보여 주는 카드
    public TMP_Text guideText;               // 미니언 고르기 안내 글씨
    [Tooltip("창이 열릴 때 위에서 떨어지는 제목 (RewardCardFx.TitleIn). 비워도 됨")]
    public RectTransform titleRoot;
    [Tooltip("카드 등장 이펙트 크기 (0 = 이펙트 없음)")]
    public float cardFxScale = 0.6f;
    public Color resonanceTextColor = new Color(1f, 0.83f, 0.3f);
    [Tooltip("(2026-12-29 사용자) 광고 다시 뽑기 버튼 (카드 단계에만 보임). 비우면 다시 뽑기 없음")]
    public AdRefreshGearButton refreshButton;
    [Tooltip("장비 보상 한 번에 광고 다시 뽑기 횟수")]
    public int refreshPerReward = 1;
    int refreshLeft;
    public int RefreshLeft => refreshLeft;

    Action rewardDone;
    List<MinionGearData> choices;
    MinionGearData selected;
    bool picking, finishing, selectingMinion;

    public bool IsRewardOpen => rewardDone != null && gameObject.activeSelf;
    public IReadOnlyList<MinionGearData> ChoicesForTest => choices;

    // refreshCount = 광고 다시 뽑기 횟수 (-1 = refreshPerReward, 0 = 없음: 멀티 시장에서 산 장비)
    public void OpenReward(List<MinionGearData> gears, Action onDone, int refreshCount = -1)
    {
        base.OpenCanvas(null);
        if (gearPanels == null || gearPanels.Length == 0)
            gearPanels = GetComponentsInChildren<MinionGearPanel>(true);
        rewardDone = onDone;
        choices = gears;
        refreshLeft = refreshCount < 0 ? refreshPerReward : refreshCount;
        ShowCards();
        RewardCardFx.TitleIn(titleRoot);
    }

    void ShowCards(bool flip = false)
    {
        if (MinionFieldController.Instance != null)
            MinionFieldController.Instance.tilePickCallback = null;
        selectingMinion = false;
        picking = false;
        SetStep(false);
        var list = new List<Transform>();
        int shown = 0;
        foreach (MinionGearPanel p in gearPanels)
        {
            if (p == null || p == selectedPanel)
                continue;
            bool active = shown < choices.Count;
            p.gameObject.SetActive(active);
            if (active)
            {
                p.SetGear(choices[shown], resonanceTextColor);
                list.Add(p.transform);
            }
            shown++;
        }
        if (flip)
            RewardCardFx.CardsFlip(list);
        else
            RewardCardFx.CardsIn(list, 0f, 0f, cardFxScale);
        if (refreshButton != null)
            refreshButton.UpdateButton();
    }

    void SetStep(bool minionStep)
    {
        if (selectGearContainer != null)
            selectGearContainer.SetActive(!minionStep);
        if (selectMinionContainer != null)
            selectMinionContainer.SetActive(minionStep);
    }

    // 카드를 누름 → 고른 카드 강조·나머지 사라짐 → 미니언 고르기
    public void SelectFromPanel(MinionGearPanel panel, MinionGearData gear)
    {
        if (picking || selectingMinion || gear == null || rewardDone == null)
            return;
        picking = true;
        SoundManager.Play(SFXType.Click);
        var others = new List<Transform>();
        foreach (MinionGearPanel p in gearPanels)
            if (p != null && p != selectedPanel)
                others.Add(p.transform);
        RewardCardFx.PickOut(panel != null ? panel.transform : null, others, () =>
        {
            picking = false;
            if (this == null || !gameObject.activeSelf || rewardDone == null)
                return;
            BeginSelectMinion(gear);
        });
    }

    void BeginSelectMinion(MinionGearData gear)
    {
        selected = gear;
        selectingMinion = true;
        SetStep(true);
        if (selectedPanel != null)
            selectedPanel.SetGear(gear, resonanceTextColor);
        if (guideText != null)
            guideText.text = TranslateManager.GetText("MinionGear_SelectMinion");
        if (MinionFieldController.Instance != null)
            MinionFieldController.Instance.tilePickCallback = OnTilePicked;
    }

    void OnTilePicked(Tile tile)
    {
        if (tile == null || selected == null)
            return;
        if (!(tile.tileObject is Minion minion))
        {
            ToastCanvas.Toast(TranslateManager.GetText("MinionGear_NeedMinion"));
            return;
        }
        bool resonant = MinionGearSystem.IsResonant(minion, selected);
        MinionGearSystem.Equip(minion, selected);
        SoundManager.Play(SFXType.ItemInstall);
        minion.PlayPowerUpEffect(0.8f, false);
        Vector3 pos = minion.StatePointPosition;
        EffectManager.PlayPopText(pos, selected.Name, MinionGearData.KindColor(selected.kind));
        if (resonant)
            EffectManager.PlayPopText(pos + Vector3.up * 0.45f, TranslateManager.GetText("MinionGear_Resonance"), resonanceTextColor);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("MinionGear_Equipped"), minion.minionData != null ? minion.minionData.Title : minion.key, selected.Name));
        Finish();
        MinionFieldController.Instance?.Select(tile); // 장착한 미니언 정보 창 (장비 칸이 보이게)
    }

    void Finish()
    {
        Action done = rewardDone;
        rewardDone = null;
        selected = null;
        finishing = true;
        CloseCanvas();
        finishing = false;
        done?.Invoke();
    }

    // 광고 다시 뽑기 (AdRefreshGearButton): 카드 단계에서만, 남은 횟수 안에서, 지금 보이는 장비는 가능하면 빼고
    public bool Refresh()
    {
        if (selectingMinion || picking || rewardDone == null || refreshLeft <= 0)
            return false;
        refreshLeft--;
        choices = MinionGearRewardSystem.PickChoices(choices);
        ShowCards(true);
        return true;
    }

    public override void CloseCanvas()
    {
        // 반드시 골라야 함: 미니언 고르기 중 닫으려 하면 카드 화면으로
        if (!finishing && rewardDone != null && gameObject.activeSelf)
        {
            ShowCards();
            return;
        }
        if (MinionFieldController.Instance != null)
            MinionFieldController.Instance.tilePickCallback = null;
        base.CloseCanvas();
    }

    // 이어하기·wave 되돌리기: 열린 창을 그냥 닫음 (보상은 버림)
    public void ForceClose()
    {
        if (!gameObject.activeSelf)
            return;
        rewardDone = null;
        finishing = true;
        CloseCanvas();
        finishing = false;
    }
}
