using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// (2026-12-08 사용자) 눈으로 보며 밸런싱하는 테스트: 미니언마다 차례로 1마리씩
//   칸 (3,2)에 머지 Lv.5(최대) + 진화 → Wave 19 → (브레이크타임 잠깐) → Wave 20 → 다음 미니언, 배속 x5
//   상성(방어 타입 배율) 적용 안 함, 슬라임 공격 끔 + 무적, 슬라임 성장 능력 제거, 룬 보상 창 안 뜸 (미니언만 보이게)
//   끝날 때마다 콘솔에 wave별 피해·처치·경로 끝 도착. 실행 = InGame Play 중 메뉴 Tools/Test/Minion Balance Watch/…
// (2026-12-08 사용자) 레벨별 테스트: 미니언마다 Lv.1 → Wave 2 · Lv.2 → Wave 5 · Lv.3 → Wave 9 · Lv.4 → Wave 14 (레벨마다 새로 놓음, 진화 없음)
public static class MinionBalanceWatch
{
    public static readonly Vector2Int TILE = new Vector2Int(3, 2);
    // 한 단계 = 머지 레벨(0부터) · 진화 · wave(표시 번호) · 새로 놓을지
    struct Step
    {
        public int mergeLevel; public bool evolve; public int wave; public bool place;
        public Step(int lv, bool ev, int w, bool p) { mergeLevel = lv; evolve = ev; wave = w; place = p; }
    }
    static readonly Step[] EVOLVED_PLAN = { new Step(4, true, 19, true), new Step(4, true, 20, false) };
    static readonly Step[] LEVEL_PLAN = { new Step(0, false, 2, true), new Step(1, false, 5, true), new Step(2, false, 9, true), new Step(3, false, 14, true) };
    static Step[] plan = EVOLVED_PLAN;
    static Step CurStep => plan[waveStep];
    public const float SPEED = 5f;
    const float BREAK_PAUSE = 1.5f; // wave 사이 쉬는 시간 (실제 초)
    const float TIMEOUT = 240f;     // 한 wave 최대 (게임 초)

    enum State { Idle, Prepare, Running, Pause }
    static State state = State.Idle;
    static readonly Queue<string> queue = new Queue<string>();
    static string current;
    static int waveStep, total;
    static float waveStartTime, pauseUntil, prevTimeScale;
    static int kills, leaked;
    static readonly List<string> lines = new List<string>();
    static bool subscribed;

    public static bool IsRunning => state != State.Idle;

    [MenuItem("Tools/Test/Minion Balance Watch/Start (Lv.5 진화, 칸 (3,2), Wave 19·20, x5)")]
    static void StartMenu() => Start(null, EVOLVED_PLAN);

    [MenuItem("Tools/Test/Minion Balance Watch/Start Levels (Lv.1 W2 · Lv.2 W5 · Lv.3 W9 · Lv.4 W14, x5)")]
    static void StartLevelsMenu() => Start(null, LEVEL_PLAN);

    // (2026-12-08 사용자) 바뀐 미니언만: 지난 테스트 시작 때 저장한 MinionData.csv(Library/BalanceWatchLastCsv.csv)와 비교해 수치 칸이 바뀐 종만
    //   Lv.1 W2 → Lv.2 W5 → Lv.3 W9 → Lv.4 W14 → Lv.5 진화 W19 → W20. 저장본이 없으면 EditorPrefs CHANGED_KEYS_PREF(쉼표 목록), 그것도 없으면 전부
    static readonly Step[] FULL_PLAN = { new Step(0, false, 2, true), new Step(1, false, 5, true), new Step(2, false, 9, true), new Step(3, false, 14, true),
        new Step(4, true, 19, true), new Step(4, true, 20, false) };
    const string CSV_PATH = "Assets/Json/MinionData.csv";
    const string SNAPSHOT_PATH = "Library/BalanceWatchLastCsv.csv";
    public const string CHANGED_KEYS_PREF = "BalanceWatch.ChangedKeys";
    static readonly HashSet<string> TEXT_COLUMNS = new HashSet<string> { "Name", "Desc", "BaseSkillDesc", "EvolutionMinionName", "EvolutionMinionDesc", "EvolutionSkillDesc", "Roles", "RoleText", "NeedToBuy", "unnlockLv" };

    [MenuItem("Tools/Test/Minion Balance Watch/Start Changed Only (Lv.1~4 + Lv.5 진화, x5)")]
    static void StartChangedMenu()
    {
        List<string> keys = GetChangedKeys(out string from);
        if (keys != null && keys.Count == 0)
        {
            Debug.Log($"[BalanceWatch] 바뀐 미니언 없음 ({from})");
            ToastCanvas.Toast("바뀐 미니언 없음");
            return;
        }
        Debug.Log($"[BalanceWatch] 바뀐 미니언 ({from}): {(keys == null ? "전부" : string.Join(", ", keys))}");
        Start(keys, FULL_PLAN);
    }

    // null = 전부
    static List<string> GetChangedKeys(out string from)
    {
        if (System.IO.File.Exists(SNAPSHOT_PATH))
        {
            from = "지난 테스트 시작 때 CSV와 비교";
            var a = LoadCsv(SNAPSHOT_PATH);
            var b = LoadCsv(CSV_PATH);
            return b.Where(kv => !a.TryGetValue(kv.Key, out var old) || kv.Value.Any(c => !TEXT_COLUMNS.Contains(c.Key) && (!old.TryGetValue(c.Key, out string ov) || ov != c.Value)))
                .Select(kv => kv.Key).ToList();
        }
        string pref = EditorPrefs.GetString(CHANGED_KEYS_PREF, "");
        if (!string.IsNullOrWhiteSpace(pref))
        {
            from = "지정 목록";
            return pref.Split(',').Select(k => k.Trim()).Where(k => k.Length > 0).ToList();
        }
        from = "저장본 없음";
        return null;
    }

    static Dictionary<string, Dictionary<string, string>> LoadCsv(string path)
    {
        var result = new Dictionary<string, Dictionary<string, string>>();
        string[] lines = System.IO.File.ReadAllText(path).TrimStart('\uFEFF').Replace("\r", "").Split('\n');
        if (lines.Length == 0)
            return result;
        string[] head = lines[0].Split('\t');
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split('\t');
            if (cols.Length == 0 || string.IsNullOrEmpty(cols[0]))
                continue;
            var row = new Dictionary<string, string>();
            for (int c = 0; c < head.Length && c < cols.Length; c++)
                row[head[c]] = cols[c];
            result[cols[0]] = row;
        }
        return result;
    }

    [MenuItem("Tools/Test/Minion Balance Watch/Skip This Minion")]
    static void SkipMenu()
    {
        if (!IsRunning)
            return;
        EndWave(GameManager.Instance, "건너뜀");
        StartNextMinion();
    }

    [MenuItem("Tools/Test/Minion Balance Watch/Stop")]
    static void StopMenu()
    {
        if (IsRunning)
            Finish("중지");
    }

    static void Start(IEnumerable<string> keys, Step[] steps)
    {
        if (IsRunning)
        {
            Debug.LogWarning("[BalanceWatch] 이미 진행 중 (Stop 먼저)");
            return;
        }
        plan = steps;
        // 다음 "바뀐 미니언만"의 비교 기준 = 지금 CSV
        try { System.IO.File.Copy(CSV_PATH, SNAPSHOT_PATH, true); EditorPrefs.DeleteKey(CHANGED_KEYS_PREF); }
        catch (System.Exception e) { Debug.LogWarning($"[BalanceWatch] CSV 저장 실패: {e.Message}"); }
        if (!Application.isPlaying || GameManager.Instance == null || Slime.Instance == null || !GameManager.Instance.isPlaying)
        {
            Debug.LogWarning("[BalanceWatch] InGame Play 중, 게임이 시작된 뒤에 실행하세요");
            return;
        }
        queue.Clear();
        lines.Clear();
        HashSet<string> filter = keys != null ? new HashSet<string>(keys) : null;
        foreach (string key in GameTestUtil.MinionKeys().Where(GameSetting.IsUsedMinion)) // 표시 순서
            if (filter == null || filter.Contains(key))
                queue.Enqueue(key);
        total = queue.Count;
        if (total == 0)
            return;
        prevTimeScale = Time.timeScale;
        DefenceInfo.ignoreForTest = true; // 상성(방어 타입 배율) 적용 안 함
        Slime.Instance.enabled = false; // 슬라임 공격 끔
        foreach (SlimeAbility a in Slime.Instance.abilityInventory.Abilities.ToList())
            Slime.Instance.abilityInventory.Remove(a.data);
        if (!subscribed)
        {
            GameEventBus.Subscribe<EnemyDeadEvent>(OnEnemyDead);
            subscribed = true;
        }
        EditorApplication.update -= Update;
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Debug.Log($"[BalanceWatch] 시작: 미니언 {total}종 × {string.Join(" · ", plan.Select(StepLabel))} (칸 {TILE}, x{SPEED}, 상성 무시)");
        StartNextMinion();
    }

    static void OnPlayModeChanged(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingPlayMode && IsRunning)
            Finish("Play 종료로 중지");
    }

    static void Finish(string reason)
    {
        state = State.Idle;
        queue.Clear();
        EditorApplication.update -= Update;
        DefenceInfo.ignoreForTest = false;
        if (subscribed)
        {
            GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDead);
            subscribed = false;
        }
        if (Application.isPlaying)
        {
            Time.timeScale = prevTimeScale;
            if (Slime.Instance != null)
                Slime.Instance.enabled = true;
        }
        Debug.Log($"[BalanceWatch] {reason}\n" + string.Join("\n", lines));
    }

    static void StartNextMinion()
    {
        if (queue.Count == 0)
        {
            Finish("완료");
            return;
        }
        current = queue.Dequeue();
        waveStep = 0;
        state = State.Prepare;
    }

    static void Update()
    {
        if (!Application.isPlaying || GameManager.Instance == null || Slime.Instance == null)
            return;
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        slime.enabled = false;
        if (slime.health != null && slime.health.curHp < slime.MaxHp)
            slime.health.curHp = slime.MaxHp; // 무적
        slime.pendingRuneRewards = 0;         // 엘리트 처치 룬 보상 창 안 뜸
        if (!HitStop.IsActive)
            Time.timeScale = SPEED;

        switch (state)
        {
            case State.Prepare:
                if (!gm.isPlaying)
                {
                    Finish("게임이 진행 중이 아니라 중지");
                    return;
                }
                if (PlaceMinion(gm, CurStep))
                    StartWave(gm);
                break;
            case State.Running:
                if (gm.isBreakTime || gm.gameTimer - waveStartTime > TIMEOUT)
                {
                    EndWave(gm, gm.isBreakTime ? null : "시간 초과");
                    waveStep++;
                    if (waveStep >= plan.Length)
                        StartNextMinion();
                    else
                    {
                        state = State.Pause;
                        pauseUntil = Time.realtimeSinceStartup + BREAK_PAUSE;
                    }
                }
                break;
            case State.Pause:
                if (Time.realtimeSinceStartup < pauseUntil)
                    break;
                if (!CurStep.place || PlaceMinion(gm, CurStep))
                    StartWave(gm);
                break;
        }
    }

    // 필드 정리 → 칸 (3,2)에 그 단계 레벨(·진화) 미니언
    static bool PlaceMinion(GameManager gm, Step step)
    {
        Wave wave = gm.CurrentWave;
        if (wave != null && !wave.isEnd)
        {
            wave.isSpawnEnd = true;
            wave.EndWave();
        }
        EnemyFieldController.Instance.ClearAllEnemies();
        GameTestUtil.ClearFieldMinions();
        foreach (Mine mine in Object.FindObjectsByType<Mine>(FindObjectsSortMode.None))
            mine.SendMessage("Release", SendMessageOptions.DontRequireReceiver);

        Tile tile = TileManager.Instance.GetTile(TILE);
        if (tile == null)
        {
            Finish($"칸 {TILE} 없음");
            return false;
        }
        if (tile.isBlocked)
            tile.Unblock();
        if (ReferenceEquals(tile.tileObject, Slime.Instance))
        {
            Tile other = TileManager.Instance.tiles.LastOrDefault(t => t.IsEmpty && t != tile && !t.isBlocked);
            TileManager.Instance.RemoveTileObject(Slime.Instance);
            other?.SetTileObject(Slime.Instance);
        }
        Minion m = GameTestUtil.SpawnMinion(current, step.mergeLevel, step.evolve, tile);
        if (m == null)
        {
            Debug.LogWarning($"[BalanceWatch] {current} 소환 실패 → 건너뜀");
            StartNextMinion();
            return false;
        }
        return true;
    }

    static void StartWave(GameManager gm)
    {
        int waveNum = CurStep.wave;
        DamageMeterSystem.Clear();
        kills = leaked = 0;
        waveStartTime = gm.gameTimer;
        gm.isBreakTime = true;
        gm.breakTimeNextWaveIdx = waveNum - 1;
        gm.EndBreakTime();
        state = State.Running;
        string msg = $"[{total - queue.Count}/{total}] {UnitLabel(CurStep)} — Wave {waveNum}";
        ToastCanvas.Toast(msg);
        Debug.Log("[BalanceWatch] " + msg);
    }

    static void EndWave(GameManager gm, string note)
    {
        if (state != State.Running && state != State.Pause)
            return;
        if (state == State.Pause)
            return;
        double damage = DamageMeterSystem.GetDamage(current);
        float time = gm != null ? gm.gameTimer - waveStartTime : 0f;
        string line = $"{UnitLabel(CurStep)}({current}) Wave {CurStep.wave}: 피해 {damage:N0} · 처치 {kills} · 경로 끝 {leaked} · {time:0.0}초" + (note != null ? $" ({note})" : "");
        lines.Add(line);
        Debug.Log("[BalanceWatch] " + line);
    }

    static void OnEnemyDead(EnemyDeadEvent e)
    {
        if (state != State.Running || e.enemy == null)
            return;
        if (e.enemy.CurHp <= 0)
            kills++;
        else
            leaked++;
    }

    static string UnitLabel(Step st) => st.evolve
        ? $"{TranslateManager.GetText($"Minion.{current}.Evolution")} 진화 Lv.{st.mergeLevel + 1}"
        : $"{TranslateManager.GetText($"Minion.{current}")} Lv.{st.mergeLevel + 1}";
    static string StepLabel(Step st) => $"Lv.{st.mergeLevel + 1}{(st.evolve ? " 진화" : "")} W{st.wave}";
}
