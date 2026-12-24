using System.IO;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-15 사용자) 싱글 판 이어하기: 앱을 껐다 켜면 로비에서 "진행 중인 게임이 있습니다. 이어하시겠습니까?"
//   저장 = 싱글 판의 브레이크타임이 시작될 때마다(카드·주사위 코인 지급이 끝난 다음 프레임) 파일 1개를 덮어씀 (GameSnapshot)
//     → wave 10 브레이크타임 중이든 wave 10 진행 중이든 끄면 wave 10 브레이크 시작 시점으로 돌아감
//     받은 카드(오퍼)·상점 진열 3개는 그때 나온 그대로, 소비(골드·주사위 코인·카드·아이템 구매·다시 뽑기 횟수)는 브레이크 시작 시점으로
//   저장 안 함: 멀티 · 첫 플레이 튜토리얼 중 · 테스트 웨이브 전환으로 되돌리는 중(GameSnapshot.IsRestoring)
//   삭제 = 게임 끝(클리어·게임 오버, GameManager.EndGame) · 로비 팝업에서 [아니오] · 버전이 다르거나 읽을 수 없는 파일
//   이어하기 = 로비 [예] → 스테이지·난이도를 저장값으로 → InGame (에너지 안 씀) → GameManager.StartGame이 첫 브레이크타임 뒤 Apply
//   이어한 판은 플레이 기록(PlayRecorder)을 남기지 않음 (처음부터 이어지지 않는 기록이라)
public static class SingleGameSave
{
    const string FILE_NAME = "single_game_resume.json";
    static string FilePath => Path.Combine(Application.persistentDataPath, FILE_NAME);

    // 로비 [예]로 들어온 판 (GameManager가 읽고 비움)
    public static GameSnapshot PendingResume { get; private set; }
    public static bool IsResumedGame { get; private set; }

    public static bool HasSave => File.Exists(FilePath);

    public static GameSnapshot Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return null;
            GameSnapshot s = JsonUtility.FromJson<GameSnapshot>(File.ReadAllText(FilePath));
            if (s == null || s.version != GameSnapshot.VERSION)
            {
                Delete();
                return null;
            }
            return s;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SingleGameSave] 읽기 실패 → 삭제: {e.Message}");
            Delete();
            return null;
        }
    }

    public static void Delete()
    {
        try
        {
            if (File.Exists(FilePath))
                File.Delete(FilePath);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SingleGameSave] 삭제 실패: {e.Message}");
        }
    }

    static void Write(GameSnapshot s)
    {
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(s));
            if (File.Exists(FilePath))
                File.Delete(FilePath);
            File.Move(tmp, FilePath); // 쓰는 도중 앱이 꺼져도 예전 파일이 깨지지 않게
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SingleGameSave] 저장 실패: {e.Message}");
        }
    }

    // 로비 [예]: 저장한 스테이지로 InGame
    public static bool BeginResume()
    {
        GameSnapshot s = Load();
        if (s == null)
            return false;
        PendingResume = s;
        UserDataManager.stageOrder = s.stageOrder;
        UserDataManager.difficultyType = s.difficulty;
        return true;
    }

    // GameManager.Start: 이번 판이 이어하기인지 (튜토리얼·플레이 기록 건너뜀)
    public static GameSnapshot TakePendingResume(bool discard = false)
    {
        GameSnapshot s = discard ? null : PendingResume;
        PendingResume = null;
        IsResumedGame = s != null;
        return s;
    }

    static bool subscribed;

    // GameManager.StartGame (싱글만)
    public static void Begin()
    {
        End();
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        subscribed = true;
    }

    public static void End()
    {
        if (subscribed)
            GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        subscribed = false;
    }

    static bool CanSave =>
        !MultiGame.IsActive
        && !GameSnapshot.IsRestoring
        && GameManager.Instance != null && GameManager.Instance.isPlaying
        && (TutorialManager.Instance == null || !TutorialManager.Instance.IsPlaying);

    // (2026-12-24 사용자) 싱글 연속 진행(브레이크타임 없음): wave를 끝낸 순간 다음 wave 시작 직전 상태를 바로 저장
    //   (그 wave의 코인 +N·슬롯 스핀·룬 보상은 이어할 때 wave가 시작되며 다시 받음)
    public static void SaveBeforeWave(int nextWaveIdx)
    {
        if (!subscribed || !CanSave)
            return;
        GameSnapshot s = GameSnapshot.Capture(nextWaveIdx);
        if (s == null)
            return;
        Write(s);
        Debug.Log($"[SingleGameSave] Wave {nextWaveIdx + 1} 시작 전 저장 (미니언 {s.minions.Count} · 골드 {s.coin} · 주사위 {s.diceCoin})");
    }

    static void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        if (!CanSave || WaveFlow.IsSingleContinuous) // 연속 진행은 SaveBeforeWave (이어하기 복구·테스트 이동의 브레이크타임은 저장 안 함)
            return;
        CaptureNextFrame(e.nextWaveIdx).Forget();
    }

    // 한 프레임 뒤: 카드 지급·주사위 코인 초기화(MinionOfferSystem)가 끝난 상태
    static async UniTaskVoid CaptureNextFrame(int nextWaveIdx)
    {
        await UniTask.Yield(PlayerLoopTiming.Update);
        GameManager gm = GameManager.Instance;
        if (!CanSave || gm == null || !gm.isBreakTime || gm.breakTimeNextWaveIdx != nextWaveIdx)
            return;
        GameSnapshot s = GameSnapshot.Capture(nextWaveIdx);
        if (s == null)
            return;
        Write(s);
        Debug.Log($"[SingleGameSave] Wave {nextWaveIdx + 1} 브레이크 시작 저장 (미니언 {s.minions.Count} · 골드 {s.coin} · 주사위 {s.diceCoin})");
    }
}
