using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// (2026-11-24) KS 관리 화면 레벨 스탯: 묶음 N줄 × 스탯 칸 (SlimeLevelStatSetting)
// (2026-12-23 사용자) 3줄 × 3칸 = 9칸, 포인트는 공용(유저 레벨 1당 1), 칸마다 최대 5. 설정에 없는 칸(4~6줄)은 꺼짐
// 이전 권능 목록(AuthorityContainer → 2026-11-27 씬 이름 TrainingContainer)을 바꿈. 씬 연결 유지 위해 guid 그대로 → slotPanels(18칸) 연결도 그대로
// 칸 순서 = 묶음 순서대로 묶음마다 SLOTS_PER_TIER칸. 씬에서 직접 만든 UI를 연결, 비운 칸은 건너뜀
public class LevelStatContainer : KSMContainer
{
    public const int SLOTS_PER_TIER = 3;

    public LevelStatSlotPanel[] slotPanels;
    [Tooltip("남은 포인트 \"남은 포인트 N\" (번역 SlimeStat_RemainPoint)")]
    public TMP_Text remainPointText;
    [Tooltip("묶음마다 찍은 포인트 / 그 묶음에서 받은 포인트 \"2/3\" (묶음 순서)")]
    public TMP_Text[] tierPointTexts;
    [Tooltip("(2026-11-27) 묶음마다 남은 포인트 \"남은 포인트 N\" = 그 묶음에서 받은 포인트 - 찍은 포인트 (묶음 제목 LvBg 오른쪽, 번역 SlimeStat_TierRemain). 받은 포인트가 없는 묶음은 숨김")]
    public TMP_Text[] tierRemainTexts;
    public Color remainColor = new Color(1f, 0.85f, 0.25f);      // 남은 포인트가 있을 때
    public Color noRemainColor = new Color(0.75f, 0.75f, 0.8f);  // 다 찍었을 때

    public override void UpdateContainer()
    {
        var user = UserDataManager.Instance.userSlimeManager;
        var tiers = SlimeLevelStatSetting.Tiers;
        for (int i = 0; i < slotPanels.Length; i++)
        {
            int tierIdx = i / SLOTS_PER_TIER;
            int optionIdx = i % SLOTS_PER_TIER;
            if (slotPanels[i] != null)
                slotPanels[i].SetOption(tierIdx, optionIdx, tierIdx < tiers.Length ? tiers[tierIdx] : null);
        }

        if (remainPointText != null)
            remainPointText.text = string.Format(TranslateManager.GetText("SlimeStat_RemainPoint"), user.RemainPoints);
        // (2026-12-23 사용자) 포인트를 묶음마다 따로 받지 않음 → 묶음별 포인트 글씨는 숨김 (남은 포인트는 remainPointText 하나)
        HideAll(tierPointTexts);
        HideAll(tierRemainTexts);
        if (remainPointText != null)
            remainPointText.color = user.RemainPoints > 0 ? remainColor : noRemainColor;
    }

    static void HideAll(TMP_Text[] texts)
    {
        if (texts == null)
            return;
        foreach (TMP_Text t in texts)
            if (t != null)
                t.gameObject.SetActive(false);
    }

    // 초기화 버튼 onClick (씬에서 연결): 찍은 포인트 전부 돌려받음
    // (2026-12-05) 씬 TrainingContainer/TrainingResetButton → 확인 팝업(YesOrNoCanvas) → 초기화
    // (2026-12-28 사용자) 확인 뒤 보상형 광고를 끝까지 봐야 초기화 (실패·중간에 닫으면 포인트 그대로)
    bool waitingAd;

    public void OnClickedReset()
    {
        if (waitingAd)
            return;
        var user = UserDataManager.Instance.userSlimeManager;
        if (user.UsedPoints <= 0)
        {
            ToastCanvas.Toast(TranslateManager.GetText("SlimeStat_ResetNone"));
            return;
        }
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("SlimeStat_ResetTitle"), TranslateManager.GetText("SlimeStat_ResetBody"), yes =>
        {
            if (!yes || waitingAd)
                return;
            waitingAd = true;
            AdManager.Show("training_reset", AdType.RA, async success =>
            {
                await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
                waitingAd = false;
                if (!success)
                    return;
                user.ResetPoints();
                ToastCanvas.Toast(TranslateManager.GetText("SlimeStat_ResetDone"));
                if (this != null)
                    Lobby.LobbyManager.Instance.GetLobbyCanvas(LobbyState.SlimeManagement).UpdateCanvas();
            });
        });
    }
}
