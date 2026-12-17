using UnityEngine;

[CreateAssetMenu(fileName = "BuildSetting", menuName = "Settings/BuildSetting", order = 0)]
public class BuildSetting : ScriptableObject
{
    private static BuildSetting instance;

    // 어디서든 쉽게 접근 가능한 인스턴스
    public static BuildSetting Instance
    {
        get
        {
            if (instance == null)
            {
                // Resources 폴더에서 자동으로 BuildSetting.asset을 로드
                instance = Resources.Load<BuildSetting>("BuildSetting");
                if (instance == null)
                {
                    Debug.LogError("BuildSetting.asset이 Resources 폴더에 없습니다!");
                }
            }
            return instance;
        }
    }

    // (2026-12-14 사용자) isTestMode를 끄면 아래 테스트 기능은 체크와 상관없이 전부 꺼짐 (출시 상태)
    //   코드는 필드 대신 아래 static 속성(IgnoreEnerge·SkipTutorial·…)으로 읽는다
    [Header("Build Settings (끄면 아래 테스트 기능 전부 동작 안 함)")]
    public bool isTestMode = false;

    [Header("체크하면 에너지를 항상 최대로 취급 (게임 시작 시 차감 안 함, 저장값은 그대로)")]
    public bool ignoreEnerge = false;

    [Header("체크하면 튜토리얼을 시작하지 않음 (완료 기록은 그대로)")]
    public bool skipTutorial = false;

    [Header("(2026-12-03) 체크하면 모든 미니언을 지급 (불러올 때·로비 시작, 저장에도 보유로 남음)")]
    public bool allMinion = false;

    [Header("(2026-12-03) 체크하면 모든 용사를 지급 (숨김 용사 제외, 저장에도 보유로 남음)")]
    public bool allHero = false;

    [Header("(2026-12-07) 체크하면 브레이크타임 미니언 카드가 슬롯머신처럼 돌다가 멈춤, 끄면 바로 나옴 (뽑기 규칙은 같음)")]
    public bool slotMachineOffer = true;

    [Header("(2026-12-14) 체크하면 핸드폰에서도 멀티를 가짜 서버(봇)로 (혼자 바로 테스트, 다른 기기와는 못 만남)")]
    public bool multiFakeOnDevice = false;

    [Header("(2026-12-14) 체크하면 유저 레벨과 상관없이 멀티 열림")]
    public bool multiIgnoreLevelLock = false;

    [Header("(2026-12-14) 체크하면 에디터도 실제 Firebase 서버로 멀티 (에디터 ↔ 핸드폰 같은 방). 위의 '핸드폰 가짜 서버'보다 우선")]
    public bool multiRealServerInEditor = false;

    [Header("(2026-12-17) 체크하면 에디터도 서버 게임 수치(Firebase gameData)로 데이터 에셋 값을 덮어씀. 끄면 CSV 값 그대로 (Play가 끝나면 에셋은 원래 값)")]
    public bool remoteGameDataInEditor = false;

    [Header("(2026-12-17) 체크하면 서버 게임 수치를 개발 DB(gamedata-dev)에서 받음 (핸드폰 포함). 끄면 프로덕션 DB")]
    public bool remoteGameDataUseDev = false;

    public static bool IsTestMode => Instance != null && Instance.isTestMode;
    public static bool RemoteGameDataInEditor => IsTestMode && Instance.remoteGameDataInEditor;
    public static bool RemoteGameDataUseDev => IsTestMode && Instance.remoteGameDataUseDev;

    public static bool IgnoreEnerge => IsTestMode && Instance.ignoreEnerge;
    public static bool SkipTutorial => IsTestMode && Instance.skipTutorial;
    public static bool AllMinion => IsTestMode && Instance.allMinion;
    public static bool AllHero => IsTestMode && Instance.allHero;
    // 출시(테스트 모드 끔)는 항상 슬롯이 돔. 끄는 건 테스트용
    public static bool SlotMachineOffer => !IsTestMode || Instance.slotMachineOffer;
    public static bool MultiIgnoreLevelLock => IsTestMode && Instance.multiIgnoreLevelLock;

    // 멀티·플레이 기록 서버를 가짜로 쓸지 (기본 = 에디터이거나 Firebase가 없으면 가짜)
    public static bool UseFakeMultiServer
    {
        get
        {
            if (FirebaseManager.Instance == null)
                return true;
            if (Application.isEditor)
                return !(IsTestMode && Instance.multiRealServerInEditor);
            return IsTestMode && Instance.multiFakeOnDevice;
        }
    }
}
