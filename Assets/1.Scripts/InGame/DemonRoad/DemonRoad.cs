using UnityEngine;

// (2026-12-28 사용자) [마계로 가는 길] = 어려움 난이도 판 안에서 열리는 깊은 층 (싱글 보통 첫 클리어 후)
// - wave 10·25가 끝난 룬 선택 창 맨 오른쪽에 [마계로 가는 열쇠(1/2)·(2/2)] 카드 (2026-12-28 사용자: 룬 대신 고름 = 열쇠를 고르면 룬 없음, 룬을 고르면 열쇠 없음)
//   wave 10에 열쇠를 안 고르면 wave 25에도 안 나옴 (열쇠 번호 순서대로만 나옴)
// - 열쇠 2개 = 그 브레이크타임(wave 31 전)에 마계문이 나타남 (평소 문은 안 보임) → 누르면 페이드 → 마계 맵(겉모습·경로만 바뀜) → wave 31부터
// - 마계에 들어가면 마지막 wave = 50 (용 보스 처치 = 클리어). wave 45는 엘리트
// - 용사 각성: 처음 한 번은 이야기(아주 강한 적 → 체력 1에서 각성, 체력 가득), 그다음부터는 들어가자마자 각성
//   각성 = 칸 위 그대로, 용사 그림 변경 + 스킬 각성 (2026-12-28 사용자: 경로로 안 나감)
// 상태는 한 판 동안 (GameManager가 판을 시작할 때 ResetForGame), 이어하기 저장 = GameSnapshot
public static class DemonRoad
{
    public static readonly int[] KEY_WAVES = { 10, 25 }; // 이 wave가 끝난 룬 선택 창에 열쇠 카드 (표시 번호). 2026-12-28 사용자 10·30 → 10·25
    public const int KEY_COUNT = 2;
    public const int ENTER_WAVE = 31;  // 마계 첫 wave (표시 번호). 문은 이 wave 전 브레이크타임에
    public const int LAST_WAVE = 50;   // 마계에 들어간 판의 마지막 wave (용 보스)
    public const int MAP_INDEX = 4;    // 마계 맵 = Resources/StageMap/Stage4 (경로·문만 씀, 칸은 원래 맵 그대로)
    public const string DRAGON_BOSS_PATH = "DemonRoad/DragonBoss"; // 마계 마지막 wave 보스 (Resources, BossWave)
    const string STORY_SEEN_KEY = "DemonRoad_StorySeen";

    public static int Keys { get; private set; }
    public static bool Entered { get; private set; }
    public static bool Awakened { get; set; }
    // 이야기 진행 중 (마계 첫 wave, 처음 한 번): 적이 아주 강하고 슬라임 체력은 1 아래로 안 내려감 → 1이 되면 각성
    public static bool StoryActive { get; set; }
    // 테스트: 해금 조건(싱글 어려움 + 보통 클리어) 무시 (Tools/DemonRoad/Test …)
    public static bool forceAvailableForTest;

    public static bool StorySeen
    {
        get => PlayerPrefs.GetInt(STORY_SEEN_KEY, 0) == 1;
        set { PlayerPrefs.SetInt(STORY_SEEN_KEY, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static void ResetForGame()
    {
        Keys = 0;
        Entered = false;
        Awakened = false;
        StoryActive = false;
    }

    // 이 판에서 열리는가: 싱글 + 어려움 + 같은 스테이지 보통 클리어 기록
    public static bool IsAvailable
    {
        get
        {
            if (MultiGame.IsActive)
                return false;
            if (forceAvailableForTest)
                return true; // 테스트: 난이도·보통 클리어 무시
            GameManager gm = GameManager.Instance;
            StageData stage = gm != null ? gm.stageData : null;
            if (stage == null || stage.difficulty != DifficultyType.Hard)
                return false;
            UserDataManager udm = UserDataManager.Instance;
            UserStage normal = udm != null && udm.userStageManager != null ? udm.userStageManager.FindUserStage(stage.order, DifficultyType.Normal) : null;
            return normal != null && normal.isClear;
        }
    }

    // 방금 끝난 wave(표시 번호)에 줄 열쇠가 있으면 그 번호(1부터), 없으면 0
    public static int GetKeyOfferFor(int clearedWave)
    {
        if (!IsAvailable || Keys >= KEY_COUNT)
            return 0;
        return KEY_WAVES[Keys] == clearedWave ? Keys + 1 : 0;
    }

    public static void AddKey()
    {
        if (Keys < KEY_COUNT)
            Keys++;
    }

    public static bool HasAllKeys => Keys >= KEY_COUNT;

    // 문이 열리는 브레이크타임 = wave 31 전 (nextWaveIdx 0부터 = 30)
    public static bool IsGateBreak(int nextWaveIdx) => IsAvailable && HasAllKeys && !Entered && nextWaveIdx + 1 == ENTER_WAVE;

    public static void MarkEntered() => Entered = true;

    // 테스트: 열쇠 수 지정 (Tools/DemonRoad/Test …)
    public static void SetKeysForTest(int keys) => Keys = Mathf.Clamp(keys, 0, KEY_COUNT);

    // 이어하기 복구
    public static void Restore(int keys, bool entered)
    {
        Keys = Mathf.Clamp(keys, 0, KEY_COUNT);
        Entered = entered;
        Awakened = false;
        StoryActive = false;
    }

    // 이야기 wave 적 체력 배율 (사실상 못 잡음)
    public const float STORY_ENEMY_HP_MUL = 1000f;
    // 이야기 중 슬라임이 한 번 맞을 때 최소 피해 = 최대 체력 × 이 값 (체력이 반드시 깎이게)
    public const float STORY_MIN_HIT_RATIO = 0.25f;

    public static float EnemyHpMul(Enemy e) => StoryActive && e != null && !e.IsEliteOrBoss ? STORY_ENEMY_HP_MUL : 1f;
}
