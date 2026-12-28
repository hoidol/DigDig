//#define TEST_MODE
using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;



#if UNITY_EDITOR
using UnityEditor;
#endif
public class StartSetting
{
    // Definition


    // Methods
#if UNITY_EDITOR
    [InitializeOnLoadMethod]
#endif
    public static void InitializeOnLoadMethod()
    {

    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (IsToolScene())
            return;

        string[] singletonTargets =
        {
            "RuneManager",
            "BulletManager",
            "UserManager",
            "StageManager",
            "EnemyManager",
            "SlimeManager",
            "MinionManager",
            "SoundManager",
            "AchievementManager",
            "EnergeManager",
            "TutorialManager",
            //"FirebaseManager"
//공용
            "InAppPurchaseManager", // (2026-12-18) 출시용 연결 (결제는 서버 영수증 확인 후 지급, PurchaseVerifier)
            "AdManager",

//UI --------
            "FadeCanvas",
            "BlockCanvas",
            "ToastCanvas",
            "YesOrNoCanvas",
            "UserSafetyCanvas", // (2026-12-28) 신고·숨기기 창 (메뉴 Tools/Safety/Make UserSafetyCanvas Prefab)
            "RewardEffectCanvas",
            "WideScreenBars" // 넓은 화면 좌우 검은 띠

        };

        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        for (int i = 0; i < singletonTargets.Length; i++)
        {
            createSingleton($"Init/{singletonTargets[i]}");
        }


#if !UNITY_EDITOR
        InitializeOnLoadMethod();
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeAfterSceneLoad()
    {
        if (IsToolScene())
            return;

#if !PLATFORM_STANDALONE_WIN
        // 프리팹 없이 생성 (설정할 인스펙터 값 없음)
        if (FirebaseManager.Instance == null)
            new GameObject(nameof(FirebaseManager)).AddComponent<FirebaseManager>();
#endif

    }


    // Functions
    // 개발 도구 씬(EffectMaker: 이펙트 고르기)은 게임 매니저·유저 데이터·사운드를 만들지 않음
    const string EFFECT_MAKER_SCENE_NAME = "EffectMaker";
    public static bool IsToolScene()
    {
#if UNITY_EDITOR
        return SceneManager.GetActiveScene().name == EFFECT_MAKER_SCENE_NAME;
#else
        return false;
#endif
    }

    private static void createSingleton(string path)
    {
        var pb = Resources.Load<GameObject>(path);
        if (pb == null)
        {
            Debug.LogWarning($"[StartSetting] Resources/{path} 프리팹 없음 → 건너뜀");
            return;
        }
        var go = GameObject.Instantiate(pb);
        GameObject.DontDestroyOnLoad(go);
    }
}