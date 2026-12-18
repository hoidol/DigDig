using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-18) 강제 광고(전면 광고, AdType.IS) 나오는 때. 접속 일차 = 접속한 날 수 (UserMyInfoManager.LoginDays, 첫 접속일 = 1)
// 1. 결과 화면 [홈]/[로비로] → 광고 → 로비 (싱글·멀티 모두, 접속 첫날 제외)            ResultCanvas.OnClickedHome · MultiResultPanel
// 2. 10 wave마다 그 wave가 끝나면 (접속 2일차부터, 멀티 제외)                               GameManager.OnWaveCleared
// 3. 5 wave마다 그 wave가 끝나면 (접속 5일차부터, 멀티 제외) — 10의 배수 wave는 한 번만    〃
// 4. 로비 멀티 참여 → "방 찾는 중… 찾는 동안 짧은 광고가 나옵니다." → 광고 → 방 접속         MultiMatchManager.Join
// 강제 광고 제거(NoForcedAds·PremiumGamePack) 구매자 = 강제 광고 없음 (멀티 포함). 보상형 광고(AdType.RA)는 구매해도 그대로 시청
// 마지막 wave는 끝나면 바로 결과 화면이라 2·3번 없음 (1번이 나옴)
// (2026-12-18) 모든 강제 광고: 마지막 광고(전면·보상형) 시청 후 MIN_INTERVAL_SEC(7분)이 안 지났으면 안 나옴 (AdManager.LastAdWatchedAt)
//   전면 광고는 끝까지 안 보고 닫아도 시청으로 침 (Admob 닫힘 = 성공). 광고 제거 구매자·테스트 모드(SkipAdForTest)는 7분 제한 없음
public static class ForcedAdSystem
{
    public const int RESULT_MIN_DAY = 2;
    public const int WAVE_10_MIN_DAY = 2;
    public const int WAVE_5_MIN_DAY = 5;
    public const double MIN_INTERVAL_SEC = 7 * 60;

    // 마지막 광고 시청 후 7분이 지났는지 (본 적 없으면 true)
    // 테스트 모드는 제한 없음 (광고 제거 구매자는 IsRemoved로 이미 광고 없음)
    public static bool IsCooldownOver => AdManager.SkipAdForTest || AdManager.SecondsSinceLastAd >= MIN_INTERVAL_SEC;

    // 멀티 참여 때 광고가 나올지 (대기 창 "짧은 광고가 나옵니다" 안내도 이걸로)
    public static bool WillShowOnMultiJoin => !IsRemoved && IsCooldownOver;

    public static bool IsRemoved => UserDataManager.Instance != null && UserDataManager.Instance.isAdRemoved;

    static int LoginDays => UserDataManager.Instance != null && UserDataManager.Instance.userMyInfoManager?.userMyInfoData != null
        ? UserDataManager.Instance.userMyInfoManager.LoginDays : 1;

    // 광고를 보는 중 (버튼 두 번 누름 방지)
    public static bool IsShowing { get; private set; }

    // ---- 규칙 (씬 없이 계산)
    public static bool ShouldShowOnResultToLobby(int loginDays) => loginDays >= RESULT_MIN_DAY;

    // clearedWave = 방금 끝난 wave 번호 (1부터)
    public static bool ShouldShowOnWaveClear(int clearedWave, int loginDays, bool multi)
    {
        if (multi || clearedWave <= 0)
            return false;
        if (loginDays >= WAVE_5_MIN_DAY && clearedWave % 5 == 0)
            return true;
        return loginDays >= WAVE_10_MIN_DAY && clearedWave % 10 == 0;
    }

    // ---- 실행 (규칙에 안 맞거나 구매자면 광고 없이 바로 next)
    public static void ShowOnResultToLobby(Action next) =>
        ShowIf(ShouldShowOnResultToLobby(LoginDays), "forced_result_to_lobby", next);

    public static void ShowOnWaveClear(int clearedWave, Action next) =>
        ShowIf(ShouldShowOnWaveClear(clearedWave, LoginDays, MultiGame.IsActive), $"forced_wave_{clearedWave}", next);

    // 멀티 참여: 일차 조건 없음 (구매자만 생략)
    public static UniTask ShowOnMultiJoin()
    {
        var done = new UniTaskCompletionSource();
        ShowIf(true, "forced_multi_join", () => done.TrySetResult());
        return done.Task;
    }

    static void ShowIf(bool condition, string adId, Action next)
    {
        if (!condition || IsRemoved || IsShowing || !IsCooldownOver)
        {
            next?.Invoke();
            return;
        }
        IsShowing = true;
        float prevTimeScale = Time.timeScale;
        Time.timeScale = 0f; // 광고 동안 게임 멈춤 (SDK가 앱을 멈추지 않는 기기 대비)
        AdManager.Show(adId, AdType.IS, async _ =>
        {
            await UniTask.SwitchToMainThread();
            IsShowing = false;
            if (Time.timeScale == 0f)
                Time.timeScale = prevTimeScale;
            next?.Invoke(); // 광고 실패해도 진행
        });
    }
}
