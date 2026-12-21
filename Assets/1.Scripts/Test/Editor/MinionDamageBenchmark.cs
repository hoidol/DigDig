using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 미니언 피해 측정 (MinionTestWindow · 자동 테스트 MinionDamageBenchmarkRun에서 실행, InGame Play 중, 에디터 전용)
// (2026-12-18 사용자) 조건 하나로 고정:
//   칸 (3,2)에 미니언 1마리 · wave 19, 20 차례로(실제 게임처럼 wave 20 엘리트 포함) · Lv.1~4 기본형 + Lv.5 진화형(진화 없는 종은 Lv.5 기본형) · 상성 무시
//   wave를 처음부터 끝까지(적 전부 처리 또는 wave 시간 초과) 돌려 그 미니언이 준 피해(DamageMeterSystem)를 잰다
// 결과는 Library/MinionDamageResults.json에 종·wave·레벨별로 쌓이고(같은 것은 덮어씀) 측정마다
// Assets/MinionDamageTest/MinionDamage_{난이도}_Wave19_20_Tile32.xlsx 를 다시 만든다
//   요약 = 미니언마다 wave 19 · wave 20 · 합계 (Lv.1~5) + 합계 Lv.5/Lv.1 배율, 상세 = 측정 한 번에 한 줄
// 측정 중: 슬라임 무적·슬라임 공격 끔·성장 능력 제거(다시 안 생김 → 측정 후엔 Play를 다시 시작 권장), 속도 = TIME_SCALE
public static class MinionDamageBenchmark
{
    public static readonly int[] WAVES = { 19, 20 };
    public static readonly Vector2Int DEFAULT_TILE = new Vector2Int(3, 2);
    // (2026-12-21 사용자) 칸 바꿔 재기: 프로젝트 Library/MinionDamageTile.txt("2,2")가 있으면 그 칸 (TILE=22 Tools/bench-minions.sh Ray)
    //   결과 저장·엑셀도 칸별로 따로 (기본 칸 결과를 덮어쓰지 않음)
    public static Vector2Int TILE = DEFAULT_TILE;
    const string TILE_FILE = "Library/MinionDamageTile.txt";
    static void LoadTile()
    {
        TILE = DEFAULT_TILE;
        if (!File.Exists(TILE_FILE))
            return;
        string[] p = File.ReadAllText(TILE_FILE).Split(',', ' ', '\n');
        var nums = p.Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        if (nums.Length >= 2 && int.TryParse(nums[0], out int x) && int.TryParse(nums[1], out int y))
            TILE = new Vector2Int(x, y);
    }
    public const string OUTPUT_FOLDER = "Assets/MinionDamageTest";
    static string STORE_PATH => TILE == DEFAULT_TILE ? "Library/MinionDamageResults.json" : $"Library/MinionDamageResults_Tile{TILE.x}{TILE.y}.json";
    const int RANDOM_SEED = 1234;
    const float EXTRA_TIMEOUT = 30f; // wave 시간 + 이만큼 지나도 안 끝나면 강제 종료 (게임 시간)
    public const float TIME_SCALE = 10f; // 측정 속도 (너무 올리면 프레임당 이동이 커져 판정이 부정확해짐)

    [Serializable]
    public class Result
    {
        public string difficulty;
        public int wave; // 표시 번호
        public string key;
        public int mergeLevel;
        public bool evolved;       // Lv.5 진화형
        public float attackPower;
        public float attackSpeed;
        public double damage;      // 이 미니언(key)이 준 피해
        public double totalDamage; // 모든 미니언 피해
        public float duration;     // wave 시작 ~ 끝 (게임 시간 초)
        public int kills;
        public int leaked;         // 경로 끝 도착
        public bool timeout;
        public string measuredAt;
    }

    [Serializable]
    class Store { public List<Result> results = new(); }

    enum State { Idle, Prepare, Running }

    struct Job { public string key; public int lv; public int wave; }

    static State state = State.Idle;
    static readonly Queue<Job> queue = new();
    static Job current;
    static bool currentEvolved;
    static float prevTimeScale;
    static float startGameTime;
    static int kills, leaked;
    static float attackPower, attackSpeed;
    static int totalCount;
    static bool subscribed;
    static bool warnedFileLocked;

    public static bool IsRunning => state != State.Idle;
    public static string Progress => IsRunning
        ? $"{totalCount - queue.Count}/{totalCount}  wave {current.wave} {current.key} Lv.{current.lv + 1}  ({(state == State.Running ? $"{GameManager.Instance.gameTimer - startGameTime:0}초" : "준비")})"
        : "";

    static string Difficulty() => GameManager.Instance != null && GameManager.Instance.stageData != null ? GameManager.Instance.stageData.key : UserDataManager.difficultyType.ToString();

    public static string GetOutputPath() => MakePath(Difficulty());

    static string MakePath(string difficulty) => $"{OUTPUT_FOLDER}/MinionDamage_{difficulty}_Wave{string.Join("_", WAVES)}_Tile{TILE.x}{TILE.y}.xlsx";

    // 종마다 wave 19 · 20 × Lv.1~5 (Lv.5는 진화형)
    public static void Run(IEnumerable<string> keys)
    {
        if (IsRunning)
            return;
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsGameStarted || !gm.isPlaying)
        {
            Debug.LogWarning("[MinionDamage] 게임이 시작된 뒤에 실행하세요");
            return;
        }
        LoadTile();
        queue.Clear();
        List<string> keyList = keys.ToList();
        foreach (int wave in WAVES)
            foreach (string key in keyList)
                for (int lv = 0; lv <= MinionData.MAX_MERGE_LEVEL; lv++)
                    queue.Enqueue(new Job { key = key, lv = lv, wave = Mathf.Clamp(wave, 1, GameSetting.LAST_WAVE) });
        totalCount = queue.Count;
        if (totalCount == 0)
            return;

        GameManager.forceBattleWaveForTest = false; // 엘리트 wave는 실제 게임처럼
        DefenceInfo.ignoreForTest = true;           // 상성 무시
        prevTimeScale = Time.timeScale;
        warnedFileLocked = false;

        Slime.Instance.enabled = false; // 슬라임 공격(Weapon) 끔
        // 슬라임 성장 능력 전부 제거 (패시브 공격·버프 칸 없이 미니언만 측정, 다시 안 생김)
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
        NextRun();
        Debug.Log($"[MinionDamage] 측정 시작: {totalCount}회 (wave {string.Join(",", WAVES)}, 칸 {TILE}, x{TIME_SCALE})");
    }

    public static void Stop()
    {
        if (!IsRunning)
            return;
        Finish("중지");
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
        if (subscribed)
        {
            GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDead);
            subscribed = false;
        }
        GameManager.forceBattleWaveForTest = false;
        DefenceInfo.ignoreForTest = false;
        if (Application.isPlaying)
        {
            Time.timeScale = prevTimeScale;
            if (Slime.Instance != null)
                Slime.Instance.enabled = true;
        }
        AssetDatabase.Refresh();
        Debug.Log($"[MinionDamage] {reason} → {(GameManager.Instance != null ? GetOutputPath() : OUTPUT_FOLDER)}");
    }

    static void NextRun()
    {
        if (queue.Count == 0)
        {
            Finish("측정 완료");
            return;
        }
        current = queue.Dequeue();
        state = State.Prepare;
    }

    static void Update()
    {
        if (!Application.isPlaying || GameManager.Instance == null || Slime.Instance == null)
            return;
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        slime.enabled = false; // 슬라임 공격 끔 (다른 곳에서 켜도 측정 중엔 계속 끔)
        if (slime.health != null && slime.health.curHp < slime.MaxHp)
            slime.health.curHp = slime.MaxHp; // 무적 (시간 초과 피해로 죽지 않게)
        Time.timeScale = TIME_SCALE;

        switch (state)
        {
            case State.Prepare:
                if (!gm.isPlaying)
                {
                    Finish("게임이 진행 중이 아니라 중지");
                    return;
                }
                StartRun(gm);
                break;
            case State.Running:
                float elapsed = gm.gameTimer - startGameTime;
                if (gm.isBreakTime || elapsed > GameSetting.WAVE_TIME + EXTRA_TIMEOUT)
                {
                    EndRun(gm, timeout: !gm.isBreakTime);
                    NextRun();
                }
                break;
        }
    }

    static void StartRun(GameManager gm)
    {
        CleanField(gm);

        // 슬라임이 측정 칸에 있으면 비켜 둠
        Tile tile = TileManager.Instance.GetTile(TILE);
        if (tile == null)
        {
            Finish($"칸 {TILE} 없음");
            return;
        }
        if (tile.isBlocked)
            tile.Unblock();
        if (ReferenceEquals(tile.tileObject, Slime.Instance))
        {
            Tile other = TileManager.Instance.tiles.LastOrDefault(t => t.IsEmpty && t != tile);
            TileManager.Instance.RemoveTileObject(Slime.Instance);
            other?.SetTileObject(Slime.Instance);
        }
        if (tile.tileObject != null)
        {
            Finish($"칸 {TILE}이 비어 있지 않음");
            return;
        }

        UnityEngine.Random.InitState(RANDOM_SEED);
        Minion minion = Slime.Instance.AddMinion(current.key, current.lv);
        tile.SetTileObject(minion);
        currentEvolved = false;
        if (current.lv == MinionData.MAX_MERGE_LEVEL && minion.CanEvolve)
        {
            minion.Evolve(); // Lv.5 = 진화형
            currentEvolved = true;
        }
        attackPower = minion.statDic.TryGetValue(StatType.AttackPower, out float ap) ? ap : 0;
        attackSpeed = minion.AttackSpeed;

        DamageMeterSystem.Clear();
        kills = leaked = 0;
        startGameTime = gm.gameTimer;
        // 브레이크타임 → Next와 같은 경로로 wave 시작
        gm.isBreakTime = true;
        gm.breakTimeNextWaveIdx = current.wave - 1;
        gm.EndBreakTime();
        state = State.Running;
    }

    // 이전 측정의 wave·적·미니언·지뢰 정리
    static void CleanField(GameManager gm)
    {
        Wave wave = gm.CurrentWave;
        if (wave != null && !wave.isEnd)
        {
            wave.isSpawnEnd = true;
            wave.EndWave();
        }
        EnemyFieldController.Instance.ClearAllEnemies();
        foreach (Minion m in MinionFieldController.Instance.activeminions.ToList())
            if (m != null && TileManager.Instance.GetTile(m) != null)
                MinionFieldController.Instance.RemoveFieldMinion(m);
        // 지뢰는 미니언이 사라져도 남으므로 회수
        foreach (Mine mine in UnityEngine.Object.FindObjectsByType<Mine>(FindObjectsSortMode.None))
            mine.SendMessage("Release", SendMessageOptions.DontRequireReceiver);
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

    static void EndRun(GameManager gm, bool timeout)
    {
        var result = new Result
        {
            difficulty = gm.stageData != null ? gm.stageData.key : "",
            wave = current.wave,
            key = current.key,
            mergeLevel = current.lv,
            evolved = currentEvolved,
            attackPower = attackPower,
            attackSpeed = attackSpeed,
            damage = DamageMeterSystem.GetDamage(current.key),
            totalDamage = DamageMeterSystem.TotalDamage,
            duration = gm.gameTimer - startGameTime,
            kills = kills,
            leaked = leaked,
            timeout = timeout,
            measuredAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
        };
        if (timeout)
        {
            // wave가 안 끝났으면 정리해 두고 다음 측정에서 새로 시작
            Wave wave = gm.CurrentWave;
            if (wave != null && !wave.isEnd)
                wave.EndWave();
        }
        Debug.Log($"[MinionDamage] wave {result.wave} {result.key} Lv.{result.mergeLevel + 1}{(result.evolved ? " 진화" : "")}: 피해 {result.damage:N0} / {result.duration:0.0}초, 처치 {result.kills}, 경로 끝 {result.leaked}{(timeout ? " (시간 초과)" : "")}");

        Store store = LoadStore();
        store.results.RemoveAll(r => r.difficulty == result.difficulty && r.wave == result.wave && r.key == result.key && r.mergeLevel == result.mergeLevel);
        store.results.Add(result);
        SaveStore(store);
        WriteExcel(store, result.difficulty);
    }

    static Store LoadStore()
    {
        try
        {
            if (File.Exists(STORE_PATH))
                return JsonUtility.FromJson<Store>(File.ReadAllText(STORE_PATH)) ?? new Store();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[MinionDamage] 저장된 결과 읽기 실패: {e.Message}");
        }
        return new Store();
    }

    static void SaveStore(Store store) => File.WriteAllText(STORE_PATH, JsonUtility.ToJson(store, true));

    // 저장된 결과로 엑셀 다시 만들기 (창의 "엑셀 다시 만들기" 버튼)
    public static void RewriteExcel()
    {
        WriteExcel(LoadStore(), Difficulty());
        AssetDatabase.Refresh();
    }

    static string LevelLabel(int lv) => lv == MinionData.MAX_MERGE_LEVEL ? $"Lv.{lv + 1} 진화" : $"Lv.{lv + 1}";

    static void WriteExcel(Store store, string difficulty)
    {
        List<Result> results = store.results.Where(r => r.difficulty == difficulty && WAVES.Contains(r.wave)).ToList();
        string path = MakePath(difficulty);
        int maxLv = MinionData.MAX_MERGE_LEVEL;
        int lvCount = maxLv + 1;

        var xlsx = new SimpleXlsxWriter();

        // 요약: 미니언마다 한 줄 = wave 19 (Lv.1~5) · wave 20 (Lv.1~5) · 합계 (Lv.1~5) · 합계 Lv.5/Lv.1 배율
        var widths = new List<float> { 10, 14 };
        for (int i = 0; i < (WAVES.Length + 1) * lvCount; i++) widths.Add(13);
        widths.Add(12);
        List<object[]> summary = xlsx.AddSheet("요약", widths.ToArray());
        var head = new List<object> { "Key", "이름" };
        foreach (int wave in WAVES)
            for (int lv = 0; lv <= maxLv; lv++) head.Add($"W{wave} {LevelLabel(lv)}");
        for (int lv = 0; lv <= maxLv; lv++) head.Add($"합계 {LevelLabel(lv)}");
        head.Add($"합계 Lv.{lvCount}/Lv.1");
        summary.Add(head.ToArray());
        foreach (var g in results.GroupBy(r => r.key).OrderBy(g => GameSetting.GetMinionOrder(g.Key)).ThenBy(g => g.Key))
        {
            var row = new List<object> { g.Key, MinionName(g.Key) };
            foreach (int wave in WAVES)
                for (int lv = 0; lv <= maxLv; lv++)
                {
                    Result r = g.FirstOrDefault(x => x.wave == wave && x.mergeLevel == lv);
                    row.Add(r != null ? (object)Math.Round(r.damage) : null);
                }
            var sums = new double?[lvCount];
            for (int lv = 0; lv <= maxLv; lv++)
            {
                var rs = WAVES.Select(w => g.FirstOrDefault(x => x.wave == w && x.mergeLevel == lv)).ToList();
                sums[lv] = rs.All(r => r != null) ? rs.Sum(r => r.damage) : null; // 두 wave 다 재야 합계
                row.Add(sums[lv].HasValue ? (object)Math.Round(sums[lv].Value) : null);
            }
            row.Add(sums[0] > 0 && sums[maxLv].HasValue ? (object)Math.Round(sums[maxLv].Value / sums[0].Value, 2) : null);
            summary.Add(row.ToArray());
        }

        // 상세: 측정 한 번에 한 줄
        List<object[]> detail = xlsx.AddSheet("상세", new float[] { 10, 14, 8, 10, 10, 10, 10, 14, 14, 10, 10, 8, 10, 10, 10, 18 });
        detail.Add(new object[] { "Key", "이름", "wave", "레벨", "진화", "공격력", "공속", "피해(이 종)", "피해(전체)", "DPS", "진행 시간", "처치", "경로 끝", "시간 초과", "난이도", "측정 시각" });
        foreach (Result r in results.OrderBy(r => GameSetting.GetMinionOrder(r.key)).ThenBy(r => r.key).ThenBy(r => r.wave).ThenBy(r => r.mergeLevel))
        {
            detail.Add(new object[]
            {
                r.key, MinionName(r.key), r.wave, $"Lv.{r.mergeLevel + 1}", r.evolved ? "O" : "", Math.Round(r.attackPower, 2), Math.Round(r.attackSpeed, 2),
                Math.Round(r.damage), Math.Round(r.totalDamage), r.duration > 0 ? Math.Round(r.damage / r.duration, 1) : 0,
                Math.Round(r.duration, 1), r.kills, r.leaked, r.timeout ? "O" : "", r.difficulty, r.measuredAt,
            });
        }

        try
        {
            Directory.CreateDirectory(OUTPUT_FOLDER); // 폴더를 지워도 다시 만듦
            xlsx.Save(path);
        }
        catch (IOException e)
        {
            if (!warnedFileLocked)
                Debug.LogWarning($"[MinionDamage] 엑셀 저장 실패 (엑셀에서 열려 있으면 닫아 주세요. 결과는 계속 쌓이고 다음 측정 때 다시 저장): {e.Message}");
            warnedFileLocked = true;
        }
    }

    static string MinionName(string key)
    {
        string name = TranslateManager.GetText($"Minion.{key}");
        return string.IsNullOrEmpty(name) || name.StartsWith("*") ? key : name;
    }
}
