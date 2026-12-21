using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AdManager : MonoSingleton<AdManager>
{
    [SerializeField] private AdNetwork adNetwork;

    // (2026-12-18) 배너 = 로비 씬에서만 화면 위에. 강제 광고 제거 구매자는 배너 없음
    public const string BANNER_SCENE = "Lobby";

    void Awake()
    {
        if (adNetwork == null)
        {
            adNetwork = GetComponentInChildren<AdNetwork>();
        }
        SceneManager.activeSceneChanged += (_, __) => RefreshBanner();
    }

    bool bannerShown;

    void Start() => RefreshBanner();

    // 구매로 광고 제거가 켜질 수 있어서 계속 확인 (bool 비교만)
    void Update()
    {
        if (bannerShown != ShouldShowBanner)
            RefreshBanner();
    }

    static bool ShouldShowBanner =>
        !SkipAdForTest
        && SceneManager.GetActiveScene().name == BANNER_SCENE
        && UserDataManager.Instance != null && !UserDataManager.Instance.isAdRemoved;

    void RefreshBanner()
    {
        if (adNetwork == null)
            return;
        bool show = ShouldShowBanner;
        bannerShown = show;
        if (show)
            adNetwork.ShowBanner("lobby_top", null);
        else
            adNetwork.HideBanner();
    }

    // 테스트용: 켜면 광고를 띄우지 않고 바로 성공 (플레이 테스트가 켜고 끝나면 끔. 기본 꺼짐)
    public static bool SkipAdForTest;

    // 광고 호출은 이걸로 (호출하는 쪽에서 광고 제거 여부를 따로 확인하지 않는다)
    // - 강제 광고 제거 구매자: 전면 광고(IS)만 광고 없이 성공 (멀티 포함). (2026-12-18) 보상형(RA)은 구매해도 광고를 봐야 보상
    // - AdManager가 아직 없으면(실제 광고 연결 전, StartSetting에서 생성 안 함): 광고 없이 성공
    // 성공하면 광고 시청 업적(Watch_Ad) +1 — 광고 없이 성공한 경우도 포함
    // 강제 광고 나오는 때 = ForcedAdSystem
    public static void Show(string ad_id, AdType adType, Action<bool> callback)
    {
        // (2026-12-21) ad_show 로그 = 광고 결과마다 (광고 없이 성공 = noad)
        if (adType == AdType.IS && UserDataManager.Instance != null && UserDataManager.Instance.isAdRemoved)
        {
            GameAnalytics.OnAdResult(ad_id, adType, true, true);
            Succeed(callback);
            return;
        }
        if (SkipAdForTest)
        {
            Debug.Log($"[Ad] 테스트: 광고 생략 → 성공 ({ad_id})");
            Succeed(callback);
            return;
        }
        if (Instance == null)
        {
            Debug.LogWarning($"[Ad] AdManager 없음 → 광고 없이 성공 처리 ({ad_id})");
            GameAnalytics.OnAdResult(ad_id, adType, true, true);
            Succeed(callback);
            return;
        }
        GameAnalytics.OnAdRequest();
        Instance.Play(ad_id, adType, async (success) =>
        {
            await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
            GameAnalytics.OnAdResult(ad_id, adType, success, false);
            if (success)
            {
                if (adType == AdType.IS || adType == AdType.RA)
                    LastAdWatchedAt = Time.realtimeSinceStartupAsDouble;
                Succeed(callback);
            }
            else
                callback?.Invoke(false);
        });
    }

    // (2026-12-18) 마지막으로 광고(전면·보상형)를 끝까지 본 시각 (앱 켠 뒤 실제 시간, 앱을 다시 켜면 초기화)
    // 전면 광고는 이 시각부터 ForcedAdSystem.MIN_INTERVAL_SEC가 지나야 나옴
    public static double? LastAdWatchedAt { get; private set; }

    public static double SecondsSinceLastAd =>
        LastAdWatchedAt.HasValue ? Time.realtimeSinceStartupAsDouble - LastAdWatchedAt.Value : double.MaxValue;

    static void Succeed(Action<bool> callback)
    {
        callback?.Invoke(true);
    }

    // ad_id = 광고를 띄운 곳 이름(로그용). 광고 단위 ID는 Admob이 종류(IS·RA·BN)별로 고름
    public void Play(string ad_id, AdType adType, Action<bool> callback)
    {
        if (adNetwork == null)
        {
            Debug.LogError("[Ad] AdNetwork 컴포넌트를 찾을 수 없습니다.");
            callback?.Invoke(false);
            return;
        }

        switch (adType)
        {
            case AdType.IS:
                adNetwork.ShowInterstitial(ad_id, callback);
                break;
            case AdType.RA:
                adNetwork.ShowRewarded(ad_id, callback);
                break;
            case AdType.BN:
                adNetwork.ShowBanner(ad_id, callback);
                break;
        }
    }
}
public enum AdType
{
    IS,
    RA,
    BN
}
