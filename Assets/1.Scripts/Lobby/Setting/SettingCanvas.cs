using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Auth;

// 설정 창
// - BGM / SFX 스위치 : 끄면 음소거 (AudioVolumeUtil, 볼륨 값과 별개로 저장)
// - 진동 스위치 : Vibration
// - 언어 버튼 : 언어 선택 팝업(LanguageSelectCanvas, 2026-12-09) → 고른 언어로
// - 로그인 안 됨 = LoginPanel(게스트 / Google / Apple), 로그인됨 = LoginStatePanel(Discord / 서버 저장 / 불러오기 / Player ID)
//   Google / Apple 버튼은 지원하는 플랫폼에서만 보인다.
// 로그인·저장·불러오기 버튼의 동작은 각 버튼 컴포넌트(FirebaseXxxLoginButton, UserDataSaveButton, UserDataLoadButton)
public class SettingCanvas : CanvasUI<SettingCanvas>
{
    // 번역 시트에 있는 언어 (누르면 이 순서로 순환)
    public static readonly LanguageType[] LANGUAGES = TranslateManager.SUPPORTED; // (2026-11-30) 한·영·일·간체·번체
    public const string DISCORD_URL = "https://discord.gg/pfFxfWqMk4"; // (2026-12-22 사용자) 디스코드 초대 주소(기한 없음). 비어 있으면 준비 중 토스트
    // (2026-12-22 사용자) 하단 [개인정보 처리방침]·[이용약관] 글씨를 누르면 여는 주소
    public const string PRIVACY_URL = "https://sites.google.com/view/baleunclass-privacy/%ED%99%88";
    public const string TERMS_URL = "https://sites.google.com/view/beheroservice/%ED%99%88";
    const string UID_FORMAT = "<color=#BEB2AD>Player ID</color> {0}";

    [Header("소리 / 진동")]
    public SettingSwitch bgmSwitch;
    public SettingSwitch sfxSwitch;
    public SettingSwitch hapticSwitch;

    [Header("언어")]
    public Button languageButton;
    public TMP_Text languageText;

    [Header("로그인")]
    public GameObject loginPanel; // 로그인 안 됨
    public GameObject loginStatePanel; // 로그인됨
    public GameObject googleLoginButton;
    public GameObject appleLoginButton;

    [Header("로그인 상태")]
    public Button discordButton;
    public Button uidCopyButton;
    public TMP_Text uidText;
    // (2026-11-30) 계정 삭제 (LoginStatePanel/DeleteAccountButton, 메뉴 Tools/Lobby/Add Delete Account Button To SettingCanvas)
    public Button deleteAccountButton;

    [Header("닉네임")]
    // (2026-12-16 사용자) [닉네임 변경] → NicknameChangeCanvas (변경권 $0.99). 메뉴 Tools/Lobby/Add Nickname Change To Lobby Scene
    public Button nicknameChangeButton;
    public TMP_Text nicknameText; // 버튼 글씨 = 지금 닉네임

    [Header("신고·숨김")]
    // (2026-12-28 사용자) [신고·숨김] → UserSafetyCanvas 관리 화면(숨긴 유저 해제 · 문의·신고). 메뉴 Tools/Lobby/Add Safety Row To SettingCanvas
    public Button safetyButton;

    [Header("약관·개인정보")]
    // (2026-12-22) Text_Privacy (1)·Text_TermsOfService (1)에 붙인 버튼 + 광고 개인정보 설정(동의가 필요한 지역만 보임)
    //   메뉴 Tools/Lobby/Add Policy Links To SettingCanvas
    public Button privacyButton;
    public Button termsButton;
    public Button adPrivacyOptionsButton;

    [Header("기타")]
    public Button closeButton;
    public TMP_Text versionText;

    void Awake()
    {
        if (bgmSwitch != null)
            bgmSwitch.onChanged = on => SetMute(AudioVolumeUtil.BGMMuteKey, !on);
        if (sfxSwitch != null)
            sfxSwitch.onChanged = on => SetMute(AudioVolumeUtil.SFXMuteKey, !on);
        if (hapticSwitch != null)
            hapticSwitch.onChanged = OnHapticChanged;

        if (languageButton != null)
            languageButton.onClick.AddListener(OnClickedLanguage);
        if (discordButton != null)
            discordButton.onClick.AddListener(OnClickedDiscord);
        if (uidCopyButton != null)
            uidCopyButton.onClick.AddListener(OnClickedCopyUid);
        if (deleteAccountButton != null)
            deleteAccountButton.onClick.AddListener(OnClickedDeleteAccount);
        else
            Debug.LogWarning("[SettingCanvas] deleteAccountButton 연결 없음 → 메뉴 Tools/Lobby/Add Delete Account Button To SettingCanvas");
        if (nicknameChangeButton != null)
            nicknameChangeButton.onClick.AddListener(OnClickedNicknameChange);
        else
            Debug.LogWarning("[SettingCanvas] nicknameChangeButton 연결 없음 → 메뉴 Tools/Lobby/Add Nickname Change To Lobby Scene");
        if (safetyButton != null)
            safetyButton.onClick.AddListener(() => UserSafetyCanvas.TryOpenManage());
        else
            Debug.LogWarning("[SettingCanvas] safetyButton 연결 없음 → 메뉴 Tools/Lobby/Add Safety Row To SettingCanvas");
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseCanvas);

        if (privacyButton != null && termsButton != null)
        {
            privacyButton.onClick.AddListener(() => Application.OpenURL(PRIVACY_URL));
            termsButton.onClick.AddListener(() => Application.OpenURL(TERMS_URL));
        }
        else
            Debug.LogWarning("[SettingCanvas] privacyButton·termsButton 연결 없음 → 메뉴 Tools/Lobby/Add Policy Links To SettingCanvas");
        if (adPrivacyOptionsButton != null)
            adPrivacyOptionsButton.onClick.AddListener(() => Admob.ShowPrivacyOptions());
        else
            Debug.LogWarning("[SettingCanvas] adPrivacyOptionsButton 연결 없음 → 메뉴 Tools/Lobby/Add Policy Links To SettingCanvas");
    }

    // ---------- 닉네임 변경 ----------
    void OnClickedNicknameChange()
    {
        NicknameChangeCanvas popup = NicknameChangeCanvas.Instance;
        if (popup == null)
        {
            Debug.LogWarning("[SettingCanvas] NicknameChangeCanvas 없음 → 메뉴 Tools/Lobby/Add Nickname Change To Lobby Scene");
            return;
        }
        popup.OpenCanvas(Refresh); // 닫히면 버튼의 닉네임 다시 표시
    }

    void OnEnable()
    {
        FirebaseAuth.OnSignedIn += OnSignedIn;
        FirebaseAuth.OnSignedOut += Refresh;
        FirebaseManager.OnInitialized += OnFirebaseInitialized;
        Refresh();
    }

    void OnDisable()
    {
        FirebaseAuth.OnSignedIn -= OnSignedIn;
        FirebaseAuth.OnSignedOut -= Refresh;
        FirebaseManager.OnInitialized -= OnFirebaseInitialized;
    }

    void OnSignedIn(FirebaseUser user) => Refresh();
    void OnFirebaseInitialized(bool success) => Refresh();

    public void Refresh()
    {
        if (bgmSwitch != null)
            bgmSwitch.SetOn(!AudioVolumeUtil.IsMuted(AudioVolumeUtil.BGMMuteKey));
        if (sfxSwitch != null)
            sfxSwitch.SetOn(!AudioVolumeUtil.IsMuted(AudioVolumeUtil.SFXMuteKey));
        if (hapticSwitch != null)
            hapticSwitch.SetOn(Vibration.IsVibrationEnabled());

        if (languageText != null)
            languageText.text = TranslateManager.GetTitle(TranslateManager.GetLanguageType());
        if (versionText != null)
            versionText.text = $"Version {Application.version}";

        if (nicknameText != null && UserDataManager.Instance != null)
            nicknameText.text = UserDataManager.Instance.userMyInfoManager.userMyInfoData.nickname;

        // 동의가 필요한 지역(EEA 등)에서만. 에디터는 모양 확인용으로 항상 보임
        if (adPrivacyOptionsButton != null)
            SetActive(adPrivacyOptionsButton.gameObject, Application.isEditor || Admob.IsPrivacyOptionsRequired);

        RefreshLogin();
    }

    // ---------- 소리 / 진동 ----------
    static void SetMute(string muteKey, bool mute)
    {
        AudioVolumeUtil.SetMuted(muteKey, mute);
        if (SoundManager.Instance != null)
            SoundManager.Instance.ApplyVolumes();
    }

    static void OnHapticChanged(bool on)
    {
        Vibration.SetVibrationEnabled(on);
        if (on)
            Vibration.Vibrate(0); // 켰을 때 한 번 울려서 확인
    }

    // ---------- 언어 ----------
    public static LanguageType GetNextLanguage(LanguageType current)
    {
        int idx = System.Array.IndexOf(LANGUAGES, current);
        return LANGUAGES[(idx + 1) % LANGUAGES.Length]; // 목록에 없는 언어(-1)면 첫 언어
    }

    // (2026-12-09) 언어 버튼 = 언어 선택 팝업(LanguageSelectCanvas)을 엶, 고르면 닫히면서 Refresh
    void OnClickedLanguage()
    {
        LanguageSelectCanvas popup = LanguageSelectCanvas.Instance;
        if (popup == null)
        {
            Debug.LogWarning("[SettingCanvas] LanguageSelectCanvas 없음 → 메뉴 Tools/Lobby/Add LanguageSelectCanvas To Lobby Scene");
            return;
        }
        popup.OpenCanvas(Refresh);
    }

    // ---------- 로그인 ----------
    void RefreshLogin()
    {
        FirebaseAuth auth = FirebaseManager.Instance != null ? FirebaseManager.Instance.firebaseAuth : null;
        bool ready = auth != null && auth.IsReady;
        bool signedIn = ready && auth.IsSignedIn;

        SetActive(loginPanel, !signedIn);
        SetActive(loginStatePanel, signedIn);
        SetActive(googleLoginButton, ready && auth.IsGoogleSupported);
        SetActive(appleLoginButton, ready && auth.IsAppleSupported);

        if (uidText != null)
            uidText.text = string.Format(UID_FORMAT, signedIn ? auth.UserId : "");
    }

    void OnClickedDiscord()
    {
        if (string.IsNullOrEmpty(DISCORD_URL))
        {
            ToastCanvas.Toast(TranslateManager.GetText("Setting_ComingSoon"));
            return;
        }
        Application.OpenURL(DISCORD_URL);
    }

    // Player ID를 누르면 복사 (문의할 때 전달용)
    void OnClickedCopyUid()
    {
        FirebaseAuth auth = FirebaseManager.Instance != null ? FirebaseManager.Instance.firebaseAuth : null;
        if (auth == null || !auth.IsReady || !auth.IsSignedIn)
            return;
        GUIUtility.systemCopyBuffer = auth.UserId;
        ToastCanvas.Toast(TranslateManager.GetText("Setting_UidCopied"));
    }

    // ---------- 계정 삭제 ----------
    // 확인 팝업 → 서버 데이터·계정·기기 데이터 삭제(AccountDeletion) → 완료 팝업 → 앱 종료 (새로 켜면 처음 상태)
    void OnClickedDeleteAccount()
    {
        if (AccountDeletion.IsRunning)
            return;
        YesOrNoCanvas.Instance.OpenCanvas(
            TranslateManager.GetText("DeleteAccount_Title"),
            TranslateManager.GetText("DeleteAccount_Body"),
            yes =>
            {
                if (yes)
                    RunDeleteAccount().Forget();
            });
    }

    async Cysharp.Threading.Tasks.UniTaskVoid RunDeleteAccount()
    {
#if UNITY_EDITOR
        // 에디터는 Firebase 네이티브가 없어 서버 삭제를 못 함 (기기에서 확인)
        ToastCanvas.Toast(TranslateManager.GetText("DeleteAccount_EditorSkip"));
        await Cysharp.Threading.Tasks.UniTask.CompletedTask;
#else
        BlockCanvas.Instance.OpenCanvas(TranslateManager.GetText("DeleteAccount_Deleting"));
        AccountDeletion.Result result = await AccountDeletion.DeleteAsync();
        BlockCanvas.Instance.CloseCanvas();

        if (result != AccountDeletion.Result.Ok)
        {
            ToastCanvas.Toast(TranslateManager.GetText("DeleteAccount_Failed"));
            Refresh();
            return;
        }

        YesOrNoCanvas.Instance.OpenCanvas(
            TranslateManager.GetText("DeleteAccount_Title"),
            TranslateManager.GetText("DeleteAccount_Done"),
            true,
            Application.Quit); // 확인·닫기 모두 종료
        YesOrNoCanvas.Instance.resultCallback = null;
#endif
    }

    static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}
