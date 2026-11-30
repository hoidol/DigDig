using UnityEngine;

// (2026-11-30) 지난 판을 실패(클리어 못 함)하고 다시 스테이지를 시작하면 광고 팝업
//   "광고를 보면 이번 판 동안 용사 에너지 최대 6개" → 광고 성공 = 이번 판 버프 (HeroSlimeAbility.MaxCharges)
//   - 실패 기록 = 싱글 결과 화면(ResultCanvas)에서 클리어 못 했으면 PlayerPrefs에 남김, 클리어하면 지움
//   - 팝업은 판 시작(GameManager.StartGame 직후, 튜토리얼·멀티 제외)에 한 번, 띄우면 기록을 지움(거절해도 다음 판엔 다시 안 뜸)
//   - 팝업 = InGame 씬의 YesOrNoCanvas, 광고 = AdManager.Show (광고 제거 구매자·광고 없음 = 바로 성공)
//   - 에너지 최대 = 스킬을 하나 이상 해방한 뒤 max(평소 최대, ENERGY_MAX)
public static class RetryEnergyBuff
{
    public const int ENERGY_MAX = 6;
    const string LAST_FAILED_KEY = "RetryEnergyBuff_LastFailed";

    // 이번 판에 버프를 받았는지 (판 시작마다 초기화)
    public static bool IsActive { get; private set; }

    // 테스트용: 팝업을 띄웠는지
    public static bool OfferedThisGame { get; private set; }

    public static bool LastGameFailed => PlayerPrefs.GetInt(LAST_FAILED_KEY, 0) == 1;

    // 싱글 판 결과 (ResultCanvas)
    public static void RecordResult(bool cleared)
    {
        PlayerPrefs.SetInt(LAST_FAILED_KEY, cleared ? 0 : 1);
        PlayerPrefs.Save();
    }

    public static void ClearRecordForTest()
    {
        PlayerPrefs.DeleteKey(LAST_FAILED_KEY);
        IsActive = false;
        OfferedThisGame = false;
    }

    // 판 시작 (GameManager.StartGame). 지난 판이 실패였으면 광고 팝업
    public static void OnGameStart()
    {
        IsActive = false;
        OfferedThisGame = false;
        if (MultiGame.IsActive || !LastGameFailed)
            return;
        if (TutorialManager.Instance != null && TutorialManager.Instance.IsPlaying)
            return;
        if (YesOrNoCanvas.Instance == null)
        {
            Debug.LogWarning("[RetryEnergyBuff] 씬에 YesOrNoCanvas가 없어 광고 팝업을 못 띄움");
            return;
        }

        RecordResult(true); // 한 번만 (거절해도 다음 판엔 다시 안 뜸)
        OfferedThisGame = true;
        YesOrNoCanvas.Instance.OpenCanvas(
            TranslateManager.GetText("RetryBuff_Title"),
            string.Format(TranslateManager.GetText("RetryBuff_Body"), ENERGY_MAX),
            yes =>
            {
                if (!yes)
                    return;
                AdManager.Show("retry_energy_buff", AdType.RA, success =>
                {
                    if (!success)
                        return;
                    Activate();
                });
            });
    }

    public static void Activate()
    {
        IsActive = true;
        if (ToastCanvas.Instance != null)
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("RetryBuff_Applied"), ENERGY_MAX));
    }

    // 평소 최대 개수에 버프 적용 (스킬 해방 전 0이면 그대로 0)
    public static int ApplyMax(int normalMax) => IsActive && normalMax > 0 ? Mathf.Max(normalMax, ENERGY_MAX) : normalMax;
}
