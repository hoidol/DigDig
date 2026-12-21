using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 사망 시 열림: 광고 보고 부활(하루 MAX_DAILY_RESURRECTION_COUNT번) 또는 취소 → 결과 화면
// (2026-12-19 사용자) 부활 보상 = 용사 에너지 가득 + 주사위 코인 REVIVE_DICE_COIN개
//   창 = 부활 버튼 위 보상 줄(RevivePerks: [에너지 아이콘] 에너지 가득 · [주사위] +5, 메뉴 Tools/InGame/Add Revive Perks To FailCanvas)
//   부활 후 = 슬라임 위 "에너지 가득!" 글씨 + 주사위 코인 칸 "+5"
public class FailCanvas : CanvasUI<FailCanvas>
{
    protected override void PlayOpenSound() { } // 사망 소리(Dead)가 따로 남
    public const string DAILY_RESURRECTION_COUNT_KEY = "DAILY_RESURRECTION_COUNT"; // 오늘 남은 부활 횟수
    public const string DAILY_RESURRECTION_DATE_KEY = "DAILY_RESURRECTION_DATE";   // 남은 횟수를 기록한 날짜 (날짜가 바뀌면 다시 가득)
    public const int MAX_DAILY_RESURRECTION_COUNT = 5;
    public const int REVIVE_DICE_COIN = 5;
    public TMP_Text leftResurrectionText;
    public GameObject adRetryButton;
    [Header("부활 보상 줄 (메뉴 Tools/InGame/Add Revive Perks To FailCanvas)")]
    public GameObject revivePerks;       // 남은 횟수 0이면 버튼과 같이 숨김
    public Image reviveEnergyIcon;       // 지금 용사 에너지 그림·색으로 바꿈
    public TMP_Text reviveEnergyText;    // 번역 Fail_ReviveEnergy
    public TMP_Text reviveDiceText;      // "+5"

    bool isWatchingAd; // 광고 보는 동안 중복 클릭 방지

    // 오늘 남은 부활 횟수
    public static int LeftResurrectionCount
    {
        get
        {
            if (!DailyCheck.IsTodayPrefs(DAILY_RESURRECTION_DATE_KEY))
                return MAX_DAILY_RESURRECTION_COUNT;
            return PlayerPrefs.GetInt(DAILY_RESURRECTION_COUNT_KEY, MAX_DAILY_RESURRECTION_COUNT);
        }
        private set
        {
            DailyCheck.MarkTodayPrefs(DAILY_RESURRECTION_DATE_KEY);
            PlayerPrefs.SetInt(DAILY_RESURRECTION_COUNT_KEY, value);
            PlayerPrefs.Save();
        }
    }

    public override void OpenCanvas(Action closeCallback = null)
    {
        base.OpenCanvas(closeCallback);
        SoundManager.Play(SFXType.Dead);
        isWatchingAd = false;
        UpdateCanvas();
    }
    void UpdateCanvas()
    {
        int count = LeftResurrectionCount;
        leftResurrectionText.text = string.Format(TranslateManager.GetText("Resurrection_Daily"), count);

        adRetryButton.SetActive(count > 0);
        UpdatePerks(count > 0);
    }

    static HeroSlimeAbility CurrentHero => Slime.Instance != null && Slime.Instance.abilityInventory != null
        ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;

    void UpdatePerks(bool show)
    {
        if (revivePerks == null)
        {
            Debug.LogWarning("[FailCanvas] revivePerks 연결 없음 → 메뉴 Tools/InGame/Add Revive Perks To FailCanvas 실행 후 씬 저장");
            return;
        }
        revivePerks.SetActive(show);
        HeroSlimeAbility hero = CurrentHero;
        if (reviveEnergyIcon != null && hero != null && hero.energyIcon != null)
            reviveEnergyIcon.sprite = hero.energyIcon;
        if (reviveEnergyText != null)
            reviveEnergyText.text = TranslateManager.GetText("Fail_ReviveEnergy");
        if (reviveDiceText != null)
            reviveDiceText.text = $"+{REVIVE_DICE_COIN}";
    }

    // 광고 성공 시에만 횟수 차감 후 부활
    public void OnClickeResume()
    {
        if (isWatchingAd || LeftResurrectionCount <= 0)
            return;

        isWatchingAd = true;
        AdManager.Show("resurrection", AdType.RA, async (success) =>
        {
            await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
            isWatchingAd = false;
            GameAnalytics.OnReviveChoice(success ? "revive" : "ad_fail", LeftResurrectionCount); // (2026-12-21) 부활 상황 로그 (차감 전 남은 횟수)
            if (success)
                Resurrect();
            else
                UpdateCanvas();
        });
    }

    void Resurrect()
    {
        LeftResurrectionCount--;
        CloseCanvas();
        GameManager.Instance.Resume();
        SoundManager.Play(SFXType.Resurrection);
        GiveReviveRewards();
    }

    // (2026-12-19 사용자) 부활 보상: 용사 에너지 가득 + 주사위 코인 (Resume 뒤 = 그 wave 브레이크타임)
    static void GiveReviveRewards()
    {
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        HeroSlimeAbility hero = CurrentHero;
        if (hero != null && hero.MaxCharges > 0)
        {
            hero.FillCharges();
            EffectManager.PlayPopText((Vector2)slime.transform.position + Vector2.up * 1.2f,
                TranslateManager.GetText("Fail_ReviveEnergyGained"), hero.energyColor);
        }
        // 브레이크타임 코인 지급 전이면 그 지급에 더해짐 (지급이 초기화로 덮어쓰지 않게)
        if (slime.AddRewardDiceCoin(REVIVE_DICE_COIN))
        {
            DiceCoinPanel panel = FindFirstObjectByType<DiceCoinPanel>(FindObjectsInactive.Include);
            if (panel != null)
                panel.ShowGain(REVIVE_DICE_COIN);
        }
    }

    public void OnClickedCancel()
    {
        GameAnalytics.OnReviveChoice("giveup", LeftResurrectionCount); // (2026-12-21) revive_left 0 = 횟수가 없어 포기
        CloseCanvas();
        ResultCanvas.Instance.OpenCanvas();
    }
}
