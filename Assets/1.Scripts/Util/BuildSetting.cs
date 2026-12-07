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

    [Header("Build Settings")]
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

    public static bool AllMinion => Instance != null && Instance.allMinion;
    public static bool AllHero => Instance != null && Instance.allHero;
    public static bool SlotMachineOffer => Instance != null && Instance.slotMachineOffer;
}
