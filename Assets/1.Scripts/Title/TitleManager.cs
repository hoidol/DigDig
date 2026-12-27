using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-11-27) Title 씬 (빌드 첫 씬): 로그인해야 Lobby로. 처음이면 닉네임도 정함
// 흐름: 서버 연결(Firebase 초기화) → 이미 로그인(저장된 세션)이면 바로 다음 / 아니면 로그인 창(게스트·Google·Apple, 지원 플랫폼만)
//   → 닉네임이 없으면(기본값 GUID) 닉네임 입력 창 → Lobby
// 에디터엔 Firebase 네이티브가 없어 로그인 단계를 건너뜀 (skipLoginInEditor). UI = Title 씬 (메뉴 Tools/Title/Create Title Scene)
// (2026-12-13 사용자) 사운드 = Title BGM(BGMType.Title, 7.Sounds/Title.ogg)을 인트로부터 재생 → Lobby에 들어가면 LobbyManager가 Lobby BGM으로 바꿈
// (2026-12-13) 맨 앞에 인트로(TitleIntro = Timeline: 슬라임 → 용사들 → 타이틀)를 다 본 뒤 접속·로그인 (Firebase 초기화는 그동안 뒤에서 진행)
public class TitleManager : MonoBehaviour
{
    public const string LOBBY_SCENE = "Lobby";

    public GameObject connectingObject;   // "서버에 연결 중…"
    public GameObject loginPanel;         // 로그인 버튼들
    public GameObject googleButton;       // 지원 플랫폼에서만 보임
    public GameObject appleButton;
    public NicknamePanel nicknamePanel;
    public TitleIntro intro;              // 없으면 인트로 없이 바로
    [Tooltip("(2026-12-25) 게임 소개 툰 (처음 실행 때 1번, 앱을 켜자마자 = 인트로 앞). 메뉴 Tools/Title/Build Intro Toon")]
    public IntroToon introToon;
    public bool skipLoginInEditor = true;
    [Tooltip("(2026-12-19) 업데이트 안내 창. 메뉴 Tools/Title/Add Update Popup To Title Scene")]
    public AppUpdatePopup updatePopup;
    [Tooltip("에디터에서도 앱 버전 체크 (기본 끔: 에디터 버전이 낮으면 막히니까)")]
    public bool checkVersionInEditor = false;

    bool signedIn;
    bool leaving;
    bool versionChecked;
    bool toonPlayed;


    void Start()
    {
        SetActive(connectingObject, false);
        SetActive(loginPanel, false);
        if (nicknamePanel != null)
            nicknamePanel.gameObject.SetActive(false);
        if (introToon != null)
            introToon.gameObject.SetActive(false);
        if (updatePopup != null)
            updatePopup.gameObject.SetActive(false);
        FirebaseAuth.OnSignedIn += OnSignedIn;
        // (2026-12-25 사용자) 소개 툰이 나오면 툰 동안 Lobby BGM(IntroToon.bgm) → 툰이 끝나면 Title BGM
        bool toonFirst = introToon != null && introToon.ShouldPlay;
        SoundManager.Instance?.PlayBGM(toonFirst ? introToon.bgm : BGMType.Title);
        RunAsync().Forget();
    }

    void OnDestroy() => FirebaseAuth.OnSignedIn -= OnSignedIn;

    void OnSignedIn(Firebase.Auth.FirebaseUser user) => signedIn = true;

    static void SetActive(GameObject go, bool active)
    {
        if (go != null)
            go.SetActive(active);
    }

    async UniTaskVoid RunAsync()
    {
        var token = this.GetCancellationTokenOnDestroy();
        bool faded = false;
        // (2026-12-25 사용자) 게임 소개 툰: 처음 실행할 때 1번, 앱을 켜자마자 (타이틀 인트로보다 먼저, Firebase 초기화는 그동안 계속 진행)
        if (introToon != null && !toonPlayed && introToon.ShouldPlay)
        {
            toonPlayed = true;
            FadeCanvs.Instance?.FadeIn("", null);
            faded = true;
            await introToon.PlayAsync(token);
            if (token.IsCancellationRequested)
                return;
            SoundManager.Instance?.PlayBGM(BGMType.Title);
        }
        if (intro != null && !intro.IsDone)
        {
            if (!faded)
                FadeCanvs.Instance?.FadeIn("", null);
            faded = true;
            await intro.PlayAsync(token);
            if (token.IsCancellationRequested)
                return;
        }
        SetActive(connectingObject, true);
        if (!faded && intro == null)
            FadeCanvs.Instance?.FadeIn("", null);

        // (2026-12-19 사용자) 앱 버전 체크: 최소 버전 미만 = 업데이트 창에서 멈춤, 최신 미만 = [나중에]로 계속
        if (!versionChecked && (!Application.isEditor || checkVersionInEditor))
        {
            versionChecked = true;
            AppVersionCheck.Info version = await AppVersionCheck.CheckAsync();
            if (token.IsCancellationRequested)
                return;
            if (version.result != AppVersionCheck.Result.Ok)
            {
                if (updatePopup == null)
                    Debug.LogWarning("[Title] updatePopup 없음 — 메뉴 Tools/Title/Add Update Popup To Title Scene");
                else
                {
                    SetActive(connectingObject, false);
                    await updatePopup.ShowAsync(version, token);
                    if (token.IsCancellationRequested)
                        return;
                    SetActive(connectingObject, true);
                }
            }
        }

        bool skipLogin = Application.isEditor && skipLoginInEditor;
        if (!skipLogin)
        {
            FirebaseAuth auth = await WaitAuthAsync();
            if (token.IsCancellationRequested)
                return;
            SetActive(connectingObject, false);
            if (auth == null)
            {
                // 서버에 연결 못 함 → 다시 시도 안내 (오프라인으로는 들어가지 않음)
                ToastCanvas.Toast(TranslateManager.GetText("Server_Connecting_Retry"));
                SetActive(connectingObject, true);
                await UniTask.Delay(3000, cancellationToken: token).SuppressCancellationThrow();
                if (!token.IsCancellationRequested)
                    RunAsync().Forget();
                return;
            }
            if (!auth.IsSignedIn)
            {
                SetActive(googleButton, auth.IsGoogleSupported);
                SetActive(appleButton, auth.IsAppleSupported);
                SetActive(loginPanel, true);
                if (await UniTask.WaitUntil(() => signedIn || auth.IsSignedIn, cancellationToken: token).SuppressCancellationThrow())
                    return;
                SetActive(loginPanel, false);
            }
            UserDataManager.Instance.SetUid(auth.UserId);

            // (2026-12-25) 서버 유저 데이터 자동 불러오기: 저장 번호(rev)만 읽어 기기가 아는 번호와 다를 때만 전체를 받음
            //  (닉네임도 서버 데이터에 있을 수 있어 닉네임 확인보다 먼저). 실패하면 몇 번 다시, 그래도 안 되면 그냥 진행
            //  → 이때는 자동 저장이 먼저 번호를 확인하고 다르면 올리지 않음
            await SyncUserDataAsync(token);
            if (token.IsCancellationRequested)
                return;
        }
        SetActive(connectingObject, false);

        // 닉네임
        UserMyInfoManager myInfo = UserDataManager.Instance.userMyInfoManager;
        if (!myInfo.HasNickname)
        {
            if (nicknamePanel == null)
            {
                Debug.LogWarning("[Title] nicknamePanel 없음 — 메뉴 Tools/Title/Create Title Scene");
            }
            else
            {
                nicknamePanel.Open();
                if (await UniTask.WaitUntil(() => myInfo.HasNickname, cancellationToken: token).SuppressCancellationThrow())
                    return;
                nicknamePanel.gameObject.SetActive(false);
            }
        }
        // (2026-12-17) 서버 게임 수치(RemoteGameData)를 받은 뒤 로비로 (최대 몇 초, 못 받으면 저장해 둔 값/앱 값)
        await RemoteGameData.WaitFirstFetchAsync();
        if (token.IsCancellationRequested)
            return;
        GoLobby();
    }

    const int USER_DATA_SYNC_TRIES = 3;

    async UniTask SyncUserDataAsync(System.Threading.CancellationToken token)
    {
        FirebaseDatabase db = FirebaseManager.Instance != null ? FirebaseManager.Instance.firebaseDB : null;
        if (db == null)
            return;
        SetActive(connectingObject, true);
        for (int i = 0; i < USER_DATA_SYNC_TRIES; i++)
        {
            if (i > 0 && await UniTask.Delay(2000, cancellationToken: token).SuppressCancellationThrow())
                return;
            FirebaseDatabase.SyncResult result = await db.SyncOnLoginAsync();
            if (token.IsCancellationRequested)
                return;
            if (result != FirebaseDatabase.SyncResult.Failed)
                break;
        }
        SetActive(connectingObject, false);
    }

    // Firebase 초기화 + Auth 준비 대기 (실패하면 null)
    static async UniTask<FirebaseAuth> WaitAuthAsync()
    {
        if (FirebaseManager.Instance == null)
            return null;
        if (!await FirebaseManager.Instance.WaitInitAsync())
            return null;
        FirebaseAuth auth = FirebaseManager.Instance.firebaseAuth;
        return auth != null && auth.IsReady ? auth : null;
    }

    void GoLobby()
    {
        if (leaving)
            return;
        leaving = true;
        if (FadeCanvs.Instance != null)
            FadeCanvs.Instance.FadeOutIn(null, () => SceneManager.LoadScene(LOBBY_SCENE));
        else
            SceneManager.LoadScene(LOBBY_SCENE);
    }
}
