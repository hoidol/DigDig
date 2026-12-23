using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-25) 카드 새로고침 횟수 (한 판 기준, GameManager.StartGame에서 ResetAll)
// 무료 FREE_PER_GAME번 → 그다음은 광고를 보고 AD_PER_GAME번까지. 다 쓰면 버튼 숨김
// (2026-12-18) 강제 광고 제거 구매자도 보상형 광고는 봐야 함 (AdManager.Show)
// 사용처: 레벨업 미니언 강화 카드(LevelUpCanvas) · 브레이크타임 미니언 카드(MinionOfferSystem)
public class RerollCounter
{
    public const int FREE_PER_GAME = 2;
    public const int AD_PER_GAME = 3;

    public static readonly RerollCounter MinionEnhance = new RerollCounter("reroll_minion_enhance", false);
    public static readonly RerollCounter BreakOffer = new RerollCounter("reroll_break_offer", true); // (2026-12-23) 로비 성장 다시 뽑기 +N

    readonly string adId;
    readonly bool useLobbyBonus;
    // (2026-12-23 사용자) 로비 성장 "다시 뽑기 +1"(HeroUpgradeAbility.FreeReroll) → 한 판 무료 횟수 +N (Reset 때 읽음)
    public int BonusFree { get; private set; }
    public int MaxFree => FREE_PER_GAME + BonusFree;
    public int FreeLeft { get; private set; } = FREE_PER_GAME;
    public int AdLeft { get; private set; } = AD_PER_GAME;
    public bool WaitingAd { get; private set; }
    public bool CanReroll => FreeLeft > 0 || AdLeft > 0;
    public bool NeedsAd => FreeLeft <= 0 && AdLeft > 0;

    RerollCounter(string adId, bool useLobbyBonus)
    {
        this.adId = adId;
        this.useLobbyBonus = useLobbyBonus;
    }

    static int GetLobbyFreeRerolls()
    {
        var user = UserDataManager.Instance != null ? UserDataManager.Instance.userSlimeManager : null;
        return user != null ? Mathf.RoundToInt(user.GetAbilityValue(HeroUpgradeAbility.FreeReroll)) : 0;
    }

    public static void ResetAll()
    {
        MinionEnhance.Reset();
        BreakOffer.Reset();
    }

    // (2026-12-15 사용자) 판 이어하기: 브레이크 시작 때 남은 횟수로 되돌림
    public void Restore(int freeLeft, int adLeft)
    {
        FreeLeft = freeLeft;
        AdLeft = adLeft;
        WaitingAd = false;
    }

    public void Reset()
    {
        BonusFree = useLobbyBonus ? GetLobbyFreeRerolls() : 0;
        FreeLeft = MaxFree;
        AdLeft = AD_PER_GAME;
        WaitingAd = false;
    }

    // 무료가 남으면 바로, 아니면 광고 → 성공하면 onReroll. 끝나면(성공·실패) onDone
    public void TryReroll(Action onReroll, Action onDone = null)
    {
        if (WaitingAd || !CanReroll)
            return;
        if (FreeLeft > 0)
        {
            FreeLeft--;
            onReroll?.Invoke();
            onDone?.Invoke();
            return;
        }
        WaitingAd = true;
        AdManager.Show(adId, AdType.RA, async success =>
        {
            await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
            WaitingAd = false;
            if (success)
            {
                AdLeft--;
                onReroll?.Invoke();
            }
            onDone?.Invoke();
        });
    }

    // (2026-11-28) 남은 횟수만 따로: 무료 단계 = "2/2" (무료 남은/한 판 무료), 광고 단계 = "3/3" (광고 남은/한 판 광고)
    public string GetCountText() => FreeLeft > 0 ? $"{FreeLeft}/{MaxFree}" : $"{AdLeft}/{AD_PER_GAME}";

    // 광고 아이콘을 보일 때 = 무료를 다 쓰고 광고로 다시 뽑는 단계
    public bool ShowAdIcon => NeedsAd;

    // 버튼 글씨: "새로고침 (2/2)" / "광고 보고 새로고침 (3)"
    public string GetLabel(string verb)
    {
        if (FreeLeft > 0)
            return $"{verb} ({FreeLeft}/{MaxFree})";
        return $"{string.Format(TranslateManager.GetText("Reroll_WithAd"), verb)} ({AdLeft})";
    }
}
