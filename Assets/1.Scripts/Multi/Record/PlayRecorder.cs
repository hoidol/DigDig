using System.Collections;
using UnityEngine;

// (2026-11-27) 플레이 기록 (스테이지 1 보통만, 싱글·멀티): 브레이크타임이 시작될 때마다(카드 지급 뒤 다음 프레임) 지금 상태 한 장(PlayRecord.Frame)
// 장면마다 그 브레이크타임이 시작된 서버 시각(ServerClock)도 남김
// 판이 끝나면(결과 화면·멀티 결과) 로컬 백업(PlayRecordBackup) → 서버(공용 DB, 최대 300판 돌려쓰기)
// (2026-12-20 사용자) 싱글·멀티 진행 방식이 달라져 싱글 판 기록은 AI 봇에 의미가 없음 → 멀티 판만 기록 (싱글은 안 남김, 예전에 남긴 진행 중 파일은 비움)
//   AI 봇 = 실제 유저 멀티 기록 + 앱에 넣은 AI 플레이어 기록(AiPlayRecordLibrary, Tools/make-ai-records.sh)
public static class PlayRecorder
{
    public const string CURRENT_FILE = "PlayRecordCurrent";

    static PlayRecord current;
    static MonoBehaviour runner;

    public static PlayRecord Current => current;

    // (2026-12-20) 판이 끝나 기록을 백업에 넣은 직후 (AI 플레이어 기록 만들기 MultiAiRecordRun이 받아 감)
    public static event System.Action<PlayRecord> Finished;

    // 남기는 판 = 멀티 판 (스테이지 1 보통 = 멀티 맵·난이도) (씬 없이 계산)
    public static bool ShouldRecord(int stageOrder, DifficultyType difficulty, bool multi) =>
        multi && stageOrder == StageData.FIRST_STAGE_ORDER && difficulty == DifficultyType.Normal;

    // GameManager: StartGame 뒤
    public static void Begin(MonoBehaviour owner)
    {
        End();
        bool multi = MultiGame.IsActive;
        if (!multi && LoadCurrent() != null)
            SaveManager.SaveData(CURRENT_FILE, new PlayRecord { id = null }); // (2026-12-20) 예전 싱글 진행 중 기록은 버림 (안 올림)
        if (!ShouldRecord(UserDataManager.stageOrder, UserDataManager.difficultyType, multi))
            return; // 싱글·다른 스테이지·난이도는 안 남김
        runner = owner;
        current = new PlayRecord
        {
            id = System.Guid.NewGuid().ToString("N"),
            mode = PlayRecord.MODE_MULTI,
            stageOrder = UserDataManager.stageOrder,
            difficulty = UserDataManager.difficultyType,
            startedAt = ServerClock.NowMs,
        };
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        if (MultiGame.IsRuleActive && GameManager.Instance != null && GameManager.Instance.IsGameStarted)
            runner.StartCoroutine(CaptureNextFrame()); // (2026-12-13) 멀티: 이미 시작한 wave 1
        else if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            runner.StartCoroutine(CaptureNextFrame()); // 이미 시작한 브레이크타임 (wave 1)
    }

    // 씬이 바뀌어 기록을 멈춤 (판은 안 끝남 — 싱글은 파일에 남아 있음)
    public static void End()
    {
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        runner = null;
        current = null;
    }

    static void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        if (runner != null && !GameSnapshot.IsRestoring)
            runner.StartCoroutine(CaptureNextFrame());
    }

    // (2026-12-13 사용자) 멀티 = 브레이크타임이 없어서 wave가 시작될 때마다 장면 (장면 wave = 시작한 wave)
    static void OnWaveStart(WaveStartEvent e)
    {
        if (MultiGame.IsRuleActive && runner != null && !GameSnapshot.IsRestoring)
            runner.StartCoroutine(CaptureNextFrame());
    }

    // (2026-12-02) 용사 스킬 사용 = 시간·wave·스킬·위치(스테이지 맵 원점 기준). 다음 장면 저장 때 같이 파일에 남음
    static void OnHeroSkillUsed(HeroSkillUsedEvent e)
    {
        if (current == null || GameSnapshot.IsRestoring || current.skillUses.Count >= PlayRecord.MAX_SKILL_USES)
            return;
        current.skillUses.Add(MakeSkillUse(e));
    }

    public static PlayRecord.SkillUse MakeSkillUse(HeroSkillUsedEvent e)
    {
        Vector2 origin = StageOrigin;
        GameManager gm = GameManager.Instance;
        return new PlayRecord.SkillUse
        {
            t = GameResultStats.PlayTime,
            wave = gm != null ? gm.waveIdx + 1 : 0,
            skill = e.skill,
            hasPos = e.hasPos,
            x = e.pos.x - origin.x,
            y = e.pos.y - origin.y,
            radius = e.radius,
        };
    }

    // 위치 기준 = 지금 스테이지 맵 원점 (없으면 0,0)
    public static Vector2 StageOrigin =>
        TileManager.Instance != null && TileManager.Instance.ActiveStage != null ? (Vector2)TileManager.Instance.ActiveStage.transform.position : Vector2.zero;

    static IEnumerator CaptureNextFrame()
    {
        yield return null;
        Capture();
    }

    public static void Capture()
    {
        if (current == null || GameManager.Instance == null)
            return;
        MultiStatus s = MultiInGameSession.BuildStatus();
        Slime slime = Slime.Instance;
        var frame = new PlayRecord.Frame
        {
            t = GameResultStats.PlayTime,
            at = ServerClock.NowMs,
            wave = s.wave,
            slimeLv = s.slimeLv,
            heroKey = s.heroKey,
            hp = slime != null && slime.MaxHp > 0 ? Mathf.Clamp01(slime.CurHp / slime.MaxHp) : 1f,
            diceCoin = slime != null ? slime.diceCoin : 0,
            minions = s.minions,
            board = s.board,
        };
        var frames = current.frames;
        if (frames.Count > 0 && frames[frames.Count - 1].wave >= frame.wave)
        {
            frames.RemoveAll(f => f.wave >= frame.wave); // 같은 브레이크타임(복구·되돌리기)은 새 값으로
            current.skillUses.RemoveAll(u => u.wave >= frame.wave); // 되돌린 wave의 스킬 사용도
        }
        frames.Add(frame);
        current.playTime = frame.t;
        current.finalWave = frame.wave;
    }

    // 판 끝 (싱글 결과 화면 / 멀티 결과). 로컬 백업 → 올리기
    public static void Finish(bool cleared)
    {
        if (current == null)
            return;
        PlayRecord r = current;
        current = null;
        GameManager gm = GameManager.Instance;
        if (gm != null)
            r.finalWave = Mathf.Max(r.finalWave, gm.waveIdx + 1);
        r.playTime = Mathf.Max(r.playTime, GameResultStats.PlayTime);
        FinishInternal(r, cleared);
    }

    static void FinishInternal(PlayRecord r, bool cleared)
    {
        r.cleared = cleared;
        if (r.frames.Count == 0)
            return; // 브레이크타임을 한 번도 못 지난 판은 버림
        PlayRecordBackup.Add(r);
        Finished?.Invoke(r);
        Cysharp.Threading.Tasks.UniTaskExtensions.Forget(PlayRecordBackup.UploadPendingAsync());
        Debug.Log($"[PlayRecord] 판 끝 {r.mode} W{r.finalWave} {(r.cleared ? "클리어" : r.abandoned ? "버림" : "")} 장면 {r.frames.Count}");
    }

    static PlayRecord LoadCurrent()
    {
        PlayRecord r = SaveManager.LoadData<PlayRecord>(CURRENT_FILE);
        return r != null && !string.IsNullOrEmpty(r.id) ? r : null;
    }
}
