using Facebook.Unity;
using UnityEngine;
#if UNITY_IOS
using Unity.Advertisement.IosSupport;
#endif

// (2026-12-21) Meta(페이스북) SDK: 페이스북 광고 성과 측정용 (설치·실행·결제가 Meta 이벤트 관리자로 감)
// - 초기화 = Admob이 개인정보 동의·iOS 추적 허용(ATT) 창을 끝낸 뒤 FacebookManager.Init() 호출 (ATT 응답 전에 초기화하면 iOS 측정이 빠짐)
// - 앱 ID·Client Token은 코드가 아니라 메뉴 Facebook → Edit Settings (Assets/FacebookSDK/SDK/Resources/FacebookSettings)
// - 앱을 다시 열 때마다 ActivateApp (씬을 넘어 유지되는 오브젝트라 로비·인게임에서도 기록됨)
public class FacebookManager : MonoBehaviour
{
    static FacebookManager instance;

    public static void Init()
    {
        if (instance != null)
            return;
        var go = new GameObject(nameof(FacebookManager));
        instance = go.AddComponent<FacebookManager>();
        DontDestroyOnLoad(go);

        if (FB.IsInitialized)
            FB.ActivateApp();
        else
            FB.Init(OnInitComplete);
    }

    static void OnInitComplete()
    {
        if (FB.IsInitialized)
        {
#if UNITY_IOS && !UNITY_EDITOR
            // iOS: 추적 허용(ATT) 결과를 Meta에 알림 (Advertiser Tracking Enabled 플래그). 거부면 이벤트를 옵트아웃으로 처리
            bool tracking = ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                            == ATTrackingStatusBinding.AuthorizationTrackingStatus.AUTHORIZED;
            FB.Mobile.SetAdvertiserTrackingEnabled(tracking);
            Debug.Log($"[Facebook] 추적 허용 = {tracking}");
#endif
            FB.ActivateApp();
            Debug.Log("[Facebook] 초기화 완료");
        }
        else
            Debug.LogWarning("[Facebook] 초기화 실패");
    }

    void OnApplicationPause(bool paused)
    {
        if (!paused && FB.IsInitialized)
            FB.ActivateApp();
    }
}
