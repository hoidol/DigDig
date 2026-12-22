using System;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;
#if UNITY_IOS
using Unity.Advertisement.IosSupport;
#endif

// AdMob 구현체 (Resources/Init/AdManager 프리팹, StartSetting이 생성)
// (2026-12-18) 출시용 연결:
// - 시작 순서 = 개인정보 동의(UMP, 동의가 필요한 지역만 창이 뜸) → iOS 추적 허용(ATT) → SDK 초기화 → 보상형·전면 광고 미리 불러 둠
//   ATT: AdMob 콘솔의 IDFA 안내 메시지(UMP)가 이미 물어봤으면 건너뜀, 아니면 시스템 창을 직접 띄움 (게임 UI 없음)
//   창 문구 = GoogleMobileAdsSettings의 User Tracking Usage Description(영어) + 언어별 AppLocalizationBuildStep
// - 광고 단위는 종류마다 하나 (보상형·전면·배너). 호출하는 쪽이 넘기는 이름("resurrection" 등)은 로그용 placement
// - 테스트 모드(BuildSetting.IsTestMode)면 Google 테스트 광고 단위 (실제 광고를 개발 중에 누르면 AdMob 계정이 정지될 수 있음)
// - 보여 줄 때 아직 못 불러왔으면 불러올 때까지 기다렸다가 보여 줌 (최대 LOAD_WAIT_SECONDS, 넘으면 실패)
// - 배너 = 로비 상단만 (AdManager가 씬에 따라 켜고 끔). 보이는 동안 높이를 BannerAdSpace에 알려 UI가 그만큼 내려감 (SafeAreaAdjuster)
// 앱 ID는 코드가 아니라 Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings (Android ~2288321134 · iOS ~8662157798)
public class Admob : AdNetwork
{
    [Header("광고 단위 ID (AdMob 콘솔 → 앱 → 광고 단위)")]
    [SerializeField] string androidRewardedId = "ca-app-pub-1607642558737924/4722374756";
    [SerializeField] string androidInterstitialId = "ca-app-pub-1607642558737924/5820154800";
    [SerializeField] string androidBannerId = "ca-app-pub-1607642558737924/2200153197";
    [SerializeField] string iosRewardedId = "ca-app-pub-1607642558737924/9486093768";
    [SerializeField] string iosInterstitialId = "ca-app-pub-1607642558737924/3409293080";
    [SerializeField] string iosBannerId = "ca-app-pub-1607642558737924/9356075135";
    [Tooltip("켜면 출시 빌드에서도 테스트 광고 단위를 씀")]
    [SerializeField] bool forceTestAds = false;

    const float LOAD_WAIT_SECONDS = 10f;
    const float RETRY_LOAD_SECONDS = 30f;

    // Google 공식 테스트 광고 단위 (배너 = 적응형 배너용)
#if UNITY_IOS
    const string TEST_REWARDED = "ca-app-pub-3940256099942544/1712485313";
    const string TEST_INTERSTITIAL = "ca-app-pub-3940256099942544/4411468910";
    const string TEST_BANNER = "ca-app-pub-3940256099942544/2435281174";
#else
    const string TEST_REWARDED = "ca-app-pub-3940256099942544/5224354917";
    const string TEST_INTERSTITIAL = "ca-app-pub-3940256099942544/1033173712";
    const string TEST_BANNER = "ca-app-pub-3940256099942544/9214589741";
#endif

    RewardedAd rewardedAd;
    InterstitialAd interstitialAd;
    BannerView bannerView;
    bool loadingRewarded, loadingInterstitial;
    bool initStarted;
    bool bannerWanted;

    bool UseTestAds => forceTestAds || BuildSetting.IsTestMode; // (2026-12-18 사용자) 테스트 모드 = 테스트 광고

    string RewardedId => UseTestAds ? TEST_REWARDED : Pick(androidRewardedId, iosRewardedId, TEST_REWARDED);
    string InterstitialId => UseTestAds ? TEST_INTERSTITIAL : Pick(androidInterstitialId, iosInterstitialId, TEST_INTERSTITIAL);
    string BannerId => UseTestAds ? TEST_BANNER : Pick(androidBannerId, iosBannerId, TEST_BANNER);

    static string Pick(string android, string ios, string fallback)
    {
#if UNITY_IOS
        string id = ios;
#else
        string id = android;
#endif
        if (string.IsNullOrEmpty(id))
        {
            Debug.LogError("[Ad] 광고 단위 ID가 비어 있음 → 테스트 광고 단위 사용");
            return fallback;
        }
        return id;
    }

    void Start()
    {
        MobileAds.RaiseAdEventsOnUnityMainThread = true;
        MobileAds.SetiOSAppPauseOnBackground(true); // iOS: 광고 동안 게임·소리 멈춤
        GatherConsentThenInit();
    }

    // ---- 동의(UMP) → 초기화
    void GatherConsentThenInit()
    {
        try
        {
            ConsentInformation.Update(new ConsentRequestParameters(), async updateError =>
            {
                await UniTask.SwitchToMainThread();
                if (updateError != null)
                {
                    Debug.LogWarning($"[Ad] 동의 정보 갱신 실패 : {updateError.Message}");
                    RequestTrackingThenInit();
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(async formError =>
                {
                    await UniTask.SwitchToMainThread();
                    if (formError != null)
                        Debug.LogWarning($"[Ad] 동의 창 실패 : {formError.Message}");
                    RequestTrackingThenInit();
                });
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Ad] 동의 확인 생략 : {e.Message}");
            RequestTrackingThenInit();
        }
    }

    // ---- (2026-12-22) 광고 개인정보 설정 다시 열기 (설정 창 [광고 개인정보 설정], Google UMP 요구사항)
    //   동의가 필요한 지역(EEA·영국 등)에서만 Required → 그 밖의 지역은 버튼을 숨김
    public static bool IsPrivacyOptionsRequired
    {
        get
        {
            try { return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required; }
            catch (Exception) { return false; }
        }
    }

    public static void ShowPrivacyOptions(Action<bool> callback = null)
    {
        try
        {
            ConsentForm.ShowPrivacyOptionsForm(async formError =>
            {
                await UniTask.SwitchToMainThread();
                if (formError != null)
                    Debug.LogWarning($"[Ad] 개인정보 설정 창 실패 : {formError.Message}");
                callback?.Invoke(formError == null);
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Ad] 개인정보 설정 창 생략 : {e.Message}");
            callback?.Invoke(false);
        }
    }

    // ---- iOS 추적 허용(ATT) → 초기화
    void RequestTrackingThenInit() => RequestTrackingThenInitAsync().Forget();

    async UniTaskVoid RequestTrackingThenInitAsync()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (ATTrackingStatusBinding.GetAuthorizationTrackingStatus() == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED)
        {
            // 앱이 활성 상태일 때만 창이 뜸
            await UniTask.WaitUntil(() => Application.isFocused);
            await UniTask.Delay(500, DelayType.Realtime);
            ATTrackingStatusBinding.RequestAuthorizationTracking();
            float until = Time.realtimeSinceStartup + 60f;
            while (ATTrackingStatusBinding.GetAuthorizationTrackingStatus() == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED
                   && Time.realtimeSinceStartup < until)
                await UniTask.Delay(300, DelayType.Realtime);
            Debug.Log($"[Ad] 추적 허용 상태 : {ATTrackingStatusBinding.GetAuthorizationTrackingStatus()}");
        }
#else
        await UniTask.Yield();
#endif
        FacebookManager.Init();   // ATT 응답 뒤에 초기화해야 iOS 광고 측정이 됨
        if (this != null)
            InitializeAds();
    }

    void InitializeAds()
    {
        if (initStarted)
            return;
        initStarted = true;
        if (!ConsentInformation.CanRequestAds())
            Debug.LogWarning("[Ad] 동의 상태상 광고를 요청할 수 없음 (광고가 나오지 않을 수 있음)");
        MobileAds.Initialize(async _ =>
        {
            await UniTask.SwitchToMainThread();
            IsInitialized = true;
            Debug.Log($"[Ad] AdMob 초기화 완료 (테스트 광고 {UseTestAds})");
            LoadRewarded();
            LoadInterstitial();
            if (bannerWanted)
                CreateBanner();
        });
    }

    // ---- 불러 두기 (실패하면 RETRY_LOAD_SECONDS 뒤 다시)
    void LoadRewarded()
    {
        if (!IsInitialized || loadingRewarded || (rewardedAd != null && rewardedAd.CanShowAd()))
            return;
        loadingRewarded = true;
        rewardedAd?.Destroy();
        rewardedAd = null;
        RewardedAd.Load(RewardedId, new AdRequest(), (ad, error) =>
        {
            loadingRewarded = false;
            if (error != null || ad == null)
            {
                Debug.LogWarning($"[Ad] 보상형 광고 불러오기 실패 : {error}");
                RetryLater(LoadRewarded).Forget();
                return;
            }
            rewardedAd = ad;
        });
    }

    void LoadInterstitial()
    {
        if (!IsInitialized || loadingInterstitial || (interstitialAd != null && interstitialAd.CanShowAd()))
            return;
        loadingInterstitial = true;
        interstitialAd?.Destroy();
        interstitialAd = null;
        InterstitialAd.Load(InterstitialId, new AdRequest(), (ad, error) =>
        {
            loadingInterstitial = false;
            if (error != null || ad == null)
            {
                Debug.LogWarning($"[Ad] 전면 광고 불러오기 실패 : {error}");
                RetryLater(LoadInterstitial).Forget();
                return;
            }
            interstitialAd = ad;
        });
    }

    async UniTaskVoid RetryLater(Action load)
    {
        await UniTask.Delay(TimeSpan.FromSeconds(RETRY_LOAD_SECONDS), DelayType.Realtime);
        if (this != null)
            load();
    }

    // 준비될 때까지 기다림 (초기화 전·불러오는 중). 시간 안에 안 되면 false
    async UniTask<bool> WaitReady(Func<bool> ready, Action load)
    {
        float until = Time.realtimeSinceStartup + LOAD_WAIT_SECONDS;
        while (Time.realtimeSinceStartup < until)
        {
            if (ready())
                return true;
            load();
            await UniTask.Delay(200, DelayType.Realtime);
            if (this == null)
                return false;
        }
        return ready();
    }

    // ---- 보여 주기
    public override void ShowRewarded(string placement, Action<bool> callback) => ShowRewardedAsync(placement, callback).Forget();

    async UniTaskVoid ShowRewardedAsync(string placement, Action<bool> callback)
    {
        if (!await WaitReady(() => rewardedAd != null && rewardedAd.CanShowAd(), LoadRewarded))
        {
            Debug.LogWarning($"[Ad] 보상형 광고 준비 안 됨 ({placement})");
            callback?.Invoke(false);
            return;
        }
        RewardedAd ad = rewardedAd;
        rewardedAd = null;
        bool rewardEarned = false, done = false;
        void Finish(bool ok)
        {
            if (done) return;
            done = true;
            ad.Destroy();
            LoadRewarded();
            callback?.Invoke(ok);
        }
        ad.OnAdFullScreenContentClosed += () => Finish(rewardEarned);
        ad.OnAdFullScreenContentFailed += e =>
        {
            Debug.LogWarning($"[Ad] 보상형 광고 표시 실패 ({placement}) : {e}");
            Finish(false);
        };
        Debug.Log($"[Ad] 보상형 광고 ({placement})");
        ad.Show(_ => rewardEarned = true);
    }

    public override void ShowInterstitial(string placement, Action<bool> callback) => ShowInterstitialAsync(placement, callback).Forget();

    async UniTaskVoid ShowInterstitialAsync(string placement, Action<bool> callback)
    {
        if (!await WaitReady(() => interstitialAd != null && interstitialAd.CanShowAd(), LoadInterstitial))
        {
            Debug.LogWarning($"[Ad] 전면 광고 준비 안 됨 ({placement})");
            callback?.Invoke(false);
            return;
        }
        InterstitialAd ad = interstitialAd;
        interstitialAd = null;
        bool done = false;
        void Finish(bool ok)
        {
            if (done) return;
            done = true;
            ad.Destroy();
            LoadInterstitial();
            callback?.Invoke(ok);
        }
        ad.OnAdFullScreenContentClosed += () => Finish(true); // 끝까지 안 보고 닫아도 시청 (강제 광고 7분 제한 시작, ForcedAdSystem)
        ad.OnAdFullScreenContentFailed += e =>
        {
            Debug.LogWarning($"[Ad] 전면 광고 표시 실패 ({placement}) : {e}");
            Finish(false);
        };
        Debug.Log($"[Ad] 전면 광고 ({placement})");
        ad.Show();
    }

    // ---- 배너 (화면 위, 가로 꽉 찬 적응형). 초기화 전이면 초기화 뒤에 만듦
    public override void ShowBanner(string placement, Action<bool> callback)
    {
        bannerWanted = true;
        if (!IsInitialized)
        {
            callback?.Invoke(false);
            return;
        }
        if (bannerView != null)
        {
            bannerView.Show();
            UpdateBannerSpace();
            callback?.Invoke(true);
            return;
        }
        CreateBanner(callback);
    }

    void CreateBanner(Action<bool> callback = null)
    {
        AdSize size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
        bannerView = new BannerView(BannerId, size, AdPosition.Top);
        bannerView.OnBannerAdLoaded += () =>
        {
            if (bannerWanted) bannerView?.Show(); else bannerView?.Hide();
            UpdateBannerSpace();
            callback?.Invoke(true);
            callback = null;
        };
        bannerView.OnBannerAdLoadFailed += error =>
        {
            Debug.LogWarning($"[Ad] 배너 불러오기 실패 : {error}");
            bannerView?.Destroy();
            bannerView = null; // 다음에 로비에 들어올 때 다시 만듦
            BannerAdSpace.SetTopPixels(0f);
            callback?.Invoke(false);
            callback = null;
        };
        bannerView.LoadAd(new AdRequest());
    }

    public override void HideBanner()
    {
        bannerWanted = false;
        bannerView?.Hide();
        BannerAdSpace.SetTopPixels(0f);
    }

    void UpdateBannerSpace()
    {
        BannerAdSpace.SetTopPixels(bannerWanted && bannerView != null ? bannerView.GetHeightInPixels() : 0f);
    }

    void OnDestroy()
    {
        interstitialAd?.Destroy();
        rewardedAd?.Destroy();
        bannerView?.Destroy();
        BannerAdSpace.SetTopPixels(0f);
    }
}
