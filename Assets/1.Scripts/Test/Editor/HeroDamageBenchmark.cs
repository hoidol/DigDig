using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// (2026-11-25) 용사 피해 측정 (MinionTestWindow "용사 테스트"에서 실행, InGame Play 중, 에디터 전용)
// 미니언 없이 슬라임(용사) 혼자 칸 TileIndex(기본 (2,2))에서 지정 wave를 처음부터 끝까지 돌려 슬라임이 준 피해를 잰다 (DamageMeterSystem 슬라임 피해)
//   구분 = 기본 공격 / 1단계 스킬 / 2단계 스킬 (HeroSlimeAbility.TAG_*). 3단계 공용 스킬·매의 눈 같은 버프는 기본 공격 피해에 섞여 들어감
// 용사 레벨(1~12, 여러 레벨 한 번에 가능) = 그 레벨까지의 HeroData 스탯·해방 스킬, 스킬 강화 옵션 = 1·2단계 스킬 강화 카드를 고른 상태
// 스킬은 에너지가 모이면 자동 사용 (위치 지정 스킬 = 적이 가장 몰린 곳), 에너지는 실제처럼 충전
// 결과: Library/HeroDamageTest.json 누적 → Assets/MinionDamageTest/HeroDamage_{난이도}_Wave{N}.xlsx (요약 + 상세)
// 측정 중: 슬라임 무적, 필드 미니언·적 정리, 슬라임 성장 능력은 측정마다 새로 장착 (측정 후엔 Play를 다시 시작 권장)
public static class HeroDamageBenchmark
{
    // (2026-12-02) 측정 칸 (기본 (2,2), 자동 측정에서 바꿈. (2,2)가 아니면 엑셀 파일 이름 뒤 _Tile{x}{y})
    public static readonly Vector2Int DEFAULT_TILE = new Vector2Int(2, 2); // (2026-12-18) 미니언 측정에서 옮겨 옴
    public static Vector2Int TileIndex = DEFAULT_TILE;
    static Vector2Int runTile;
    const string STORE_PATH = "Library/HeroDamageTest.json";
    const int RANDOM_SEED = 1234;
    const float EXTRA_TIMEOUT = 30f;
    const float MAX_WAVE_TIME = 180f; // 슬라임 혼자라 적이 경로 끝까지 가도 wave는 끝남. 그래도 안 끝나면 강제 종료

    [Serializable]
    public class Result
    {
        public string difficulty;
        public int wave;
        public string hero;
        public int level;
        public bool enhanced;
        public float attackPower;
        public float attackSpeed;
        public double damage;
        public double basicDamage;
        public double skill1Damage;
        public double skill2Damage;
        public int skill1Uses, skill2Uses, skill3Uses;
        public float duration;
        public int kills;
        public int leaked;
        public bool timeout;
        public bool noEliteBoss;
        public bool noDefence;
        public string tile; // (2026-12-02) 측정 칸 "x,y" (비면 (2,2))
        public bool noSkill; // (2026-12-02) 스킬 안 씀 = 기본 공격만
        // (2026-12-02) 정예 칸 고정 + 그 칸에 미니언: 칸(용사 기준 차이 "dx,dy;…") · 미니언 key("A,B") · 미니언 피해 (damage = 용사만, 합산 = damage + minionDamage)
        public string eliteOffsets;
        public string eliteMinions;
        public double minionDamage;
        public int extraElite;            // (2026-12-03) wave 시작 때 더 소환한 엘리트 수
        public string minionDamageByKey;  // (2026-12-03) 정예 칸 미니언 종별 피해 "Random:123,Iron:456"
        public string measuredAt;
    }

    [Serializable]
    class Store { public List<Result> results = new(); }

    enum State { Idle, Prepare, Running }

    static State state = State.Idle;
    static readonly Queue<(AbilityData hero, int level)> queue = new();
    static AbilityData current;
    static int waveNum, heroLevel;
    static bool enhance, noEliteBoss, noDefence, subscribed, warnedFileLocked;
    // (2026-12-02) false면 스킬을 쓰지 않고 기본 공격만 잰다 (에너지가 판마다 1번밖에 안 모여 스킬 선택에 따라 결과가 출렁여서)
    public static bool UseSkills = true;
    // (2026-12-07) 눈으로 보며 돌릴 때 배속 (0 = 기본 최대 x10)
    public static float TimeScaleOverride;
    static bool runUseSkills;
    // (2026-12-02) 정예 칸 고정 (null = 용사 프리팹 값) + 그 칸마다 미니언(머지 레벨 EliteMinionLevel)을 올림
    //   EliteMinionKeys가 비면 게임에서 쓰는 미니언 중 랜덤(시드 고정)으로 칸 수만큼 한 번 뽑아 모든 용사·레벨에 같은 미니언
    public static Vector2Int[] EliteOffsets;
    public static string[] EliteMinionKeys;
    public static int EliteMinionLevel;
    static Vector2Int[] runOffsets;
    static string[] runMinionKeys;
    // (2026-12-03) wave 시작 때 엘리트 N마리 추가 (그 wave 방어 타입, 강적 관련 버프·처럴 확인용)
    public static int ExtraEliteCount;
    static int runExtraElite;
    static float prevTimeScale, startGameTime;
    static int kills, leaked, totalCount;
    static readonly int[] uses = new int[HeroSlimeAbility.SKILL_COUNT];

    public static bool IsRunning => state != State.Idle;
    public static string Progress => IsRunning
        ? $"{totalCount - queue.Count}/{totalCount}  {current?.title} Lv.{heroLevel}{(enhance ? " 강화" : "")}  ({(state == State.Running ? $"{GameManager.Instance.gameTimer - startGameTime:0}초" : "준비")})"
        : "";

    public static string GetOutputPath(int wave) => GetOutputPathFor(Difficulty(), wave, TileIndex);

    static string Difficulty() => GameManager.Instance != null && GameManager.Instance.stageData != null
        ? GameManager.Instance.stageData.key : UserDataManager.difficultyType.ToString();

    public static void Run(IEnumerable<AbilityData> heroes, int wave, int level, bool enhanceSkills, bool withoutEliteBoss, bool ignoreDefence)
        => Run(heroes, wave, new[] { level }, enhanceSkills, withoutEliteBoss, ignoreDefence);

    // (2026-12-02) 여러 레벨을 한 번에 (용사마다 레벨 순서대로)
    public static void Run(IEnumerable<AbilityData> heroes, int wave, IEnumerable<int> levels, bool enhanceSkills, bool withoutEliteBoss, bool ignoreDefence)
    {
        if (IsRunning)
            return;
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsGameStarted || !gm.isPlaying)
        {
            Debug.LogWarning("[HeroDamage] 게임이 시작된 뒤에 실행하세요");
            return;
        }
        queue.Clear();
        int[] lvs = levels.Select(l => Mathf.Clamp(l, 1, GameSetting.SLIME_MAX_LEVEL)).Distinct().ToArray();
        foreach (AbilityData h in heroes)
            if (h != null && h.prefab is HeroSlimeAbility)
                foreach (int lv in lvs)
                    queue.Enqueue((h, lv));
        totalCount = queue.Count;
        if (totalCount == 0)
            return;
        waveNum = Mathf.Clamp(wave, 1, GameSetting.LAST_WAVE);
        runTile = TileIndex;
        runUseSkills = UseSkills;
        runExtraElite = Mathf.Max(0, ExtraEliteCount);
        runOffsets = EliteOffsets != null && EliteOffsets.Length > 0 ? (Vector2Int[])EliteOffsets.Clone() : null;
        runMinionKeys = null;
        if (runOffsets != null)
        {
            if (EliteMinionKeys != null && EliteMinionKeys.Length > 0)
                runMinionKeys = EliteMinionKeys;
            else
            {
                var rng = new System.Random(RANDOM_SEED);
                runMinionKeys = GameTestUtil.MinionKeys().Where(GameSetting.IsUsedMinion).OrderBy(_ => rng.Next()).Take(runOffsets.Length).ToArray();
            }
        }
        enhance = enhanceSkills;
        noEliteBoss = withoutEliteBoss;
        noDefence = ignoreDefence;
        GameManager.forceBattleWaveForTest = noEliteBoss;
        DefenceInfo.ignoreForTest = noDefence;
        prevTimeScale = Time.timeScale;
        warnedFileLocked = false;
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
        Debug.Log($"[HeroDamage] 측정 시작: {totalCount}회 (wave {waveNum}, Lv.{string.Join(",", lvs)}, 칸 {runTile}{(runUseSkills ? "" : ", 스킬 안 씀")}{(runOffsets != null ? $", 정예 칸 {string.Join(" ", runOffsets.Select(o => runTile + o))} 미니언 {string.Join(",", runMinionKeys)}" : "")}{(enhance ? ", 스킬 강화" : "")})");
    }

    public static void Stop()
    {
        if (IsRunning)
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
            Time.timeScale = prevTimeScale;
        AssetDatabase.Refresh();
        Debug.Log($"[HeroDamage] {reason} → {(GameManager.Instance != null ? GetOutputPathFor(Difficulty(), waveNum, runTile, runOffsets != null) : MinionDamageBenchmark.OUTPUT_FOLDER)}");
    }

    static void NextRun()
    {
        if (queue.Count == 0)
        {
            Finish("측정 완료");
            return;
        }
        (current, heroLevel) = queue.Dequeue();
        state = State.Prepare;
    }

    static void Update()
    {
        if (!Application.isPlaying || GameManager.Instance == null || Slime.Instance == null)
            return;
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        slime.enabled = true;
        if (slime.health != null && slime.health.curHp < slime.MaxHp)
            slime.health.curHp = slime.MaxHp;
        Time.timeScale = TimeScaleOverride > 0f ? TimeScaleOverride : MinionDamageBenchmark.TIME_SCALE;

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
                if (runUseSkills)
                    AutoUseSkills(slime);
                float elapsed = gm.gameTimer - startGameTime;
                if (gm.isBreakTime || elapsed > MAX_WAVE_TIME + EXTRA_TIMEOUT)
                {
                    EndRun(gm, timeout: !gm.isBreakTime);
                    NextRun();
                }
                break;
        }
    }

    // 에너지가 모이면 높은 단계 스킬부터 (위치 지정 = 적이 가장 몰린 곳)
    static void AutoUseSkills(Slime slime)
    {
        HeroSlimeAbility hero = slime.abilityInventory.Get<HeroSlimeAbility>();
        if (hero == null)
            return;
        for (int idx = hero.UnlockedSkillCount - 1; idx >= 0; idx--)
        {
            if (hero.Charges < hero.GetSkillCost(idx))
                continue;
            HeroSlimeAbility.UseResult r;
            if (idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx))
            {
                if (!HeroSlimeAbility.FindDensest(Mathf.Max(1f, hero.GetTargetRadius(idx)), out Vector2 pos))
                    continue;
                r = hero.TryUseSkillAt(idx, pos);
                hero.UseAllPendingPicksAt(idx, pos); // (2026-12-15) 여러 번 누르는 스킬 (레인저 매의 눈)
            }
            else
                r = hero.TryUseSkill(idx);
            if (r == HeroSlimeAbility.UseResult.Used)
            {
                uses[idx]++;
                return;
            }
        }
    }

    // 용사 장착 = GameTestUtil.EquipHero (기기 테스트 패널·창·자동 테스트 공용)
    public static HeroSlimeAbility EquipHero(AbilityData heroData, int level, bool enhanceSkills) => GameTestUtil.EquipHero(heroData, level, enhanceSkills);

    static void StartRun(GameManager gm)
    {
        CleanField(gm);
        Tile tile = TileManager.Instance.GetTile(runTile);
        if (tile == null)
        {
            Finish($"칸 {runTile} 없음");
            return;
        }
        if (tile.isBlocked)
            tile.Unblock();
        Slime slime = Slime.Instance;
        if (!ReferenceEquals(tile.tileObject, slime))
        {
            if (tile.tileObject != null)
            {
                Finish($"칸 {runTile}이 비어 있지 않음");
                return;
            }
            TileManager.Instance.RemoveTileObject(slime);
            tile.SetTileObject(slime);
            slime.transform.position = tile.transform.position;
        }

        UnityEngine.Random.InitState(RANDOM_SEED);
        HeroSlimeAbility hero = GameTestUtil.EquipHero(current, heroLevel, enhance, runOffsets);
        if (hero == null)
        {
            Finish($"{current.key} 용사 장착 실패");
            return;
        }
        // 정예 칸마다 미니언 (용사를 장착해 정예 칸이 정해진 뒤에 올려야 버프를 받음)
        if (runOffsets != null)
            for (int i = 0; i < runOffsets.Length && i < runMinionKeys.Length; i++)
            {
                Tile t = TileManager.Instance.GetTile(runTile + runOffsets[i]);
                if (t == null)
                {
                    Finish($"정예 칸 {runTile + runOffsets[i]} 없음");
                    return;
                }
                if (t.isBlocked)
                    t.Unblock();
                if (GameTestUtil.SpawnMinion(runMinionKeys[i], EliteMinionLevel, false, t) == null)
                {
                    Finish($"정예 칸 {runTile + runOffsets[i]}에 {runMinionKeys[i]} 소환 실패");
                    return;
                }
            }
        Array.Clear(uses, 0, uses.Length);
        DamageMeterSystem.Clear();
        kills = leaked = 0;
        startGameTime = gm.gameTimer;
        gm.isBreakTime = true;
        gm.breakTimeNextWaveIdx = waveNum - 1;
        gm.EndBreakTime();
        if (runExtraElite > 0)
            GameTestUtil.SpawnEnemies(EnemyType.Elite, GameManager.GetWaveDefenceType(gm.waveIdx), runExtraElite);
        state = State.Running;
    }

    static void CleanField(GameManager gm)
    {
        Wave wave = gm.CurrentWave;
        if (wave != null && !wave.isEnd)
        {
            wave.isSpawnEnd = true;
            wave.EndWave();
        }
        EnemyFieldController.Instance.ClearAllEnemies();
        // (2026-12-08) 용사만 측정: 칸에 있든 없든 살아 있는 미니언 전부 제거
        foreach (Minion m in MinionFieldController.Instance.activeminions.ToList())
        {
            if (m != null)
                MinionFieldController.Instance.RemoveFieldMinion(m);
        }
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
        Slime slime = Slime.Instance;
        var result = new Result
        {
            difficulty = gm.stageData != null ? gm.stageData.key : "",
            wave = waveNum,
            hero = current.key,
            level = heroLevel,
            enhanced = enhance,
            attackPower = slime.statMgr.AttackPower,
            attackSpeed = slime.statMgr.AttackSpeed,
            damage = DamageMeterSystem.SlimeTotalDamage,
            basicDamage = DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_BASIC),
            skill1Damage = DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_SKILL1),
            skill2Damage = DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_SKILL2),
            skill1Uses = uses[0], skill2Uses = uses[1], skill3Uses = uses[2],
            duration = gm.gameTimer - startGameTime,
            kills = kills,
            leaked = leaked,
            timeout = timeout,
            noEliteBoss = noEliteBoss,
            noDefence = noDefence,
            tile = TileKey(runTile),
            noSkill = !runUseSkills,
            eliteOffsets = runOffsets != null ? string.Join(";", runOffsets.Select(o => $"{o.x},{o.y}")) : "",
            eliteMinions = runMinionKeys != null ? string.Join(",", runMinionKeys) + $"@{EliteMinionLevel}" : "",
            minionDamage = DamageMeterSystem.TotalDamage,
            extraElite = runExtraElite,
            minionDamageByKey = runMinionKeys != null ? string.Join(",", runMinionKeys.Distinct().Select(k => $"{k}:{Math.Round(DamageMeterSystem.GetDamage(k))}")) : "",
            measuredAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
        };
        if (timeout)
        {
            Wave wave = gm.CurrentWave;
            if (wave != null && !wave.isEnd)
                wave.EndWave();
        }
        Debug.Log($"[HeroDamage] {current.title} Lv.{heroLevel}{(enhance ? " 강화" : "")}: 피해 {result.damage:N0} (기본 {result.basicDamage:N0} / 스킬1 {result.skill1Damage:N0} / 스킬2 {result.skill2Damage:N0}) / {result.duration:0.0}초, 처치 {kills}, 경로 끝 {leaked}");

        Store store = LoadStore();
        store.results.RemoveAll(r => r.difficulty == result.difficulty && r.wave == result.wave && r.hero == result.hero && r.level == result.level
                                     && r.enhanced == result.enhanced && r.noEliteBoss == result.noEliteBoss && r.noDefence == result.noDefence && TileOf(r) == result.tile && r.noSkill == result.noSkill
                                     && (r.eliteOffsets ?? "") == result.eliteOffsets && (r.eliteMinions ?? "") == result.eliteMinions && r.extraElite == result.extraElite);
        store.results.Add(result);
        File.WriteAllText(STORE_PATH, JsonUtility.ToJson(store, true));
        WriteExcel(store, result.difficulty, result.wave, runTile, runOffsets != null);
    }

    static string TileKey(Vector2Int t) => $"{t.x},{t.y}";
    static string TileOf(Result r) => string.IsNullOrEmpty(r.tile) ? TileKey(DEFAULT_TILE) : r.tile;

    static Store LoadStore()
    {
        try
        {
            if (File.Exists(STORE_PATH))
                return JsonUtility.FromJson<Store>(File.ReadAllText(STORE_PATH)) ?? new Store();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[HeroDamage] 저장된 결과 읽기 실패: {e.Message}");
        }
        return new Store();
    }

    public static void RewriteExcel(int wave)
    {
        WriteExcel(LoadStore(), Difficulty(), wave, TileIndex, false);
        AssetDatabase.Refresh();
    }

    static bool IsElite(Result r) => !string.IsNullOrEmpty(r.eliteOffsets);

    static void WriteExcel(Store store, string difficulty, int wave, Vector2Int tile, bool elite)
    {
        string tileKey = TileKey(tile);
        List<Result> results = store.results.Where(r => r.difficulty == difficulty && r.wave == wave && TileOf(r) == tileKey && IsElite(r) == elite)
            .OrderBy(r => r.hero).ThenBy(r => r.level).ThenBy(r => r.enhanced).ToList();
        var xlsx = new SimpleXlsxWriter();

        // (2026-12-02) 요약 = 행 용사, 열 레벨(Lv.1~), 칸 총 피해 (스킬 강화·상성·엘리트 조건이 다르면 이름 뒤에 표시해 따로 한 줄)
        int[] levels = results.Select(r => r.level).Distinct().OrderBy(l => l).ToArray();
        // (2026-12-02) 정예 칸 + 미니언 측정 = 합산 / 용사만 / 미니언만 3장
        var sums = elite
            ? new (string name, Func<Result, double> get)[] { ("합산", r => r.damage + r.minionDamage), ("용사만", r => r.damage), ("미니언만", r => r.minionDamage) }
            : new (string name, Func<Result, double> get)[] { ("요약", r => r.damage) };
        if (elite) // 정예 칸 미니언 종별 시트 (같은 종이 두 칸이면 합)
            sums = sums.Concat(results.SelectMany(r => (r.eliteMinions ?? "").Split('@')[0].Split(',')).Where(k => k.Length > 0).Distinct()
                .Select(k => ($"{TranslateManager.GetText($"Minion.{k}")}만", (Func<Result, double>)(r => KeyDamage(r, k))))).ToArray();
        foreach (var (name, get) in sums)
        {
            List<object[]> summary = xlsx.AddSheet(name, new[] { 30f }.Concat(levels.Select(_ => 10f)).ToArray());
            summary.Add(new object[] { "용사" }.Concat(levels.Select(l => (object)$"Lv.{l}")).ToArray());
            foreach (var g in results.GroupBy(SummaryRowName))
                summary.Add(new object[] { g.Key }.Concat(levels.Select(l =>
                {
                    Result r = g.FirstOrDefault(x => x.level == l);
                    double v = r != null ? get(r) : double.NaN;
                    return double.IsNaN(v) ? "" : (object)Math.Round(v);
                })).ToArray());

        }

        List<object[]> sheet = xlsx.AddSheet("상세", new float[] { 14, 8, 8, 10, 10, 14, 14, 14, 14, 10, 8, 8, 8, 10, 8, 8, 10, 12, 12, 18 });
        sheet.Add(new object[] { "용사", "레벨", "스킬 강화", "공격력", "공속", "총 피해", "기본 공격", "1단계 스킬", "2단계 스킬", "DPS", "1단계 사용", "2단계 사용", "3단계 사용",
            "진행 시간", "처치", "경로 끝", "시간 초과", "엘리트·보스 없이", "상성 무시", "측정 시각" });
        foreach (Result r in results)
            sheet.Add(new object[]
            {
                HeroName(r.hero), r.level, r.enhanced ? "O" : "", Math.Round(r.attackPower, 2), Math.Round(r.attackSpeed, 2),
                Math.Round(r.damage), Math.Round(r.basicDamage), Math.Round(r.skill1Damage), Math.Round(r.skill2Damage),
                r.duration > 0 ? Math.Round(r.damage / r.duration, 1) : 0, r.skill1Uses, r.skill2Uses, r.skill3Uses,
                Math.Round(r.duration, 1), r.kills, r.leaked, r.timeout ? "O" : "", r.noEliteBoss ? "O" : "", r.noDefence ? "O" : "", r.measuredAt,
            });
        try
        {
            Directory.CreateDirectory(MinionDamageBenchmark.OUTPUT_FOLDER);
            xlsx.Save(GetOutputPathFor(difficulty, wave, tile, elite));
        }
        catch (IOException e)
        {
            if (!warnedFileLocked)
                Debug.LogWarning($"[HeroDamage] 엑셀 저장 실패 (엑셀에서 열려 있으면 닫아 주세요): {e.Message}");
            warnedFileLocked = true;
        }
    }

    static string GetOutputPathFor(string difficulty, int wave, Vector2Int tile, bool elite = false) =>
        $"{MinionDamageBenchmark.OUTPUT_FOLDER}/HeroDamage_{difficulty}_Wave{wave}{(tile != DEFAULT_TILE ? $"_Tile{tile.x}{tile.y}" : "")}{(elite ? "_Elite" : "")}.xlsx";

    static string SummaryRowName(Result r) =>
        HeroName(r.hero) + (IsElite(r) ? $" [{MinionLabel(r.eliteMinions)}]" : "") + (r.extraElite > 0 ? $" +엘리트{r.extraElite}" : "") + (r.noSkill && !IsElite(r) ? " (기본 공격만)" : "") + (r.enhanced ? " (스킬 강화)" : "") + (r.noDefence ? "" : " (상성 포함)") + (r.noEliteBoss ? "" : " (엘리트·보스 포함)");

    // "Flame,Ice@0" → "부리 Lv.1, 송송 Lv.1"
    static string MinionLabel(string s)
    {
        if (string.IsNullOrEmpty(s))
            return "";
        string[] p = s.Split('@');
        int lv = p.Length > 1 && int.TryParse(p[1], out int v) ? v + 1 : 1;
        return string.Join(", ", p[0].Split(',').Select(k => $"{TranslateManager.GetText($"Minion.{k}")} Lv.{lv}"));
    }

    static double KeyDamage(Result r, string key)
    {
        foreach (string part in (r.minionDamageByKey ?? "").Split(','))
        {
            string[] kv = part.Split(':');
            if (kv.Length == 2 && kv[0] == key && double.TryParse(kv[1], out double v))
                return v;
        }
        return double.NaN;
    }

    static string HeroName(string key)
    {
        AbilityData d = SlimeGrowthSetting.Instance != null ? SlimeGrowthSetting.Instance.heroAbilities.FirstOrDefault(h => h != null && h.key == key) : null;
        return d != null && !string.IsNullOrEmpty(d.title) ? d.title : key;
    }
}
