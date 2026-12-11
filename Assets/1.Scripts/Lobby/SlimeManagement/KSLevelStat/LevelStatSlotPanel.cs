using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-24) 용사 강화 한 칸 (스탯 또는 능력, SlimeLevelStatSetting.StatOption) (한 줄 = 한 묶음, 이전 권능 칸 AuthoritySlotPanel을 바꿈. 씬 연결 유지 위해 guid 그대로)
// 누르면 1포인트 찍음 (OnClickedSlot, 이전 권능 칸 버튼 연결 그대로 동작). 빼기는 전체 초기화(LevelStatContainer.OnClickedReset)
// 씬에서 직접 만든 UI를 연결. 비운 칸은 건너뜀
public class LevelStatSlotPanel : MonoBehaviour
{
    [Header("표시")]
    public Image iconImage;          // 스탯 아이콘 (StatData.GetThum)
    public TMP_Text titleText;       // 스탯 이름
    [Tooltip("스탯 = 1포인트당 \"+1\" / 능력 = 설명 (번역 HeroUpgrade.{이름}.Desc)")]
    public TMP_Text descText;
    [Tooltip("찍은 포인트 수")]
    public TMP_Text pointText;
    [Tooltip("찍은 포인트로 오른 값 합계 \"+3\"")]
    public TMP_Text totalValueText;
    [Tooltip("포인트를 1 이상 찍었으면 켜짐")]
    public GameObject highlightObject;
    [UnityEngine.Serialization.FormerlySerializedAs("equiptingPanel")]
    [UnityEngine.Serialization.FormerlySerializedAs("equippedPanel")]
    [Tooltip("포인트를 1 이상 찍었으면 켜짐 (이전 권능 '선택됨' 표시)")]
    public GameObject selectedPanel;
    [Header("(2026-11-28) 칸 모양 = TrainingSlotPanel_T1_1 (메뉴 Tools/Lobby/Rebuild Training Slots From T1_1)")]
    [Tooltip("찍은 포인트 / 묶음 최대 \"1/5\" (UpgradeButton 위 라벨)")]
    public TMP_Text countText;
    [Tooltip("누르면 1포인트 찍음 (스탯 +1)")]
    public Button upgradeButton;
    [Header("잠김 (묶음 해금 레벨 미달)")]
    public GameObject lockPanel;
    public TMP_Text lockText;        // "Lv.N"

    [HideInInspector] public int tierIdx;
    [HideInInspector] public int optionIdx;
    SlimeLevelStatSetting.StatOption option;

    public void SetOption(int tierIdx, int optionIdx, SlimeLevelStatSetting.Tier tier)
    {
        this.tierIdx = tierIdx;
        this.optionIdx = optionIdx;
        option = tier != null && optionIdx < tier.options.Length ? tier.options[optionIdx] : null;
        gameObject.SetActive(option != null);
        if (option == null)
            return;

        var user = UserDataManager.Instance.userSlimeManager;
        int points = user.GetPoints(tierIdx, optionIdx);
        // (2026-12-11 사용자) 첫 묶음은 처음(Lv.0)부터 열린 모양 (포인트는 그대로 Lv.1부터 받음 → Lv.0에서 누르면 "Lv.1부터 찍을 수 있습니다" 안내)
        bool unlocked = tierIdx == 0 || user.IsTierUnlocked(tierIdx);

        if (iconImage != null && option.kind == SlimeLevelStatSetting.OptionKind.Stat)
        {
            Sprite icon = StatData.GetThum(option.statType);
            if (icon != null)
                iconImage.sprite = icon;
        }
        if (titleText != null)
            titleText.text = option.Title;
        if (descText != null) // 스탯 = 1포인트당 "+1", 능력 = 지금 포인트(0이면 1포인트) 값의 설명. 이름 글씨 칸이 없으면 첫 줄에 이름
            descText.text = titleText != null ? option.GetDesc(points) : $"<b>{option.Title}</b>\n<size=85%>{option.GetDesc(points)}</size>";
        if (countText != null)
            countText.text = $"{points}/{tier.maxPoints}";
        if (upgradeButton != null && !upgradeHooked)
        {
            upgradeHooked = true;
            upgradeButton.onClick.AddListener(OnClickedSlot);
        }
        if (pointText != null)
            pointText.text = points.ToString();
        if (totalValueText != null)
            totalValueText.text = points > 0 ? option.GetValueText(points) : "";
        if (highlightObject != null)
            highlightObject.SetActive(points > 0);
        if (selectedPanel != null)
            selectedPanel.SetActive(points > 0);
        if (lockPanel != null)
            lockPanel.SetActive(!unlocked);
        if (lockText != null)
            lockText.text = $"Lv.{tier.unlockLevel}";
    }

    bool upgradeHooked;

    // 1포인트 찍기 (UpgradeButton, 코드에서 연결)
    public void OnClickedSlot()
    {
        if (option == null)
            return;
        var tier = SlimeLevelStatSetting.Tiers[tierIdx];
        SlimeStatPointResult result = UserDataManager.Instance.userSlimeManager.TryAddPoint(tierIdx, optionIdx);
        switch (result)
        {
            case SlimeStatPointResult.Success:
                SoundManager.Play(SFXType.SlimeUpgrade);
                break;
            case SlimeStatPointResult.Locked:
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("SlimeStat_Locked"), tier.unlockLevel));
                break;
            case SlimeStatPointResult.TierFull:
                SoundManager.Play(SFXType.Fail_NotEnough);
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("SlimeStat_TierFull"), tier.maxPoints));
                break;
            case SlimeStatPointResult.NoPoint:
                // (2026-11-26) 이 묶음 구간에서 받은 포인트를 다 씀 → 다음 포인트를 받는 레벨 안내
                SoundManager.Play(SFXType.Fail_NotEnough);
                int nextLv = UserDataManager.Instance.userSlimeManager.GetTierNextPointLevel(tierIdx);
                ToastCanvas.Toast(nextLv > 0 ? string.Format(TranslateManager.GetText("SlimeStat_TierNoPoint"), nextLv) : TranslateManager.GetText("SlimeStat_NoPoint"));
                break;
        }
        Lobby.LobbyManager.Instance.GetLobbyCanvas(LobbyState.SlimeManagement).UpdateCanvas();
    }
}
